#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine;

namespace PackTheBoxes
{
    internal static class DeveloperCarton
    {
        internal static void Create(WarehouseSettings settings, WarehouseCargoPool pool, CartonShelf shelf,
            WorkerActions worker, DeliveryRecipe recipe, bool networked)
        {
            if (recipe == null || recipe.items.Length == 0)
                return;

            var prefabs = new WarehouseItem[recipe.items.Length];
            for (int i = 0; i < prefabs.Length; i++)
            {
                ItemDefinition definition = recipe.items[i];
                if (definition == null)
                    return;

                foreach (GameObject prefab in settings.itemPrefabs)
                    if (prefab != null && prefab.TryGetComponent(out WarehouseItem item) && item.Definition.id == definition.id)
                    {
                        prefabs[i] = item;
                        break;
                    }

                if (prefabs[i] == null)
                    return;
            }

            System.Array.Sort(prefabs, (a, b) => Volume(b.Definition.CollisionSize).CompareTo(Volume(a.Definition.CollisionSize)));
            var positions = new Vector3[prefabs.Length];
            bool fits = false;
            for (int index = 0; index < settings.cartonPrefabs.Length; index++)
            {
                ItemDefinition box = settings.cartonPrefabs[index].GetComponent<WarehouseItem>().Definition;
                if (!Pack(prefabs, box.carton, positions))
                    continue;

                fits = true;
                if (!worker.CanReceiveDeveloperCarton(box.id))
                    continue;

                Spawn(pool, shelf, worker, index, prefabs, positions, networked);
                return;
            }

            worker.ReportFeedback(fits ? WorkshopFeedback.NoSpace : WorkshopFeedback.Protrudes);
        }

        private static void Spawn(WarehouseCargoPool pool, CartonShelf shelf, WorkerActions worker, int index,
            WarehouseItem[] prefabs, Vector3[] positions, bool networked)
        {
            // Stage below the floor so the temporary rigidbodies do not disturb the warehouse.
            Vector3 origin = worker.transform.position - Vector3.up * 8f;
            WarehouseItem carton = shelf.CreateCarton(index, origin, Quaternion.identity);
            var contents = new List<WarehouseItem>(prefabs.Length);
            bool received = false;
            try
            {
                for (int i = 0; i < prefabs.Length; i++)
                    contents.Add(pool.Drop(prefabs[i], origin + positions[i], Quaternion.identity, networked, 0f));

                received = carton.Carton.SealDeveloperContents(contents) && worker.ReceiveDeveloperCarton(carton);
                if (received)
                {
                    shelf.TrackDeveloperCarton(carton);
                    worker.ReportFeedback(WorkshopFeedback.Sealed);
                }
            }
            finally
            {
                if (!received)
                {
                    foreach (WarehouseItem item in contents)
                        item.RemoveFromWarehouse();
                    carton.RemoveFromWarehouse();
                }
            }
        }

        private static bool Pack(WarehouseItem[] items, CartonDefinition carton, Vector3[] positions)
        {
            var free = new List<Bounds> { new Bounds(carton.Center, carton.innerSize) };
            for (int i = 0; i < items.Length; i++)
            {
                Vector3 size = items[i].Definition.CollisionSize + Vector3.one * .006f;
                int space = free.FindIndex(bounds => Fits(size, bounds.size));
                if (space < 0)
                    return false;

                Bounds cell = free[space];
                free.RemoveAt(space);
                Vector3 min = cell.min;
                Vector3 max = cell.max;
                Vector3 end = min + size;
                positions[i] = min + size * .5f;
                AddSpace(free, new Vector3(end.x, min.y, min.z), max);
                AddSpace(free, new Vector3(min.x, min.y, end.z), new Vector3(end.x, max.y, max.z));
                AddSpace(free, new Vector3(min.x, end.y, min.z), new Vector3(end.x, max.y, end.z));
            }
            return true;
        }

        private static void AddSpace(List<Bounds> free, Vector3 min, Vector3 max)
        {
            Vector3 size = max - min;
            if (size.x > .01f && size.y > .01f && size.z > .01f)
                free.Add(new Bounds((min + max) * .5f, size));
        }

        private static bool Fits(Vector3 item, Vector3 space) =>
            item.x <= space.x && item.y <= space.y && item.z <= space.z;

        private static float Volume(Vector3 size) => size.x * size.y * size.z;
    }
}
#endif
