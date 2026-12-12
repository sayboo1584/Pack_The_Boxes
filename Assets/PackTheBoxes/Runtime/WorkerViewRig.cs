using UnityEngine;

namespace PackTheBoxes
{
    internal sealed class WorkerViewRig
    {
        private const float AimDistance = 100f;
        private readonly Transform camera;
        private readonly Transform player;
        private readonly WarehouseSettings settings;
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private float boomLength;

        internal Vector3 AimOrigin { get; private set; }
        internal Quaternion AimRotation { get; private set; }
        internal Vector3 AimDirection => AimRotation * Vector3.forward;
        internal bool ThirdPerson { get; private set; }
        internal bool CanShowBody => ThirdPerson && boomLength > .60f;

        internal WorkerViewRig(Transform camera, Transform player, WarehouseSettings settings)
        {
            this.camera = camera;
            this.player = player;
            this.settings = settings;
        }

        internal void Toggle()
        {
            ThirdPerson = !ThirdPerson;
            boomLength = float.PositiveInfinity;
        }

        internal void Position(float pitch, float bob, float sway, float dip, float deltaTime)
        {
            Quaternion look = player.rotation * Quaternion.Euler(pitch, 0f, 0f);
            Vector3 eyes = player.position + Vector3.up * settings.eyeHeight;
            if (!ThirdPerson)
            {
                AimOrigin = player.TransformPoint(new Vector3(sway, settings.eyeHeight + bob - dip, 0f));
                AimRotation = look * Quaternion.Euler(0f, 0f, sway * 38f);
                camera.SetPositionAndRotation(AimOrigin, AimRotation);
                return;
            }

            var offset = player.right * settings.thirdPersonShoulder + Vector3.up * settings.thirdPersonLift -
                look * Vector3.forward * settings.thirdPersonDistance;
            float length = offset.magnitude;
            Vector3 boom = offset / length;
            int hitCount = Physics.SphereCastNonAlloc(eyes, settings.thirdPersonCollisionRadius, boom, hits, length, ~0,
                QueryTriggerInteraction.Ignore);
            float clearance = length;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = hits[i];
                if (BelongsToPlayer(hit.collider))
                    continue;
                clearance = Mathf.Min(clearance, Mathf.Max(0f, hit.distance - .05f));
            }

            if (clearance < boomLength)
                boomLength = clearance;
            else
                boomLength = Mathf.MoveTowards(boomLength, clearance, settings.thirdPersonRecoverySpeed * deltaTime);
            camera.SetPositionAndRotation(eyes + boom * boomLength, look);

            Vector3 forward = look * Vector3.forward;
            Vector3 target = camera.position + forward * AimDistance;
            float closest = AimDistance;
            hitCount = Physics.RaycastNonAlloc(camera.position, forward, hits, AimDistance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= closest || BelongsToPlayer(hit.collider) || Vector3.Dot(hit.point - eyes, forward) <= .05f)
                    continue;
                closest = hit.distance;
                target = hit.point;
            }

            // Interaction and throw rays still originate at the worker's eyes.
            AimOrigin = eyes;
            AimRotation = Quaternion.LookRotation(target - eyes, look * Vector3.up);
        }

        private bool BelongsToPlayer(Collider collider) => collider.transform.IsChildOf(player);
    }
}
