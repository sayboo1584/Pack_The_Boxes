using Unity.Netcode;
using UnityEngine;

namespace PackTheBoxes
{
    public sealed partial class WorkerActions
    {
        private double localPunchAt = double.NegativeInfinity;
        private float localPunchPitch;
        private double nextLocalPunch;
        private double nextAuthorityPunch;
        private double punchImpactAt = double.PositiveInfinity;
        private Vector3 punchDirection;

        private float PunchDuration => settings.throwMotion != null ? settings.throwMotion.PunchDuration : .30f;
        private float PunchInterval => Mathf.Max(PunchDuration, settings.punchCooldown);

        internal void RequestPunch()
        {
            double now = Time.timeAsDouble;
            if (!HasLocalControl || Charging || ReadSlot(Selected).Count > 0 || now < nextLocalPunch)
                return;

            Vector3 origin = view.AimOrigin;
            Vector3 direction = view.AimDirection;
            pendingReleaseUntil = 0d;
            localPunchAt = now;
            localPunchPitch = AimPitch(direction);
            nextLocalPunch = now + PunchInterval;
            if (standalone)
                StartPunch(origin, direction);
            else
                PunchRpc(origin, direction);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PunchRpc(Vector3 origin, Vector3 direction) => StartPunch(origin, direction);

        private void StartPunch(Vector3 origin, Vector3 direction)
        {
            double now = Time.timeAsDouble;
            if (!HasSimulation || now < nextAuthorityPunch || authorityChargeAt >= 0 ||
                inventory.Peek(inventory.Selected) != null || !ValidAim(origin, direction))
                return;

            nextAuthorityPunch = now + PunchInterval;
            punchImpactAt = now + PunchDuration * WorkerThrowMotion.PunchContact;
            punchDirection = direction.normalized;
            Shift?.PlayWorldSound(WarehouseSound.Punch, origin, .7f);

            WorkerThrowState state = ThrowState;
            state.Phase = (byte)ThrowPhase.Punching;
            state.PhaseAt = VisualTime;
            state.ItemId = 0;
            state.Power = (byte)Mathf.RoundToInt((AimPitch(punchDirection) + 90f) * (255f / 180f));
            WriteThrowState(state);
        }

        private void FixedUpdate()
        {
            if (!HasSimulation || Time.timeAsDouble < punchImpactAt)
                return;

            punchImpactAt = double.PositiveInfinity;
            if (inventory.Peek(inventory.Selected) != null)
                return;

            Vector3 origin = transform.position + Vector3.up * settings.eyeHeight;
            int count = Physics.SphereCastNonAlloc(origin, settings.punchRadius, punchDirection, aimHits,
                settings.punchReach, ~0, QueryTriggerInteraction.Ignore);
            if (count == aimHits.Length || !FindNearestHit(count, out RaycastHit hit))
                return;

            var item = hit.collider.GetComponentInParent<WarehouseItem>();
            if (item == null || !item.IsAvailable)
                return;

            Vector3 planar = Vector3.ProjectOnPlane(punchDirection, Vector3.up).normalized;
            Vector3 push = (planar + Vector3.up * Mathf.Max(.18f, punchDirection.y)).normalized;
            float impulse = Mathf.Min(settings.punchImpulse, item.Body.mass * settings.punchSpeedGain);
            if (impulse > 0f)
            {
                item.ApplyContactImpulse(push * impulse, hit.point);
                Shift?.PlayWorldSound(WarehouseSound.PunchHit, hit.point);
            }
        }

        private static float AimPitch(Vector3 direction) =>
            -Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
    }
}

