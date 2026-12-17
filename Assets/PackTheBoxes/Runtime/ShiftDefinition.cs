using System;
using UnityEngine;

namespace PackTheBoxes
{
    [Serializable]
    public sealed class IntakeLine
    {
        public ItemDefinition item;
        [Min(0)] public int count;
        [Tooltip("Introduce this item early in the intake after the opening orders.")]
        public bool earlyDelivery;
    }

    [Serializable]
    public sealed class DeliveryRecipe
    {
        public ItemDefinition[] items = Array.Empty<ItemDefinition>();
    }

    [CreateAssetMenu(menuName = "Pack the Boxes/Shift Definition")]
    public sealed class ShiftDefinition : ScriptableObject
    {
        [Min(1)] public int day = 1;
        [Min(1)] public int durationSeconds = 270;
        [Min(1)] public int quota = 240;
        [Min(0)] public int rerollCooldown = 30;
        [Min(0)] public int newOrderSeconds = 15;
        [Range(0, DeliveryOrders.Limit)] public int openingSimpleOrders;
        [Range(1, 8)] public int mixedOrderWeight = 2;
        [Range(1, 8)] public int largeOrderWeight = 1;
        public IntakeLine[] intake = Array.Empty<IntakeLine>();
        public DeliveryRecipe[] recipes = Array.Empty<DeliveryRecipe>();

        [Tooltip("Default destination names, indexed by outbound route.")]
        public string[] destinations = { "NORTH", "SOUTH", "WEST" };
    }
}
