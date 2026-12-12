using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace PackTheBoxes
{
    public struct WarehouseSlot : INetworkSerializable, IEquatable<WarehouseSlot>
    {
        public int ItemId;
        public byte Count;
        public byte Condition;
        public float UnitWeight;
        public bool Sealed;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ItemId);
            serializer.SerializeValue(ref Count);
            serializer.SerializeValue(ref Condition);
            serializer.SerializeValue(ref UnitWeight);
            serializer.SerializeValue(ref Sealed);
        }

        public bool Equals(WarehouseSlot other)
        {
            return ItemId == other.ItemId && Count == other.Count && Condition == other.Condition &&
                UnitWeight == other.UnitWeight && Sealed == other.Sealed;
        }
    }

    internal sealed class WorkerInventory
    {
        public const int BaseCapacity = 4;
        public const int MaxCapacity = 8;
        public int Capacity { get; private set; } = BaseCapacity;
        private const int StackLimit = 99;
        private readonly List<WarehouseItem>[] slots = new List<WarehouseItem>[MaxCapacity];

        public WorkerInventory()
        {
            for (int index = 0; index < MaxCapacity; index++)
                slots[index] = new List<WarehouseItem>();
        }

        public void SetCapacity(int value) => Capacity = value;

        public int Selected { get; private set; }
        public float Weight { get; private set; }

        public void Select(int index)
        {
            if (index >= 0 && index < Capacity)
                Selected = index;
        }

        public WarehouseItem Peek(int index)
        {
            List<WarehouseItem> stack = slots[index];
            return stack.Count == 0 ? null : stack[stack.Count - 1];
        }

        public WarehouseSlot Read(int index)
        {
            WarehouseItem item = Peek(index);
            return item == null ? default : new WarehouseSlot
            {
                ItemId = item.Definition.id,
                Count = (byte)slots[index].Count,
                Condition = (byte)UnityEngine.Mathf.RoundToInt(item.Condition),
                UnitWeight = item.CarryWeight,
                Sealed = item.Carton != null && item.Carton.Phase == CartonPhase.Sealed
            };
        }

        public bool CanAdd(int itemId) => FindFreeSlot(itemId) >= 0;

        private int FindFreeSlot(int itemId)
        {
            int empty = -1;
            int target = -1;
            for (int index = 0; index < Capacity; index++)
            {
                var stack = slots[index];
                if (stack.Count == 0 && empty < 0)
                    empty = index;
                if (stack.Count > 0 && stack.Count < StackLimit && stack[0].Definition.id == itemId)
                {
                    target = index;
                    break;
                }
            }

            return target < 0 ? empty : target;
        }

        public bool TryAdd(WarehouseItem item) => Add(item, false);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal bool TryAddAndSelect(WarehouseItem item) => Add(item, true);
#endif

        private bool Add(WarehouseItem item, bool select)
        {
            int target = FindFreeSlot(item.Definition.id);
            if (target < 0 || !item.TryPocket())
                return false;

            if (select || slots[Selected].Count == 0)
                Selected = target;
            slots[target].Add(item);
            Weight += item.CarryWeight;
            return true;
        }

        public WarehouseItem RemoveSelected()
        {
            var stack = slots[Selected];
            WarehouseItem item = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            Weight = UnityEngine.Mathf.Max(0f, Weight - item.CarryWeight);
            if (stack.Count != 0)
                return item;

            for (int offset = 1; offset < Capacity; offset++)
            {
                int next = (Selected + offset) % Capacity;
                if (slots[next].Count != 0)
                {
                    Selected = next;
                    break;
                }
            }
            return item;
        }

        public void ReleaseAll(Action<WarehouseItem> release)
        {
            foreach (var stack in slots)
            {
                foreach (var item in stack)
                {
                    if (item != null)
                        release(item);
                }
                stack.Clear();
            }
            Weight = 0f;
            Selected = 0;
        }
    }
}
