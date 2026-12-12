using UnityEngine;

namespace PackTheBoxes
{
    [CreateAssetMenu(menuName = "Pack the Boxes/Carton Definition")]
    public sealed class CartonDefinition : ScriptableObject
    {
        public Vector3 innerSize = new(0.54f, 0.54f, 0.54f);
        [Min(0.008f)] public float wall = 0.024f;
        [Min(0f)] public float sideTolerance = 0.02f;
        [Min(0f)] public float topTolerance = 0.024f;
        [Min(0f)] public float overlapTolerance = 0.012f;
        [Min(0f)] public float impactMultiplier = .55f;
        [Min(0)] public int startingStock = 20;
        [Header("Rigged box visuals")]
        public GameObject openedModel;
        public GameObject closedModel;
        [Tooltip("Closed model dimensions before scaling, measured in model root space.")]
        public Vector3 closedModelSize = new(0.457201f, 0.309800f, 0.355600f);
        public Material cardboard;
        public Material tape;
        public Material label;

        internal Vector3 OuterSize => innerSize + new Vector3(2f * wall, wall, 2f * wall);
        internal Vector3 Center => Vector3.up * (wall * 0.5f);

        internal void AddPanels(System.Action<Vector3, Vector3> add)
        {
            Vector3 size = OuterSize;
            add(new Vector3(0f, (wall - size.y) * 0.5f, 0f), new Vector3(size.x, wall, size.z));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                add(new Vector3(sign * (size.x - wall) * 0.5f, 0f, 0f),
                    new Vector3(wall, size.y, size.z));
                add(new Vector3(0f, 0f, sign * (size.z - wall) * 0.5f),
                    new Vector3(innerSize.x, size.y, wall));
            }
        }

        internal GameObject CreateVisual(Transform parent, bool sealedBox)
        {
            var model = new GameObject(sealedBox ? "Packed carton" : "Open carton");
            model.transform.SetParent(parent, false);
            if (openedModel != null && closedModel != null)
            {
                GameObject rig = Instantiate(openedModel, model.transform, false);
                rig.transform.localScale = RigScale;
                model.AddComponent<CartonFlapVisual>().Initialize(rig.transform, closedModel.transform,
                    AddSeal(model.transform, includeLid: false), sealedBox);
                return model;
            }

            AddPanels((position, size) => WarehouseGeometry.Block(model.transform, "Cardboard", position, size, cardboard));
            if (sealedBox)
                AddSeal(model.transform);
            return model;
        }

        internal Vector3 RigScale => new(OuterSize.x / closedModelSize.x, OuterSize.y / closedModelSize.y,
            OuterSize.z / closedModelSize.z);

        internal GameObject AddSeal(Transform parent, bool includeLid = true)
        {
            Vector3 size = OuterSize;
            var cover = new GameObject("Tape and shipping label");
            cover.transform.SetParent(parent, false);
            if (includeLid)
                WarehouseGeometry.Block(cover.transform, "Lid", Vector3.up * (size.y - wall) * 0.5f,
                    new Vector3(size.x, wall, size.z), cardboard);
            WarehouseGeometry.Block(cover.transform, "Packing tape", Vector3.up * (size.y * 0.5f + .002f),
                new Vector3(.067f, .004f, size.z + .002f), tape);
            var mark = new Vector3(size.x * .23f, size.y * .5f + .003f, size.z * .16f);
            WarehouseGeometry.Block(cover.transform, "Label", mark, new Vector3(.121f, .004f, .08f), label);
            for (int i = -2; i <= 2; i++)
                WarehouseGeometry.Block(cover.transform, "Label ink", mark + new Vector3(i * .012f, .003f, 0f),
                    new Vector3(i % 2 == 0 ? .006f : .003f, .002f, .044f), tape);
            return cover;
        }
    }

    internal static class WarehouseGeometry
    {
        internal static GameObject Block(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            Collider shape = part.GetComponent<Collider>();
            shape.enabled = false;
            Object.Destroy(shape);
            if (material != null)
                part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }
    }
}
