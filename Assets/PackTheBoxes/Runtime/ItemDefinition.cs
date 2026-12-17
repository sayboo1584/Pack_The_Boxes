using UnityEngine;

namespace PackTheBoxes
{
    [CreateAssetMenu(menuName = "Pack the Boxes/Item Definition")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Min(1)] public int id = 1;
        public string displayName = "책 묶음";
        public GameObject model;
        [Tooltip("Artwork displayed alongside this item on the warehouse order screen.")]
        public Sprite orderIcon;
        public CartonDefinition carton;
        [Min(0f)] public float colliderInset = 0.006f;
        public Vector3 modelOffset;
        public Vector3 modelRotation;
        public Vector3 modelScale = Vector3.one;
        public Vector3 dimensions = new(0.54f, 0.18f, 0.36f);
        [Min(0f), Tooltip("Optional maximum displayed diameter while held. Zero uses the shared limit.")]
        public float heldMaxDiameter;
        [Min(0.05f)] public float weight = 1.8f;
        [Min(0f)] public float impactSensitivity = 0.28f;
        [Min(0)] public int baseValue = 24;

        internal Vector3 CollisionSize => carton != null ? carton.OuterSize : Vector3.Max(dimensions - Vector3.one * (2f * colliderInset), Vector3.one * .03f);

        internal GameObject CreateHeldModel(Transform grip, bool sealedBox, float maxWorldDiameter)
        {
            GameObject instance = CreateModel(grip, sealedBox);
            if (maxWorldDiameter > 0f && heldMaxDiameter > 0f)
                maxWorldDiameter = heldMaxDiameter;
            if (instance == null || maxWorldDiameter <= 0f)
                return instance;

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return instance;

            Matrix4x4 toGrip = grip.worldToLocalMatrix;
            Vector3 min = Vector3.one * float.PositiveInfinity;
            Vector3 max = Vector3.one * float.NegativeInfinity;
            foreach (Renderer renderer in renderers)
            {
                Matrix4x4 toLocal = toGrip * renderer.localToWorldMatrix;
                Bounds mesh = renderer.localBounds;
                Vector3 center = toLocal.MultiplyPoint3x4(mesh.center);
                Vector3 x = toLocal.MultiplyVector(new Vector3(mesh.extents.x, 0f, 0f));
                Vector3 y = toLocal.MultiplyVector(new Vector3(0f, mesh.extents.y, 0f));
                Vector3 z = toLocal.MultiplyVector(new Vector3(0f, 0f, mesh.extents.z));
                Vector3 extents = Abs(x) + Abs(y) + Abs(z);
                min = Vector3.Min(min, center - extents);
                max = Vector3.Max(max, center + extents);
            }

            float diameter = (max - min).magnitude * Mathf.Abs(grip.lossyScale.x);
            if (diameter > maxWorldDiameter)
            {
                float factor = maxWorldDiameter / diameter;
                instance.transform.localPosition = (instance.transform.localPosition - (min + max) * .5f) * factor;
                instance.transform.localScale *= factor;
            }
            return instance;
        }

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        internal GameObject CreateModel(Transform parent, bool sealedBox = false)
        {
            if (model == null)
                return carton != null ? carton.CreateVisual(parent, sealedBox) : null;

            GameObject instance = Instantiate(model, parent, false);
            instance.transform.SetLocalPositionAndRotation(modelOffset, Quaternion.Euler(modelRotation));
            instance.transform.localScale = modelScale;
            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (Rigidbody body in instance.GetComponentsInChildren<Rigidbody>(true))
            {
                body.detectCollisions = false;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            if (sealedBox && carton != null)
                carton.AddSeal(parent).transform.SetParent(instance.transform, true);
            return instance;
        }
    }
}
