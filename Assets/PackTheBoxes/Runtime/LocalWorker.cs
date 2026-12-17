using UnityEngine;

namespace PackTheBoxes
{
    [DefaultExecutionOrder(30)]
    [RequireComponent(typeof(CharacterController))]
    internal sealed class LocalWorker : MonoBehaviour
    {
        private CharacterController body;
        private Transform view;
        private WorkerAvatar avatar;
        private WorkerViewRig cameraRig;
        private WarehouseSettings settings;
        private float pitch;
        private float verticalSpeed;
        private Vector3 planarVelocity;
        private float airborneSpeed;
        private float groundStepOffset;
        private WorkerActions actions;
        private WarehouseHud hud;
        private GameObject gripRoot;
        private GameObject heldModel;
        private FirstPersonWorkerArm viewArm;
        private float viewDraw;
        private float viewReach;
        private float viewHandCarry;
        private int heldItemId;
        private bool heldSealed;
        private float bobPhase;
        private float bob;
        private float sway;
        private float dip;
        private float knockdownBlend;
        private Vector3 carryOffset;
        private Vector3 carryAngles;
        private float wheelRemainder;
        private bool showAllOrders;
        private bool grounded;
        private bool inputEnabled = true;
        private bool focused = true;

        public void Initialize(Camera camera, WorkerActions worker)
        {
            settings = worker.Settings;
            actions = worker;
            avatar = GetComponent<WorkerAvatar>();
            body = GetComponent<CharacterController>();
            body.radius = 0.32f;
            body.height = Mathf.Max(1.8f, settings.eyeHeight + 0.1f);
            body.center = Vector3.up * (body.height * 0.5f);
            groundStepOffset = Mathf.Min(0.3f, body.height);
            body.stepOffset = groundStepOffset;
            body.minMoveDistance = 0f;
            body.skinWidth = 0.035f;
            view = camera.transform;
            cameraRig = new WorkerViewRig(view, transform, settings);
            actions.BindView(cameraRig);
            avatar?.SetLocalVisibility(false);
            focused = Application.isFocused;
            hud = Instantiate(settings.hudPrefab);
            hud.Initialize(settings, camera);
            gripRoot = new GameObject("Held item");
            if (settings.throwMotion != null && settings.throwMotion.viewHand != null)
            {
                var viewModel = Instantiate(settings.throwMotion.viewHand, view, false);
                viewArm = viewModel.GetComponent<FirstPersonWorkerArm>();
                viewModel.SetActive(false);
            }
            RefreshGripParent();
            PositionCamera(0f);
        }

        private void Update()
        {
            if (actions == null || !inputEnabled)
                return;

            if (!focused || Cursor.lockState != CursorLockMode.Locked)
            {
                wheelRemainder = 0f;
                actions.CancelCharge();
                actions.SetSprintIntent(false);
                avatar?.PublishMotion(0f, 0f, grounded, verticalSpeed > 0f);
                return;
            }

            float dt = Time.deltaTime;
            if (actions.IsKnockedDown)
            {
                actions.CancelCharge();
                actions.SetSprintIntent(false);
                planarVelocity = Vector3.zero;
                StepMovement(Vector2.zero, false, false, dt);
                return;
            }
            transform.Rotate(0f, Input.GetAxisRaw("Mouse X") * settings.lookSensitivity, 0f);
            pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * settings.lookSensitivity, -74f, 74f);

            if (Input.GetKeyDown(KeyCode.V))
                TogglePerspective();

            var input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            StepMovement(input, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift), Input.GetButtonDown("Jump"), dt);
            ReadWorkInput();
        }

        private void StepMovement(Vector2 input, bool sprintHeld, bool jumpPressed, float dt)
        {
            input = Vector2.ClampMagnitude(input, 1f);
            bool wasGrounded = grounded;
            bool moving = input.sqrMagnitude > .0001f;
            bool sprinting = moving && wasGrounded && actions.CanSprint && sprintHeld;
            bool takingOff = wasGrounded && jumpPressed;
            float walkSpeed = settings.walkSpeed * actions.MovementScale;
            Vector3 wishDirection = transform.right * input.x + transform.forward * input.y;

            if (wasGrounded)
            {
                planarVelocity = wishDirection * (walkSpeed * (sprinting ? settings.sprintMultiplier : 1f));
                airborneSpeed = planarVelocity.magnitude;
                if (verticalSpeed <= 0f)
                    verticalSpeed = -2f;
            }
            else if (moving)
            {
                Vector3 airTarget = wishDirection * Mathf.Max(airborneSpeed, walkSpeed);
                planarVelocity = Vector3.MoveTowards(planarVelocity, airTarget, settings.airSteering * dt);
            }

            if (takingOff)
                verticalSpeed = Mathf.Sqrt(2f * settings.jumpHeight * settings.gravity);
            body.stepOffset = wasGrounded && !takingOff ? groundStepOffset : 0f;
            float gravity = settings.gravity * (!wasGrounded && verticalSpeed < 0f ? settings.fallGravityMultiplier : 1f);
            float verticalTravel = (verticalSpeed - .5f * gravity * dt) * dt;
            verticalSpeed -= gravity * dt;

            Vector3 previous = transform.position;
            CollisionFlags flags = body.Move(planarVelocity * dt + Vector3.up * verticalTravel);
            bool landed = (flags & CollisionFlags.Below) != 0;
            if (landed && !wasGrounded && verticalSpeed < -3f)
                dip = settings.landingDip * Mathf.Clamp01(-verticalSpeed / 7f);
            grounded = landed;
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;

            Vector3 displacement = transform.position - previous;
            Vector3 planarDisplacement = new(displacement.x, 0f, displacement.z);
            if (!grounded && dt > 0f && (flags & CollisionFlags.Sides) != 0)
                planarVelocity = planarDisplacement / dt;
            float distance = planarDisplacement.magnitude;
            actions.SetSprintIntent(sprinting && distance > 0.0001f);
            float speed = dt > 0f ? distance / dt : 0f;
            float gait = speed <= settings.walkSpeed ? speed / settings.walkSpeed :
                1f + Mathf.InverseLerp(settings.walkSpeed, settings.walkSpeed * settings.sprintMultiplier, speed);
            Vector3 relative = transform.InverseTransformDirection(displacement);
            float facing = distance > .001f ? Mathf.Atan2(relative.x, relative.z) * Mathf.Rad2Deg : 0f;
            avatar?.PublishMotion(gait, facing, grounded, verticalSpeed > 0f);
            UpdateHeadBob(distance, sprinting, dt);
            PositionCamera(dt);
        }

        private void LateUpdate()
        {
            if (actions == null || !inputEnabled)
                return;

            var slot = actions.ReadSlot(actions.Selected);
            if (heldItemId != slot.ItemId || heldSealed != slot.Sealed)
            {
                if (heldModel != null)
                {
                    heldModel.SetActive(false);
                    Destroy(heldModel);
                }
                heldItemId = slot.ItemId;
                heldSealed = slot.Sealed;
                heldModel = settings.FindItem(heldItemId)?.CreateHeldModel(gripRoot.transform, heldSealed,
                    settings.throwMotion != null ? settings.throwMotion.maxHeldDiameter : 0f);
            }
            UpdateThrowView(slot.Count > 0);
            hud.Render(actions, showAllOrders);
        }

        private void UpdateThrowView(bool holding)
        {
            ThrowPose pose = actions.ReadThrowPose();
            if (heldModel != null)
                heldModel.SetActive(!pose.Releasing && !pose.Punching);

            float response = 1f - Mathf.Exp(-30f * Time.deltaTime);
            viewDraw = Mathf.Lerp(viewDraw, pose.Draw, response);
            viewReach = Mathf.Lerp(viewReach, pose.Reach, response);
            if (cameraRig.ThirdPerson)
            {
                gripRoot.transform.rotation = cameraRig.AimRotation * actions.Grip;
                return;
            }

            WorkerThrowMotion motion = settings.throwMotion;
            if (motion == null)
            {
                gripRoot.transform.SetLocalPositionAndRotation(DefaultViewGrip + carryOffset,
                    Quaternion.Euler(carryAngles) * actions.Grip);
                return;
            }

            Vector3 position = motion.viewGrip + motion.viewDrawBack * viewDraw + motion.viewReach * viewReach;
            Quaternion tilt = Quaternion.Euler(motion.viewTiltBack * viewDraw + motion.viewTiltForward * viewReach);
            if (pose.Punching)
            {
                position = motion.viewGrip + motion.punchViewTravel * pose.Reach;
                tilt = Quaternion.Euler(11f * pose.Reach, -9f * pose.Reach, 24f * pose.Reach);
            }
            float carryBlend = pose.Punching ? 0f : 1f - Mathf.Clamp01(viewDraw * .65f + viewReach * .85f);
            position += carryOffset * carryBlend;
            tilt = Quaternion.Euler(carryAngles * carryBlend) * tilt;
            gripRoot.transform.SetLocalPositionAndRotation(position, tilt * actions.Grip);

            if (viewArm == null)
                return;

            float carryTarget = holding || pose.Releasing ? 1f : 0f;
            viewHandCarry = Mathf.MoveTowards(viewHandCarry, carryTarget,
                Time.deltaTime / Mathf.Max(.02f, motion.viewHandTransitionSeconds));

            // Retract only the hand in camera space so the held item keeps its own pose.
            float visibility = pose.Punching ? pose.Weight : viewHandCarry;
            float stow = 1f - Mathf.SmoothStep(0f, 1f, visibility);
            viewArm.gameObject.SetActive(visibility > 0f);
            if (visibility > 0f)
                viewArm.Pose(position + tilt * motion.viewHandOffset + motion.viewHandStowOffset * stow,
                    tilt * Quaternion.Euler(motion.viewHandAngles + motion.viewHandStowAngles * stow),
                    motion.viewHandScale);
        }

        public void SetInputEnabled(bool value)
        {
            inputEnabled = value;
            hud.SetVisible(value);
            RefreshGripParent();
            if (!value)
            {
                wheelRemainder = 0f;
                actions.CancelCharge();
                actions.SetSprintIntent(false);
                avatar?.PublishMotion(0f, 0f, grounded, verticalSpeed > 0f);
            }
        }

        private void TogglePerspective()
        {
            cameraRig.Toggle();
            PositionCamera(0f);
            RefreshGripParent();
        }

        private void PositionCamera(float dt)
        {
            cameraRig.Position(pitch, bob, sway, dip, dt);
            knockdownBlend = Mathf.MoveTowards(knockdownBlend, actions.IsKnockedDown ? 1f : 0f, dt * 7f);
            if (!cameraRig.ThirdPerson)
            {
                view.position -= Vector3.up * (settings.eyeHeight * .72f * knockdownBlend);
                view.rotation *= Quaternion.Euler(0f, 0f, 70f * knockdownBlend);
            }
            avatar?.SetLocalVisibility(cameraRig.CanShowBody);
        }

        private static readonly Vector3 DefaultViewGrip = new(.26f, -.29f, .73f);

        private void RefreshGripParent()
        {
            Transform hand = cameraRig.ThirdPerson ? avatar?.ItemAnchor : null;
            Transform parent = hand != null ? hand : view;
            gripRoot.transform.SetParent(parent, false);
            Vector3 viewGrip = settings.throwMotion != null ? settings.throwMotion.viewGrip : DefaultViewGrip;
            gripRoot.transform.localPosition = hand != null ? Vector3.zero : viewGrip;
            gripRoot.transform.localScale = Vector3.one * (hand != null
                ? .56f / Mathf.Max(.1f, Mathf.Abs(parent.lossyScale.x)) : .56f);
            gripRoot.SetActive(inputEnabled && (!cameraRig.ThirdPerson || hand != null));
            viewHandCarry = 0f;
            if (viewArm != null)
                viewArm.gameObject.SetActive(false);
        }

        private void ReadWorkInput()
        {
            if (Input.GetKeyDown(KeyCode.E)) actions.RequestPickup();
            if (Input.GetKeyDown(KeyCode.Q)) actions.RequestPlace();
            if (Input.GetKeyDown(KeyCode.F)) actions.RequestPacking();
            if (Input.GetKeyDown(KeyCode.Tab)) showAllOrders = !showAllOrders;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Input.GetKeyDown(KeyCode.F9))
            {
                actions.Shift?.SpawnDeveloperOrder(actions);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F10))
            {
                actions.Shift?.AddDeveloperRevenue();
                return;
            }

            if (Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Plus) ||
                (Input.GetKeyDown(KeyCode.Equals) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))))
                actions.Shift?.AddDeveloperCredit();
#endif
            ReadSlotInput();

            if (Input.GetKeyDown(KeyCode.R)) actions.RotateGrip(Vector3.up);
            if (Input.GetKeyDown(KeyCode.T)) actions.RotateGrip(Vector3.right);
            if (Input.GetKeyDown(KeyCode.Y)) actions.RotateGrip(Vector3.forward);
            if (Input.GetMouseButtonDown(1) && actions.Charging)
            {
                actions.CancelCharge();
                WarehouseAudio.Active?.Personal(WarehouseSound.CancelCharge);
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                if (actions.ReadSlot(actions.Selected).Count == 0)
                    actions.RequestPunch();
                else
                    actions.BeginCharge();
            }
            if (Input.GetMouseButtonUp(0)) actions.RequestThrow();
        }

        private void ReadSlotInput()
        {
            for (int index = 0; index < actions.BagSlots; index++)
            {
                if (!Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + index)))
                    continue;
                wheelRemainder = 0f;
                actions.RequestSelect(index);
                return;
            }

            wheelRemainder += Input.mouseScrollDelta.y;
            int steps = (int)wheelRemainder;
            if (steps == 0)
                return;

            wheelRemainder -= steps;
            actions.RequestCycleSlot(-steps);
        }

        private void UpdateHeadBob(float distance, bool sprinting, float dt)
        {
            float normalizedSpeed = dt > 0f ? Mathf.Clamp01(distance / (settings.walkSpeed * dt)) : 0f;
            float amplitude = grounded ? normalizedSpeed * (sprinting ? settings.sprintBob : settings.walkBob) : 0f;
            if (grounded)
                bobPhase = Mathf.Repeat(bobPhase + distance * Mathf.PI / settings.metersPerStep, 2f * Mathf.PI);

            float response = 1f - Mathf.Exp(-14f * dt);
            bob = Mathf.Lerp(bob, Mathf.Sin(bobPhase * 2f) * amplitude, response);
            sway = Mathf.Lerp(sway, Mathf.Cos(bobPhase) * amplitude * 0.35f, response);
            dip *= Mathf.Exp(-13f * dt);

            float step = Mathf.Sin(bobPhase * 2f - .75f) * amplitude;
            float side = Mathf.Cos(bobPhase - .4f) * amplitude;
            float airborneLag = grounded ? 0f : Mathf.Clamp(-verticalSpeed * .005f, -.045f, .045f);
            var targetOffset = new Vector3(side * .45f, step * .72f + airborneLag - dip * .55f,
                Mathf.Cos(bobPhase * 2f - .75f) * amplitude * .22f);
            var targetAngles = new Vector3(step * 55f - airborneLag * 28f + dip * 45f, side * 14f, -side * 45f);
            float carryResponse = 1f - Mathf.Exp(-17f * dt);
            carryOffset = Vector3.Lerp(carryOffset, targetOffset * settings.carryMotionScale, carryResponse);
            carryAngles = Vector3.Lerp(carryAngles, targetAngles * settings.carryMotionScale, carryResponse);
        }

        private void OnDestroy()
        {
            if (gripRoot != null)
                Destroy(gripRoot);
            if (viewArm != null)
                Destroy(viewArm.gameObject);
            if (hud != null)
                hud.Dispose();
        }

        private void OnApplicationFocus(bool active)
        {
            focused = active;
        }
    }
}
