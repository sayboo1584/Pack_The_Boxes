using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace PackTheBoxes
{
    internal sealed class OnlineRoom
    {
        public const int Capacity = 4;

        private readonly GameObject[] prefabs;
        private NetworkManager manager;
        private readonly WarehouseCargoPool cargoPool;
        private ISession session;
        private bool createdRoom;
        private const string JoinProof = "warehouseJoinProof";
        private readonly Dictionary<ulong, string> playerIds = new();
        private bool acceptingConnections = true;
        private Task windowUpdate = Task.CompletedTask;
        public NetworkManager Manager => manager;
        public bool IsHost => createdRoom && IsConnected && manager.IsHost;

        public OnlineRoom(GameObject[] prefabs, WarehouseCargoPool cargoPool)
        {
            this.prefabs = prefabs ?? Array.Empty<GameObject>();
            this.cargoPool = cargoPool;
        }

        public bool IsOpen => session != null;
        public bool IsConnected => manager != null && manager.IsConnectedClient;
        public string Code => createdRoom && session != null ? session.Code : string.Empty;
        public int PlayerCount => session?.PlayerCount ?? 0;
        public string PlayerId(ulong clientId) => playerIds.TryGetValue(clientId, out var id) ? id : null;

        public async Task ConnectAsync(string code, CancellationToken cancellationToken)
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            cancellationToken.ThrowIfCancellationRequested();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            cancellationToken.ThrowIfCancellationRequested();

            EnsureNetworkManager();
            cargoPool.Register(manager);
            acceptingConnections = true;
            playerIds.Clear();
            manager.NetworkConfig.ConnectionData = Array.Empty<byte>();

            if (string.IsNullOrEmpty(code))
            {
                var options = new SessionOptions { IsPrivate = true, MaxPlayers = Capacity }.WithRelayNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(options, cancellationToken);
                createdRoom = true;
                return;
            }

            byte[] nonce = new byte[32];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                rng.GetBytes(nonce);
            manager.NetworkConfig.ConnectionData = nonce;
            var join = new JoinSessionOptions
            {
                PlayerProperties = new Dictionary<string, PlayerProperty>
                {
                    [JoinProof] = new PlayerProperty(Digest(nonce, AuthenticationService.Instance.PlayerId),
                        VisibilityPropertyOptions.Member)
                }
            };
            session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code, join, cancellationToken);
        }

        public bool CanAdmitWorkers => acceptingConnections;

        public void SetJoinWindow(bool open)
        {
            if (!IsHost || acceptingConnections == open)
                return;

            // NGO admission is gated immediately. Lobby visibility catches up asynchronously.
            acceptingConnections = open;
            windowUpdate = UpdateJoinWindowAsync(windowUpdate, session, open);
        }

        private async Task UpdateJoinWindowAsync(Task previous, ISession current, bool open)
        {
            await previous;
            for (int attempt = 0; attempt < 3 && session == current && acceptingConnections == open; attempt++)
            {
                try
                {
                    IHostSession host = current.AsHost();
                    host.IsLocked = !open;
                    await host.SavePropertiesAsync();
                    return;
                }
                catch (SessionException error)
                {
                    if (attempt == 2)
                        Debug.LogWarning($"Warehouse could not update lobby admission: {error.Message}");
                    else
                        await Task.Delay(500 * (attempt + 1));
                }
            }
        }

        public async Task CloseAsync()
        {
            ISession closing = session;
            bool deleteRoom = createdRoom;
            session = null;
            createdRoom = false;
            acceptingConnections = false;
            playerIds.Clear();

            try
            {
                await windowUpdate;
                if (deleteRoom && closing is IHostSession hosting && hosting.IsHost)
                    await hosting.DeleteAsync();
                else if (closing != null && closing.IsMember)
                    await closing.LeaveAsync();
            }
            catch (SessionException) when (manager == null || !manager.IsConnectedClient)
            {
                // The service may already have removed the disconnected room.
            }
            finally
            {
                if (manager != null && manager.IsListening)
                    manager.Shutdown();
            }
        }

        private void EnsureNetworkManager()
        {
            if (manager != null)
            {
                if (manager.ShutdownInProgress || manager.IsListening)
                    throw new InvalidOperationException("The previous network connection is still stopping.");
                return;
            }

            if (NetworkManager.Singleton != null)
                throw new InvalidOperationException("GameScene already has a NetworkManager.");

            var root = new GameObject("Warehouse Network");
            root.SetActive(false);
            var transport = root.AddComponent<UnityTransport>();
            manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = true,
                ConnectionApproval = true,
                ClientConnectionBufferTimeout = 10,
                TickRate = 30
            };
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.OnClientDisconnectCallback += PlayerDisconnected;
            root.SetActive(true);
            foreach (var prefab in prefabs)
            {
                if (prefab != null)
                    manager.AddNetworkPrefab(prefab);
            }
        }
        private async void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                playerIds[request.ClientNetworkId] = AuthenticationService.Instance.PlayerId;
                response.Approved = true;
                return;
            }

            response.Approved = false;
            response.Reason = "Join from the lobby or between shifts.";
            if (!acceptingConnections || request.Payload == null || request.Payload.Length != 32 || session == null)
                return;

            ISession current = session;
            response.Pending = true;
            try
            {
                // Match the Relay connection to the authenticated member who published the nonce digest.
                string player = FindMember(current, request.Payload);
                if (player == null)
                {
                    await current.RefreshAsync();
                    player = FindMember(current, request.Payload);
                }

                if (session == current && acceptingConnections && player != null &&
                    playerIds.Count < Capacity && !playerIds.ContainsValue(player))
                {
                    playerIds[request.ClientNetworkId] = player;
                    response.Approved = true;
                }
            }
            catch (SessionException)
            {
                response.Reason = "Warehouse could not verify session membership.";
            }
            finally
            {
                response.Pending = false;
            }
        }

        private static string FindMember(ISession session, byte[] nonce)
        {
            foreach (IReadOnlyPlayer member in session.Players)
                if (member.Properties.TryGetValue(JoinProof, out PlayerProperty proof) &&
                    string.Equals(proof.Value, Digest(nonce, member.Id), StringComparison.Ordinal))
                    return member.Id;
            return null;
        }

        private static string Digest(byte[] nonce, string playerId)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(
                Convert.ToBase64String(nonce) + ":" + playerId)));
        }

        private async void PlayerDisconnected(ulong clientId)
        {
            if (!playerIds.Remove(clientId, out string player) || clientId == NetworkManager.ServerClientId ||
                !IsHost || manager.ShutdownInProgress)
                return;

            try
            {
                if (session.GetPlayer(player) != null)
                    await session.AsHost().RemovePlayerAsync(player);
            }
            catch (SessionException error)
            {
                Debug.LogWarning($"Warehouse could not remove departed player: {error.Message}");
            }
        }
    }
}
