using UnityEngine;

namespace PackTheBoxes
{
    internal sealed class WorkerThrowArm
    {
        private readonly Transform shoulder;
        private readonly Transform elbow;
        private readonly Transform wrist;

        internal WorkerThrowArm(Transform grip)
        {
            wrist = grip != null ? grip.parent : null;
            elbow = wrist != null ? wrist.parent : null;
            shoulder = elbow != null ? elbow.parent : null;
        }

        internal void Pose(Transform facing, Vector3 target, float weight)
        {
            if (shoulder == null || elbow == null || wrist == null || weight < .001f)
                return;

            Vector3 origin = shoulder.position;
            float upper = Vector3.Distance(origin, elbow.position);
            float lower = Vector3.Distance(elbow.position, wrist.position);
            float length = upper + lower;
            if (upper < .01f || lower < .01f)
                return;

            Vector3 desired = facing.TransformDirection(target) * length;
            if (desired.sqrMagnitude < .0001f)
                return;

            Vector3 axis = desired.normalized;
            float distance = Mathf.Clamp(desired.magnitude, Mathf.Abs(upper - lower) + .002f, length - .002f);
            Vector3 pole = Vector3.ProjectOnPlane(facing.right * .72f - facing.up, axis);
            if (pole.sqrMagnitude < .001f)
                pole = Vector3.ProjectOnPlane(facing.forward, axis);

            float along = (upper * upper + distance * distance - lower * lower) / (2f * distance);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Vector3 elbowTarget = origin + axis * along + pole.normalized * bend;
            Vector3 wristTarget = origin + axis * distance;

            Turn(shoulder, elbow.position - origin, elbowTarget - origin, weight);
            Turn(elbow, wrist.position - elbow.position, wristTarget - elbow.position, weight);
        }

        private static void Turn(Transform bone, Vector3 before, Vector3 after, float weight)
        {
            if (before.sqrMagnitude < .0001f || after.sqrMagnitude < .0001f)
                return;
            Quaternion target = Quaternion.FromToRotation(before, after) * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, target, weight);
        }
    }
}
