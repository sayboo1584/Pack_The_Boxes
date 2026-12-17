using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    internal sealed class WarehouseCargoPool
    {
        private const int WarmPerType = 32;
        private const int RestChecksPerFrame = 48;
        private const int RestSendsPerFrame = 6;
        private readonly Dictionary<WarehouseItem, Bucket> buckets = new();
        private readonly List<Bucket> warmOrder = new();
        private readonly List<WarehouseItem> authority = new(500);
        private readonly List<WarehouseItem> protectedItems = new(96);
        private int nextWarm;
        private int nextRest;
        private readonly Collider[] neighboringColliders = new Collider[48];

        internal WarehouseCargoPool(GameObject[] prefabs)
        {
            foreach (GameObject source in prefabs)
            {
                if (source == null || !source.TryGetComponent(out WarehouseItem prefab) || prefab.GetComponent<Carton>() != null ||
                    buckets.ContainsKey(prefab))
                    continue;

                var bucket = new Bucket(this, prefab);
                buckets.Add(prefab, bucket);
                warmOrder.Add(bucket);
            }
        }

        internal int ProtectedCount => protectedItems.Count;

        internal void Register(NetworkManager manager)
        {
            foreach (var entry in buckets)
                manager.PrefabHandler.AddHandler(entry.Key.gameObject, entry.Value);
        }

        internal void WarmOne()
        {
            for (int step = 0; step < warmOrder.Count; step++)
            {
                Bucket bucket = warmOrder[nextWarm];
                nextWarm = (nextWarm + 1) % warmOrder.Count;
                if (bucket.Created < WarmPerType)
                {
                    bucket.WarmOne();
                    return;
                }
            }
        }

        internal WarehouseItem Drop(WarehouseItem prefab, Vector3 position, Quaternion rotation, bool networked, float fallSpeed)
        {
            WarehouseItem item = buckets[prefab].Rent(position, rotation);
            item.AuthorityIndex = authority.Count;
            authority.Add(item);
            if (networked)
                item.NetworkObject.Spawn(true);
            else
                item.BeginStandalone();

            item.BeginIntakeFall(fallSpeed);
            Protect(item, CollisionDetectionMode.ContinuousSpeculative, 3.05f);
            return item;
        }

        internal void Protect(WarehouseItem item, CollisionDetectionMode mode, float seconds)
        {
            if (item.ProtectionIndex < 0)
            {
                item.ProtectionIndex = protectedItems.Count;
                protectedItems.Add(item);
            }

            item.ProtectedUntil = Time.time + seconds;
            item.Body.collisionDetectionMode = mode;
        }

        internal void Maintain()
        {
            int checks = Mathf.Min(RestChecksPerFrame, authority.Count);
            int sent = 0;
            for (int i = 0; i < checks && sent < RestSendsPerFrame; i++)
            {
                WarehouseItem item = authority[nextRest];
                nextRest = (nextRest + 1) % authority.Count;
                if (item.IsSpawned && item.IsAvailable && item.Body.IsSleeping() && item.PublishRest())
                    sent++;
            }
        }

        internal void StepPhysics()
        {
            for (int i = protectedItems.Count - 1; i >= 0; i--)
            {
                WarehouseItem item = protectedItems[i];
                if (!item.IsAvailable || (Time.fixedTime >= item.ProtectedUntil &&
                    (item.Body.IsSleeping() || item.Body.linearVelocity.sqrMagnitude < 12.25f)))
                    EndProtection(item);
                else
                    item.LimitIntakeSpeed();
            }
        }

        internal void WakeNeighbors(BoxCollider removedShape)
        {
            Bounds bounds = removedShape.bounds;
            var margin = new Vector3(.035f, .09f, .035f);
            int found = Physics.OverlapBoxNonAlloc(bounds.center + Vector3.up * .045f,
                bounds.extents + margin, neighboringColliders, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < found; i++)
            {
                Rigidbody nearby = neighboringColliders[i].attachedRigidbody;
                if (nearby != null && nearby != removedShape.attachedRigidbody && !nearby.isKinematic && nearby.IsSleeping())
                    nearby.WakeUp();
            }
        }

        internal void ClearAuthority()
        {
            // Returning an item removes it from the active list, including in the NGO despawn handler.
            while (authority.Count > 0)
            {
                WarehouseItem item = authority[authority.Count - 1];
                Untrack(item);
                item.RemoveFromWarehouse();
            }
        }

        private void EndProtection(WarehouseItem item)
        {
            int index = item.ProtectionIndex;
            if (index < 0) return;

            WarehouseItem last = protectedItems[protectedItems.Count - 1];
            protectedItems[index] = last;
            last.ProtectionIndex = index;
            protectedItems.RemoveAt(protectedItems.Count - 1);
            item.ProtectionIndex = -1;
            item.EndIntakeFall();
            if (!item.Body.isKinematic)
                item.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        private void Untrack(WarehouseItem item)
        {
            EndProtection(item);
            int index = item.AuthorityIndex;
            if (index < 0) return;

            WarehouseItem last = authority[authority.Count - 1];
            authority[index] = last;
            last.AuthorityIndex = index;
            authority.RemoveAt(authority.Count - 1);
            item.AuthorityIndex = -1;
            if (nextRest >= authority.Count)
                nextRest = 0;
        }

        private sealed class Bucket : INetworkPrefabInstanceHandler
        {
            private readonly WarehouseCargoPool pool;
            private readonly WarehouseItem prefab;
            private readonly Stack<WarehouseItem> available = new();
            internal int Created { get; private set; }

            internal Bucket(WarehouseCargoPool pool, WarehouseItem prefab)
            {
                this.pool = pool;
                this.prefab = prefab;
            }

            private WarehouseItem Create()
            {
                WarehouseItem item = Object.Instantiate(prefab);
                item.AttachPool(pool, Return);
                Created++;
                return item;
            }

            internal void WarmOne() => Return(Create());

            internal WarehouseItem Rent(Vector3 position, Quaternion rotation)
            {
                WarehouseItem item = available.Count > 0 ? available.Pop() : Create();
                item.transform.SetPositionAndRotation(position, rotation);
                item.BeginRental();
                item.gameObject.SetActive(true);
                item.Body.position = position;
                item.Body.rotation = rotation;
                return item;
            }

            private void Return(WarehouseItem item)
            {
                if (item.InReserve)
                    return;

                pool.Untrack(item);
                item.Park();
                item.gameObject.SetActive(false);
                available.Push(item);
            }

            public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation) =>
                Rent(position, rotation).NetworkObject;

            public void Destroy(NetworkObject instance)
            {
                if (instance != null)
                    Return(instance.GetComponent<WarehouseItem>());
            }
        }
    }
}
