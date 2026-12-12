using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PackTheBoxes
{
    internal sealed class WarehouseEntry : MonoBehaviour
    {
        private const string GameplayScene = "Assets/Scenes/GameScene.unity";

        private Camera view;
        private Transform savedView;
        private Vector3 previewPosition;
        private Quaternion previewRotation;
        private WarehouseSettings settings;
        private WarehouseMenu menu;
        private LocalWorker worker;
        private WorkerActions activeActions;
        private WarehousePlayArea playArea;
        private WarehouseCargoPool cargoPool;
        private bool workMenuOpen;
        private bool pausedShiftTime;
        private float shiftTimeScale;
        private OnlineRoom room;
        private bool roomBusy;
        private CampaignStore soloStore;
        private CampaignStore hostStore;
        private bool resumeHosted;
        private SupplyShopPanel shop;
        private WarehouseAudio audioDirector;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartWhenLoaded()
        {
            if (SceneManager.GetActiveScene().path != GameplayScene)
                return;

            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("PACK THE BOXES requires a MainCamera in GameScene.");
                return;
            }

            var root = new GameObject("Warehouse Entry");
            root.AddComponent<WarehouseEntry>().Initialize(camera);
        }

        private void Initialize(Camera camera)
        {
            view = camera;
            savedView = view.transform.parent;
            previewPosition = view.transform.position;
            previewRotation = view.transform.rotation;
            settings = Resources.Load<WarehouseSettings>("PackTheBoxes/WarehouseSettings");
            if (settings == null)
                settings = ScriptableObject.CreateInstance<WarehouseSettings>();

            audioDirector = gameObject.AddComponent<WarehouseAudio>();
            audioDirector.Initialize(settings.audioSettings, view.transform);
            GameObject[] prefabs = settings.networkPrefabs.Concat(settings.itemPrefabs).Concat(settings.cartonPrefabs)
                .Append(settings.workerPrefab).Append(settings.shelfPrefab).Append(settings.shiftPrefab).Where(prefab => prefab != null).Distinct().ToArray();
            cargoPool = new WarehouseCargoPool(settings.itemPrefabs);
            room = new OnlineRoom(prefabs, cargoPool);
            playArea = new WarehousePlayArea(settings, cargoPool);
            soloStore = new CampaignStore(settings, false);
            hostStore = new CampaignStore(settings, true);
            menu = WarehouseMenu.Create(transform, settings, StartSolo,
                resume => _ = ConnectAsync(null, resume), code => _ = ConnectAsync(code),
                () => _ = CloseRoomAsync(false), StartOnlineWork, () => SetWorkMenu(false), LeaveWork, RestartCampaign);
            shop = new SupplyShopPanel(transform, settings, CloseSupplyShop);
            RefreshSaves();
            SetCursor(false);
        }

        private Quaternion StartingHeading => Quaternion.Euler(0f, previewRotation.eulerAngles.y, 0f);

        private void StartSolo(bool resume)
        {
            if (worker != null || roomBusy || room.IsOpen || !WorkshopAvailable())
                return;

            if (!SelectCheckpoint(soloStore, resume, out CampaignCheckpoint checkpoint))
                return;

            playArea.Populate(false, soloStore, checkpoint);
            OnWorkerReady(playArea.CreateWorker(FindSpawn(), StartingHeading, "solo"));
        }

        private void StartOnlineWork()
        {
            if (roomBusy || !room.IsHost || worker != null || !WorkshopAvailable())
                return;

            roomBusy = true;
            menu.SetBusy(true, settings.startingWork);
            try
            {
                if (!SelectCheckpoint(hostStore, resumeHosted, out CampaignCheckpoint checkpoint))
                    return;

                var ids = room.Manager.ConnectedClientsIds.ToArray();
                playArea.Populate(true, hostStore, checkpoint, room);
                room.Manager.OnClientConnectedCallback += AdmitWorker;
                foreach (ulong id in ids)
                    AdmitWorker(id);
            }
            catch (Exception error)
            {
                if (this != null)
                {
                    Debug.LogWarning($"Warehouse work could not start: {error.Message}");
                    menu.SetStatus(settings.connectionFailed);
                }
            }
            finally
            {
                roomBusy = false;
                if (this != null)
                    menu.SetBusy(false);
            }
        }

        private void AdmitWorker(ulong id)
        {
            if (!room.IsHost || playArea.Shift == null || !room.Manager.ConnectedClients.TryGetValue(id, out var client) ||
                client.PlayerObject != null)
                return;

            string playerId = room.PlayerId(id);
            if (!room.CanAdmitWorkers || playArea.Shift.Phase != ShiftPhase.Ready || playerId == null)
            {
                if (id != room.Manager.LocalClientId)
                    room.Manager.DisconnectClient(id);
                return;
            }

            int index = room.Manager.ConnectedClients.Values.Count(other => other.PlayerObject != null);
            Quaternion heading = StartingHeading;
            Vector3 offset = heading * new Vector3(index * 0.85f, 0f, 0f);
            playArea.CreateWorker(FindSpawn() + offset, heading, playerId, id);
        }

        private bool SelectCheckpoint(CampaignStore store, bool resume, out CampaignCheckpoint checkpoint)
        {
            checkpoint = resume ? store.Load() : null;
            if (!resume || (checkpoint != null && checkpoint.outcome == CampaignOutcome.Open))
                return true;

            RefreshSaves();
            menu.SetStatus(settings.unavailableSave);
            return false;
        }

        private void RefreshSaves() => menu.UpdateSaves(soloStore.Load(), hostStore.Load());

        internal void OpenSupplyShop(WorkerActions actions)
        {
            if (worker == null || activeActions != actions || workMenuOpen || shop.IsOpen)
                return;

            var shelf = FindFirstObjectByType<CartonShelf>();
            if (shelf == null)
                return;

            worker.SetInputEnabled(false);
            SetCursor(false);
            shop.Show(actions, shelf);
        }

        private void CloseSupplyShop()
        {
            shop.Hide();
            if (worker == null)
                return;

            worker.SetInputEnabled(true);
            SetCursor(true);
        }

        private bool WorkshopAvailable()
        {
            var fixtures = FindFirstObjectByType<ShiftFixtures>();
            if (settings.HasWorkshop && fixtures != null &&
                fixtures.HasLayout(settings.cartonPrefabs.Length, settings.dayOne.destinations.Length))
                return true;

            menu.SetStatus(settings.workUnavailable);
            return false;
        }

        internal void OnWorkerReady(WorkerActions actions)
        {
            if (worker != null)
                return;

            activeActions = actions;
             worker = actions.gameObject.AddComponent<LocalWorker>();
            worker.Initialize(view, actions);
            workMenuOpen = false;
            menu.MarkWorkStarted();
            menu.SetVisible(false);
            SetCursor(true);
        }

        internal void OnWorkerRemoved(WorkerActions actions)
        {
            if (activeActions == actions)
                StopWorker();
        }

        private Vector3 FindSpawn()
        {
            var anchor = GameObject.Find("PlayerSpawn");
            if (anchor != null)
                return anchor.transform.position;

            // Use the floor below the existing scene camera until a spawn anchor is authored.
            var from = previewPosition + Vector3.up * 0.2f;
            return Physics.Raycast(from, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point + Vector3.up * 0.06f
                : previewPosition - Vector3.up * (settings.eyeHeight - 0.06f);
        }

        private async Task ConnectAsync(string code, bool resume = false)
        {
            if (roomBusy || room.IsOpen || worker != null)
                return;
            if (code != null && string.IsNullOrWhiteSpace(code))
            {
                menu.SetStatus(settings.enterCodeStatus);
                return;
            }

            if (code == null && resume && !SelectCheckpoint(hostStore, true, out _))
                return;

            resumeHosted = resume;
            roomBusy = true;
            menu.SetBusy(true, settings.connectionPending);
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                await room.ConnectAsync(code?.Trim().ToUpperInvariant(), timeout.Token);
                if (this == null)
                    return;
                if (!room.IsConnected)
                    throw new InvalidOperationException("The room returned without a connected local client.");

                menu.ShowRoom(room.Code);
                if (worker != null)
                    menu.MarkWorkStarted();
                menu.UpdatePlayerCount(room.PlayerCount, OnlineRoom.Capacity);
            }
            catch (Exception error)
            {
                if (this != null)
                {
                    Debug.LogWarning($"Warehouse connection failed: {error.GetType().Name}: {error.Message}");
                    await CleanupRoomAsync();
                    if (this != null)
                        menu.SetStatus(settings.connectionFailed);
                }
            }
            finally
            {
                roomBusy = false;
                if (this != null)
                    menu.SetBusy(false);
            }
        }

        private async Task CloseRoomAsync(bool lost)
        {
            if (roomBusy)
                return;

            roomBusy = true;
            StopWorker();
            menu.SetVisible(true);
            menu.SetBusy(true, settings.closingRoom);
            if (room.Manager != null)
                room.Manager.OnClientConnectedCallback -= AdmitWorker;
            await CleanupRoomAsync();
            playArea.ResetRoom();
            roomBusy = false;
            if (this == null)
                return;

            menu.ShowMain();
            RefreshSaves();
            menu.SetBusy(false);
            menu.SetStatus(lost ? settings.connectionLost : string.Empty);
        }

        private async Task CleanupRoomAsync()
        {
            try
            {
                await room.CloseAsync();
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Warehouse room cleanup failed: {error.GetType().Name}: {error.Message}");
            }
        }

        private void Update()
        {
            audioDirector?.Tick(activeActions == null ? null : activeActions.Shift, workMenuOpen || shop.IsOpen);
            cargoPool.Maintain();
            if (activeActions == null || activeActions.Shift?.Phase == ShiftPhase.Ready)
                cargoPool.WarmOne();
            if (room.IsOpen && !roomBusy)
            {
                if (!room.IsConnected)
                    _ = CloseRoomAsync(true);
                else
                    menu.UpdatePlayerCount(room.PlayerCount, OnlineRoom.Capacity);
            }

            if (shop.IsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || !shop.Refresh())
                    CloseSupplyShop();
                return;
            }

            if (worker == null || !Input.GetKeyDown(KeyCode.Escape))
                return;

            if (!workMenuOpen || !menu.CancelRestartConfirmation())
                SetWorkMenu(!workMenuOpen);
        }

        private void SetWorkMenu(bool open)
        {
            if (worker == null || roomBusy || workMenuOpen == open)
                return;

            workMenuOpen = open;
            worker.SetInputEnabled(!open);
            if (open && !room.IsOpen)
            {
                shiftTimeScale = Time.timeScale;
                pausedShiftTime = true;
                Time.timeScale = 0f;
            }
            else if (!open)
                RestoreShiftTime();

            if (open)
                menu.ShowWorkMenu(room.IsHost, !room.IsOpen || room.IsHost,
                    (!room.IsOpen || room.IsHost) && activeActions.Shift?.Phase == ShiftPhase.Working);
            menu.SetVisible(open);
            SetCursor(!open);
        }

        private void RestoreShiftTime()
        {
            if (!pausedShiftTime)
                return;

            Time.timeScale = shiftTimeScale;
            pausedShiftTime = false;
        }

        private void RestartCampaign()
        {
            if (!workMenuOpen || worker == null || roomBusy || (room.IsOpen && !room.IsHost))
                return;

            if (!playArea.TryRestartCampaign())
            {
                menu.SetStatus(settings.restartSaveFailed);
                return;
            }

            RefreshSaves();
            SetWorkMenu(false);
        }

        private void LeaveWork()
        {
            if (!workMenuOpen || worker == null)
                return;

            if (room.IsOpen)
            {
                _ = CloseRoomAsync(false);
                return;
            }

            bool working = activeActions.Shift != null && activeActions.Shift.Phase == ShiftPhase.Working;
            StopWorker();
            playArea.ClearLocal();
            menu.SetVisible(true);
            menu.ShowMain();
            RefreshSaves();
            if (working)
                menu.SetStatus(settings.rewindNotice);
        }

        private void StopWorker()
        {
            RestoreShiftTime();
            workMenuOpen = false;
            if (shop.IsOpen)
                shop.Hide();
            if (activeActions == null && worker == null)
                return;

            if (worker != null)
            {
                worker.SetInputEnabled(false);
                worker.enabled = false;
                Destroy(worker);
            }
            worker = null;
            activeActions = null;
            view.transform.SetParent(savedView, true);
            view.transform.SetPositionAndRotation(previewPosition, previewRotation);
            SetCursor(false);
        }

        private void OnDestroy()
        {
            RestoreShiftTime();
            if (worker != null)
                SetCursor(false);
        }

        private static void SetCursor(bool playing)
        {
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
        }
    }
}
