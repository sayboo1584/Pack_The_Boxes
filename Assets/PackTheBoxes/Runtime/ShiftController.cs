using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PackTheBoxes
{
    internal enum ShiftPhase : byte { Ready, Working, Passed, Failed }
    internal enum StationKind : byte { Intake, Reroll, Close }

    public struct ShiftSnapshot : INetworkSerializable, IEquatable<ShiftSnapshot>
    {
        public byte Phase;
        public int Day;
        public int TargetQuota;
        public bool SaveProblem;
        public long SavedAtSeconds;
        public int Wallet;
        public int Revenue;
        public double Deadline;
        public double RerollAt;
        public double QuotaUntil;
        public uint Receipt;
        public byte ReceiptResult;
        public int ReceiptAmount;
        public int ReceiptRoute;
        public double ReceiptUntil;
        public int ReceiptDamage;
        public int Delivered;
        public int Misrouted;
        public int DamageDeduction;
        public int ReportTarget;
        public int ReportRevenue;
        public double ReportUntil;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Phase);
            serializer.SerializeValue(ref Day);
            serializer.SerializeValue(ref TargetQuota);
            serializer.SerializeValue(ref SaveProblem);
            serializer.SerializeValue(ref SavedAtSeconds);
            serializer.SerializeValue(ref Wallet);
            serializer.SerializeValue(ref Revenue);
            serializer.SerializeValue(ref Deadline);
            serializer.SerializeValue(ref RerollAt);
            serializer.SerializeValue(ref QuotaUntil);
            serializer.SerializeValue(ref Receipt);
            serializer.SerializeValue(ref ReceiptResult);
            serializer.SerializeValue(ref ReceiptAmount);
            serializer.SerializeValue(ref ReceiptRoute);
            serializer.SerializeValue(ref ReceiptUntil);
            serializer.SerializeValue(ref ReceiptDamage);
            serializer.SerializeValue(ref Delivered);
            serializer.SerializeValue(ref Misrouted);
            serializer.SerializeValue(ref DamageDeduction);
            serializer.SerializeValue(ref ReportTarget);
            serializer.SerializeValue(ref ReportRevenue);
            serializer.SerializeValue(ref ReportUntil);
        }

        public bool Equals(ShiftSnapshot other) => Phase == other.Phase && Day == other.Day &&
            TargetQuota == other.TargetQuota && SaveProblem == other.SaveProblem &&
            SavedAtSeconds == other.SavedAtSeconds && Wallet == other.Wallet &&
            Revenue == other.Revenue && Deadline == other.Deadline && RerollAt == other.RerollAt &&
            QuotaUntil == other.QuotaUntil && Receipt == other.Receipt && ReceiptResult == other.ReceiptResult &&
            ReceiptAmount == other.ReceiptAmount && ReceiptRoute == other.ReceiptRoute && ReceiptUntil == other.ReceiptUntil &&
            ReceiptDamage == other.ReceiptDamage && Delivered == other.Delivered && Misrouted == other.Misrouted &&
            DamageDeduction == other.DamageDeduction && ReportTarget == other.ReportTarget &&
            ReportRevenue == other.ReportRevenue && ReportUntil == other.ReportUntil;
    }

    [RequireComponent(typeof(NetworkObject))]
    public sealed class ShiftController : NetworkBehaviour
    {
        [SerializeField] private WarehouseSettings settings;
        private readonly NetworkVariable<ShiftSnapshot> snapshot = new();
        private NetworkList<DeliveryOrder> publishedOrders;
        private ShiftSnapshot offline;
        private bool local;
        private WarehouseCargoPool cargoPool;
        private const int MaximumCargo = 500;
        private static readonly ProfilerMarker IntakeMarker = new("Warehouse.Intake");
        private static readonly ProfilerMarker CargoPhysicsMarker = new("Warehouse.CargoPhysics");
        private readonly Vector3[] batchPositions = new Vector3[8];
        private readonly float[] batchRadii = new float[8];
        private DeliveryOrders orders;
        private ShiftFixtures fixtures;
        private string[] recipes;
        private ShiftDefinition labeledPlan;
        private ShiftCampaign campaign;
        private CartonShelf shelf;
        private Action resetWorld;
        private OnlineRoom online;
        private readonly List<WarehouseItem> intake = new();
        private readonly List<CargoLine> cargo = new();
        private readonly Dictionary<Carton, int> contacts = new();
        private int intakeIndex;
        private double nextDrop;
        private readonly Dictionary<ulong, double> closingConfirmation = new();

        internal WarehouseSettings SettingsText => settings;
        internal ShiftDefinition Plan => settings.GetDay(Current.Day);
        internal int Quota => Current.TargetQuota > 0 ? Current.TargetQuota : Plan.quota;
        internal ShiftSnapshot Current => IsSpawned ? snapshot.Value : offline;
        internal ShiftPhase Phase => (ShiftPhase)Current.Phase;
        internal double Now => IsSpawned ? NetworkManager.ServerTime.Time : Time.timeAsDouble;
        private bool IsAuthority => local || (IsSpawned && IsServer);

        private void Awake()
        {
            publishedOrders = new NetworkList<DeliveryOrder>();
            fixtures = FindFirstObjectByType<ShiftFixtures>();
        }

        internal void Configure(ShiftCampaign campaign, CartonShelf shelf, WarehouseCargoPool cargoPool,
            Action resetWorld, OnlineRoom online)
        {
            this.campaign = campaign;
            this.shelf = shelf;
            this.cargoPool = cargoPool;
            this.resetWorld = resetWorld;
            this.online = online;
        }

        internal void BeginStandalone()
        {
            local = true;
            fixtures?.Bind(this);
            BeginCampaign();
        }

        public override void OnNetworkSpawn()
        {
            fixtures?.Bind(this);
            if (IsServer)
                BeginCampaign();
        }

        public override void OnNetworkDespawn() => fixtures?.Unbind(this);
        private void OnDisable() => fixtures?.Unbind(this);

        private void BeginCampaign()
        {
            CampaignCheckpoint resume = campaign.Resume;
            Prepare(resume?.day ?? 1, resume?.wallet ?? Mathf.Max(0, settings.startingWallet), resume);
        }

        internal int BagSlots(string playerId) => campaign.BagSlots(playerId);
        internal SavedOrder[] CaptureOrders() => orders.Capture(Now);

        internal string SaveProblemText
        {
            get
            {
                if (!Current.SaveProblem)
                    return string.Empty;
                long saved = Current.SavedAtSeconds;
                return string.Format(settings.saveFailure, saved > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(saved).ToLocalTime().ToString("MM-dd HH:mm") : settings.noCheckpoint);
            }
        }

        internal void BuySupply(WorkerActions worker, int product)
        {
            if (IsAuthority)
                campaign.Checkout(this, worker, product);
        }

        internal void MarkSaveProblem()
        {
            ShiftSnapshot state = Current;
            state.SaveProblem = true;
            Write(state);
        }

        internal void ApplyPurchase(ShiftSnapshot state)
        {
            state.SaveProblem = false;
            Write(state);
        }

        internal DeliveryOrder OrderAt(int index)
        {
            if (local && orders != null)
                return orders.Rows[index];
            return index < publishedOrders.Count ? publishedOrders[index] : new DeliveryOrder { Recipe = -1 };
        }

        internal void Use(StationKind station, WorkerActions worker)
        {
            if (!IsAuthority)
                return;

            ShiftSnapshot state = Current;
            if (Phase == ShiftPhase.Passed || Phase == ShiftPhase.Failed)
                return;

            switch (station)
            {
                case StationKind.Intake:
                    if (Phase != ShiftPhase.Ready)
                        return;
                    state.TargetQuota = CalculateQuota(Plan);
                    state.SaveProblem = !campaign.Save(this, state);
                    if (state.SaveProblem)
                    {
                        Write(state);
                        worker.ReportFeedback(WorkshopFeedback.SaveFailed);
                        return;
                    }

                    online?.SetJoinWindow(false);
                    shelf.ClearPrepWithdrawals();
                    PrioritizeOpeningIntake();
                    state.Delivered = 0;
                    state.Misrouted = 0;
                    state.DamageDeduction = 0;
                    state.ReportUntil = 0;
                    state.Phase = (byte)ShiftPhase.Working;
                    state.Deadline = Now + Plan.durationSeconds;
                    nextDrop = Now;
                    Write(state);
                    PublishOrders();
                    PlayWorldSound(WarehouseSound.Intake, fixtures != null ? fixtures.StationPosition(station) : worker.transform.position);
                    AnimateStation(station);
                    worker.ReportFeedback(WorkshopFeedback.IntakeStarted);
                    break;
                case StationKind.Reroll:
                    if (Now < state.RerollAt)
                    {
                        worker.ReportFeedback(WorkshopFeedback.RerollWaiting);
                        return;
                    }
                    orders.Reroll(Now + Plan.newOrderSeconds);
                    state.RerollAt = Now + Plan.rerollCooldown;
                    if (Phase == ShiftPhase.Ready)
                        state.SaveProblem = !campaign.Save(this, state);
                    Write(state);
                    PublishOrders();
                    PlayWorldSound(WarehouseSound.Reroll, fixtures != null ? fixtures.StationPosition(station) : worker.transform.position);
                    AnimateStation(station);
                    worker.ReportFeedback(WorkshopFeedback.OrdersRerolled);
                    break;
                case StationKind.Close:
                    if (Phase != ShiftPhase.Working)
                    {
                        worker.ReportFeedback(WorkshopFeedback.BeginIntakeFirst);
                        return;
                    }

                    if (state.Revenue < Quota &&
                        (!closingConfirmation.TryGetValue(worker.OwnerClientId, out double until) || Now > until))
                    {
                        closingConfirmation[worker.OwnerClientId] = Now + 4d;
                        worker.ReportFeedback(WorkshopFeedback.ConfirmClose);
                        return;
                    }

                    AnimateStation(station);
                    Finish();
                    break;
            }
        }

        private void AnimateStation(StationKind kind)
        {
            if (IsSpawned)
                AnimateStationRpc((byte)kind);
            else
                fixtures?.AnimateStation(kind);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void AnimateStationRpc(byte kind) => fixtures?.AnimateStation((StationKind)kind);

        internal void Contact(Carton carton, int route)
        {
            if (IsAuthority && Phase == ShiftPhase.Working && carton.CanDispatch)
                contacts.TryAdd(carton, route);
        }

        private void ProcessContacts()
        {
            foreach (var contact in contacts)
                if (contact.Key != null) Dispatch(contact.Key, contact.Value);
            contacts.Clear();
        }

        private void Dispatch(Carton carton, int route)
        {
            if (!IsAuthority || Phase != ShiftPhase.Working || !carton.TryStartDispatch(cargo))
                return;

            ShiftSnapshot state = Current;
            PlayWorldSound(WarehouseSound.Belt, carton.transform.position, .65f);
            DispatchResult disposition = orders.Dispatch(cargo, route, Now + Plan.newOrderSeconds);
            int damage = 0;
            int paid = 0;
            if (disposition == DispatchResult.Paid)
            {
                paid = DeliveryOrders.Payout(cargo, carton.ShellCondition, out damage);
                state.Delivered++;
                state.DamageDeduction += damage;
            }
            else
            {
                state.Misrouted++;
            }
            state.ReceiptDamage = damage;
            state = AddRevenue(state, paid);
            state.Receipt++;
            state.ReceiptAmount = paid;
            state.ReceiptResult = (byte)disposition;
            state.ReceiptRoute = route;
            state.ReceiptUntil = Now + 5d;
            Write(state);
            PublishOrders();
            if (paid > 0)
            {
                if (IsSpawned)
                    DispatchRewardRpc(route, paid);
                else
                    ShowDispatchReward(route, paid);
            }
            else
                PlayWorldSound(WarehouseSound.WrongDispatch, carton.transform.position);
            carton.CompleteDispatch();
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void DispatchRewardRpc(int route, int amount) => ShowDispatchReward(route, amount);

        private void ShowDispatchReward(int route, int amount)
        {
            if (fixtures != null)
                fixtures.ShowDispatchReward(route, amount);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void SpawnDeveloperOrder(WorkerActions worker)
        {
            if (!IsAuthority || (Phase != ShiftPhase.Ready && Phase != ShiftPhase.Working))
                return;

            DeliveryOrder first = OrderAt(0);
            if (first.Recipe >= 0 && first.Recipe < Plan.recipes.Length)
                DeveloperCarton.Create(settings, cargoPool, shelf, worker, Plan.recipes[first.Recipe], IsSpawned);
        }

        internal void AddDeveloperRevenue()
        {
            if (IsAuthority && (Phase == ShiftPhase.Ready || Phase == ShiftPhase.Working))
                Write(AddRevenue(Current, 100));
        }

        internal void AddDeveloperCredit()
        {
            if (IsAuthority && Phase != ShiftPhase.Failed && Phase != ShiftPhase.Passed)
            {
                ShiftSnapshot state = Current;
                if (Phase == ShiftPhase.Ready)
                    state.Wallet += 100;
                else
                    state = AddRevenue(state, 100);
                Write(state);
            }
        }
#endif

        private ShiftSnapshot AddRevenue(ShiftSnapshot state, int paid)
        {
            int old = state.Revenue;
            state.Wallet += paid;
            state.Revenue += paid;
            if (old < Quota && state.Revenue >= Quota)
            {
                state.QuotaUntil = Now + 5d;
                CelebrateQuotaReached();
            }
            return state;
        }

        private void Update()
        {
            fixtures?.Render(this);
            if (!IsAuthority)
                return;

            if (WarehouseAudio.Active != null && WarehouseAudio.Active.TryTakeImpact(out var impact))
                PlayWorldSound(impact.Sound, impact.Point, impact.Strength);

            if (Phase == ShiftPhase.Working)
            {
                if (Now >= Current.Deadline)
                    Finish();
                else
                    PumpIntake();
            }
            else if (Phase == ShiftPhase.Ready && Current.TargetQuota != CalculateQuota(Plan))
            {
                ShiftSnapshot state = Current;
                state.TargetQuota = CalculateQuota(Plan);
                Write(state);
            }
        }

        private void FixedUpdate()
        {
            if (!IsAuthority || Phase != ShiftPhase.Working)
                return;

            using (CargoPhysicsMarker.Auto())
                cargoPool.StepPhysics();
            ProcessContacts();
        }

        private void PumpIntake()
        {
            if (intakeIndex >= intake.Count || Now < nextDrop)
                return;

            using var sample = IntakeMarker.Auto();
            int remainingBudget = settings.intakeProtectedBudget - cargoPool.ProtectedCount;
            int burst = IsSpawned ? settings.onlineIntakeBatchSize : settings.intakeBatchSize;
            int batchSize = Mathf.Min(Mathf.Min(batchPositions.Length, Mathf.Max(1, burst)),
                Mathf.Min(remainingBudget, intake.Count - intakeIndex));
            nextDrop = Now + settings.intakeBatchInterval;
            if (batchSize <= 0)
                return;

            Transform drop = fixtures.ReceivingDrop;
            for (int dropped = 0; dropped < batchSize; dropped++)
            {
                // A large item can be temporarily blocked while a smaller one still fits.
                // Keep blocked items in the queue and try a few alternatives.
                int selected = -1;
                Vector3 point = default;
                Quaternion rotation = Quaternion.identity;
                int end = Mathf.Min(intake.Count, intakeIndex + 6);
                for (int candidate = intakeIndex; candidate < end; candidate++)
                {
                    rotation = Random.rotation;
                    if (!TryDropPoint(drop, intake[candidate].Definition.CollisionSize, rotation, dropped, out point))
                        continue;
                    selected = candidate;
                    break;
                }
                if (selected < 0)
                    break;

                (intake[intakeIndex], intake[selected]) = (intake[selected], intake[intakeIndex]);
                WarehouseItem prefab = intake[intakeIndex];

                var item = cargoPool.Drop(prefab, point, rotation, IsSpawned, settings.intakeMaximumFallSpeed);
                item.StockLost += OnStockLost;
                item.Body.linearVelocity = new Vector3(Random.Range(-.24f, .24f), Random.Range(-.95f, -.20f),
                    Random.Range(-.24f, .24f));
                item.Body.angularVelocity = Random.insideUnitSphere * 3.1f;
                intakeIndex++;
            }
        }

        private void PrioritizeOpeningIntake()
        {
            int next = 0;
            // Show one of each newly introduced item in the first intake batch.
            foreach (IntakeLine line in Plan.intake)
            {
                if (!line.earlyDelivery || line.item == null || next >= intake.Count)
                    continue;
                int found = intake.FindIndex(next, candidate => candidate.Definition.id == line.item.id);
                if (found < 0)
                    continue;
                (intake[next], intake[found]) = (intake[found], intake[next]);
                next++;
            }
            int rows = Mathf.Min(Plan.openingSimpleOrders, orders.Rows.Length);
            for (int row = 0; row < rows && next < intake.Count; row++)
            {
                int recipe = orders.Rows[row].Recipe;
                if (recipe < 0)
                    continue;
                foreach (ItemDefinition item in Plan.recipes[recipe].items)
                {
                    if (item == null || next >= intake.Count)
                        break;
                    int found = intake.FindIndex(next, candidate => candidate.Definition.id == item.id);
                    if (found < 0)
                        continue;
                    (intake[next], intake[found]) = (intake[found], intake[next]);
                    next++;
                }
            }

            // Introduce each newly available item early, while spacing out its remaining copies.
            var early = new Dictionary<int, List<WarehouseItem>>();
            var groups = new List<List<WarehouseItem>>();
            foreach (IntakeLine line in Plan.intake)
            {
                if (!line.earlyDelivery || line.item == null || early.ContainsKey(line.item.id))
                    continue;
                var group = new List<WarehouseItem>();
                early.Add(line.item.id, group);
                groups.Add(group);
            }
            if (groups.Count == 0 || next >= intake.Count)
                return;

            var ordinary = new List<WarehouseItem>();
            for (int i = next; i < intake.Count; i++)
            {
                WarehouseItem item = intake[i];
                if (early.TryGetValue(item.Definition.id, out var group))
                    group.Add(item);
                else
                    ordinary.Add(item);
            }

            intake.RemoveRange(next, intake.Count - next);
            int ordinaryIndex = 0;
            for (int round = 0; groups.Exists(group => group.Count > round); round++)
            {
                foreach (var group in groups)
                    if (round < group.Count)
                        intake.Add(group[round]);
                for (int i = 0; i < 8 && ordinaryIndex < ordinary.Count; i++)
                    intake.Add(ordinary[ordinaryIndex++]);
            }
            for (; ordinaryIndex < ordinary.Count; ordinaryIndex++)
                intake.Add(ordinary[ordinaryIndex]);
        }

        private bool TryDropPoint(Transform drop, Vector3 size, Quaternion rotation, int dropped, out Vector3 point)
        {
            float radius = size.magnitude * .5f;
            for (int attempt = 0; attempt < 7; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * settings.intakeDropRadius;
                point = drop.TransformPoint(new Vector3(offset.x, Random.Range(-.23f, .31f), offset.y));
                bool separated = true;
                for (int i = 0; i < dropped; i++)
                {
                    float clearance = radius + batchRadii[i];
                    if ((point - batchPositions[i]).sqrMagnitude >= clearance * clearance)
                        continue;
                    separated = false;
                    break;
                }

                if (!separated || Physics.CheckBox(point, size * .5f, rotation, ~0, QueryTriggerInteraction.Ignore))
                    continue;

                batchPositions[dropped] = point;
                batchRadii[dropped] = radius;
                return true;
            }

            point = default;
            return false;
        }

        private int CalculateQuota(ShiftDefinition plan)
        {
            int players = online?.Manager.ConnectedClientsIds.Count ?? 1;
            return Mathf.RoundToInt(plan.quota * (1f + Mathf.Max(0, players - 1) * settings.quotaPerExtraWorker));
        }

        private void Prepare(int day, int wallet, CampaignCheckpoint resume = null, ShiftSnapshot previous = default)
        {
            ShiftDefinition plan = settings.GetDay(day);
            intake.Clear();
            intakeIndex = 0;
            orders = new DeliveryOrders(plan, CreateIntake(plan, intake));
            double now = Now;
            if (resume != null)
                orders.Restore(resume.orders, now);

            var state = new ShiftSnapshot
            {
                Phase = (byte)ShiftPhase.Ready,
                Day = day,
                TargetQuota = CalculateQuota(plan),
                Wallet = wallet,
                RerollAt = resume == null ? 0d : now + resume.rerollRemaining,
                Delivered = previous.Delivered,
                Misrouted = previous.Misrouted,
                DamageDeduction = previous.DamageDeduction,
                ReportTarget = previous.TargetQuota,
                ReportRevenue = previous.Revenue,
                ReportUntil = previous.TargetQuota > 0 ? now + 9d : 0d
            };

            closingConfirmation.Clear();
            if (resume == null)
                state.SaveProblem = !campaign.Save(this, state);
            Write(state);
            PublishOrders();
        }

        internal bool TryRestartCampaign()
        {
            if (!IsAuthority)
                return false;

            ShiftDefinition plan = settings.GetDay(1);
            var nextIntake = new List<WarehouseItem>();
            var nextOrders = new DeliveryOrders(plan, CreateIntake(plan, nextIntake));
            var nextCampaign = campaign.NewCampaign();
            var state = new ShiftSnapshot
            {
                Phase = (byte)ShiftPhase.Ready,
                Day = 1,
                TargetQuota = CalculateQuota(plan),
                Wallet = Mathf.Max(0, settings.startingWallet)
            };
            int[] stock = shelf.StartingStock();
            double now = Now;
            if (!nextCampaign.Save(state, nextOrders.Capture(now), now, CampaignOutcome.Open, stock))
                return false;

            resetWorld();
            shelf.RestoreStock(stock);
            contacts.Clear();
            closingConfirmation.Clear();
            campaign = nextCampaign;
            orders = nextOrders;
            intake.Clear();
            intake.AddRange(nextIntake);
            intakeIndex = 0;
            nextDrop = 0;
            Write(state);
            PublishOrders();
            online?.SetJoinWindow(true);
            return true;
        }

        private List<ItemDefinition> CreateIntake(ShiftDefinition plan, List<WarehouseItem> destination)
        {
            var prefabs = new Dictionary<int, WarehouseItem>();
            foreach (GameObject source in settings.itemPrefabs)
            {
                if (source != null && source.TryGetComponent(out WarehouseItem item) && item.Definition.carton == null)
                    prefabs[item.Definition.id] = item;
            }

            long total = 0;
            foreach (IntakeLine line in plan.intake)
                if (line.item != null && line.count > 0 && prefabs.ContainsKey(line.item.id))
                    total += line.count;

            int limit = (int)Math.Min(total, MaximumCargo);
            var supply = new List<ItemDefinition>(limit);
            long requested = 0;
            foreach (IntakeLine line in plan.intake)
            {
                if (line.item == null || line.count <= 0 || !prefabs.TryGetValue(line.item.id, out WarehouseItem prefab))
                    continue;

                requested += line.count;
                int end = (int)(requested * limit / total);
                while (destination.Count < end)
                {
                    supply.Add(prefab.Definition);
                    destination.Add(prefab);
                }
            }

            for (int i = destination.Count - 1; i > 0; i--)
            {
                int other = Random.Range(0, i + 1);
                (destination[i], destination[other]) = (destination[other], destination[i]);
            }

            return supply;
        }

        private void OnStockLost(WarehouseItem item)
        {
            orders?.LoseStock(item.Definition.id);
        }

        private void Finish()
        {
            ProcessContacts();
            ShiftSnapshot state = Current;
            bool success = state.Revenue >= Quota;
            if (success && state.Day < settings.LastDay)
            {
                resetWorld();
                Prepare(state.Day + 1, state.Wallet, previous: state);
                online?.SetJoinWindow(true);
                return;
            }

            state.Phase = (byte)(success ? ShiftPhase.Passed : ShiftPhase.Failed);
            state.SaveProblem = !campaign.Save(this, state, success ? CampaignOutcome.Won : CampaignOutcome.Lost);
            Write(state);
        }

        private void CelebrateQuotaReached()
        {
            if (IsSpawned)
                QuotaCelebrationRpc();
            else
                ShowQuotaCelebration();
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void QuotaCelebrationRpc() => ShowQuotaCelebration();

        private void ShowQuotaCelebration()
        {
            WarehouseAudio.Active?.Quota();
            if (fixtures != null)
                fixtures.ShowQuotaCelebration();
        }

        internal void PlayWorldSound(WarehouseSound sound, Vector3 point, float strength = 1f)
        {
            if (!IsAuthority)
                return;
            if (IsSpawned)
                WorldSoundRpc((byte)sound, point, strength);
            else
                WarehouseAudio.Active?.Spatial(sound, point, strength);
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
        private void WorldSoundRpc(byte sound, Vector3 point, float strength) =>
            WarehouseAudio.Active?.Spatial((WarehouseSound)sound, point, strength);

        private void Write(ShiftSnapshot value)
        {
            if (campaign != null)
                value.SavedAtSeconds = campaign.LastSavedAt;
            if (IsSpawned)
                snapshot.Value = value;
            else
                offline = value;
        }

        private void PublishOrders()
        {
            if (!IsSpawned)
                return;

            for (int i = 0; i < orders.Rows.Length; i++)
            {
                DeliveryOrder row = orders.Rows[i];
                if (i == publishedOrders.Count)
                    publishedOrders.Add(row);
                else if (!publishedOrders[i].Equals(row))
                    publishedOrders[i] = row;
            }
        }

        internal string NameOf(StationKind station)
        {
            string authored = fixtures?.StationTitle(station);
            if (!string.IsNullOrEmpty(authored))
                return authored;

            return station switch
            {
                StationKind.Intake => settings.intakeStation,
                StationKind.Reroll => settings.rerollStation,
                _ => settings.closeStation
            };
        }

        internal Color DestinationColor(int route) => fixtures != null ? fixtures.DestinationColor(route) : OrderDisplay.RouteColor(route);

        internal string DestinationName(int route)
        {
            string authored = fixtures?.DestinationTitle(route);
            return string.IsNullOrEmpty(authored) ? Plan.destinations[route] : authored;
        }

        internal string FormatOrder(int index)
        {
            if (labeledPlan != Plan)
            {
                labeledPlan = Plan;
                recipes = new string[Plan.recipes.Length];
                for (int i = 0; i < recipes.Length; i++)
                    recipes[i] = RecipeLabel(Plan.recipes[i]);
            }

            DeliveryOrder row = OrderAt(index);
            if (row.Recipe < 0 || row.Recipe >= recipes.Length)
                return settings.orderWaiting;

            string fresh = Now < row.NewUntil ? $"  {settings.newOrderTag}" : string.Empty;
            return $"{DestinationName(row.Route)}   {recipes[row.Recipe]}{fresh}";
        }

        internal string FormatOrders()
        {
            var builder = new System.Text.StringBuilder();
            for (int i = 0; i < DeliveryOrders.Limit; i++)
            {
                if (i > 0) builder.Append('\n');
                builder.Append(FormatOrder(i));
            }
            return builder.ToString();
        }

        internal string FormatClock()
        {
            int seconds = Phase switch
            {
                ShiftPhase.Ready => Plan.durationSeconds,
                ShiftPhase.Working => Mathf.Max(0, (int)Math.Ceiling(Current.Deadline - Now)),
                _ => 0
            };
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }

        internal string Instruction => Phase switch
        {
            ShiftPhase.Ready => Current.Day > 1 ? settings.prepAgain : settings.waitingForIntake,
            ShiftPhase.Working => settings.runningInstruction,
            ShiftPhase.Passed => settings.campaignCleared,
            _ => settings.shiftFailed
        };

        internal string ReceiptText
        {
            get
            {
                ShiftSnapshot state = Current;
                if (Now >= state.ReceiptUntil || state.Receipt == 0)
                    return string.Empty;

                string route = DestinationName(state.ReceiptRoute);
                string message = (DispatchResult)state.ReceiptResult switch
                {
                    DispatchResult.Paid => settings.receiptPaid,
                    DispatchResult.WrongRoute => settings.receiptWrongRoute,
                    _ => settings.receiptWrongCargo
                };
                string receipt = $"{route}   {message}   +${state.ReceiptAmount}";
                return state.ReceiptDamage > 0
                    ? receipt + "   " + WarehouseText.Format(settings.receiptDamageFormat, "손상 -${0}", state.ReceiptDamage)
                    : receipt;
            }
        }

        private static string RecipeLabel(DeliveryRecipe recipe)
        {
            var counts = new Dictionary<ItemDefinition, int>();
            foreach (ItemDefinition item in recipe.items)
            {
                if (item == null) continue;
                counts.TryGetValue(item, out int count);
                counts[item] = count + 1;
            }

            var words = new List<string>();
            foreach (var pair in counts)
                words.Add(pair.Value > 1 ? $"{pair.Key.displayName} ×{pair.Value}" : pair.Key.displayName);
            return string.Join(" · ", words);
        }
    }
}
