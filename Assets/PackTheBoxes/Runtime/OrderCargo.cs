using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    public struct OrderCargo : INetworkSerializable, IEquatable<OrderCargo>
    {
        // Over 1,000 entries fit, including a full intake of 500 items.
        private FixedList4096Bytes<int> items;
        private bool overflow;

        internal void Add(int id)
        {
            if (items.Length == items.Capacity)
            {
                overflow = true;
                return;
            }

            int index = items.Length;
            items.Add(id);
            while (index > 0 && items[index - 1] > id)
            {
                items[index] = items[index - 1];
                index--;
            }
            items[index] = id;
        }

        internal static OrderCargo FromRecipe(DeliveryRecipe recipe)
        {
            var result = new OrderCargo();
            if (recipe != null)
                foreach (ItemDefinition item in recipe.items)
                    if (item != null)
                        result.Add(item.id);
            return result;
        }

        internal static OrderCargo FromDispatch(IReadOnlyList<CargoLine> cargo)
        {
            var result = new OrderCargo();
            foreach (CargoLine item in cargo)
                result.Add(item.Id);
            return result;
        }

        internal bool Contains(int id) => id > 0 && items.Contains(id);
        internal bool Matches(in OrderCargo other) => items.Length > 0 && !overflow && !other.overflow && Equals(other);

        public bool Equals(OrderCargo other) => overflow == other.overflow && items.Equals(other.items);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref overflow);
            ushort count = (ushort)items.Length;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader)
                items.Clear();
            for (int i = 0; i < count; i++)
            {
                int id = serializer.IsWriter ? items[i] : 0;
                serializer.SerializeValue(ref id);
                if (serializer.IsReader)
                    items.Add(id);
            }
        }
    }

    public struct OrderFocus : INetworkSerializable, IEquatable<OrderFocus>
    {
        public int ItemId;
        public bool Sealed;
        public OrderCargo Cargo;

        public bool Equals(OrderFocus other) => ItemId == other.ItemId && Sealed == other.Sealed && Cargo.Equals(other.Cargo);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ItemId);
            serializer.SerializeValue(ref Sealed);
            if (Sealed)
                Cargo.NetworkSerialize(serializer);
            else if (serializer.IsReader)
                Cargo = default;
        }
    }

    internal struct OrderItemCount
    {
        internal ItemDefinition Item;
        internal int Count;
    }

    internal static class OrderDisplay
    {
        private static readonly Color[] Colors =
        {
            new Color32(131, 221, 247, 255), new Color32(255, 177, 126, 255), new Color32(197, 169, 255, 255)
        };

        internal static Color[] DefaultRouteColors() => (Color[])Colors.Clone();
        internal static Color RouteColor(int route) => route >= 0 && route < Colors.Length ? Colors[route] : Color.white;

        internal static void FillLines(DeliveryRecipe recipe, List<OrderItemCount> result)
        {
            result.Clear();
            if (recipe == null) return;

            foreach (ItemDefinition item in recipe.items)
            {
                if (item == null) continue;

                int index = 0;
                while (index < result.Count && result[index].Item.id != item.id)
                    index++;
                if (index == result.Count)
                    result.Add(new OrderItemCount { Item = item, Count = 1 });
                else
                {
                    OrderItemCount line = result[index];
                    line.Count++;
                    result[index] = line;
                }
            }
        }
    }
}
