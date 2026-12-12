using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    internal sealed class WarehousePlayArea
    {
        private readonly WarehouseSettings settings;
        private readonly WarehouseCargoPool cargoPool;
        private readonly List<GameObject> localObjects = new();
        private readonly List<GameObject> shiftItems = new();
        private readonly List<WorkerActions> workers = new();
        public ShiftController Shift { get; private set; }

        public WarehousePlayArea(WarehouseSettings settings, WarehouseCargoPool cargoPool)
        {
            this.settings = settings;
            this.cargoPool = cargoPool;
        }

        public void Populate(bool networked, CampaignStore store, CampaignCheckpoint resume, OnlineRoom room = null)
        {
            var shelf = Object.Instantiate(settings.shelfPrefab.GetComponent<CartonShelf>());
            shelf.TrackStock(TrackShiftItem);
            if (networked)
                shelf.NetworkObject.Spawn(true);
            else
            {
                shelf.BeginStandalone(TrackShiftItem);
                Track(shelf.gameObject);
            }

            Shift = Object.Instantiate(settings.shiftPrefab.GetComponent<ShiftController>());
            Shift.Configure(new ShiftCampaign(store, shelf, resume), shelf, cargoPool, ClearShiftItems, room);
            if (networked)
                Shift.NetworkObject.Spawn(true);
            else
            {
                Shift.BeginStandalone();
                Track(Shift.gameObject);
            }
        }

        private void Track(GameObject item)
        {
            localObjects.Add(item);
        }

        public WorkerActions CreateWorker(Vector3 spawn, Quaternion heading, string playerId, ulong? clientId = null)
        {
            var worker = Object.Instantiate(settings.workerPrefab.GetComponent<WorkerActions>(), FindFloor(spawn), heading);
            worker.ConfigurePlayer(playerId, Shift.BagSlots(playerId));
            workers.RemoveAll(existing => existing == null);
            var avatar = worker.GetComponent<WorkerAvatar>();
            if (avatar != null)
                avatar.ConfigureModel(ChooseAvatar(avatar.ModelCount));
            workers.Add(worker);
            if (clientId.HasValue)
                worker.NetworkObject.SpawnAsPlayerObject(clientId.Value, true);
            else
            {
                worker.StartStandalone();
                Track(worker.gameObject);
            }
            return worker;
        }

        private int ChooseAvatar(int modelCount)
        {
            for (int index = 0; index < modelCount; index++)
            {
                bool occupied = false;
                foreach (WorkerActions worker in workers)
                {
                    if (worker.TryGetComponent(out WorkerAvatar avatar) && avatar.ModelIndex == index)
                    {
                        occupied = true;
                        break;
                    }
                }

                if (!occupied)
                    return index;
            }

            return 0;
        }

        private void TrackShiftItem(GameObject item) => shiftItems.Add(item);

        private void ClearShiftItems()
        {
            foreach (WorkerActions worker in workers)
                if (worker != null)
                    worker.ResetForShift();

            foreach (GameObject item in shiftItems)
                if (item != null)
                    item.GetComponent<WarehouseItem>().RemoveFromWarehouse();

            shiftItems.Clear();
            cargoPool.ClearAuthority();
        }

        internal bool TryRestartCampaign()
        {
            if (Shift == null || !Shift.TryRestartCampaign())
                return false;

            foreach (WorkerActions worker in workers)
                if (worker != null)
                    worker.ResetBagForCampaign();
            return true;
        }

        public void ResetRoom()
        {
            Shift = null;
            shiftItems.Clear();
            workers.Clear();
        }

        public void ClearLocal()
        {
            ClearShiftItems();
            foreach (GameObject item in localObjects)
            {
                if (item == null)
                    continue;

                item.SetActive(false);
                Object.Destroy(item);
            }
            localObjects.Clear();
            ResetRoom();
        }

        private static Vector3 FindFloor(Vector3 approximate)
        {
            return Physics.Raycast(approximate + Vector3.up * 0.8f, Vector3.down, out var hit, 1.6f, ~0,
                QueryTriggerInteraction.Ignore) ? hit.point + Vector3.up * 0.04f : approximate;
        }
    }
}
