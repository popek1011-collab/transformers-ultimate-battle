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
        Vector3 lungeVelocity;
        float lungeTimer;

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
                ClearLunge();
            }
        }

        /// <summary>Short melee step-in added on top of normal movement, so momentum is untouched.</summary>
        public void StartLunge(Vector3 velocity, float duration)
        {
            velocity.y = 0f;
            lungeVelocity = velocity;
            lungeTimer = duration;
        }

        public void ClearLunge()
        {
            lungeVelocity = Vector3.zero;
            lungeTimer = 0f;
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
            if (!simulationEnabled || controller == null || input == null)
            {
                return;
            }

            Vector2 moveInput = ReadMoveInput();
            Vector3 wish = CameraRelativeWish(moveInput);
            bool grounded = controller.isGrounded;

            UpdatePlanarVelocity(wish, grounded);
            UpdateVerticalVelocity(grounded);

            if (faceCameraForward)
            {
                AlignToCameraNow();
            }
            else if (wish.sqrMagnitude > 0.0001f)
            {
                RotateToward(wish);
            }

            Vector3 motion = planarVelocity;
            motion.y = verticalVelocity;
            Vector3 step = motion * Time.deltaTime;
            if (lungeTimer > 0f)
            {
                step += lungeVelocity * Mathf.Min(lungeTimer, Time.deltaTime);
                lungeTimer -= Time.deltaTime;
            }

            CollisionFlags flags = controller.Move(step);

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
            if (!simulationEnabled || !faceCameraForward)
            {
                return;
            }

            Transform cam = ResolveCamera();
            if (cam == null)
            {
                return;
            }

            Vector3 cameraForward = cam.forward;
            cameraForward.y = 0f;
            if (cameraForward.sqrMagnitude < 0.0001f)
            {
                return;
            }

            RotateToward(cameraForward);
        }

        void RotateToward(Vector3 planarForward)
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
                turnSpeedDegrees * Time.deltaTime);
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
            Vector3 target = wish * walkSpeed;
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

        void UpdateVerticalVelocity(bool grounded)
        {
            if (grounded && verticalVelocity < 0f)
            {
                verticalVelocity = groundedStickForce;
                jumpCutAvailable = false;
            }

            if (grounded && input.JumpPressedThisFrame)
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
