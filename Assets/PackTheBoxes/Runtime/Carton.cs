using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    internal enum WorkshopFeedback : byte
    {
        None, NoSpace, EmptyCarton, Protrudes, Overlap, NestedCarton, PutOnFloor, LoadedCarton, Sealed, Opened,
        IntakeStarted, OrdersRerolled, RerollWaiting, BeginIntakeFirst, ConfirmClose, ShopClosed, ShopNoMoney, ShopPurchased, SaveFailed, ItemUnavailable, PackingChanged
    }

    internal enum CartonPhase : byte { Open, Sealing, Sealed }

    public struct CartonStatus : INetworkSerializable, IEquatable<CartonStatus>
    {
        public uint Revision;
        public byte Phase;
        public int Count;
        public float Payload;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Revision);
            serializer.SerializeValue(ref Phase);
            serializer.SerializeValue(ref Count);
            serializer.SerializeValue(ref Payload);
        }

        public bool Equals(CartonStatus other)
        {
            return Revision == other.Revision && Phase == other.Phase && Count == other.Count && Payload == other.Payload;
        }
    }

    [RequireComponent(typeof(WarehouseItem))]
    public sealed class Carton : NetworkBehaviour
    {
        private struct PackedItem
        {
            internal WarehouseItem Item;
            internal Vector3 Position;
            internal Quaternion Rotation;
        }

        internal const float SealingSeconds = 0.5f;
        private readonly NetworkVariable<CartonStatus> replicated = new();
        private readonly List<WarehouseItem> candidates = new();
        private Collider[] scanHits = new Collider[24];
        private readonly List<PackedItem> contents = new();
        private readonly List<BoxCollider> walls = new();
        private CartonStatus offline;
        private WarehouseItem shell;
        private BoxCollider interior;
        private GameObject lid;
        private CartonFlapVisual flapVisual;
        private bool visible = true;
        private float finishAt;
        private WorkerActions packer;
        private bool dispatched;
        private float nextLoadSound;

        internal CartonDefinition Spec => shell.Definition.carton;
        internal CartonStatus Status => IsSpawned ? replicated.Value : offline;
        internal CartonPhase Phase => (CartonPhase)Status.Phase;
        internal float TotalWeight => shell.Definition.weight + Status.Payload;
        internal bool CanInteract => shell.IsAvailable && !dispatched;
        internal OrderCargo PackedOrderCargo { get; private set; }
        internal bool CanDispatch => CanInteract && Phase == CartonPhase.Sealed;
        internal float ShellCondition => shell.Condition;

        internal void Initialize(WarehouseItem item, GameObject model)
        {
            shell = item;
            gameObject.AddComponent<WarehouseSurface>().impactMultiplier = Spec.impactMultiplier;
            Spec.AddPanels((center, size) => walls.Add(AddCollider("Carton wall", center, size, false)));
            interior = AddCollider("Carton interior", Spec.Center, Spec.innerSize, true);
            flapVisual = model != null ? model.GetComponent<CartonFlapVisual>() : null;
            if (flapVisual == null)
                lid = Spec.AddSeal(transform);
            ApplyVisibility();
        }

        public override void OnNetworkSpawn()
        {
            replicated.OnValueChanged += OnStatusChanged;
            if (flapVisual != null)
                flapVisual.SetPhase(Phase, Phase != CartonPhase.Sealing);
            ApplyVisibility();
        }

        public override void OnNetworkDespawn()
        {
            replicated.OnValueChanged -= OnStatusChanged;
        }

        internal void SetVisible(bool value)
        {
            visible = value;
            ApplyVisibility();
        }

        internal bool AcceptsPickup()
        {
            if (Phase == CartonPhase.Sealed)
                return true;
            if (Phase == CartonPhase.Sealing)
                return false;

            Scan();
            return candidates.Count == 0;
        }

        internal void RequestPacking(WorkerActions worker, uint expectedRevision)
        {
            CartonStatus status = Status;
            if (!shell.HasSimulation)
                return;
            if (!CanInteract || expectedRevision != status.Revision || Phase == CartonPhase.Sealing)
            {
                worker.ReportFeedback(WorkshopFeedback.PackingChanged);
                return;
            }

            if (Phase == CartonPhase.Sealed)
            {
                Reopen();
                worker.ReportFeedback(WorkshopFeedback.Opened);
                return;
            }

            WorkshopFeedback failure = InspectContents(out var culprit, out var blocking);
            if (failure != WorkshopFeedback.None)
            {
                worker.ReportFeedback(failure, culprit, blocking);
                return;
            }

            packer = worker;
            finishAt = Time.time + SealingSeconds;
            SetStatus(CartonPhase.Sealing, 0, 0f);
        }

        private void FixedUpdate()
        {
            if (Phase != CartonPhase.Sealing || !shell.HasSimulation || Time.time < finishAt)
                return;

            WorkshopFeedback result = InspectContents(out var culprit, out var blocking);
            if (result != WorkshopFeedback.None)
            {
                SetStatus(CartonPhase.Open, 0, 0f);
            }
            else
            {
                SealContents(candidates);
                result = WorkshopFeedback.Sealed;
            }

            if (packer != null)
                packer.ReportFeedback(result, culprit, blocking);
            packer = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!shell.HasSimulation || Phase != CartonPhase.Open || !CanInteract || Time.time < nextLoadSound ||
                other.attachedRigidbody == null ||
                !other.attachedRigidbody.TryGetComponent(out WarehouseItem item) ||
                !item.IsAvailable || item.Carton != null || !interior.bounds.Intersects(item.Shape.bounds))
                return;

            nextLoadSound = Time.time + .18f;
            WarehouseAudio.Active?.OfferImpact(WarehouseSound.ImpactSoft, item.Shape.bounds.center, 4f, item.Definition.weight);
        }

        private void SealContents(IReadOnlyList<WarehouseItem> items)
        {
            float payload = 0f;
            foreach (WarehouseItem item in items)
            {
                var packed = new PackedItem
                {
                    Item = item,
                    Position = transform.InverseTransformPoint(item.transform.position),
                    Rotation = Quaternion.Inverse(transform.rotation) * item.transform.rotation
                };
                if (!item.TryPocket())
                    continue;

                contents.Add(packed);
                payload += item.CarryWeight;
            }

            SetStatus(CartonPhase.Sealed, contents.Count, payload);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal bool SealDeveloperContents(IReadOnlyList<WarehouseItem> items)
        {
            if (!shell.HasSimulation || Phase != CartonPhase.Open || items.Count == 0)
                return false;

            SealContents(items);
            return contents.Count == items.Count;
        }
#endif

        internal bool TryStartDispatch(List<CargoLine> manifest)
        {
            if (!CanDispatch || !shell.HasSimulation)
                return false;

            shell.ResolveImpact();
            if (!CanDispatch)
                return false;

            manifest.Clear();
            foreach (PackedItem entry in contents)
            {
                if (entry.Item != null)
                    manifest.Add(new CargoLine(entry.Item.Definition, entry.Item.Condition));
            }
            if (manifest.Count == 0)
                return false;

            dispatched = true;
            return true;
        }

        internal void CompleteDispatch()
        {
            foreach (PackedItem entry in contents)
                if (entry.Item != null) entry.Item.RemoveFromWarehouse();
            contents.Clear();
            shell.RemoveFromWarehouse();
        }

        internal void Reopen()
        {
            SetStatus(CartonPhase.Open, 0, 0f);
            foreach (PackedItem entry in contents)
            {
                if (entry.Item == null)
                    continue;
                Vector3 world = transform.TransformPoint(entry.Position);
                entry.Item.Release(world, transform.rotation * entry.Rotation, shell.Body.GetPointVelocity(world),
                    shell.Body.angularVelocity);
            }
            contents.Clear();
        }

        internal bool ContainsForAim(WarehouseItem item)
        {
            return Phase != CartonPhase.Sealed && CanInteract &&
                Physics.ComputePenetration(interior, interior.transform.position, interior.transform.rotation,
                    item.Shape, item.transform.position, item.transform.rotation, out _, out _);
        }

        private WorkshopFeedback InspectContents(out WarehouseItem culprit, out WarehouseItem blocking)
        {
            culprit = null;
            blocking = null;
            Scan();
            if (candidates.Count == 0)
                return WorkshopFeedback.EmptyCarton;

            for (int i = 0; i < candidates.Count; i++)
            {
                WarehouseItem item = candidates[i];
                if (item.Carton != null)
                    return WorkshopFeedback.NestedCarton;
                if (!Fits(item))
                {
                    culprit = item;
                    return WorkshopFeedback.Protrudes;
                }

                for (int j = 0; j < i; j++)
                {
                    WarehouseItem other = candidates[j];
                    if (Physics.ComputePenetration(item.Shape, item.transform.position, item.transform.rotation,
                        other.Shape, other.transform.position, other.transform.rotation, out _, out float depth) &&
                        depth > Spec.overlapTolerance)
                    {
                        culprit = item;
                        blocking = other;
                        return WorkshopFeedback.Overlap;
                    }
                }
            }
            return WorkshopFeedback.None;
        }

        private void Scan()
        {
            candidates.Clear();
            int count;
            while (true)
            {
                count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(Spec.Center), Spec.innerSize * .5f,
                    scanHits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                if (count < scanHits.Length)
                    break;
                Array.Resize(ref scanHits, scanHits.Length * 2);
            }
            for (int i = 0; i < count; i++)
            {
                WarehouseItem item = scanHits[i].GetComponentInParent<WarehouseItem>();
                if (item == null || item == shell || !item.IsAvailable || candidates.Contains(item))
                    continue;
                item.ResolveImpact();
                if (item != null && item.IsAvailable)
                    candidates.Add(item);
            }
        }

        private bool Fits(WarehouseItem item)
        {
            Vector3 half = item.Shape.size * 0.5f;
            Vector3 limit = Spec.innerSize * 0.5f;
            for (int mask = 0; mask < 8; mask++)
            {
                var corner = new Vector3((mask & 1) == 0 ? -half.x : half.x,
                    (mask & 2) == 0 ? -half.y : half.y, (mask & 4) == 0 ? -half.z : half.z);
                Vector3 p = transform.InverseTransformPoint(item.Shape.transform.TransformPoint(item.Shape.center + corner)) - Spec.Center;
                if (Mathf.Abs(p.x) > limit.x + Spec.sideTolerance ||
                    Mathf.Abs(p.z) > limit.z + Spec.sideTolerance ||
                    p.y < -limit.y - Spec.overlapTolerance || p.y > limit.y + Spec.topTolerance)
                    return false;
            }
            return true;
        }

        private BoxCollider AddCollider(string name, Vector3 center, Vector3 size, bool trigger)
        {
            var part = new GameObject(name);
            part.transform.SetParent(transform, false);
            part.transform.localPosition = center;
            var shape = part.AddComponent<BoxCollider>();
            shape.size = size;
            shape.isTrigger = trigger;
            return shape;
        }

        private void SetStatus(CartonPhase phase, int count, float payload)
        {
            var cargo = new OrderCargo();
            if (phase == CartonPhase.Sealed)
                foreach (PackedItem entry in contents)
                    if (entry.Item != null)
                        cargo.Add(entry.Item.Definition.id);
            PackedOrderCargo = cargo;

            var value = new CartonStatus { Revision = Status.Revision + 1, Phase = (byte)phase, Count = count, Payload = payload };
            if (IsSpawned)
                replicated.Value = value;
            else
            {
                var previous = (CartonPhase)offline.Phase;
                offline = value;
                ApplyStatus(previous);
            }
        }

        private void OnStatusChanged(CartonStatus previous, CartonStatus current) =>
            ApplyStatus((CartonPhase)previous.Phase);

        private void ApplyStatus(CartonPhase previous)
        {
            if (visible && previous != Phase)
            {
                if (Phase == CartonPhase.Sealing)
                    WarehouseAudio.Active?.Spatial(WarehouseSound.Cardboard, transform.position);
                else if (previous == CartonPhase.Sealing && Phase == CartonPhase.Sealed)
                    WarehouseAudio.Active?.Spatial(WarehouseSound.Tape, transform.position);
                else if (previous == CartonPhase.Sealed && Phase == CartonPhase.Open)
                    WarehouseAudio.Active?.Spatial(WarehouseSound.Reopen, transform.position);
            }
            if (flapVisual != null)
                flapVisual.SetPhase(Phase, !visible);
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            if (shell == null)
                return;

            bool closed = Phase == CartonPhase.Sealed;
            shell.Shape.enabled = visible && closed;
            foreach (BoxCollider wall in walls)
                wall.enabled = visible && !closed;
            interior.enabled = visible && !closed;
            if (lid != null)
                lid.SetActive(visible && closed);
            shell.Body.mass = TotalWeight;
        }
    }
}
