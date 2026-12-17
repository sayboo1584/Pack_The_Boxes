using System;
using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    public struct WorkerMotion : INetworkSerializable, IEquatable<WorkerMotion>
    {
        public byte Gait;
        public byte Facing;
        public byte Air;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Gait);
            serializer.SerializeValue(ref Facing);
            serializer.SerializeValue(ref Air);
        }

        public bool Equals(WorkerMotion other) => Gait == other.Gait && Facing == other.Facing && Air == other.Air;
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class WorkerAvatar : NetworkBehaviour
    {
        private const byte Grounded = 0;
        private const byte Rising = 1;
        private const byte Falling = 2;
        private static readonly int GaitParameter = Animator.StringToHash("Gait");
        private static readonly int GroundedParameter = Animator.StringToHash("Grounded");
        private static readonly int RisingParameter = Animator.StringToHash("Rising");

        [SerializeField] private Transform facingRoot;
        [SerializeField] private Animator[] models;
        [SerializeField] private Transform[] itemAnchors;
        private readonly NetworkVariable<int> variant = new();
        private readonly NetworkVariable<WorkerMotion> networkMotion = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private Animator activeModel;
        private Renderer[] activeRenderers;
        private WorkerMotion localMotion;
        private double nextMotionUpdate;
        private float visualYaw;
        private float knockdownBlend;
        private bool visible = true;
        private WorkerActions actions;
        private WorkerThrowArm throwArm;
        private float throwWeight;
        private Vector3 throwTarget;
        private Transform remoteGrip;
        private GameObject remoteHeldModel;
        private int remoteItemId;
        private bool remoteSealed;
        private const float MinimumLandingAirTime = .16f;
        private const float MinimumLandingDrop = .45f;
        private const float MinimumStepInterval = .18f;
        private bool trackingAir;
        private float airTime;
        private float airPeakY;
        private float nextStepAudioTime;
        private Vector3 lastFootPosition;
        private bool sampledFootPosition;
        private float strideProgress;
        private AudioClip lastFootstep;

        internal int ModelIndex { get; private set; }
        internal int ModelCount => models?.Length ?? 0;
        internal Transform ItemAnchor => itemAnchors != null && ModelIndex < itemAnchors.Length
            ? itemAnchors[ModelIndex] : null;

        private void Awake()
        {
            actions = GetComponent<WorkerActions>();
            ShowModel(0);
        }

        internal void ConfigureModel(int index) => ShowModel(index);

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                variant.Value = ModelIndex;
            variant.OnValueChanged += OnVariantChanged;
            ShowModel(variant.Value);
        }

        public override void OnNetworkDespawn() => variant.OnValueChanged -= OnVariantChanged;

        private void OnVariantChanged(int previous, int current) => ShowModel(current);

        private void ShowModel(int index)
        {
            if (ModelCount == 0)
                return;

            ModelIndex = Mathf.Clamp(index, 0, ModelCount - 1);
            activeModel = models[ModelIndex];
            for (int i = 0; i < models.Length; i++)
                if (models[i] != null)
                    models[i].gameObject.SetActive(i == ModelIndex);

            activeRenderers = activeModel != null ? activeModel.GetComponentsInChildren<Renderer>(true) : null;
            ApplyVisibility();
            throwArm = new WorkerThrowArm(ItemAnchor);
            if (remoteGrip != null)
                BindRemoteGrip();
        }

        internal void SetLocalVisibility(bool value)
        {
            if (visible == value)
                return;
            visible = value;
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            if (activeRenderers == null)
                return;
            foreach (Renderer renderer in activeRenderers)
                renderer.forceRenderingOff = !visible;
        }

        internal void PublishMotion(float gait, float facing, bool grounded, bool rising)
        {
            localMotion = new WorkerMotion
            {
                Gait = (byte)Mathf.RoundToInt(Mathf.Clamp(gait, 0f, 2f) * 100f),
                Facing = (byte)(Mathf.RoundToInt(Mathf.Repeat(facing, 360f) * (256f / 360f)) & 255),
                Air = grounded ? Grounded : rising ? Rising : Falling
            };

            if (!IsSpawned || !IsOwner || networkMotion.Value.Equals(localMotion))
                return;

            double now = Time.unscaledTimeAsDouble;
            if (now >= nextMotionUpdate || networkMotion.Value.Air != localMotion.Air || localMotion.Gait == 0)
            {
                networkMotion.Value = localMotion;
                nextMotionUpdate = now + 1d / 15d;
            }
        }

        private void Update()
        {
            if (activeModel == null || !activeModel.isActiveAndEnabled)
                return;

            WorkerMotion motion = IsSpawned && !IsOwner ? networkMotion.Value : localMotion;
            UpdateStepAudio(motion);
            activeModel.SetFloat(GaitParameter, motion.Gait * .01f, .10f, Time.deltaTime);
            activeModel.SetBool(GroundedParameter, motion.Air == Grounded);
            activeModel.SetBool(RisingParameter, motion.Air == Rising);
            if (facingRoot != null)
            {
                float locomotionYaw = motion.Facing * (360f / 256f);
                float desiredYaw = Mathf.LerpAngle(locomotionYaw, 0f, throwWeight);
                visualYaw = Mathf.MoveTowardsAngle(visualYaw, desiredYaw, 720f * Time.deltaTime);
                knockdownBlend = Mathf.MoveTowards(knockdownBlend, actions.IsKnockedDown ? 1f : 0f,
                    Time.deltaTime * 7f);
                facingRoot.localRotation = Quaternion.Euler(85f * knockdownBlend, visualYaw, 0f);
            }
        }

        private void UpdateStepAudio(WorkerMotion motion)
        {
            Vector3 position = transform.position;
            Vector3 displacement = sampledFootPosition ? position - lastFootPosition : Vector3.zero;
            sampledFootPosition = true;
            lastFootPosition = position;
            displacement.y = 0f;

            if (motion.Air != Grounded)
            {
                if (!trackingAir)
                {
                    trackingAir = true;
                    airTime = 0f;
                    airPeakY = position.y;
                }

                airTime += Time.deltaTime;
                airPeakY = Mathf.Max(airPeakY, position.y);
                return;
            }

            if (trackingAir)
            {
                bool hardLanding = airTime >= MinimumLandingAirTime && airPeakY - position.y >= MinimumLandingDrop;
                trackingAir = false;
                airTime = 0f;

                // Small drops between stair treads retain the walking cadence.
                if (hardLanding)
                {
                    strideProgress = 0f;
                    if (Time.time >= nextStepAudioTime)
                    {
                        WarehouseAudio.Active?.Spatial(WarehouseSound.Land, position, .8f, ref lastFootstep);
                        nextStepAudioTime = Time.time + MinimumStepInterval;
                    }
                    return;
                }
            }

            float distance = displacement.magnitude;
            if (motion.Gait < 12 || distance < .0001f || Time.deltaTime <= 0f)
                return;

            WarehouseSettings settings = actions.Settings;
            float maximumStrideTravel = Mathf.Max(.55f, settings.walkSpeed * settings.sprintMultiplier * Time.deltaTime * 2.5f);
            if (distance > maximumStrideTravel)
            {
                strideProgress = 0f;
                return;
            }

            float sprintBlend = Mathf.InverseLerp(100f, 200f, motion.Gait);
            float strideLength = settings.metersPerStep * Mathf.Lerp(1f, 1.18f, sprintBlend);
            strideProgress += distance / Mathf.Max(.1f, strideLength);
            if (strideProgress < 1f)
                return;

            strideProgress -= Mathf.Floor(strideProgress);
            if (Time.time < nextStepAudioTime)
                return;

            WarehouseSound sound = sprintBlend >= .5f ? WarehouseSound.Run : WarehouseSound.Step;
            WarehouseAudio.Active?.Spatial(sound, position, Mathf.Lerp(.64f, .76f, sprintBlend), ref lastFootstep);
            nextStepAudioTime = Time.time + MinimumStepInterval;
        }

        private void LateUpdate()
        {
            WorkerThrowMotion motion = actions != null ? actions.Settings.throwMotion : null;
            if (motion == null || activeModel == null || facingRoot == null)
                return;

            ThrowPose pose = actions.ReadThrowPose();
            float response = 1f - Mathf.Exp(-30f * Time.deltaTime);
            Vector3 drawn = Vector3.Lerp(motion.carryTarget, motion.windupTarget, pose.Draw);
            Vector3 target = Vector3.Lerp(drawn, motion.releaseTarget, pose.Reach);
            if (pose.Punching)
            {
                Vector3 reach = Vector3.LerpUnclamped(motion.punchGuardTarget, motion.punchStrikeTarget, pose.Reach);
                target = Quaternion.Euler(pose.AimPitch, 0f, 0f) * reach;
            }
            if (throwWeight < .001f)
                throwTarget = motion.carryTarget;
            throwTarget = Vector3.Lerp(throwTarget, target, response);
            throwWeight = Mathf.Lerp(throwWeight, pose.Weight, response);

            throwArm?.Pose(facingRoot, throwTarget, throwWeight);
            if (IsSpawned && !IsOwner)
                RenderRemoteGrip(pose);
        }

        private void BindRemoteGrip()
        {
            if (ItemAnchor == null)
            {
                remoteGrip.gameObject.SetActive(false);
                return;
            }

            remoteGrip.SetParent(ItemAnchor, false);
            remoteGrip.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            remoteGrip.localScale = Vector3.one * (.56f / Mathf.Max(.1f, Mathf.Abs(ItemAnchor.lossyScale.x)));
        }

        private void RenderRemoteGrip(ThrowPose pose)
        {
            bool show = pose.Preparing && pose.ItemId > 0 && ItemAnchor != null;
            if (!show)
            {
                if (remoteGrip != null && remoteGrip.gameObject.activeSelf)
                    remoteGrip.gameObject.SetActive(false);
                return;
            }

            if (remoteGrip == null)
            {
                remoteGrip = new GameObject("Remote Throw Grip").transform;
                BindRemoteGrip();
            }

            if (remoteItemId != pose.ItemId || remoteSealed != pose.Sealed)
            {
                if (remoteHeldModel != null)
                {
                    remoteHeldModel.SetActive(false);
                    Destroy(remoteHeldModel);
                }

                remoteItemId = pose.ItemId;
                remoteSealed = pose.Sealed;
                remoteHeldModel = actions.Settings.FindItem(remoteItemId)?.CreateHeldModel(remoteGrip, remoteSealed,
                    actions.Settings.throwMotion.maxHeldDiameter);
            }

            if (!remoteGrip.gameObject.activeSelf)
                remoteGrip.gameObject.SetActive(true);
            remoteGrip.rotation = transform.rotation;
        }
    }
}
