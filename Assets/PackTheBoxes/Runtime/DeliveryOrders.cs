using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace PackTheBoxes
{
    public struct DeliveryOrder : INetworkSerializable, IEquatable<DeliveryOrder>
    {
        public int Recipe;
        public int Route;
        public uint Sequence;
        public double NewUntil;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Recipe);
            serializer.SerializeValue(ref Route);
            serializer.SerializeValue(ref Sequence);
            serializer.SerializeValue(ref NewUntil);
        }

        public bool Equals(DeliveryOrder other) => Sequence == other.Sequence && Recipe == other.Recipe &&
            Route == other.Route && NewUntil == other.NewUntil;
    }

    internal enum DispatchResult : byte { None, Paid, WrongRoute, WrongCargo }

    internal readonly struct CargoLine
    {
        internal readonly int Id;
        internal readonly int Value;
        internal readonly float Condition;

        internal CargoLine(ItemDefinition item, float condition)
        {
            Id = item.id;
            Value = item.baseValue;
            Condition = condition;
        }
    }

    internal sealed class DeliveryOrders
    {
        internal const int Limit = 6;
        private readonly DeliveryRecipe[] recipes;
        private readonly OrderCargo[] recipeCargo;
        private readonly Dictionary<int, int> stock = new();
        private readonly Dictionary<int, int> remaining = new();
        private readonly HashSet<int> usedRecipes = new();
        private readonly List<int> options = new();
        private readonly System.Random random = new();
        private readonly int routeCount;
        private readonly int mixedOrderWeight;
        private readonly int largeOrderWeight;
        private int nextRoute;
        private uint sequence;
        internal readonly DeliveryOrder[] Rows = new DeliveryOrder[Limit];

        internal DeliveryOrders(ShiftDefinition plan, IReadOnlyList<ItemDefinition> supply)
        {
            recipes = plan.recipes;
            recipeCargo = Array.ConvertAll(recipes, OrderCargo.FromRecipe);
            routeCount = plan.destinations.Length;
            mixedOrderWeight = Math.Max(1, plan.mixedOrderWeight);
            largeOrderWeight = Math.Max(1, plan.largeOrderWeight);
            nextRoute = random.Next(routeCount);
            foreach (ItemDefinition item in supply)
            {
                stock.TryGetValue(item.id, out int count);
                stock[item.id] = count + 1;
            }
            ResetRows();
            Fill(0d, plan.openingSimpleOrders);
        }

        internal SavedOrder[] Capture(double now)
        {
            var saved = new SavedOrder[Rows.Length];
            for (int i = 0; i < Rows.Length; i++)
            {
                var row = Rows[i];
                saved[i] = new SavedOrder { recipe = row.Recipe, route = row.Route, sequence = row.Sequence,
                    freshRemaining = Math.Max(0d, row.NewUntil - now) };
            }
            return saved;
        }

        internal void Restore(SavedOrder[] saved, double now)
        {
            sequence = 0;
            for (int i = 0; i < Rows.Length; i++)
            {
                SavedOrder row = saved[i];
                Rows[i] = new DeliveryOrder { Recipe = row.recipe, Route = row.route, Sequence = row.sequence,
                    NewUntil = now + row.freshRemaining };
                if (row.sequence > sequence)
                {
                    sequence = row.sequence;
                    nextRoute = (row.route + 1) % routeCount;
                }
            }
        }

        internal void Reroll(double newUntil)
        {
            ResetRows();
            Fill(newUntil);
        }

        internal void LoseStock(int id)
        {
            if (stock.TryGetValue(id, out int amount) && amount > 0)
                stock[id] = amount - 1;
        }

        internal DispatchResult Dispatch(IReadOnlyList<CargoLine> cargo, int route, double newUntil)
        {
            foreach (CargoLine line in cargo)
                LoseStock(line.Id);

            OrderCargo submitted = OrderCargo.FromDispatch(cargo);
            bool otherRoute = false;
            for (int row = 0; row < Rows.Length; row++)
            {
                var order = Rows[row];
                if (order.Recipe < 0 || !recipeCargo[order.Recipe].Matches(submitted))
                    continue;
                if (order.Route != route)
                {
                    otherRoute = true;
                    continue;
                }

                Rows[row] = Empty();
                Fill(newUntil);
                return DispatchResult.Paid;
            }
            return otherRoute ? DispatchResult.WrongRoute : DispatchResult.WrongCargo;
        }

        internal static int Payout(IReadOnlyList<CargoLine> cargo, float boxCondition, out int damageDeduction)
        {
            float total = 0f;
            int undamaged = 0;
            foreach (CargoLine item in cargo)
            {
                undamaged += item.Value;
                total += item.Value * ConditionRate(item.Condition);
            }
            int paid = (int)Math.Round(total * ConditionRate(boxCondition), MidpointRounding.AwayFromZero);
            damageDeduction = undamaged - paid;
            return paid;
        }

        private void Fill(double newUntil, int simpleRows = 0)
        {
            remaining.Clear();
            foreach (var pair in stock)
                remaining.Add(pair.Key, pair.Value);

            usedRecipes.Clear();
            foreach (DeliveryOrder row in Rows)
            {
                if (row.Recipe < 0)
                    continue;
                usedRecipes.Add(row.Recipe);
                Reserve(recipes[row.Recipe], -1);
            }

            for (int row = 0; row < Rows.Length; row++)
            {
                if (Rows[row].Recipe >= 0)
                    continue;

                options.Clear();
                for (int recipe = 0; recipe < recipes.Length; recipe++)
                {
                    if (!usedRecipes.Contains(recipe) && HasStock(recipes[recipe]))
                        options.Add(recipe);
                }

                if (options.Count == 0)
                    continue;

                int selected = PickRecipe(row < simpleRows);
                int route = nextRoute;
                nextRoute = (nextRoute + 1) % routeCount;
                usedRecipes.Add(selected);
                Reserve(recipes[selected], -1);
                Rows[row] = new DeliveryOrder { Recipe = selected, Route = route, Sequence = ++sequence, NewUntil = newUntil };
            }
        }

        private int PickRecipe(bool preferSingle)
        {
            int shortest = int.MaxValue;
            if (preferSingle)
                foreach (int option in options)
                    shortest = Math.Min(shortest, recipes[option].items.Length);

            int total = 0;
            int selected = options[0];
            foreach (int option in options)
            {
                int count = recipes[option].items.Length;
                if (preferSingle && count != shortest)
                    continue;

                int weight = count >= 3 ? largeOrderWeight : count == 2 ? mixedOrderWeight : 1;
                total += weight;
                if (random.Next(total) < weight)
                    selected = option;
            }
            return selected;
        }

        private void Reserve(DeliveryRecipe recipe, int change)
        {
            foreach (ItemDefinition item in recipe.items)
            {
                remaining.TryGetValue(item.id, out int amount);
                remaining[item.id] = amount + change;
            }
        }

        private bool HasStock(DeliveryRecipe recipe)
        {
            if (recipe == null || recipe.items.Length == 0)
                return false;

            for (int index = 0; index < recipe.items.Length; index++)
            {
                ItemDefinition item = recipe.items[index];
                if (item == null || !remaining.TryGetValue(item.id, out int available))
                    return false;

                int used = 1;
                for (int before = 0; before < index; before++)
                    if (recipe.items[before].id == item.id)
                        used++;
                if (available < used)
                    return false;
            }
            return true;
        }

        private void ResetRows()
        {
            for (int i = 0; i < Rows.Length; i++)
                Rows[i] = Empty();
        }

        private static DeliveryOrder Empty() => new() { Recipe = -1 };
        private static float ConditionRate(float hp) => hp >= 90f ? 1f : hp >= 60f ? .8f :
            hp >= 30f ? .55f : hp > 0f ? .25f : 0f;
    }
}
