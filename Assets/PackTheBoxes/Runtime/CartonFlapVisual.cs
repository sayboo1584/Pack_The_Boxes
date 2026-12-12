using UnityEngine;

namespace PackTheBoxes
{
    internal sealed class CartonFlapVisual : MonoBehaviour
    {
        private static readonly string[] FlapNames = { "Left.Top", "Right.Top", "Front.Top", "Back.Top" };

        private Transform[] flaps;
        private Pose[] openPoses;
        private Pose[] closedPoses;
        private Vector3[] hingeAxes;
        private float[] foldAngles;
        private GameObject seal;
        private float amount;
        private float target;
        private bool sealedBox;

        internal void Initialize(Transform openRig, Transform closedPrefab, GameObject seal, bool startsClosed)
        {
            flaps = FindFlaps(openRig);
            Transform[] closed = FindFlaps(closedPrefab);
            openPoses = new Pose[flaps.Length];
            closedPoses = new Pose[flaps.Length];
            hingeAxes = new Vector3[flaps.Length];
            foldAngles = new float[flaps.Length];
            for (int i = 0; i < flaps.Length; i++)
            {
                openPoses[i] = new Pose(flaps[i].localPosition, flaps[i].localRotation);
                closedPoses[i] = new Pose(closed[i].localPosition, closed[i].localRotation);

                Quaternion delta = Quaternion.Inverse(openPoses[i].rotation) * closedPoses[i].rotation;
                delta.ToAngleAxis(out float angle, out hingeAxes[i]);
                float shortest = Mathf.DeltaAngle(0f, angle);
                // Close over the rim. The shortest rotation passes underneath it.
                foldAngles[i] = Mathf.Approximately(shortest, 0f) ? 0f : shortest - 360f * Mathf.Sign(shortest);
            }

            this.seal = seal;
            SetPhase(startsClosed ? CartonPhase.Sealed : CartonPhase.Open, true);
        }

        internal void SetPhase(CartonPhase phase, bool immediate)
        {
            sealedBox = phase == CartonPhase.Sealed;
            target = phase == CartonPhase.Open ? 0f : 1f;
            if (immediate)
            {
                amount = target;
                ApplyPose();
            }
            UpdateSeal();
            enabled = amount != target;
        }

        private void Update()
        {
            float duration = target > 0f ? Carton.SealingSeconds : .32f;
            amount = Mathf.MoveTowards(amount, target, Time.deltaTime / duration);
            ApplyPose();
            UpdateSeal();
            enabled = amount != target;
        }

        private void ApplyPose()
        {
            for (int i = 0; i < flaps.Length; i++)
            {
                float start = i < 2 ? 0f : .24f;
                float end = i < 2 ? .76f : 1f;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, amount));
                Quaternion rotation = t >= 1f ? closedPoses[i].rotation :
                    openPoses[i].rotation * Quaternion.AngleAxis(foldAngles[i] * t, hingeAxes[i]);
                flaps[i].SetLocalPositionAndRotation(Vector3.Lerp(openPoses[i].position, closedPoses[i].position, t),
                    rotation);
            }
        }

        private void UpdateSeal() => seal.SetActive(sealedBox && amount >= 1f);

        private static Transform[] FindFlaps(Transform rig)
        {
            var result = new Transform[FlapNames.Length];
            foreach (Transform bone in rig.GetComponentsInChildren<Transform>(true))
            {
                int index = System.Array.IndexOf(FlapNames, bone.name);
                if (index >= 0)
                    result[index] = bone;
            }
            return result;
        }
    }
}
