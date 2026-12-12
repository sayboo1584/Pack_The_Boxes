using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PackTheBoxes
{
    internal enum CampaignOutcome : byte { Open, Won, Lost }

    [Serializable]
    internal sealed class CampaignCheckpoint
    {
        public int version = 1;
        public string campaignId;
        public string savedAt;
        public int day;
        public int wallet;
        public int[] stock;
        public SavedOrder[] orders;
        public double rerollRemaining;
        public BagPurchase[] bags;
        public CampaignOutcome outcome;
    }

    [Serializable]
    internal struct SavedOrder
    {
        public int recipe;
        public int route;
        public uint sequence;
        public double freshRemaining;
    }

    [Serializable]
    internal struct BagPurchase
    {
        public string playerId;
        public int slots;
    }

    internal sealed class CampaignStore
    {
        private readonly string path;
        private readonly WarehouseSettings settings;

        internal CampaignStore(WarehouseSettings settings, bool hosted, string directory = null)
        {
            this.settings = settings;
            directory ??= Path.Combine(Application.persistentDataPath, "Campaigns");
            path = Path.Combine(directory, hosted ? "hosted.json" : "solo.json");
        }

        internal CampaignCheckpoint Load() => Read(path) ?? Read(path + ".bak");

        internal bool TrySave(CampaignCheckpoint checkpoint)
        {
            string temp = path + ".tmp";
            try
            {
                checkpoint.savedAt = DateTimeOffset.UtcNow.ToString("O");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] json = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(checkpoint, true));
                    stream.Write(json, 0, json.Length);
                    stream.Flush(true);
                }

                if (Read(temp) == null)
                    throw new IOException("The campaign checkpoint could not be validated.");

                if (File.Exists(path))
                {
                    // Keep the last readable copy if the primary file was damaged.
                    File.Replace(temp, path, Read(path) != null ? path + ".bak" : null);
                }
                else
                    File.Move(temp, path);

                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Debug.LogWarning($"Warehouse campaign could not be saved: {error.Message}");
                return false;
            }
        }

        private CampaignCheckpoint Read(string source)
        {
            try
            {
                if (!File.Exists(source))
                    return null;

                var data = JsonUtility.FromJson<CampaignCheckpoint>(File.ReadAllText(source));
                return Valid(data) ? data : null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                return null;
            }
        }

        private bool Valid(CampaignCheckpoint data)
        {
            if (data == null || data.version != 1 || !Guid.TryParse(data.campaignId, out _) ||
                !DateTimeOffset.TryParse(data.savedAt, out _) || data.day < 1 || data.day > settings.LastDay ||
                data.wallet < 0 || data.stock?.Length != settings.cartonPrefabs.Length ||
                data.orders?.Length != DeliveryOrders.Limit || data.bags == null ||
                !Enum.IsDefined(typeof(CampaignOutcome), data.outcome) || !NonNegative(data.rerollRemaining))
                return false;

            foreach (int count in data.stock)
                if (count < 0)
                    return false;

            ShiftDefinition plan = settings.GetDay(data.day);
            foreach (SavedOrder order in data.orders)
                if (order.recipe < -1 || order.recipe >= plan.recipes.Length ||
                    order.route < 0 || order.route >= plan.destinations.Length || !NonNegative(order.freshRemaining))
                    return false;

            var players = new HashSet<string>(StringComparer.Ordinal);
            foreach (BagPurchase bag in data.bags)
                if (string.IsNullOrWhiteSpace(bag.playerId) || !players.Add(bag.playerId) ||
                    (bag.slots != 6 && bag.slots != 8))
                    return false;

            return true;
        }

        private static bool NonNegative(double seconds) =>
            !double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds >= 0;
    }
}
