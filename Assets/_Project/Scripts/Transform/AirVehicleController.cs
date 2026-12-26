using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Family-friendly arcade jet: camera-aimed flight, hover-cruise, explicit climb/dive,
    /// banking, soft ceiling, and courtyard bounds so the recon jet never stalls into the floor.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputRouter))]
    public sealed class AirVehicleController : MonoBehaviour
    {
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] AirFlightConfig config = null;
        [SerializeField] Transform cameraTransform = null;
        [SerializeField] TransformVisualBlend visualBlend = null;
        [SerializeField] Transform leanRoot = null;

        CharacterController controller;
        Vector3 velocity;
        float leanRoll;
        float leanPitch;
        bool simulationEnabled;

        public AirFlightConfig Config => config;
        public Vector3 PlanarVelocity
        {
            get
            {
                Vector3 planar = velocity;
                planar.y = 0f;
                return planar;
            }
        }

        public Vector3 WorldVelocity => velocity;
        public float VerticalVelocity => velocity.y;
        public float CurrentSpeed => velocity.magnitude;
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

        public void Bind(PlayerInputRouter router, AirFlightConfig flightConfig, TransformVisualBlend blend)
        {
            if (router != null)
            {
                input = router;
            }

            if (flightConfig != null)
            {
                config = flightConfig;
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

        public void SetPlanarVelocity(Vector3 planar)
        {
            planar.y = 0f;
            velocity.x = planar.x;
            velocity.z = planar.z;
        }

        public void SetVerticalVelocity(float vertical)
        {
            velocity.y = vertical;
        }

        public void SetWorldVelocity(Vector3 worldVelocity)
        {
            velocity = worldVelocity;
        }

        public void LiftToClearance()
        {
            if (config == null)
            {
                return;
            }

            Vector3 position = transform.position;
            float floor = SampleFloorY(position) + config.minGroundClearance;
            if (position.y < floor)
            {
                if (controller != null)
                {
                    controller.enabled = false;
                }

                transform.position = new Vector3(position.x, floor, position.z);
                if (controller != null)
                {
                    controller.enabled = true;
                }
            }

            if (velocity.y < 0.4f)
            {
                velocity.y = 0.4f;
            }
        }

        void Update()
        {
            if (!simulationEnabled || controller == null || input == null || config == null)
            {
                return;
            }

            Vector2 moveInput = ReadMoveInput();
            float climb = ReadClimbInput();
            SteerAndFly(moveInput, climb);
            ApplyBounds();

            Vector3 before = transform.position;
            CollisionFlags flags = controller.Move(velocity * Time.deltaTime);
            Vector3 delta = transform.position - before;

            if ((flags & CollisionFlags.Sides) != 0)
            {
                SlideAlongWalls(delta);
            }

            if ((flags & CollisionFlags.Below) != 0 && velocity.y < 0f)
            {
                velocity.y = 0.6f;
            }

            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f)
            {
                velocity.y = 0f;
            }

            EnforceClearance();
            UpdateLean(moveInput, climb);
            if (visualBlend != null)
            {
                visualBlend.PulseThrusters(CurrentSpeed, Time.deltaTime);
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

        float ReadClimbInput()
        {
            float climb = 0f;
            if (input.JumpHeld)
            {
                climb += 1f;
            }

            if (input.DescendHeld)
            {
                climb -= 1f;
            }

            return climb;
        }

        void SteerAndFly(Vector2 moveInput, float climb)
        {
            Transform cam = ResolveCamera();
            Vector3 camForward = cam != null ? cam.forward : transform.forward;
            Vector3 camRight = cam != null ? cam.right : transform.right;
            Vector3 planarForward = camForward;
            planarForward.y = 0f;
            if (planarForward.sqrMagnitude < 0.0001f)
            {
                planarForward = transform.forward;
                planarForward.y = 0f;
            }

            planarForward.Normalize();
            camRight.y = 0f;
            if (camRight.sqrMagnitude < 0.0001f)
            {
                camRight = transform.right;
                camRight.y = 0f;
            }

            camRight.Normalize();

            Vector3 wish = Vector3.zero;
            if (moveInput.sqrMagnitude > 0.0001f)
            {
                Vector3 aimed = camForward * moveInput.y + camRight * moveInput.x;
                Vector3 planar = planarForward * moveInput.y + camRight * moveInput.x;
                wish = Vector3.Lerp(planar, aimed, Mathf.Clamp01(config.cameraAimWeight));
            }

            wish.y += climb;
            if (wish.sqrMagnitude > 1f)
            {
                wish.Normalize();
            }

            Vector3 target = Vector3.zero;
            if (wish.sqrMagnitude > 0.0001f)
            {
                float throttle = wish.magnitude;
                Vector3 direction = wish.normalized;
                float planarSpeed = moveInput.y < -0.2f ? config.reverseSpeed : config.maxSpeed;
                if (Mathf.Abs(moveInput.x) > Mathf.Abs(moveInput.y) && Mathf.Abs(moveInput.y) < 0.35f)
                {
                    planarSpeed = config.strafeSpeed;
                }

                float vertical = Mathf.Abs(climb) > 0.01f && moveInput.sqrMagnitude < 0.01f
                    ? config.verticalSpeed
                    : Mathf.Max(planarSpeed, config.verticalSpeed);
                target = direction * Mathf.Lerp(planarSpeed, vertical, Mathf.Abs(direction.y)) * throttle;
            }

            float accel = wish.sqrMagnitude > 0.0001f ? config.acceleration : config.hoverDamping;
            velocity = Vector3.MoveTowards(velocity, target, accel * Time.deltaTime);
            if (wish.sqrMagnitude < 0.0001f && velocity.sqrMagnitude < 0.04f)
            {
                velocity = Vector3.zero;
            }

            Vector3 face = planarForward;
            if (velocity.sqrMagnitude > 0.35f)
            {
                Vector3 planarVelocity = velocity;
                planarVelocity.y = 0f;
                if (planarVelocity.sqrMagnitude > 0.2f)
                {
                    face = Vector3.Slerp(planarForward, planarVelocity.normalized, 0.35f);
                }
            }

            Quaternion targetRotation = Quaternion.LookRotation(face, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, config.yawTurnSpeed * Time.deltaTime);
        }

        void ApplyBounds()
        {
            Vector3 position = transform.position;
            float hardCeiling = ResolveHardCeiling();
            float cushion = Mathf.Max(0.2f, config.ceilingSoftness);
            float dampStart = hardCeiling - cushion;
            if (position.y > dampStart && velocity.y > 0f)
            {
                float t = Mathf.InverseLerp(dampStart, hardCeiling, position.y);
                float damp = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                velocity.y *= damp;
            }

            if (position.y >= hardCeiling)
            {
                velocity.y = Mathf.Min(velocity.y, 0f);
            }

            float limit = config.arenaHalfExtent;
            SoftAxis(ref position.x, ref velocity.x, limit, config.wallSoftness);
            SoftAxis(ref position.z, ref velocity.z, limit, config.wallSoftness);
        }

        float ResolveHardCeiling()
        {
            float hardCeiling = config.hardCeiling > 0.1f ? config.hardCeiling : config.softCeiling + 0.5f;
            return Mathf.Max(hardCeiling, config.softCeiling);
        }

        static void SoftAxis(ref float position, ref float axisVelocity, float limit, float softness)
        {
            float abs = Mathf.Abs(position);
            if (abs <= limit - softness)
            {
                return;
            }

            float sign = Mathf.Sign(position);
            if (abs >= limit && axisVelocity * sign > 0f)
            {
                axisVelocity = 0f;
            }
            else if (axisVelocity * sign > 0f)
            {
                float t = Mathf.InverseLerp(limit - softness, limit, abs);
                axisVelocity *= 1f - Mathf.Clamp01(t);
            }
        }

        void EnforceClearance()
        {
            Vector3 position = transform.position;
            float floor = SampleFloorY(position) + config.minGroundClearance;
            if (position.y < floor)
            {
                float lift = floor - position.y;
                controller.Move(Vector3.up * lift);
                if (velocity.y < 0f)
                {
                    velocity.y = 0f;
                }
            }

            float limit = config.arenaHalfExtent;
            Vector3 clamped = transform.position;
            clamped.x = Mathf.Clamp(clamped.x, -limit, limit);
            clamped.z = Mathf.Clamp(clamped.z, -limit, limit);
            clamped.y = Mathf.Min(clamped.y, ResolveHardCeiling());
            if ((clamped - transform.position).sqrMagnitude > 0.0001f)
            {
                controller.enabled = false;
                transform.position = clamped;
                controller.enabled = true;
                if (velocity.y > 0f)
                {
                    velocity.y = 0f;
                }
            }
        }

        float SampleFloorY(Vector3 position)
        {
            Vector3 origin = position + Vector3.up * 2.5f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != transform && !hit.transform.IsChildOf(transform))
                {
                    return hit.point.y;
                }
            }

            return 0f;
        }

        void SlideAlongWalls(Vector3 actualDelta)
        {
            Vector3 remaining = velocity;
            Vector3 origin = transform.position + controller.center;
            float radius = Mathf.Max(0.2f, controller.radius * 0.92f);
            Vector3 direction = remaining.sqrMagnitude > 0.0001f ? remaining.normalized : transform.forward;
            if (Physics.SphereCast(origin, radius, direction, out RaycastHit hit, controller.radius + 0.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && hit.transform != transform && !hit.transform.IsChildOf(transform))
                {
                    velocity = Vector3.ProjectOnPlane(remaining, hit.normal) * config.wallSlideRetain;
                    return;
                }
            }

            if (Time.deltaTime > 0.0001f)
            {
                velocity = (actualDelta / Time.deltaTime) * config.wallSlideRetain;
            }
        }

        void UpdateLean(Vector2 moveInput, float climb)
        {
            if (leanRoot == null && visualBlend != null)
            {
                leanRoot = visualBlend.VehicleLeanRoot;
            }

            if (leanRoot == null)
            {
                return;
            }

            float targetRoll = -moveInput.x * config.bankRollDegrees;
            float targetPitch = (-moveInput.y * 0.65f - climb * 0.55f) * config.pitchTiltDegrees;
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

        Transform ResolveCamera()
        {
            if (cameraTransform != null)
            {
                return cameraTransform;
            }

            return Camera.main != null ? Camera.main.transform : null;
        }
    }
}
