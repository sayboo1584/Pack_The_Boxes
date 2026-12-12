using System.Collections.Generic;
using UnityEngine;

namespace PackTheBoxes
{
    public sealed class AimOutlineFocus : MonoBehaviour
    {
        internal struct Draw
        {
            internal Renderer Renderer;
            internal int Submesh;
        }

        private WarehouseItem target;
        private WarehouseItem secondary;
        internal readonly List<Draw> Draws = new();

        internal void Show(WarehouseItem item, WarehouseItem other = null)
        {
            if (item == target && other == secondary && (item != null || other != null || Draws.Count == 0))
                return;

            target = item;
            secondary = other;
            Draws.Clear();
            Append(item);
            if (other != item)
                Append(other);
        }

        private void Append(WarehouseItem item)
        {
            if (item == null || item.VisualRoot == null)
                return;

            foreach (Renderer renderer in item.VisualRoot.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh :
                    renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null)
                    continue;

                for (int index = 0; index < mesh.subMeshCount; index++)
                    Draws.Add(new Draw { Renderer = renderer, Submesh = index });
            }
        }
    }
}
