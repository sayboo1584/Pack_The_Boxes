using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace PackTheBoxes
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider), typeof(NetworkTransform))]
    public sealed class WarehouseItem : NetworkBehaviour
    {
        [SerializeField] private ItemDefinition definition;

        private readonly NetworkVariable<bool> pocketed = new();
        private readonly NetworkVariable<float> condition = new(100f);
        private Rigidbody body;
        private BoxCollider hitbox;
        private NetworkTransform replication;
        private GameObject model;
        private bool storedLocally;
        private bool standalone;
        private float localCondition = 100f;
        private bool removed;
        private WarehouseCargoPool pool;
        private System.Action<WarehouseItem> returnToPool;
        private bool sentRest;
        private float fallSpeedLimit;
        private Vector3 lastRestPosition;
        private Quaternion lastRestRotation;
        internal int AuthorityIndex { get; set; } = -1;
        internal int ProtectionIndex { get; set; } = -1;
        internal float ProtectedUntil { get; set; }
        internal bool InReserve { get; private set; }
        internal event System.Action<WarehouseItem> StockLost;
        private float pendingDamage;
        private bool impactPending;
        private Vector3 impactNormal;
        private Vector3 impactPoint;
        private WorkerActions thrower;
        private float thrownUntil;

        public ItemDefinition Definition => definition;
        internal GameObject VisualRoot => model;
        public float Condition => IsSpawned ? condition.Value : localCondition;
        internal Carton Carton { get; private set; }
        internal float CarryWeight => Carton != null ? Carton.TotalWeight : definition.weight;
        internal BoxCollider Shape => hitbox;
        internal Rigidbody Body => body;
        internal bool HasSimulation => standalone || (IsSpawned && IsServer);
        internal bool IsAvailable => isActiveAndEnabled && !storedLocally && !pocketed.Value && !removed && Condition > 0f;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            hitbox = GetComponent<BoxCollider>();
            replication = GetComponent<NetworkTransform>();
            hitbox.size = definition.CollisionSize;
            body.mass = definition.weight;
            model = definition.CreateModel(transform);
            Carton = GetComponent<Carton>();
            if (Carton != null)
                Carton.Initialize(this, model);
            SetPhysicalState(false);
        }

        internal void AttachPool(WarehouseCargoPool owner, System.Action<WarehouseItem> release)
        {
            pool = owner;
            returnToPool = release;
            replication.PositionThreshold = .022f;
            replication.RotAngleThreshold = 2.25f;
            replication.SyncScaleX = replication.SyncScaleY = replication.SyncScaleZ = false;
            replication.UseUnreliableDeltas = true;
            replication.UseHalfFloatPrecision = true;
            replication.UseQuaternionSynchronization = true;
            replication.UseQuaternionCompression = true;
        }

        internal void BeginRental()
        {
            InReserve = false;
            removed = false;
            sentRest = false;
            condition.Reset(100f);
            pocketed.Reset(false);
            localCondition = 100f;
        }

        internal void Park()
        {
            thrower = null;
            thrownUntil = 0f;
            InReserve = true;
            standalone = false;
            storedLocally = false;
            pendingDamage = 0f;
            impactPending = false;
            fallSpeedLimit = 0f;
            StockLost = null;
            UpdateWorldState(true);
        }

        internal void BeginIntakeFall(float speedLimit) => fallSpeedLimit = speedLimit;
        internal void EndIntakeFall() => fallSpeedLimit = 0f;

        internal void LimitIntakeSpeed()
        {
            if (fallSpeedLimit <= 0f) return;

            Vector3 velocity = body.linearVelocity;
            if (velocity.y < -fallSpeedLimit)
            {
                velocity.y = -fallSpeedLimit;
                body.linearVelocity = velocity;
            }
        }

        internal bool PublishRest()
        {
            Vector3 position = body.position;
            Quaternion rotation = body.rotation;
            if (sentRest && (position - lastRestPosition).sqrMagnitude < .0001f &&
                Quaternion.Angle(rotation, lastRestRotation) < 1f)
                return false;

            lastRestPosition = position;
            lastRestRotation = rotation;
            sentRest = true;
            // Send the final pose reliably even if the final moving delta was dropped.
            replication.Teleport(position, rotation, transform.localScale);
            return true;
        }

        internal void BeginStandalone()
        {
            standalone = true;
            UpdateWorldState(false);
        }

        public override void OnNetworkSpawn()
        {
            pocketed.OnValueChanged += OnPocketChanged;
            UpdateWorldState(pocketed.Value);
        }

        public override void OnNetworkDespawn()
        {
            pocketed.OnValueChanged -= OnPocketChanged;
        }

        internal bool TryPocket()
        {
            ResolveImpact();
            if (!IsAvailable || (IsSpawned && !IsServer))
                return false;

            if (pool != null)
                pool.WakeNeighbors(hitbox);
            fallSpeedLimit = 0f;
            storedLocally = true;
            if (IsSpawned)
                pocketed.Value = true;
            else
                UpdateWorldState(true);
            return true;
        }

        internal void Release(Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 spin)
        {
            thrower = null;
            thrownUntil = 0f;
            body.position = position;
            body.rotation = rotation;
            if (IsSpawned)
                replication.Teleport(position, rotation, transform.localScale);
            else
                transform.SetPositionAndRotation(position, rotation);

            storedLocally = false;
            if (IsSpawned)
                pocketed.Value = false;
            else
                UpdateWorldState(false);

            body.linearVelocity = velocity;
            body.angularVelocity = spin;
            body.WakeUp();
            if (pool != null && velocity.sqrMagnitude >= 12.25f)
                pool.Protect(this, CollisionDetectionMode.ContinuousDynamic, .45f);
        }

        internal void MarkThrown(WorkerActions worker)
        {
            thrower = worker;
            thrownUntil = Time.time + 1.5f;
        }

        internal void ApplyContactImpulse(Vector3 impulse, Vector3 point)
        {
            if (!HasSimulation || !IsAvailable || body.isKinematic)
                return;

            fallSpeedLimit = 0f;
            sentRest = false;
            if (pool != null && (body.linearVelocity + impulse / body.mass).sqrMagnitude >= 12.25f)
                pool.Protect(this, CollisionDetectionMode.ContinuousDynamic, .45f);
            body.AddForceAtPosition(impulse, point, ForceMode.Impulse);
        }

        private void OnPocketChanged(bool previous, bool current) => UpdateWorldState(current);

        private void UpdateWorldState(bool stored)
        {
            if (Carton != null)
                Carton.SetVisible(!stored);
            else
                hitbox.enabled = !stored;
            if (model != null)
                model.SetActive(!stored);
            SetPhysicalState(!stored && HasSimulation);
        }

        private void FixedUpdate() => ResolveImpact();

        private void OnCollisionEnter(Collision collision)
        {
            if (!HasSimulation || !IsAvailable)
                return;

            Vector3 velocity = collision.relativeVelocity;
            if (thrower != null)
            {
                WorkerActions target = collision.collider.GetComponentInParent<WorkerActions>();
                if (target == thrower)
                    return;

                if (Time.time <= thrownUntil && target != null)
                    target.TryKnockDown(velocity.magnitude);
                thrower = null;
                thrownUntil = 0f;
            }
            if (velocity.sqrMagnitude <= 3.8f * 3.8f)
                return;
            var surface = collision.collider.GetComponentInParent<WarehouseSurface>();
            float factor = surface != null ? surface.impactMultiplier : 1f;
            if (collision.contactCount > 0)
            {
                var contact = collision.GetContact(0);
                float speed = Mathf.Abs(Vector3.Dot(velocity, contact.normal));
                if (speed > 3.8f)
                {
                    WarehouseSound sound = factor < .75f || Carton != null ? WarehouseSound.ImpactSoft :
                        definition.impactSensitivity >= .7f ? WarehouseSound.ImpactFragile : WarehouseSound.ImpactHard;
                    WarehouseAudio.Active?.OfferImpact(sound, contact.point, speed, definition.weight);
                }
            }
            if (definition.impactSensitivity <= 0f)
                return;

            for (int index = 0; index < collision.contactCount; index++)
            {
                ContactPoint contact = collision.GetContact(index);
                float speed = Vector3.Dot(velocity, contact.normal);
                if (speed < 0f)
                    speed = -speed;
                if (speed <= 3.8f)
                    continue;

                float damage = Mathf.Pow(speed - 3.8f, 1.35f) * definition.impactSensitivity * factor * 3.25f;
                // A CCD step can report a mat and the slab immediately behind it.
                float offset = Vector3.Dot(contact.point - impactPoint, impactNormal);
                bool sameDirection = impactPending && Vector3.Dot(impactNormal, contact.normal) > .96f;
                if (sameDirection && offset < -.012f)
                    continue;

                if (!impactPending || damage > pendingDamage || (sameDirection && offset > .012f))
                {
                    impactPending = true;
                    pendingDamage = damage;
                    impactNormal = contact.normal;
                    impactPoint = contact.point;
                }
            }
        }

        internal void ResolveImpact()
        {
            if (!impactPending)
                return;

            impactPending = false;
            if (pendingDamage <= 0f)
                return;

            float remaining = Mathf.Max(0f, Condition - pendingDamage);
            pendingDamage = 0f;
            if (IsSpawned)
                condition.Value = remaining;
            else
                localCondition = remaining;

            if (remaining > 0f)
                return;

            StockLost?.Invoke(this);
            if (Carton != null)
                Carton.Reopen();
            RemoveFromWarehouse();
        }

        internal void RemoveFromWarehouse()
        {
            if (removed)
                return;
            removed = true;
            if (pool != null && AuthorityIndex >= 0 && hitbox.enabled)
                pool.WakeNeighbors(hitbox);
            UpdateWorldState(true);
            if (IsSpawned)
                NetworkObject.Despawn();
            else if (returnToPool != null)
                returnToPool(this);
            else
                Destroy(gameObject);
        }

        private void SetPhysicalState(bool simulate)
        {
            if (!simulate && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            if (!simulate)
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = !simulate;
            if (simulate)
                body.collisionDetectionMode = pool == null ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.ContinuousSpeculative;
        }
    }
}
