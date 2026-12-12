using System.Collections.Generic;
using UnityEngine;

namespace PackTheBoxes
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FirstPersonWorkerArm : MonoBehaviour
    {
        private const int RingSides = 8;
        private const int RingCount = 18;
        private const float ReachMargin = .012f;

        [SerializeField] private Vector3 shoulder = new(.40f, -.54f, .36f);
        [SerializeField] private Vector3 elbowDirection = new(.65f, -1f, 0f);
        [SerializeField, Min(.1f)] private float upperArmLength = .36f;
        [SerializeField, Min(.1f)] private float forearmLength = .42f;
        [SerializeField, Min(.01f)] private float armWidth = .078f;

        private readonly Vector3[] vertices = new Vector3[RingCount * RingSides];
        private Mesh mesh;

        internal void Pose(Vector3 wristTarget, Quaternion handRotation, float handScale)
        {
            if (mesh == null)
                CreateMesh();

            Vector3 reach = wristTarget - shoulder;
            Vector3 axis = reach.sqrMagnitude > .0001f ? reach.normalized : Vector3.forward;
            float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(upperArmLength - forearmLength) + ReachMargin,
                upperArmLength + forearmLength - ReachMargin);
            float along = (upperArmLength * upperArmLength - forearmLength * forearmLength + distance * distance) /
                (2f * distance);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upperArmLength * upperArmLength - along * along));
            Vector3 pole = Vector3.ProjectOnPlane(elbowDirection, axis);
            if (pole.sqrMagnitude < .001f)
                pole = Vector3.ProjectOnPlane(Vector3.forward, axis);
            if (pole.sqrMagnitude < .001f)
                pole = Vector3.ProjectOnPlane(Vector3.down, axis);

            Vector3 elbow = shoulder + axis * along + pole.normalized * bend;
            Vector3 wrist = shoulder + axis * distance;
            Vector3 upper = (elbow - shoulder).normalized;
            Vector3 lower = (wrist - elbow).normalized;
            Vector3 handForward = (lower + handRotation * Vector3.forward).normalized;
            if (handForward.sqrMagnitude < .001f)
                handForward = lower;
            Vector3 handUp = handRotation * Vector3.up;

            // The uniform ends above the elbow. The same surface continues into the bare arm.
            WriteRing(0, shoulder, upper, Vector3.up, 1.25f, 1.16f);
            WriteRing(1, Vector3.Lerp(shoulder, elbow, .39f), upper, Vector3.up, 1.14f, 1.08f);
            WriteRing(2, Vector3.Lerp(shoulder, elbow, .60f), upper, Vector3.up, 1.03f, .96f);
            WriteRing(3, Vector3.Lerp(shoulder, elbow, .67f), upper, Vector3.up, .84f, .81f);
            WriteRing(4, elbow - upper * .058f, upper, Vector3.up, .83f, .80f);
            WriteRing(5, elbow, (upper + lower).normalized, Vector3.up, .83f, .79f);
            WriteRing(6, elbow + lower * .094f, lower, Vector3.up, .86f, .80f);
            WriteRing(7, wrist - lower * .135f, lower, handUp, .74f, .69f);
            WriteRing(8, wrist - lower * .042f, lower, handUp, .64f, .60f);
            WriteRing(9, wrist, handForward, handUp, .60f, .56f);

            float size = handScale / .70f;
            WriteRing(10, wrist + handForward * (.034f * size), handForward, handUp, .71f * size, .58f * size);
            WriteRing(11, wrist + handForward * (.092f * size), handForward, handUp, .77f * size, .64f * size);
            WriteRing(12, wrist + handForward * (.135f * size), handForward, handUp, .68f * size, .56f * size);
            WriteRing(13, wrist + handForward * (.151f * size), handForward, handUp, .49f * size, .39f * size);

            Vector3 thumbSide = -Vector3.Cross(handUp, handForward).normalized;
            Vector3 thumbStart = wrist + (handForward * .047f + thumbSide * .037f) * size;
            Vector3 thumbAxis = (handForward + thumbSide * .43f + handUp * .24f).normalized;
            WriteRing(14, thumbStart, thumbAxis, handUp, .31f * size, .31f * size);
            WriteRing(15, thumbStart + thumbAxis * (.032f * size), thumbAxis, handUp, .37f * size, .36f * size);
            WriteRing(16, thumbStart + thumbAxis * (.062f * size), thumbAxis, handUp, .33f * size, .32f * size);
            WriteRing(17, thumbStart + thumbAxis * (.080f * size), thumbAxis, handUp, .18f * size, .18f * size);

            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private void WriteRing(int ring, Vector3 center, Vector3 forward, Vector3 upHint, float width, float height)
        {
            Vector3 right = Vector3.Cross(upHint, forward);
            if (right.sqrMagnitude < .001f)
                right = Vector3.Cross(Vector3.right, forward);
            right.Normalize();
            Vector3 up = Vector3.Cross(forward, right);
            for (int side = 0; side < RingSides; side++)
            {
                float angle = Mathf.PI * (2f * side / RingSides);
                vertices[ring * RingSides + side] = center +
                    (right * (Mathf.Cos(angle) * width) + up * (Mathf.Sin(angle) * height)) * armWidth;
            }
        }

        private void CreateMesh()
        {
            mesh = new Mesh { name = "First Person Worker Arm" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = new Vector2[vertices.Length];
            mesh.subMeshCount = 3;
            var sleeve = new List<int>();
            var stripe = new List<int>();
            var skin = new List<int>();
            AddTube(sleeve, 0, 2);
            AddTube(stripe, 2, 3);
            AddTube(skin, 3, 13);
            AddTube(skin, 14, 17);
            AddCap(sleeve, 0, false);
            AddCap(skin, 13, true);
            AddCap(skin, 14, false);
            AddCap(skin, 17, true);
            mesh.SetTriangles(sleeve, 0, false);
            mesh.SetTriangles(stripe, 1, false);
            mesh.SetTriangles(skin, 2, false);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private static void AddTube(List<int> indices, int start, int end)
        {
            for (int ring = start; ring < end; ring++)
            {
                for (int side = 0; side < RingSides; side++)
                {
                    int a = ring * RingSides + side;
                    int b = ring * RingSides + (side + 1) % RingSides;
                    indices.Add(a);
                    indices.Add(b);
                    indices.Add(b + RingSides);
                    indices.Add(a);
                    indices.Add(b + RingSides);
                    indices.Add(a + RingSides);
                }
            }
        }

        private static void AddCap(List<int> indices, int ring, bool front)
        {
            int start = ring * RingSides;
            for (int side = 1; side < RingSides - 1; side++)
            {
                indices.Add(start);
                indices.Add(start + (front ? side : side + 1));
                indices.Add(start + (front ? side + 1 : side));
            }
        }

        private void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
        }
    }
}
