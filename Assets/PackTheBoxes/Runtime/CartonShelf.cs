using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class CartonShelf : NetworkBehaviour
    {
        [SerializeField] private WarehouseSettings settings;
        private NetworkList<int> stock;
        private System.Action<GameObject> trackObject;
        private int[] localStock;
        private ShelfBin[] bins = System.Array.Empty<ShelfBin>();
        private int[] prepWithdrawals;
        internal int BinCount => localStock.Length;

        private void Awake()
        {
            stock = new NetworkList<int>();
            localStock = new int[settings.cartonPrefabs.Length];
            prepWithdrawals = new int[localStock.Length];
        }

        internal void BeginStandalone(System.Action<GameObject> track)
        {
            trackObject = track;
            for (int index = 0; index < BinCount; index++)
                localStock[index] = DefinitionAt(index).carton.startingStock;
            BindView();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                for (int i = 0; i < BinCount; i++)
                    stock.Add(DefinitionAt(i).carton.startingStock);
            }

            stock.OnListChanged += OnStockChanged;
            BindView();
        }

        internal void TrackStock(System.Action<GameObject> track) => trackObject = track;

        public override void OnNetworkDespawn()
        {
            stock.OnListChanged -= OnStockChanged;
            UnbindView();
        }

        private void OnDisable() => UnbindView();

        private ItemDefinition DefinitionAt(int index) =>
            settings.cartonPrefabs[index].GetComponent<WarehouseItem>().Definition;

        private void BindView()
        {
            var fixtures = FindFirstObjectByType<ShiftFixtures>();
            if (fixtures == null)
                return;

            bins = fixtures.ShelfBins;
            foreach (ShelfBin bin in bins)
                bin.Bind(this, DefinitionAt(bin.Index));
            Refresh();
        }

        private void UnbindView()
        {
            foreach (ShelfBin bin in bins)
                if (bin != null) bin.Unbind(this);

            bins = System.Array.Empty<ShelfBin>();
        }

        internal int StockAt(int index)
        {
            return IsSpawned && index < stock.Count ? stock[index] : localStock[index];
        }

        internal bool Take(ShelfBin bin, WorkerInventory bag, bool preparing)
        {
            if ((IsSpawned && !IsServer) || bin == null || bin.Shelf != this ||
                StockAt(bin.Index) <= 0 || !bag.CanAdd(bin.Definition.id))
                return false;

            WarehouseItem item = CreateCarton(bin.Index, bin.transform.position, bin.transform.rotation);

            if (!bag.TryAdd(item))
            {
                if (IsSpawned)
                    item.NetworkObject.Despawn();
                else
                    Destroy(item.gameObject);
                return false;
            }

            trackObject(item.gameObject);
            SetStock(bin.Index, StockAt(bin.Index) - 1);
            if (preparing)
                prepWithdrawals[bin.Index]++;
            return true;
        }

        internal WarehouseItem CreateCarton(int index, Vector3 position, Quaternion rotation)
        {
            var item = Instantiate(settings.cartonPrefabs[index].GetComponent<WarehouseItem>(), position, rotation);
            if (IsSpawned)
                item.NetworkObject.Spawn(true);
            else
                item.BeginStandalone();
            return item;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void TrackDeveloperCarton(WarehouseItem item) => trackObject(item.gameObject);
#endif

        internal int[] StartingStock()
        {
            var result = new int[BinCount];
            for (int i = 0; i < result.Length; i++)
                result[i] = DefinitionAt(i).carton.startingStock;
            return result;
        }

        internal int[] CaptureStock(bool refundPrep)
        {
            var result = new int[BinCount];
            for (int i = 0; i < BinCount; i++)
                result[i] = StockAt(i) + (refundPrep ? prepWithdrawals[i] : 0);
            return result;
        }

        internal void RestoreStock(int[] counts)
        {
            ClearPrepWithdrawals();
            for (int i = 0; i < counts.Length; i++)
                SetStock(i, counts[i]);
        }

        internal void ClearPrepWithdrawals() => System.Array.Clear(prepWithdrawals, 0, prepWithdrawals.Length);
        internal void Refill(int index, int count) => SetStock(index, count);

        private void SetStock(int index, int count)
        {
            if (IsSpawned)
                stock[index] = count;
            else
            {
                localStock[index] = count;
                Refresh();
            }
        }

        private void OnStockChanged(NetworkListEvent<int> change) => Refresh();

        private void Refresh()
        {
            foreach (ShelfBin bin in bins)
            {
                int count = StockAt(bin.Index);
                bin.UpdateStock(count, settings.stockSuffix);
            }
        }

    }
}
