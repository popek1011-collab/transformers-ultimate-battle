using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Grounded CharacterController locomotion for a heavy mech: snappy starts/stops,
    /// committed air control, punchy jump, and decisive gravity.
    /// Robot Mode faces camera yaw so Torque can backpedal and strafe while shooting forward.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputRouter))]
    public sealed class BasicLocomotion : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] Transform cameraTransform = null;

        [Header("Ground Movement")]
        [SerializeField] float walkSpeed = 7.5f;
        [SerializeField] float turnSpeedDegrees = 900f;
        [SerializeField] bool faceCameraForward = true;
        [SerializeField] float facingSnapDegrees = 0.08f;
        [SerializeField] float groundAcceleration = 95f;
        [SerializeField] float groundDeceleration = 140f;
        [SerializeField] float moveDeadzone = 0.12f;

        [Header("Air Movement")]
        [SerializeField] [Range(0f, 1f)] float airControl = 0.38f;

        [Header("Jump & Gravity")]
        [SerializeField] float jumpHeight = 4.25f;
        [SerializeField] float gravity = -34f;
        [SerializeField] float fallGravityMultiplier = 1.55f;
        [SerializeField] float apexGravityMultiplier = 1.35f;
        [SerializeField] float apexSpeedThreshold = 2.4f;
        [SerializeField] float jumpCutMultiplier = 0.42f;
        [SerializeField] float groundedStickForce = -12f;

        CharacterController controller;
        float verticalVelocity;
        Vector3 planarVelocity;
        bool jumpCutAvailable;
        bool simulationEnabled = true;
        float overspeedDecay;
        float overspeedTurnRate;
        bool lunging;
        Vector3 lungeDirection;
        float lungeDistance;
        float lungeRoom;
        float lungeDuration;
        float lungeTime;
        float lungeSpeed;
        float lungeEaseRate;
        float freezeTimer;
        bool facingOverride;
        Vector3 facingDirection;
        float facingTurnSpeed;
        float facingReturnTimer;
        float? forcedVerticalVelocity;
        readonly RaycastHit[] lungeHits = new RaycastHit[16];

        /// <summary>Walking speed multiplier while attacking. 1 is normal.</summary>
        public float MoveScale { get; set; } = 1f;
        /// <summary>True during a melee swing or stagger, so Jump cannot cut it short.</summary>
        public bool JumpLocked { get; set; }
        public float WalkSpeed => walkSpeed * SpeedScale;
        /// <summary>Team boost on walking speed. Kept apart from MoveScale, which attacks reset.</summary>
        public float SpeedScale { get; set; } = 1f;

        public bool IsGrounded => controller != null && controller.isGrounded;
        public Vector3 PlanarVelocity => planarVelocity;
        public float VerticalVelocity => verticalVelocity;
        public bool SimulationEnabled => simulationEnabled;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (input == null)
            {
                input = GetComponent<PlayerInputRouter>();
            }

            if (GetComponent<CharacterFormController>() == null)
            {
                gameObject.AddComponent<CharacterFormController>();
            }
        }

        void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        public void SetSimulationEnabled(bool enabled)
        {
            simulationEnabled = enabled;
            if (!enabled)
            {
                ClearAttackMotion();
                overspeedDecay = 0f;
            }
        }

        /// <summary>
        /// Melee step-in. It replaces forward speed instead of adding to it, eases out along its path,
        /// and stops short of walls. Sideways input still works.
        /// </summary>
        public void StartLunge(Vector3 direction, float distance, float duration)
        {
            lungeDirection = FeelMath.Flatten(direction, transform.forward);
            lungeDistance = LimitByWalls(lungeDirection, Mathf.Max(0f, distance));
            lungeRoom = lungeDistance;
            lungeDuration = Mathf.Max(0.02f, duration);
            lungeTime = 0f;
            lungeSpeed = 0f;
            lungeEaseRate = 0f;
            lunging = true;
            overspeedDecay = 0f;

            // Whatever is left after the lunge should be a walk, not leftover car speed.
            planarVelocity = Vector3.ClampMagnitude(planarVelocity, WalkSpeed);
        }

        /// <summary>Bends the lunge toward a moving target and limits how much farther it may go.</summary>
        public void SteerLunge(Vector3 direction, float room)
        {
            if (lunging)
            {
                lungeDirection = FeelMath.Flatten(direction, lungeDirection);
                lungeRoom = Mathf.Max(0f, room);
            }
        }

        /// <summary>Local hitstop: holds the hero in place, then eases out whatever lunge was left.</summary>
        public void FreezeThenEaseLunge(float freezeTime, float easeTime)
        {
            freezeTimer = freezeTime;
            if (lunging)
            {
                lungeEaseRate = lungeSpeed / Mathf.Max(0.001f, easeTime);
                if (lungeEaseRate <= 0f)
                {
                    lunging = false;
                }
            }
        }

        /// <summary>Turns the body toward an attack target instead of the camera until cleared.</summary>
        public void SetFacingOverride(Vector3 direction, float degreesPerSecond)
        {
            facingOverride = true;
            facingDirection = FeelMath.Flatten(direction, transform.forward);
            facingTurnSpeed = degreesPerSecond;
        }

        public void ClearFacingOverride(float returnTime)
        {
            if (facingOverride)
            {
                facingOverride = false;
                facingReturnTimer = returnTime;
            }
        }

        /// <summary>Holds a fixed fall speed for a dive attack. Null returns to normal gravity.</summary>
        public void SetForcedVerticalVelocity(float? velocity)
        {
            forcedVerticalVelocity = velocity;
        }

        public void ClearAttackMotion()
        {
            lunging = false;
            lungeSpeed = 0f;
            freezeTimer = 0f;
            MoveScale = 1f;
            JumpLocked = false;
            forcedVerticalVelocity = null;
            facingOverride = false;
            facingReturnTimer = 0f;
        }

        /// <summary>Lets speed from an alt-mode run down over a set time instead of snapping to a walk.</summary>
        public void BeginOverspeed(float decayTime, float turnRate)
        {
            float extra = planarVelocity.magnitude - WalkSpeed;
            overspeedDecay = extra > 0f ? extra / Mathf.Max(0.01f, decayTime) : 0f;
            overspeedTurnRate = turnRate;
        }

        float LimitByWalls(Vector3 direction, float distance)
        {
            if (controller == null || distance <= 0f)
            {
                return distance;
            }

            float radius = controller.radius * 0.9f;
            Vector3 middle = transform.position + controller.center;
            Vector3 half = Vector3.up * Mathf.Max(0f, controller.height * 0.5f - radius - 0.2f);
            int count = Physics.CapsuleCastNonAlloc(middle - half, middle + half, radius, direction, lungeHits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = lungeHits[i];
                if (hit.distance > 0f && hit.normal.y < 0.6f && !hit.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<IDamageableTarget>() == null)
                {
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.05f));
                }
            }

            return distance;
        }

        public void SetPlanarVelocity(Vector3 velocity)
        {
            velocity.y = 0f;
            planarVelocity = velocity;
        }

        public void SetVerticalVelocity(float velocity)
        {
            verticalVelocity = velocity;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!simulationEnabled || controller == null || input == null || dt <= 0f)
            {
                return;
            }

            Vector2 moveInput = ReadMoveInput();
            Vector3 wish = CameraRelativeWish(moveInput);
            bool grounded = controller.isGrounded;

            UpdatePlanarVelocity(wish, grounded);
            UpdateVerticalVelocity(grounded);

            if (facingOverride)
            {
                RotateToward(facingDirection, facingTurnSpeed * dt);
            }
            else if (faceCameraForward)
            {
                if (facingReturnTimer > 0f)
                {
                    ReturnFacingToCamera(dt);
                }
                else
                {
                    AlignToCameraNow();
                }
            }
            else if (wish.sqrMagnitude > 0.0001f)
            {
                RotateToward(wish, turnSpeedDegrees * dt);
            }

            bool frozenInAir = freezeTimer > 0f && !grounded;
            Vector3 motion = AttackMotion(planarVelocity, dt);
            motion.y = frozenInAir ? 0f : verticalVelocity;
            CollisionFlags flags = controller.Move(motion * dt);

            if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
            {
                verticalVelocity = groundedStickForce;
                jumpCutAvailable = false;
            }

            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            {
                verticalVelocity = 0f;
                jumpCutAvailable = false;
            }
        }

        /// <summary>Applies hitstop and the lunge on top of the player's own movement.</summary>
        Vector3 AttackMotion(Vector3 planar, float dt)
        {
            if (freezeTimer > 0f)
            {
                freezeTimer -= dt;
                return Vector3.zero;
            }

            if (!lunging)
            {
                return planar;
            }

            if (lungeEaseRate > 0f)
            {
                lungeSpeed = Mathf.MoveTowards(lungeSpeed, 0f, lungeEaseRate * dt);
                lunging = lungeSpeed > 0f;
            }
            else
            {
                float before = EaseOut(lungeTime / lungeDuration);
                lungeTime += dt;
                float step = Mathf.Min((EaseOut(lungeTime / lungeDuration) - before) * lungeDistance, lungeRoom);
                lungeRoom -= step;
                lungeSpeed = step / dt;
                lunging = lungeTime < lungeDuration;
            }

            return lungeDirection * lungeSpeed + Vector3.ProjectOnPlane(planar, lungeDirection);
        }

        static float EaseOut(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t;
        }

        void LateUpdate()
        {
            if (!simulationEnabled)
            {
                return;
            }

            AlignToCameraNow();
        }

        public void AlignToCameraNow()
        {
            if (!simulationEnabled || !faceCameraForward || facingOverride || facingReturnTimer > 0f)
            {
                return;
            }

            if (TryCameraForward(out Vector3 cameraForward))
            {
                RotateToward(cameraForward, turnSpeedDegrees * Time.deltaTime);
            }
        }

        void ReturnFacingToCamera(float dt)
        {
            if (TryCameraForward(out Vector3 cameraForward))
            {
                float angle = Vector3.Angle(transform.forward, cameraForward);
                RotateToward(cameraForward, angle * Mathf.Clamp01(dt / facingReturnTimer));
            }

            facingReturnTimer = Mathf.Max(0f, facingReturnTimer - dt);
        }

        bool TryCameraForward(out Vector3 cameraForward)
        {
            Transform cam = ResolveCamera();
            cameraForward = cam != null ? FeelMath.Flatten(cam.forward, Vector3.zero) : Vector3.zero;
            return cameraForward != Vector3.zero;
        }

        void RotateToward(Vector3 planarForward, float maxDegrees)
        {
            Quaternion targetRotation = Quaternion.LookRotation(planarForward.normalized, Vector3.up);
            float angle = Quaternion.Angle(transform.rotation, targetRotation);
            if (angle <= facingSnapDegrees)
            {
                transform.rotation = targetRotation;
                return;
            }

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                maxDegrees);
        }

        Transform ResolveCamera()
        {
            if (cameraTransform != null)
            {
                return cameraTransform;
            }

            return Camera.main != null ? Camera.main.transform : null;
        }

        Vector2 ReadMoveInput()
        {
            Vector2 moveInput = input.Move;
            if (moveInput.magnitude < moveDeadzone)
            {
                return Vector2.zero;
            }

            return Vector2.ClampMagnitude(moveInput, 1f);
        }

        void UpdatePlanarVelocity(Vector3 wish, bool grounded)
        {
            if (TickOverspeed(wish, Time.deltaTime))
            {
                return;
            }

            Vector3 target = wish * (WalkSpeed * MoveScale);
            float accel;

            if (grounded)
            {
                accel = wish.sqrMagnitude > 0.0001f ? groundAcceleration : groundDeceleration;
            }
            else
            {
                float airAccel = groundAcceleration * airControl;
                float airDecel = groundDeceleration * airControl * 0.45f;
                accel = wish.sqrMagnitude > 0.0001f ? airAccel : airDecel;
            }

            planarVelocity = Vector3.MoveTowards(planarVelocity, target, accel * Time.deltaTime);

            if (grounded && wish.sqrMagnitude < 0.0001f && planarVelocity.sqrMagnitude < 0.0025f)
            {
                planarVelocity = Vector3.zero;
            }
        }

        /// <summary>True while alt-mode speed is still running down. Pulling back drops out to normal braking.</summary>
        bool TickOverspeed(Vector3 wish, float dt)
        {
            float speed = planarVelocity.magnitude;
            if (overspeedDecay <= 0f || speed <= WalkSpeed || Vector3.Dot(wish, planarVelocity) < -0.2f * speed)
            {
                overspeedDecay = 0f;
                return false;
            }

            Vector3 direction = planarVelocity / speed;
            if (wish.sqrMagnitude > 0.0001f)
            {
                direction = Vector3.RotateTowards(direction, wish.normalized, overspeedTurnRate * Mathf.Deg2Rad * dt, 0f);
            }

            planarVelocity = direction * Mathf.Max(WalkSpeed, speed - overspeedDecay * dt);
            return true;
        }

        void UpdateVerticalVelocity(bool grounded)
        {
            if (!grounded && forcedVerticalVelocity.HasValue)
            {
                verticalVelocity = forcedVerticalVelocity.Value;
                jumpCutAvailable = false;
                return;
            }

            if (grounded && verticalVelocity < 0f)
            {
                verticalVelocity = groundedStickForce;
                jumpCutAvailable = false;
            }

            if (grounded && input.JumpPressedThisFrame && !JumpLocked)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                jumpCutAvailable = true;
            }

            if (jumpCutAvailable && !grounded && verticalVelocity > 0f && input.JumpReleasedThisFrame)
            {
                verticalVelocity *= jumpCutMultiplier;
                jumpCutAvailable = false;
            }

            verticalVelocity += CurrentGravity() * Time.deltaTime;
        }

        float CurrentGravity()
        {
            if (verticalVelocity < 0f)
            {
                return gravity * fallGravityMultiplier;
            }

            if (verticalVelocity < apexSpeedThreshold)
            {
                return gravity * apexGravityMultiplier;
            }

            return gravity;
        }

        Vector3 CameraRelativeWish(Vector2 moveInput)
        {
            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;

            Transform cam = ResolveCamera();
            if (cam != null)
            {
                forward = cam.forward;
                right = cam.right;
            }

            forward.y = 0f;
            right.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = transform.forward;
                forward.y = 0f;
            }

            forward.Normalize();
            right.Normalize();
            return Vector3.ClampMagnitude(forward * moveInput.y + right * moveInput.x, 1f);
        }
    }
}
