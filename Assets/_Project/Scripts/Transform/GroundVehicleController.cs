using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Family-friendly arcade car: camera-guided steering, fast top speed, wall sliding, planted gravity.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputRouter))]
    public sealed class GroundVehicleController : MonoBehaviour
    {
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] VehicleMovementConfig config = null;
        [SerializeField] Transform cameraTransform = null;
        [SerializeField] TransformVisualBlend visualBlend = null;
        [SerializeField] Transform leanRoot = null;

        CharacterController controller;
        Vector3 planarVelocity;
        float verticalVelocity;
        float currentSpeed;
        float leanRoll;
        float leanPitch;
        bool simulationEnabled;

        public VehicleMovementConfig Config => config;
        public Vector3 PlanarVelocity => planarVelocity;
        public float VerticalVelocity => verticalVelocity;
        public float CurrentSpeed => currentSpeed;
        public bool IsGrounded => controller != null && controller.isGrounded;
        public bool SimulationEnabled => simulationEnabled;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (input == null)
            {
                input = GetComponent<PlayerInputRouter>();
            }

            simulationEnabled = false;
        }

        void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            if (leanRoot == null && visualBlend != null)
            {
                leanRoot = visualBlend.VehicleLeanRoot;
            }
        }

        public void Bind(PlayerInputRouter router, VehicleMovementConfig movementConfig, TransformVisualBlend blend)
        {
            if (router != null)
            {
                input = router;
            }

            if (movementConfig != null)
            {
                config = movementConfig;
            }

            visualBlend = blend;
            if (blend != null)
            {
                leanRoot = blend.VehicleLeanRoot;
            }
        }

        public void SetSimulationEnabled(bool enabled)
        {
            simulationEnabled = enabled;
            if (!enabled)
            {
                ResetLean();
            }
        }

        public void SetPlanarVelocity(Vector3 velocity)
        {
            velocity.y = 0f;
            planarVelocity = velocity;
            if (velocity.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
                currentSpeed = velocity.magnitude;
            }
            else
            {
                currentSpeed = Vector3.Dot(planarVelocity, Flatten(transform.forward));
            }
        }

        public void SetVerticalVelocity(float velocity)
        {
            verticalVelocity = velocity;
        }

        void Update()
        {
            if (!simulationEnabled || controller == null || input == null || config == null)
            {
                return;
            }

            Vector2 moveInput = ReadMoveInput();
            bool grounded = controller.isGrounded;
            SteerAndDrive(moveInput, grounded);
            UpdateVerticalVelocity(grounded);

            Vector3 motion = planarVelocity;
            motion.y = verticalVelocity;
            Vector3 before = transform.position;
            CollisionFlags flags = controller.Move(motion * Time.deltaTime);
            Vector3 delta = transform.position - before;
            delta.y = 0f;

            if ((flags & CollisionFlags.Sides) != 0)
            {
                SlideAlongWalls(delta);
            }
            else if (Time.deltaTime > 0.0001f)
            {
                Vector3 actual = delta / Time.deltaTime;
                if (actual.sqrMagnitude + 0.01f < planarVelocity.sqrMagnitude)
                {
                    planarVelocity = Vector3.Lerp(planarVelocity, actual, 0.35f);
                }
            }

            currentSpeed = Vector3.Dot(planarVelocity, Flatten(transform.forward));

            if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
            {
                verticalVelocity = config.groundedStickForce;
            }

            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            {
                verticalVelocity = 0f;
            }

            UpdateLean(moveInput);
            if (visualBlend != null && !visualBlend.IsBlending)
            {
                visualBlend.SpinWheels(currentSpeed, Time.deltaTime);
            }
        }

        Vector2 ReadMoveInput()
        {
            Vector2 moveInput = input.Move;
            if (moveInput.magnitude < config.moveDeadzone)
            {
                return Vector2.zero;
            }

            return Vector2.ClampMagnitude(moveInput, 1f);
        }

        void SteerAndDrive(Vector2 moveInput, bool grounded)
        {
            Vector3 wish = CameraRelativeWish(moveInput);
            Vector3 forward = Flatten(transform.forward);
            float throttle = 0f;
            bool reversing = false;

            if (wish.sqrMagnitude > 0.0001f)
            {
                float headingError = Vector3.SignedAngle(forward, wish, Vector3.up);
                float absError = Mathf.Abs(headingError);
                reversing = moveInput.y < -0.35f && absError >= config.reverseEngageAngle && Mathf.Abs(currentSpeed) <= config.reverseEngageSpeed;

                if (!reversing)
                {
                    float speed01 = Mathf.Clamp01(Mathf.Abs(currentSpeed) / Mathf.Max(0.1f, config.maxSpeed));
                    float turnRate = config.turnSpeedDegrees * Mathf.Lerp(1f, config.highSpeedTurnScale, speed01);
                    float maxStep = turnRate * Time.deltaTime;
                    float step = Mathf.Clamp(headingError, -maxStep, maxStep);
                    if (Mathf.Abs(headingError) <= config.steerAlignDegrees)
                    {
                        step = headingError;
                    }

                    transform.Rotate(0f, step, 0f, Space.World);
                    forward = Flatten(transform.forward);
                    throttle = Mathf.Clamp01(wish.magnitude);
                }
                else
                {
                    throttle = -Mathf.Clamp01(-moveInput.y);
                }
            }

            float targetSpeed;
            float accel;
            if (Mathf.Abs(throttle) > 0.01f)
            {
                if (throttle >= 0f)
                {
                    targetSpeed = config.maxSpeed * throttle;
                    accel = currentSpeed < targetSpeed ? config.acceleration : config.brakeDeceleration;
                }
                else
                {
                    targetSpeed = -config.reverseSpeed * Mathf.Abs(throttle);
                    accel = config.acceleration * 0.7f;
                }
            }
            else
            {
                targetSpeed = 0f;
                accel = grounded ? config.coastDeceleration : config.coastDeceleration * 0.35f;
            }

            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * Time.deltaTime);
            if (grounded && Mathf.Abs(throttle) < 0.01f && Mathf.Abs(currentSpeed) < 0.08f)
            {
                currentSpeed = 0f;
            }

            Vector3 drive = Flatten(transform.forward) * currentSpeed;
            if (!grounded)
            {
                planarVelocity = Vector3.MoveTowards(planarVelocity, drive, config.acceleration * 0.35f * Time.deltaTime);
            }
            else
            {
                planarVelocity = drive;
            }
        }

        void UpdateVerticalVelocity(bool grounded)
        {
            if (grounded && verticalVelocity < 0f)
            {
                verticalVelocity = config.groundedStickForce;
            }

            verticalVelocity += config.gravity * Time.deltaTime;
        }

        void SlideAlongWalls(Vector3 actualPlanarDelta)
        {
            Vector3 remaining = planarVelocity;
            remaining.y = 0f;
            Vector3 origin = transform.position + controller.center;
            float radius = Mathf.Max(0.2f, controller.radius * 0.92f);
            Vector3 direction = remaining.sqrMagnitude > 0.0001f ? remaining.normalized : Flatten(transform.forward);
            if (Physics.SphereCast(origin, radius, direction, out RaycastHit hit, controller.radius + 0.35f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && hit.transform != transform && !hit.transform.IsChildOf(transform))
                {
                    Vector3 slide = Vector3.ProjectOnPlane(remaining, hit.normal);
                    slide.y = 0f;
                    planarVelocity = slide * config.wallSlideRetain;
                    currentSpeed = Vector3.Dot(planarVelocity, Flatten(transform.forward));
                    return;
                }
            }

            if (Time.deltaTime > 0.0001f)
            {
                planarVelocity = (actualPlanarDelta / Time.deltaTime) * config.wallSlideRetain;
                currentSpeed = Vector3.Dot(planarVelocity, Flatten(transform.forward));
            }
        }

        void UpdateLean(Vector2 moveInput)
        {
            if (leanRoot == null && visualBlend != null)
            {
                leanRoot = visualBlend.VehicleLeanRoot;
            }

            if (leanRoot == null)
            {
                return;
            }

            float targetRoll = -moveInput.x * config.bodyRollDegrees;
            float accelHint = 0f;
            if (config.acceleration > 0.01f)
            {
                accelHint = Mathf.Clamp((config.maxSpeed * moveInput.y - currentSpeed) / config.maxSpeed, -1f, 1f);
            }

            float targetPitch = -accelHint * config.bodyPitchDegrees;
            leanRoll = Mathf.Lerp(leanRoll, targetRoll, 1f - Mathf.Exp(-config.leanResponse * Time.deltaTime));
            leanPitch = Mathf.Lerp(leanPitch, targetPitch, 1f - Mathf.Exp(-config.leanResponse * Time.deltaTime));
            leanRoot.localRotation = Quaternion.Euler(leanPitch, 0f, leanRoll);
        }

        void ResetLean()
        {
            leanRoll = 0f;
            leanPitch = 0f;
            if (leanRoot != null)
            {
                leanRoot.localRotation = Quaternion.identity;
            }
        }

        Vector3 CameraRelativeWish(Vector2 moveInput)
        {
            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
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

        static Vector3 Flatten(Vector3 value)
        {
            value.y = 0f;
            return value.sqrMagnitude > 0.0001f ? value.normalized : Vector3.forward;
        }
    }
}
