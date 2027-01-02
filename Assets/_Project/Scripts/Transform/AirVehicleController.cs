using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Family-friendly hover gunship: the stick moves it level, only Up and Down change height,
    /// and letting go holds that height. Aiming never pushes the craft up or down.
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

        const int MaxFloorHits = 16;

        readonly WallSlide walls = new WallSlide();
        readonly RaycastHit[] floorHits = new RaycastHit[MaxFloorHits];

        CharacterController controller;
        Vector3 velocity;
        bool holdingAltitude;
        float heldAltitude;
        float altitudeCorrection;
        float verticalBrake;
        float takeoffTimer;
        float leanRoll;
        float leanPitch;
        float bobPhase;
        Vector3 leanRestPosition;
        bool leanRestCached;
        bool moving;
        bool simulationEnabled;
        Transform shadow;
        float arenaHalfExtentOverride;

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
        /// <summary>Team boost on level flight speed. Climbing and the flight ceiling stay the same.</summary>
        public float SpeedScale { get; set; } = 1f;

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

        float ArenaHalfExtent => arenaHalfExtentOverride > 0f ? arenaHalfExtentOverride : config.arenaHalfExtent;

        /// <summary>Lets a larger arena widen the flight area without changing the shared flight config.</summary>
        public void SetArenaHalfExtent(float halfExtent)
        {
            arenaHalfExtentOverride = halfExtent;
        }

        /// <summary>0 on the floor, 1 at the hard ceiling. Used by the HUD height marker.</summary>
        public float Height01 => config != null ? Mathf.Clamp01(transform.position.y / HardCeiling) : 0f;
        public bool AtSoftCeiling => config != null && transform.position.y >= config.softCeiling - 0.05f;

        public void SetSimulationEnabled(bool enabled)
        {
            simulationEnabled = enabled;
            if (!enabled)
            {
                holdingAltitude = false;
                takeoffTimer = 0f;
                if (shadow != null)
                {
                    shadow.gameObject.SetActive(false);
                }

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

        /// <summary>Starts a short smooth lift to safe height. Incoming speed is kept.</summary>
        public void BeginTakeoff()
        {
            holdingAltitude = false;
            altitudeCorrection = 0f;
            if (config == null)
            {
                return;
            }

            takeoffTimer = config.takeoffTime;
            // A long fall is caught in the same time the craft needs to stop sideways.
            verticalBrake = Mathf.Max(VerticalAcceleration, Mathf.Abs(velocity.y) / Mathf.Max(0.05f, config.airStopTime));
        }

        float VerticalAcceleration => config.verticalSpeed / Mathf.Max(0.01f, config.verticalAccelTime);

        void Update()
        {
            float dt = Time.deltaTime;
            if (!simulationEnabled || controller == null || input == null || config == null || dt <= 0f)
            {
                return;
            }

            Vector2 moveInput = FeelMath.ShapeStick(Vector2.ClampMagnitude(input.Move, 1f), config.moveDeadzone, input.IsGamepadActive ? config.stickExponent : 1f);
            float aimClimb = Fly(moveInput, dt);
            UpdateHeight(aimClimb, dt);
            LimitToArena(dt);

            float yBefore = transform.position.y;
            walls.BeginMove();
            moving = true;
            CollisionFlags flags = controller.Move(velocity * dt);
            moving = false;

            Vector3 planar = PlanarVelocity;
            if (walls.Resolve(ref planar, config.wallSlideRetain, dt))
            {
                SetPlanarVelocity(planar);
            }

            bool blockedDown = (flags & CollisionFlags.Below) != 0 && velocity.y < 0f;
            bool blockedUp = (flags & CollisionFlags.Above) != 0 && velocity.y > 0f;
            if (blockedDown || blockedUp)
            {
                velocity.y = 0f;
                altitudeCorrection = 0f;
                heldAltitude = transform.position.y;
            }
            else if (holdingAltitude && transform.position.y - yBefore > velocity.y * dt + 0.02f)
            {
                // Slid up over something: keep the new height instead of sinking back onto it.
                heldAltitude = Mathf.Max(heldAltitude, transform.position.y);
            }

            ClampPosition();
            UpdateLean(dt);
            UpdateShadow();
            if (visualBlend != null)
            {
                visualBlend.PulseThrusters(CurrentSpeed, dt);
            }
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (moving)
            {
                walls.AddHit(hit);
            }
        }

        /// <summary>Level movement and facing. Returns extra climb from aiming, which is 0 at the default weight.</summary>
        float Fly(Vector2 moveInput, float dt)
        {
            Transform cam = ResolveCamera();
            FeelMath.CameraAxes(cam, transform, out Vector3 forward, out Vector3 right);

            Vector3 target = Vector3.zero;
            float stopping = config.airStopTime;
            float amount = moveInput.magnitude;
            if (amount > 0.0001f)
            {
                Vector2 direction = moveInput / amount;
                float ahead = direction.y >= 0f ? config.maxSpeed : config.reverseSpeed;
                float x = direction.x / Mathf.Max(0.1f, config.strafeSpeed);
                float y = direction.y / Mathf.Max(0.1f, ahead);
                float speed = amount / Mathf.Sqrt(x * x + y * y) * SpeedScale;
                target = (forward * direction.y + right * direction.x) * speed;
                stopping = config.airAccelTime;
            }

            float rate = config.maxSpeed / Mathf.Max(0.05f, stopping);
            SetPlanarVelocity(Vector3.MoveTowards(PlanarVelocity, target, rate * dt));
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(forward, Vector3.up), config.yawTurnSpeed * dt);
            return cam != null ? cam.forward.y * moveInput.y * config.maxSpeed * config.cameraAimWeight : 0f;
        }

        void UpdateHeight(float aimClimb, float dt)
        {
            float y = transform.position.y;
            float climb = (input.JumpHeld ? 1f : 0f) - (input.DescendHeld ? 1f : 0f);
            float wanted = climb * config.verticalSpeed + aimClimb;
            if (Mathf.Abs(wanted) > 0.01f)
            {
                holdingAltitude = false;
                velocity.y = Mathf.MoveTowards(velocity.y, wanted, Mathf.Max(VerticalAcceleration, verticalBrake) * dt);
                if (Mathf.Approximately(velocity.y, wanted))
                {
                    verticalBrake = 0f;
                }
            }
            else if (!holdingAltitude)
            {
                velocity.y = Mathf.MoveTowards(velocity.y, 0f, Mathf.Max(VerticalAcceleration, verticalBrake) * dt);
                if (Mathf.Abs(velocity.y) < 0.01f)
                {
                    holdingAltitude = true;
                    heldAltitude = y;
                    altitudeCorrection = 0f;
                    verticalBrake = 0f;
                }
            }

            if (holdingAltitude)
            {
                float next = Mathf.SmoothDamp(y, heldAltitude, ref altitudeCorrection, config.altitudeSmoothTime, config.altitudeMaxCorrection, dt);
                velocity.y = (next - y) / dt;
            }

            KeepClear(y, dt);
            velocity.y = Mathf.Min(velocity.y, MaxClimb(y, dt));
        }

        /// <summary>Rises smoothly over the floor and obstacles just ahead, and stops descents from hitting them.</summary>
        void KeepClear(float y, float dt)
        {
            Vector3 position = transform.position;
            float ground = SampleFloorY(position);
            Vector3 planar = PlanarVelocity;
            if (config.obstacleLookAhead > 0f && planar.sqrMagnitude > 0.25f)
            {
                ground = Mathf.Max(ground, SampleFloorY(position + planar.normalized * (controller.radius + config.obstacleLookAhead)));
            }

            float gap = ground + config.minGroundClearance - y;
            float riseTime = Mathf.Max(0.02f, config.clearanceRiseTime);
            if (gap > 0.001f)
            {
                float time = takeoffTimer > 0f ? Mathf.Max(takeoffTimer, dt) : Mathf.Max(riseTime, dt);
                velocity.y = Mathf.Max(velocity.y, Mathf.Min(gap / time, config.obstacleRiseSpeed));
                if (holdingAltitude)
                {
                    heldAltitude = Mathf.Max(heldAltitude, y + gap);
                    altitudeCorrection = 0f;
                }
            }
            else
            {
                velocity.y = Mathf.Max(velocity.y, gap / Mathf.Max(riseTime, dt));
            }

            takeoffTimer = Mathf.Max(0f, takeoffTimer - dt);
        }

        /// <summary>Climb limit from remaining headroom alone, so it feels the same at any frame rate.</summary>
        float MaxClimb(float y, float dt)
        {
            float hard = HardCeiling;
            float limit = Mathf.Lerp(config.verticalSpeed, config.ceilingMinClimb, Mathf.InverseLerp(config.ceilingSlowStart, config.softCeiling, y));
            if (y < config.ceilingSlowStart)
            {
                limit = float.MaxValue;
            }
            else if (y > config.softCeiling)
            {
                limit = config.ceilingMinClimb * (1f - Mathf.InverseLerp(config.softCeiling, hard, y));
            }

            return Mathf.Min(limit, Mathf.Max(0f, hard - y) / dt);
        }

        float HardCeiling => Mathf.Max(config.hardCeiling, config.softCeiling);

        void LimitToArena(float dt)
        {
            Vector3 position = transform.position;
            velocity.x = LimitAxis(position.x, velocity.x, dt);
            velocity.z = LimitAxis(position.z, velocity.z, dt);
        }

        float LimitAxis(float position, float axisVelocity, float dt)
        {
            float sign = Mathf.Sign(position);
            float outward = axisVelocity * sign;
            float room = Mathf.Max(0f, ArenaHalfExtent - Mathf.Abs(position));
            if (outward <= 0f || room >= config.wallSoftness)
            {
                return axisVelocity;
            }

            float limit = Mathf.Min(config.maxSpeed * room / config.wallSoftness, room / dt);
            return Mathf.Min(outward, limit) * sign;
        }

        void ClampPosition()
        {
            float limit = ArenaHalfExtent;
            Vector3 position = transform.position;
            Vector3 clamped = new Vector3(Mathf.Clamp(position.x, -limit, limit), Mathf.Min(position.y, HardCeiling), Mathf.Clamp(position.z, -limit, limit));
            if ((clamped - position).sqrMagnitude > 0.0001f)
            {
                controller.enabled = false;
                transform.position = clamped;
                controller.enabled = true;
            }
        }

        /// <summary>Highest solid surface under a point. Skips this hero and combat targets, so bots never lift the craft.</summary>
        float SampleFloorY(Vector3 position)
        {
            const float radius = 0.4f;
            Vector3 origin = position + Vector3.up * (controller.height + radius);
            int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, floorHits, 40f, ~0, QueryTriggerInteraction.Ignore);
            float floor = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = floorHits[i];
                if (hit.distance <= 0f || hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<IDamageableTarget>() != null)
                {
                    continue;
                }

                floor = Mathf.Max(floor, hit.point.y);
            }

            return floor > float.MinValue ? floor : 0f;
        }

        void UpdateLean(float dt)
        {
            if (leanRoot == null && visualBlend != null)
            {
                leanRoot = visualBlend.VehicleLeanRoot;
            }

            if (leanRoot == null)
            {
                return;
            }

            if (!leanRestCached)
            {
                leanRestPosition = leanRoot.localPosition;
                leanRestCached = true;
            }

            Vector3 local = transform.InverseTransformDirection(PlanarVelocity);
            float targetRoll = -Mathf.Clamp(local.x / Mathf.Max(0.1f, config.strafeSpeed), -1f, 1f) * config.bankRollDegrees;
            float targetPitch = Mathf.Clamp(local.z / Mathf.Max(0.1f, config.maxSpeed), -1f, 1f) * config.pitchTiltDegrees;
            float blend = FeelMath.Smooth(config.leanResponse, dt);
            leanRoll = Mathf.Lerp(leanRoll, targetRoll, blend);
            leanPitch = Mathf.Lerp(leanPitch, targetPitch, blend);
            bobPhase = Mathf.Repeat(bobPhase + config.hoverBobRate * dt, 1f);
            leanRoot.localPosition = leanRestPosition + Vector3.up * (Mathf.Sin(bobPhase * 2f * Mathf.PI) * config.hoverBobHeight);
            leanRoot.localRotation = Quaternion.Euler(leanPitch, 0f, leanRoll);
        }

        void UpdateShadow()
        {
            if (config.hoverShadowSize <= 0f)
            {
                if (shadow != null)
                {
                    shadow.gameObject.SetActive(false);
                }

                return;
            }

            if (shadow == null)
            {
                shadow = FeelVisuals.CreateBlobShadow(transform, config.hoverShadowColor);
            }

            Vector3 position = transform.position;
            float ground = SampleFloorY(position);
            float height01 = Mathf.Clamp01((position.y - ground) / HardCeiling);
            float size = config.hoverShadowSize * Mathf.Lerp(1f, config.hoverShadowMinScale, height01);
            shadow.gameObject.SetActive(true);
            shadow.localScale = new Vector3(size, 0.005f, size);
            shadow.position = new Vector3(position.x, ground + 0.03f, position.z);
        }

        void ResetLean()
        {
            leanRoll = 0f;
            leanPitch = 0f;
            if (leanRoot != null && leanRestCached)
            {
                leanRoot.localPosition = leanRestPosition;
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
