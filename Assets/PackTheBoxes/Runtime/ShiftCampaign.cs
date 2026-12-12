using System;
using System.Collections.Generic;
using UnityEngine;

namespace PackTheBoxes
{
    internal sealed class ShiftCampaign
    {
        internal const int RefillCount = 50;
        internal const int SixSlots = -1;
        internal const int EightSlots = -2;
        private readonly CampaignStore store;
        private readonly CartonShelf shelf;
        private readonly string id;
        private readonly Dictionary<string, int> bags = new(StringComparer.Ordinal);
        internal CampaignCheckpoint Resume { get; }
        internal long LastSavedAt { get; private set; }

        internal ShiftCampaign(CampaignStore store, CartonShelf shelf, CampaignCheckpoint resume)
        {
            this.store = store;
            this.shelf = shelf;
            Resume = resume;
            id = resume?.campaignId ?? Guid.NewGuid().ToString();
            ReadSaveTime(resume ?? store.Load());

            if (resume == null)
                return;

            shelf.RestoreStock(resume.stock);
            foreach (BagPurchase bag in resume.bags)
                bags.Add(bag.playerId, bag.slots);
        }

        private void ReadSaveTime(CampaignCheckpoint checkpoint)
        {
            if (DateTimeOffset.TryParse(checkpoint?.savedAt, out var saved))
                LastSavedAt = saved.ToUnixTimeSeconds();
        }

        internal int BagSlots(string playerId) =>
            playerId != null && bags.TryGetValue(playerId, out int size) ? size : WorkerInventory.BaseCapacity;

        internal bool Checkout(ShiftController shift, WorkerActions worker, int product)
        {
            if (shift.Phase != ShiftPhase.Ready)
            {
                worker.ReportFeedback(WorkshopFeedback.ShopClosed);
                return false;
            }

            ShiftSnapshot state = shift.Current;
            WarehouseSettings settings = shift.SettingsText;
            int stockIndex = product >= 0 && product < shelf.BinCount ? product : -1;
            int previousSlots = BagSlots(worker.PlayerId);
            int nextSlots = product == SixSlots && previousSlots == 4 ? 6 :
                product == EightSlots && previousSlots == 6 ? 8 : 0;

            if ((stockIndex < 0 && (nextSlots == 0 || string.IsNullOrEmpty(worker.PlayerId))) ||
                (stockIndex >= 0 && shelf.StockAt(stockIndex) != 0))
                return false;

            int price = stockIndex >= 0 ? settings.RefillPrice(stockIndex) :
                Mathf.Max(0, nextSlots == 6 ? settings.sixSlotPrice : settings.eightSlotPrice);

            if (state.Wallet < price)
            {
                worker.ReportFeedback(WorkshopFeedback.ShopNoMoney);
                return false;
            }

            int[] savedStock = shelf.CaptureStock(true);
            if (stockIndex >= 0)
                savedStock[stockIndex] += RefillCount;
            else
                bags[worker.PlayerId] = nextSlots;

            state.Wallet -= price;
            if (!Save(shift, state, CampaignOutcome.Open, savedStock))
            {
                if (nextSlots != 0 && previousSlots == WorkerInventory.BaseCapacity)
                    bags.Remove(worker.PlayerId);
                else if (nextSlots != 0)
                    bags[worker.PlayerId] = previousSlots;
                shift.MarkSaveProblem();
                worker.ReportFeedback(WorkshopFeedback.SaveFailed);
                return false;
            }

            if (stockIndex >= 0)
                shelf.Refill(stockIndex, RefillCount);
            else
                worker.SetBagSlots(nextSlots);

            shift.ApplyPurchase(state);
            worker.ReportFeedback(WorkshopFeedback.ShopPurchased);
            return true;
        }

        internal ShiftCampaign NewCampaign() => new(store, shelf, null);

        internal bool Save(ShiftController shift, ShiftSnapshot state, CampaignOutcome outcome = CampaignOutcome.Open,
            int[] stockOverride = null) =>
            Save(state, shift.CaptureOrders(), shift.Now, outcome, stockOverride);

        internal bool Save(ShiftSnapshot state, SavedOrder[] orders, double now, CampaignOutcome outcome,
            int[] stockOverride)
        {
            var purchases = new BagPurchase[bags.Count];
            int index = 0;
            foreach (var entry in bags)
                purchases[index++] = new BagPurchase { playerId = entry.Key, slots = entry.Value };

            var checkpoint = new CampaignCheckpoint
            {
                campaignId = id,
                day = state.Day,
                wallet = state.Wallet,
                stock = stockOverride ?? shelf.CaptureStock(outcome == CampaignOutcome.Open),
                orders = orders,
                rerollRemaining = Math.Max(0d, state.RerollAt - now),
                bags = purchases,
                outcome = outcome
            };

            if (!store.TrySave(checkpoint))
                return false;

            ReadSaveTime(checkpoint);
            return true;
        }
    }
}
