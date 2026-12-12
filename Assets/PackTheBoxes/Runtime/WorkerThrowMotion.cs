using System;
using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    internal enum ThrowPhase : byte { Idle, Preparing, Released, Punching }

    public struct WorkerThrowState : INetworkSerializable, IEquatable<WorkerThrowState>
    {
        public double PhaseAt;
        public uint Release;
        public int ItemId;
        public byte Phase;
        // Charge for a throw, or aim pitch for a punch.
        public byte Power;
        public bool Sealed;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref PhaseAt);
            serializer.SerializeValue(ref Release);
            serializer.SerializeValue(ref ItemId);
            serializer.SerializeValue(ref Phase);
            serializer.SerializeValue(ref Power);
            serializer.SerializeValue(ref Sealed);
        }

        public bool Equals(WorkerThrowState other) => PhaseAt == other.PhaseAt && Release == other.Release &&
            ItemId == other.ItemId && Phase == other.Phase && Power == other.Power && Sealed == other.Sealed;
    }

    internal readonly struct ThrowPose
    {
        internal readonly ThrowPhase Phase;
        internal readonly float Draw;
        internal readonly float Reach;
        internal readonly float Weight;
        internal readonly int ItemId;
        internal readonly bool Sealed;
        internal readonly float AimPitch;

        internal ThrowPose(ThrowPhase phase, float draw, float reach, float weight, int itemId = 0, bool sealedBox = false,
            float aimPitch = 0f)
        {
            Phase = phase;
            Draw = draw;
            Reach = reach;
            Weight = weight;
            ItemId = itemId;
            Sealed = sealedBox;
            AimPitch = aimPitch;
        }

        internal bool Preparing => Phase == ThrowPhase.Preparing;
        internal bool Releasing => Phase == ThrowPhase.Released;
        internal bool Punching => Phase == ThrowPhase.Punching;
    }

    [CreateAssetMenu(menuName = "Pack the Boxes/Worker Throw Motion")]
    public sealed class WorkerThrowMotion : ScriptableObject
    {
        [Header("Timing")]
        [Min(.08f)] public float releaseSeconds = .34f;
        public AnimationCurve draw = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        public AnimationCurve reach = new(
            new Keyframe(0f, .30f), new Keyframe(.25f, 1f), new Keyframe(.56f, .58f), new Keyframe(1f, 0f));
        public AnimationCurve recovery = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

        [Min(.1f)] public float maxHeldDiameter = .40f;

        [Header("First person")]
        public GameObject viewHand;
        [Min(.1f)] public float viewHandScale = .70f;
        public Vector3 viewGrip = new(.26f, -.29f, .73f);
        public Vector3 viewDrawBack = new(.13f, .038f, -.13f);
        public Vector3 viewReach = new(-.09f, .07f, .23f);
        public Vector3 viewHandOffset = new(.076f, -.055f, -.048f);
        public Vector3 viewHandAngles = new(-24f, -24f, -12f);
        public Vector3 viewHandStowOffset = new(.15f, -.58f, 0f);
        public Vector3 viewHandStowAngles = new(-16f, -10f, 0f);
        [Min(.02f)] public float viewHandTransitionSeconds = .12f;
        public Vector3 viewTiltBack = new(-12f, 15f, -14f);
        public Vector3 viewTiltForward = new(20f, -11f, 8f);

        [Header("Third person (relative to arm reach)")]
        public Vector3 carryTarget = new(.01f, -.46f, .60f);
        public Vector3 windupTarget = new(.47f, -.05f, -.30f);
        public Vector3 releaseTarget = new(.10f, -.18f, .96f);

        [Header("Punch")]
        [Min(.12f)] public float punchSeconds = .30f;
        public AnimationCurve punchExtension = new(new Keyframe(0f, 0f), new Keyframe(.12f, -.32f),
            new Keyframe(PunchContact, 1f), new Keyframe(.60f, .63f), new Keyframe(1f, 0f));
        public Vector3 punchViewTravel = new(-.24f, .21f, .30f);
        public Vector3 punchGuardTarget = new(.18f, -.36f, .40f);
        public Vector3 punchStrikeTarget = new(.06f, -.12f, .98f);

        internal const float PunchContact = .38f;
        internal float PunchDuration => Mathf.Max(.12f, punchSeconds);

        internal ThrowPose Punch(float elapsed, float pitch)
        {
            float time = elapsed / PunchDuration;
            if (time >= 1f)
                return default;

            time = Mathf.Max(0f, time);
            float blend = Mathf.Clamp01(time * 16f) * Mathf.Clamp01((1f - time) * 5f);
            return new ThrowPose(ThrowPhase.Punching, 0f, Mathf.Clamp(punchExtension.Evaluate(time), -.5f, 1f),
                blend, aimPitch: pitch);
        }

        internal ThrowPose Prepare(float power, int itemId, bool sealedBox) =>
            new(ThrowPhase.Preparing, Mathf.Clamp01(draw.Evaluate(power)), 0f, 1f, itemId, sealedBox);

        internal ThrowPose FollowThrough(float elapsed, float power)
        {
            float time = elapsed / Mathf.Max(.08f, releaseSeconds);
            if (time >= 1f)
                return default;

            time = Mathf.Max(0f, time);
            return new ThrowPose(ThrowPhase.Released,
                Mathf.Clamp01(draw.Evaluate(power)) * Mathf.Clamp01(1f - time * 4.5f),
                Mathf.Clamp01(reach.Evaluate(time)) * Mathf.Lerp(.65f, 1f, power),
                Mathf.Clamp01(recovery.Evaluate(time)));
        }
    }
}
