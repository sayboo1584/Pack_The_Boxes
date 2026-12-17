using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed partial class WorkerActions : NetworkBehaviour
    {
        [SerializeField] private WarehouseSettings settings;
        private readonly WorkerInventory inventory = new();
        private NetworkList<WarehouseSlot> slots;
        private readonly NetworkVariable<OrderFocus> heldOrderFocus = new(default, NetworkVariableReadPermission.Owner);
        private readonly NetworkVariable<int> bagSlots = new(WorkerInventory.BaseCapacity, NetworkVariableReadPermission.Owner);
        internal string PlayerId { get; private set; }
        internal int BagSlots => standalone ? inventory.Capacity : bagSlots.Value;
        private readonly NetworkVariable<int> selection = new(0, NetworkVariableReadPermission.Owner);
        private readonly NetworkVariable<float> carried = new(0f, NetworkVariableReadPermission.Owner);
        private readonly NetworkVariable<float> stamina = new(0f, NetworkVariableReadPermission.Owner);
        private readonly NetworkVariable<bool> exhausted = new(false, NetworkVariableReadPermission.Owner);
        private readonly RaycastHit[] aimHits = new RaycastHit[24];
        private readonly Collider[] releaseHits = new Collider[16];
        private readonly Collider[] interiorHits = new Collider[24];
        private WorkerViewRig view;
        private ShiftController shift;
        private WorkshopFeedback feedback;
        private WarehouseItem packingCulprit;
        private WarehouseItem packingBlocker;
        private float packingHighlightUntil;

        internal void ReadPackingHighlight(out WarehouseItem culprit, out WarehouseItem blocker)
        {
            bool visible = Time.unscaledTime < packingHighlightUntil;
            culprit = visible && packingCulprit != null && packingCulprit.IsAvailable ? packingCulprit : null;
            blocker = visible && packingBlocker != null && packingBlocker.IsAvailable ? packingBlocker : null;
        }
        private float feedbackUntil;

        internal WorkshopFeedback Feedback => Time.unscaledTime < feedbackUntil ? feedback : WorkshopFeedback.None;
        private bool standalone;
        private bool sprinting;
        private bool lastSprintIntent;
        private bool authorityExhausted;
        private float authorityStamina;
        private float serverStaminaNextUpdate;
        private double authorityChargeAt = -1;
        private double localChargeAt = -1;
        private readonly NetworkVariable<WorkerThrowState> throwState = new();
        private WorkerThrowState offlineThrow;
        private double pendingReleaseUntil;
        private uint pendingReleaseRevision;
        private WarehouseSlot pendingThrowSlot;
        private float pendingPower;
        private readonly NetworkVariable<bool> knockedDown = new();
        private bool localKnockedDown;
        private float recoverAt;

        internal bool IsKnockedDown => standalone ? localKnockedDown : knockedDown.Value;

        internal void TryKnockDown(float speed)
        {
            if (!HasSimulation || !settings.enableThrownItemKnockdown ||
                speed < settings.knockdownMinSpeed || IsKnockedDown)
                return;

            recoverAt = Time.time + settings.knockdownSeconds;
            if (standalone)
                localKnockedDown = true;
            else
                knockedDown.Value = true;

            EndAuthorityCharge();
        }

        private void UpdateKnockdown()
        {
            if (!HasSimulation || !IsKnockedDown || Time.time < recoverAt)
                return;

            if (standalone)
                localKnockedDown = false;
            else
                knockedDown.Value = false;
        }

        internal ShiftController Shift
        {
            get
            {
                if (shift == null)
                    shift = FindFirstObjectByType<ShiftController>();
                return shift;
            }
        }

        internal bool Charging => localChargeAt >= 0;
        internal WarehouseSettings Settings => settings;
        internal int Selected => standalone ? inventory.Selected : selection.Value;
        internal float Weight => standalone ? inventory.Weight : carried.Value;
        internal float Stamina => standalone ? authorityStamina : stamina.Value;
        internal bool CanSprint => standalone ? !authorityExhausted : !exhausted.Value;
        internal Quaternion Grip { get; private set; } = Quaternion.identity;
        internal float Charge
        {
            get
            {
                if (!Charging)
                    return 0f;

                WarehouseSlot slot = ReadSlot(Selected);
                if (slot.Count == 0)
                    return 0f;

                float progress = (float)(Time.timeAsDouble - localChargeAt) / settings.throwChargeSeconds;
                float affordable = (Stamina / MaxThrowCost(slot.UnitWeight) - 0.2f) / 0.8f;
                return Mathf.Clamp01(Mathf.Min(progress, affordable));
            }
        }

        internal float MovementScale
        {
            get
            {
                float load = Weight / settings.CarryReference(BagSlots);
                if (load > 1f) return 0.3f;
                if (load >= 0.9f) return 0.46f;
                return load > 0.7f ? 0.72f : 1f;
            }
        }

        private WorkerThrowState ThrowState => IsSpawned ? throwState.Value : offlineThrow;
        private double VisualTime => IsSpawned ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

        internal ThrowPose ReadThrowPose()
        {
            WorkerThrowMotion motion = settings.throwMotion;
            if (motion == null)
                return default;

            WorkerThrowState state = ThrowState;
            var phase = (ThrowPhase)state.Phase;
            if (HasLocalControl)
            {
                if (Charging)
                {
                    WarehouseSlot slot = ReadSlot(Selected);
                    return slot.Count > 0 ? motion.Prepare(Charge, slot.ItemId, slot.Sealed) : default;
                }

                ThrowPose punch = motion.Punch((float)(Time.timeAsDouble - localPunchAt), localPunchPitch);
                if (punch.Punching)
                    return punch;

                // Hold the windup during the brief wait for the host to accept or reject the release.
                if (Time.timeAsDouble < pendingReleaseUntil && state.Release == pendingReleaseRevision)
                    return motion.Prepare(pendingPower, pendingThrowSlot.ItemId, pendingThrowSlot.Sealed);
            }
            else if (phase == ThrowPhase.Preparing)
            {
                float progress = (float)(VisualTime - state.PhaseAt) / settings.throwChargeSeconds;
                return motion.Prepare(Mathf.Clamp(progress, 0f, state.Power / 255f), state.ItemId, state.Sealed);
            }

            float elapsed = (float)(VisualTime - state.PhaseAt);
            return phase switch
            {
                ThrowPhase.Released => motion.FollowThrough(elapsed, state.Power / 255f),
                ThrowPhase.Punching when !HasLocalControl => motion.Punch(elapsed, state.Power * (180f / 255f) - 90f),
                _ => default
            };
        }

        private void WriteThrowState(WorkerThrowState state)
        {
            if (IsSpawned)
                throwState.Value = state;
            else
                offlineThrow = state;
        }

        private void EndAuthorityCharge()
        {
            authorityChargeAt = -1;
            WorkerThrowState state = ThrowState;
            if ((ThrowPhase)state.Phase != ThrowPhase.Idle)
            {
                state.Phase = (byte)ThrowPhase.Idle;
                state.ItemId = 0;
                WriteThrowState(state);
            }
        }

        private bool HasLocalControl => view != null && (standalone || (IsSpawned && IsOwner));
        private bool HasSimulation => standalone || (IsSpawned && IsServer);

        private void Awake()
        {
            slots = new NetworkList<WarehouseSlot>(readPerm: NetworkVariableReadPermission.Owner);
        }

        internal void StartStandalone()
        {
            standalone = true;
            authorityStamina = settings.staminaCapacity;
        }

        internal void ConfigurePlayer(string playerId, int capacity)
        {
            PlayerId = playerId;
            inventory.SetCapacity(capacity);
        }

        internal void SetBagSlots(int capacity)
        {
            inventory.SetCapacity(capacity);
            if (IsSpawned)
                bagSlots.Value = capacity;
        }

        internal void ResetBagForCampaign()
        {
            SetBagSlots(WorkerInventory.BaseCapacity);
            inventory.Select(0);
            if (IsSpawned)
                selection.Value = 0;

            if (IsSpawned && !IsOwner)
                ClearCampaignInputRpc();
            else
                ClearCampaignInput();
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ClearCampaignInputRpc() => ClearCampaignInput();

        private void ClearCampaignInput()
        {
            Grip = Quaternion.identity;
            localChargeAt = -1d;
            pendingReleaseUntil = 0d;
            localPunchAt = double.NegativeInfinity;
            nextLocalPunch = 0d;
            feedback = WorkshopFeedback.None;
        }

        internal void ResetForShift()
        {
            localKnockedDown = false;
            if (IsSpawned && IsServer)
                knockedDown.Value = false;
            inventory.ReleaseAll(_ => { });
            EndAuthorityCharge();
            localChargeAt = -1;
            pendingReleaseUntil = 0d;
            localPunchAt = double.NegativeInfinity;
            punchImpactAt = double.PositiveInfinity;
            nextLocalPunch = nextAuthorityPunch = 0d;
            sprinting = false;
            authorityStamina = settings.staminaCapacity;
            SetExhausted(false);
            if (IsSpawned)
                stamina.Value = authorityStamina;
            PublishInventory();
        }

        internal void BindView(WorkerViewRig viewRig) => view = viewRig;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                authorityStamina = settings.staminaCapacity;
                stamina.Value = authorityStamina;
                bagSlots.Value = inventory.Capacity;
                for (int i = 0; i < WorkerInventory.MaxCapacity; i++)
                    slots.Add(default);
            }

            if (IsOwner)
                FindFirstObjectByType<WarehouseEntry>()?.OnWorkerReady(this);
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null && !NetworkManager.ShutdownInProgress)
                SpillInventory();
            if (IsOwner)
                FindFirstObjectByType<WarehouseEntry>()?.OnWorkerRemoved(this);
        }

        private void SpillInventory()
        {

            int offset = 0;
            inventory.ReleaseAll(item =>
            {
                var direction = Quaternion.Euler(0f, offset * 137.5f, 0f) * Vector3.forward;
                var radius = 0.45f + 0.22f * Mathf.Sqrt(offset++);
                var point = transform.position + Vector3.up * 0.55f + direction * radius;
                if (Physics.CheckBox(point, item.Definition.CollisionSize * 0.5f, Quaternion.identity, ~0,
                    QueryTriggerInteraction.Ignore))
                    point = transform.position + Vector3.up * 1.15f;
                item.Release(point, Quaternion.identity, direction, Vector3.zero);
            });
        }

        internal OrderFocus ReadOrderFocus() => standalone ? ReadInventoryFocus() : heldOrderFocus.Value;

        private OrderFocus ReadInventoryFocus()
        {
            WarehouseItem item = inventory.Peek(inventory.Selected);
            if (item == null)
                return default;

            Carton carton = item.Carton;
            return carton == null
                ? new OrderFocus { ItemId = item.Definition.id }
                : carton.Phase == CartonPhase.Sealed
                    ? new OrderFocus { Sealed = true, Cargo = carton.PackedOrderCargo }
                    : default;
        }

        internal WarehouseSlot ReadSlot(int index)
        {
            if (standalone)
                return inventory.Read(index);
            return index < slots.Count ? slots[index] : default;
        }

        internal void ReadAim(out WarehouseItem item, out Carton carton, out ShelfBin bin)
        {
            item = null;
            carton = null;
            bin = null;
            if (HasLocalControl)
                InspectAim(view.AimOrigin, view.AimDirection, out item, out carton, out bin);
        }

        internal ShiftStation ReadStation() => HasLocalControl
            ? FindStation(view.AimOrigin, view.AimDirection)
            : null;

        private ShiftStation FindStation(Vector3 origin, Vector3 direction)
        {
            var station = RaycastPastWorker(origin, direction, settings.pickupReach, out RaycastHit hit)
                ? hit.collider.GetComponentInParent<ShiftStation>() : null;
            return station != null && station.Shift != null ? station : null;
        }

        internal SupplyShopStation ReadShop() => HasLocalControl
            ? FindShop(view.AimOrigin, view.AimDirection) : null;

        private SupplyShopStation FindShop(Vector3 origin, Vector3 direction) =>
            RaycastPastWorker(origin, direction, settings.pickupReach, out RaycastHit hit)
                ? hit.collider.GetComponentInParent<SupplyShopStation>() : null;

        internal void RequestSupply(int product)
        {
            if (!HasLocalControl || Shift == null)
                return;

            Vector3 origin = view.AimOrigin;
            Vector3 direction = view.AimDirection;
            int day = Shift.Current.Day;
            if (standalone)
                BuySupply(product, day, origin, direction);
            else
                SupplyRpc(product, day, origin, direction);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SupplyRpc(int product, int day, Vector3 origin, Vector3 direction) =>
            BuySupply(product, day, origin, direction);

        private void BuySupply(int product, int day, Vector3 origin, Vector3 direction)
        {
            if (Shift != null && Shift.Current.Day == day && ValidAim(origin, direction) &&
                FindShop(origin, direction) != null)
                Shift.BuySupply(this, product);
        }

        public void RequestPickup()
        {
            if (!HasLocalControl)
                return;

            ReadAim(out WarehouseItem item, out _, out ShelfBin bin);
            var origin = view.AimOrigin;
            var direction = view.AimDirection;
            if (item == null && bin == null)
            {
                ShiftStation station = FindStation(origin, direction);
                if (station != null)
                {
                    if (standalone)
                        UseStation(station.Shift, station.Kind, origin, direction);
                    else
                        StationRpc(station.Shift.NetworkObject, (byte)station.Kind, station.Shift.Current.Day, origin, direction);
                }
                else if (FindShop(origin, direction) != null)
                {
                    if (Shift != null && Shift.Phase == ShiftPhase.Ready)
                        FindFirstObjectByType<WarehouseEntry>()?.OpenSupplyShop(this);
                    else
                        SetFeedback(WorkshopFeedback.ShopClosed);
                }
                return;
            }

            if (item != null)
            {
                if (standalone)
                    Pickup(item, origin, direction);
                else
                    PickupRpc(item.NetworkObject, origin, direction);
            }
            else if (standalone)
                TakeFromShelf(bin.Shelf, bin.Index, origin, direction);
            else
                ShelfRpc(bin.Shelf.NetworkObject, bin.Index, Shift != null ? Shift.Current.Day : 0, origin, direction);
        }

        public void RequestPacking()
        {
            ReadAim(out _, out Carton carton, out _);
            if (carton == null)
                return;

            Vector3 origin = view.AimOrigin;
            Vector3 direction = view.AimDirection;
            uint revision = carton.Status.Revision;
            if (standalone)
                Pack(carton, revision, origin, direction);
            else
                PackRpc(carton.NetworkObject, revision, origin, direction);
        }

        public void RequestPlace()
        {
            if (!HasLocalControl || settings.FindItem(ReadSlot(Selected).ItemId)?.carton == null)
                return;

            CancelCharge();
            Vector3 origin = view.AimOrigin;
            Vector3 direction = view.AimDirection;
            if (standalone)
                Place(origin, direction);
            else
                PlaceRpc(origin, direction);
        }

        internal void ReportFeedback(WorkshopFeedback message, WarehouseItem culprit = null, WarehouseItem blocker = null)
        {
            if (standalone || IsOwner)
                SetFeedback(message, culprit, blocker);
            else if (IsSpawned && IsServer)
                FeedbackRpc((byte)message, culprit != null && culprit.IsSpawned ? culprit.NetworkObjectId : ulong.MaxValue,
                    blocker != null && blocker.IsSpawned ? blocker.NetworkObjectId : ulong.MaxValue);
        }

        private void SetFeedback(WorkshopFeedback message, WarehouseItem culprit = null, WarehouseItem blocker = null)
        {
            packingCulprit = culprit;
            packingBlocker = blocker;
            packingHighlightUntil = Time.unscaledTime + 1.5f;
            feedback = message;
            feedbackUntil = Time.unscaledTime + 2.6f;
            if (message == WorkshopFeedback.ShopPurchased)
                WarehouseAudio.Active?.Personal(WarehouseSound.Purchase);
        }

        public void RequestSelect(int index)
        {
            if (!HasLocalControl || index < 0 || index >= BagSlots || index == Selected)
                return;

            CancelCharge();
            Grip = Quaternion.identity;
            WarehouseAudio.Active?.Personal(WarehouseSound.Slot);
            if (standalone)
                inventory.Select(index);
            else
                SelectRpc(index);
        }

        internal void RequestCycleSlot(int offset)
        {
            if (!HasLocalControl || offset == 0 || BagSlots < 2)
                return;

            CancelCharge();
            Grip = Quaternion.identity;
            WarehouseAudio.Active?.Personal(WarehouseSound.Slot);
            if (standalone)
                CycleSlot(offset);
            else
                CycleSlotRpc(offset);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal bool CanReceiveDeveloperCarton(int itemId) =>
            HasSimulation && HasLocalControl && inventory.CanAdd(itemId);

        internal bool ReceiveDeveloperCarton(WarehouseItem item)
        {
            if (!CanReceiveDeveloperCarton(item.Definition.id) || !inventory.TryAddAndSelect(item))
                return false;

            CancelCharge();
            Grip = Quaternion.identity;
            PublishInventory();
            return true;
        }
#endif

        internal void RotateGrip(Vector3 axis)
        {
            if (HasLocalControl && ReadSlot(Selected).Count > 0)
                Grip *= Quaternion.AngleAxis(90f, axis);
        }

        public void BeginCharge()
        {
            if (!HasLocalControl || Charging || ReadSlot(Selected).Count == 0)
                return;

            pendingReleaseUntil = 0d;
            localPunchAt = double.NegativeInfinity;
            localChargeAt = Time.timeAsDouble;
            WarehouseAudio.Active?.Personal(WarehouseSound.Charge);
            if (standalone)
                BeginAuthorityCharge();
            else
                BeginChargeRpc();
        }

        internal void CancelCharge()
        {
            pendingReleaseUntil = 0d;
            if (!Charging)
                return;

            localChargeAt = -1;
            if (standalone)
                EndAuthorityCharge();
            else if (HasLocalControl)
                CancelChargeRpc();
        }

        public void RequestThrow()
        {
            if (!HasLocalControl || !Charging)
                return;

            float requested = Charge;
            localChargeAt = -1;
            if (!standalone && !IsServer)
            {
                pendingThrowSlot = ReadSlot(Selected);
                pendingPower = requested;
                pendingReleaseRevision = ThrowState.Release;
                pendingReleaseUntil = Time.timeAsDouble + .20d;
            }
            var origin = view.AimOrigin;
            var direction = view.AimDirection;
            var rotation = view.AimRotation * Grip;
            if (standalone)
                Throw(origin, direction, rotation, requested);
            else
                ThrowRpc(origin, direction, rotation, requested);
        }

        internal void SetSprintIntent(bool value)
        {
            if (!HasLocalControl || value == lastSprintIntent)
                return;

            lastSprintIntent = value;
            if (standalone)
                sprinting = value;
            else
                SprintRpc(value);
        }

        private void Update()
        {
            UpdateKnockdown();
            if (!HasSimulation)
                return;

            if (sprinting && !authorityExhausted)
                authorityStamina = Mathf.Max(0f, authorityStamina - settings.sprintCost * Time.deltaTime);
            else if (authorityChargeAt < 0)
                authorityStamina = Mathf.Min(settings.staminaCapacity, authorityStamina + settings.recoveryRate * Time.deltaTime);

            if (authorityStamina <= 0f)
                SetExhausted(true);
            else if (authorityStamina >= settings.staminaCapacity * 0.13f)
                SetExhausted(false);

            if (IsSpawned && Time.time >= serverStaminaNextUpdate)
            {
                stamina.Value = authorityStamina;
                serverStaminaNextUpdate = Time.time + 0.1f;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PickupRpc(NetworkObjectReference reference, Vector3 origin, Vector3 direction)
        {
            if (reference.TryGet(out var target, NetworkManager))
                Pickup(target.GetComponent<WarehouseItem>(), origin, direction);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ShelfRpc(NetworkObjectReference reference, int index, int day, Vector3 origin, Vector3 direction)
        {
            if (Shift != null && Shift.Current.Day == day && reference.TryGet(out var target, NetworkManager))
                TakeFromShelf(target.GetComponent<CartonShelf>(), index, origin, direction);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void StationRpc(NetworkObjectReference reference, byte kind, int day, Vector3 origin, Vector3 direction)
        {
            if (Shift != null && Shift.Current.Day == day && reference.TryGet(out var target, NetworkManager))
                UseStation(target.GetComponent<ShiftController>(), (StationKind)kind, origin, direction);
        }

        private void UseStation(ShiftController session, StationKind kind, Vector3 origin, Vector3 direction)
        {
            if (session == null || !ValidAim(origin, direction))
                return;

            ShiftStation seen = FindStation(origin, direction);
            if (seen != null && seen.Shift == session && seen.Kind == kind)
                session.Use(kind, this);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PackRpc(NetworkObjectReference reference, uint revision, Vector3 origin, Vector3 direction)
        {
            if (reference.TryGet(out var target, NetworkManager))
                Pack(target.GetComponent<Carton>(), revision, origin, direction);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PlaceRpc(Vector3 origin, Vector3 direction) => Place(origin, direction);

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void FeedbackRpc(byte message, ulong culprit, ulong blocker) =>
            SetFeedback((WorkshopFeedback)message, FindFeedbackItem(culprit), FindFeedbackItem(blocker));

        private WarehouseItem FindFeedbackItem(ulong id) =>
            id != ulong.MaxValue && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(id, out var target)
                ? target.GetComponent<WarehouseItem>() : null;

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SelectRpc(int index) => SelectInventorySlot(index);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CycleSlotRpc(int offset) => CycleSlot(offset);

        private void CycleSlot(int offset)
        {
            int capacity = inventory.Capacity;
            int index = (inventory.Selected + offset % capacity + capacity) % capacity;
            SelectInventorySlot(index);
        }

        private void SelectInventorySlot(int index)
        {
            EndAuthorityCharge();
            inventory.Select(index);
            if (IsSpawned)
            {
                selection.Value = inventory.Selected;
                heldOrderFocus.Value = ReadInventoryFocus();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void BeginChargeRpc() => BeginAuthorityCharge();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CancelChargeRpc() => EndAuthorityCharge();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SprintRpc(bool value) => sprinting = value;

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ThrowRpc(Vector3 origin, Vector3 direction, Quaternion rotation, float amount)
        {
            Throw(origin, direction, rotation, amount);
        }

        private void BeginAuthorityCharge()
        {
            WarehouseItem item = inventory.Peek(inventory.Selected);
            if (item == null || authorityChargeAt >= 0)
                return;

            authorityChargeAt = Time.timeAsDouble;
            punchImpactAt = double.PositiveInfinity;
            WorkerThrowState state = ThrowState;
            state.Phase = (byte)ThrowPhase.Preparing;
            state.PhaseAt = VisualTime;
            state.ItemId = item.Definition.id;
            state.Sealed = item.Carton != null && item.Carton.Phase == CartonPhase.Sealed;
            float affordable = (authorityStamina / MaxThrowCost(item.CarryWeight) - .2f) / .8f;
            state.Power = (byte)Mathf.RoundToInt(Mathf.Clamp01(affordable) * 255f);
            WriteThrowState(state);
        }

        private void Pickup(WarehouseItem item, Vector3 origin, Vector3 direction)
        {
            if (!ValidAim(origin, direction))
                return;
            if (item == null || !item.IsAvailable)
            {
                ReportFeedback(WorkshopFeedback.ItemUnavailable);
                return;
            }

            InspectAim(origin, direction, out WarehouseItem seen, out _, out _);
            if (seen != item)
                return;

            if (item.Carton != null && !item.Carton.AcceptsPickup())
                ReportFeedback(WorkshopFeedback.LoadedCarton);
            else if (inventory.TryAdd(item))
            {
                PublishInventory();
                PlayPickupSound();
            }
            else
                ReportFeedback(WorkshopFeedback.NoSpace);
        }

        private void PlayPickupSound()
        {
            if (standalone || IsOwner)
                WarehouseAudio.Active?.Personal(WarehouseSound.Pickup);
            else if (IsSpawned)
                PickupSoundRpc();
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void PickupSoundRpc() => WarehouseAudio.Active?.Personal(WarehouseSound.Pickup);

        private void TakeFromShelf(CartonShelf shelf, int index, Vector3 origin, Vector3 direction)
        {
            if (shelf == null || Shift == null || (Shift.Phase != ShiftPhase.Ready && Shift.Phase != ShiftPhase.Working) ||
                !ValidAim(origin, direction))
                return;

            InspectAim(origin, direction, out _, out _, out ShelfBin bin);
            if (bin == null || bin.Shelf != shelf || bin.Index != index)
                return;

            if (shelf.Take(bin, inventory, Shift.Phase == ShiftPhase.Ready))
            {
                PublishInventory();
                PlayPickupSound();
            }
            else
                ReportFeedback(WorkshopFeedback.NoSpace);
        }

        private void Pack(Carton carton, uint revision, Vector3 origin, Vector3 direction)
        {
            if (carton == null || !ValidAim(origin, direction))
                return;

            InspectAim(origin, direction, out _, out Carton seen, out _);
            if (seen == carton)
                carton.RequestPacking(this, revision);
        }

        private void Place(Vector3 origin, Vector3 direction)
        {
            WarehouseItem item = inventory.Peek(inventory.Selected);
            if (item == null || item.Carton == null || !ValidAim(origin, direction))
                return;

            if (!RaycastPastWorker(origin, direction, settings.pickupReach, out var hit) || hit.normal.y < .84f ||
                hit.collider.GetComponentInParent<WarehouseItem>() != null)
            {
                ReportFeedback(WorkshopFeedback.PutOnFloor);
                return;
            }

            Vector3 position = hit.point + Vector3.up * (item.Definition.CollisionSize.y * .5f + .026f);
            Vector3 forward = Vector3.ProjectOnPlane(direction, Vector3.up);
            Quaternion rotation = Quaternion.LookRotation(forward.sqrMagnitude > .01f ? forward : transform.forward);
            if (!ReleaseSpaceIsClear(item.Definition.CollisionSize, position, rotation))
            {
                ReportFeedback(WorkshopFeedback.PutOnFloor);
                return;
            }

            inventory.RemoveSelected();
            item.Release(position, rotation, Vector3.zero, Vector3.zero);
            PublishInventory();
        }

        private void InspectAim(Vector3 origin, Vector3 direction, out WarehouseItem item, out Carton carton, out ShelfBin bin)
        {
            item = null;
            carton = null;
            bin = null;
            if (!RaycastPastWorker(origin, direction, settings.pickupReach, out var hit))
                return;

            bin = hit.collider.GetComponentInParent<ShelfBin>();
            item = hit.collider.GetComponentInParent<WarehouseItem>();
            if (item == null || !item.IsAvailable)
            {
                item = null;
                return;
            }

            carton = item.Carton;
            if (carton != null)
                return;

            int count = Physics.OverlapBoxNonAlloc(item.transform.position, item.Shape.size * .5f, interiorHits,
                item.transform.rotation, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                if (!interiorHits[i].isTrigger)
                    continue;
                Carton candidate = interiorHits[i].GetComponentInParent<Carton>();
                if (candidate != null && candidate.ContainsForAim(item))
                {
                    carton = candidate;
                    return;
                }
            }
        }

        private void Throw(Vector3 origin, Vector3 direction, Quaternion rotation, float requested)
        {
            double started = authorityChargeAt;
            if (started < 0)
                return;

            EndAuthorityCharge();
            WarehouseItem item = inventory.Peek(inventory.Selected);
            if (item == null || !ValidAim(origin, direction) ||
                !float.IsFinite(requested) || !float.IsFinite(Quaternion.Dot(rotation, rotation)))
                return;

            direction.Normalize();
            rotation = Quaternion.Normalize(rotation);
            float distance = Mathf.Max(0.72f, item.Definition.CollisionSize.magnitude * 0.5f + 0.3f);
            Vector3 release = origin + direction * distance;
            if (RaycastPastWorker(origin, direction, distance, out _) ||
                !ReleaseSpaceIsClear(item.Definition.CollisionSize, release, rotation))
                return;

            float maxCost = MaxThrowCost(item.CarryWeight);
            if (authorityStamina < maxCost * 0.2f)
                return;

            float elapsed = (float)(Time.timeAsDouble - started);
            float charge = Mathf.Clamp01(Mathf.Min(requested, (elapsed + 0.06f) / settings.throwChargeSeconds,
                (authorityStamina / maxCost - 0.2f) / 0.8f));
            float cost = maxCost * Mathf.Lerp(0.2f, 1f, charge);
            authorityStamina = Mathf.Max(0f, authorityStamina - cost);
            float weightFactor = 1f / (1f + item.CarryWeight * 0.085f);
            float speed = Mathf.Lerp(settings.shortThrowSpeed * .68f, settings.fullThrowSpeed, charge * charge) * weightFactor;
            Vector3 velocity = direction * speed + Vector3.up * (charge * 0.85f);
            Vector3 spin = (Vector3.Cross(Vector3.up, direction) * 2.5f + Random.insideUnitSphere) *
                Mathf.Lerp(0.45f, 2.2f, charge);
            inventory.RemoveSelected();
            item.Release(release, rotation, velocity, spin);
            item.MarkThrown(this);
            Shift?.PlayWorldSound(WarehouseSound.Throw, release, Mathf.Lerp(.45f, 1f, charge));
            WorkerThrowState state = ThrowState;
            state.Phase = (byte)ThrowPhase.Released;
            state.PhaseAt = VisualTime;
            state.Release++;
            state.Power = (byte)Mathf.RoundToInt(charge * 255f);
            WriteThrowState(state);
            PublishInventory();
            if (IsSpawned)
                stamina.Value = authorityStamina;
        }

        private bool RaycastPastWorker(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, aimHits, distance, ~0, QueryTriggerInteraction.Ignore);
            return FindNearestHit(count, out nearest);
        }

        private bool FindNearestHit(int count, out RaycastHit nearest)
        {
            nearest = default;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = aimHits[i];
                if (candidate.distance >= closest || candidate.collider.transform.IsChildOf(transform))
                    continue;

                closest = candidate.distance;
                nearest = candidate;
            }
            return nearest.collider != null;
        }

        private bool ReleaseSpaceIsClear(Vector3 size, Vector3 position, Quaternion rotation)
        {
            int count = Physics.OverlapBoxNonAlloc(position, size * 0.5f, releaseHits, rotation,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == releaseHits.Length)
                return false;

            for (int index = 0; index < count; index++)
            {
                if (!releaseHits[index].transform.IsChildOf(transform))
                    return false;
            }
            return true;
        }

        private bool ValidAim(Vector3 origin, Vector3 direction)
        {
            if (IsKnockedDown)
                return false;

            Vector3 eye = transform.position + Vector3.up * settings.eyeHeight;
            float distanceSquared = (origin - eye).sqrMagnitude;
            float aimLength = direction.sqrMagnitude;
            return distanceSquared <= (IsSpawned && !IsOwner ? 1f : 0.18f) &&
                aimLength > 0.9f && aimLength < 1.1f;
        }

        private float MaxThrowCost(float kilograms) => settings.throwBaseCost + kilograms * settings.throwCostPerKg;

        private void PublishInventory()
        {
            if (!IsSpawned)
                return;

            for (int index = 0; index < WorkerInventory.MaxCapacity; index++)
            {
                WarehouseSlot state = inventory.Read(index);
                if (!slots[index].Equals(state))
                    slots[index] = state;
            }
            selection.Value = inventory.Selected;
            heldOrderFocus.Value = ReadInventoryFocus();
            carried.Value = inventory.Weight;
        }

        private void SetExhausted(bool value)
        {
            authorityExhausted = value;
            if (IsSpawned && exhausted.Value != value)
                exhausted.Value = value;
        }
    }
}
