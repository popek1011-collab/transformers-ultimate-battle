using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Family-friendly arcade car: camera-guided steering, punchy launch, planted grip, automatic drift on hard turns,
    /// crisp brakes, and wall sliding. Weight comes from visual suspension, never from the collider.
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

        readonly WallSlide walls = new WallSlide();
        readonly TankRam ram = new TankRam();
        readonly float[] wheelHeights = new float[4];

        CharacterController controller;
        TeamMember member;
        Vector3 planarVelocity;
        float verticalVelocity;
        float currentSpeed;
        float steerRamp;
        float steerSign;
        float driftAmount;
        bool autoDrifting;
        float groundedTimer;
        float yawRate;
        float forwardAcceleration;
        float leanRoll;
        float leanPitch;
        float terrainRoll;
        float terrainPitch;
        float bodyOffset;
        float bodyOffsetVelocity;
        Vector3 leanRestPosition;
        bool leanRestCached;
        bool moving;
        bool simulationEnabled;
        ParticleSystem dust;

        public VehicleMovementConfig Config => config;
        public Vector3 PlanarVelocity => planarVelocity;
        public float VerticalVelocity => verticalVelocity;
        public float CurrentSpeed => currentSpeed;
        public bool IsGrounded => groundedTimer > 0f;
        public bool IsDrifting => driftAmount > 0.5f;
        public bool SimulationEnabled => simulationEnabled;
        /// <summary>Team boost on driving speed. The config asset stays as tuned.</summary>
        public float SpeedScale { get; set; } = 1f;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            member = GetComponent<TeamMember>();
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
            steerRamp = 0f;
            driftAmount = 0f;
            autoDrifting = false;
            groundedTimer = 0f;
            FeelVisuals.SetRate(dust, 0f);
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
                currentSpeed = Vector3.Dot(planarVelocity, FeelMath.Flatten(transform.forward, Vector3.forward));
            }
        }

        public void SetVerticalVelocity(float velocity)
        {
            verticalVelocity = velocity;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!simulationEnabled || controller == null || input == null || config == null || dt <= 0f)
            {
                return;
            }

            Vector2 moveInput = FeelMath.ShapeStick(Vector2.ClampMagnitude(input.Move, 1f), config.moveDeadzone, input.IsGamepadActive ? config.stickExponent : 1f);
            bool grounded = controller.isGrounded || ProbeRoad();
            float speedBefore = currentSpeed;
            float yawBefore = transform.eulerAngles.y;
            SteerAndDrive(moveInput, grounded, dt);
            float fallSpeed = -verticalVelocity;
            UpdateVerticalVelocity(grounded, dt);

            bool wasGrounded = groundedTimer > 0f;
            CollisionFlags flags = MoveBody((planarVelocity + Vector3.up * verticalVelocity) * dt);
            bool landed = (flags & CollisionFlags.Below) != 0;
            if (!landed && grounded && verticalVelocity <= 0f)
            {
                landed = SnapToGround();
            }

            walls.Resolve(ref planarVelocity, config.wallSlideRetain, dt);
            currentSpeed = Vector3.Dot(planarVelocity, FeelMath.Flatten(transform.forward, Vector3.forward));

            if (landed && verticalVelocity < 0f)
            {
                if (!wasGrounded)
                {
                    bodyOffsetVelocity -= Mathf.Clamp(fallSpeed, 0f, 30f) * config.landingCompression;
                }

                verticalVelocity = config.groundedStickForce;
            }
            else if (!landed && grounded && verticalVelocity < 0f)
            {
                // Driving off a real ledge: drop the stick force so the car arcs instead of slamming down.
                verticalVelocity = Mathf.Max(verticalVelocity, -2f);
            }

            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            {
                verticalVelocity = 0f;
            }

            groundedTimer = landed ? Mathf.Max(config.groundCoyoteTime, 0.001f) : Mathf.Max(0f, groundedTimer - dt);
            yawRate = Mathf.DeltaAngle(yawBefore, transform.eulerAngles.y) / dt;
            forwardAcceleration = (currentSpeed - speedBefore) / dt;
            UpdateBody(dt);
            UpdateDust(moveInput);
            if (visualBlend != null && !visualBlend.IsBlending)
            {
                visualBlend.SpinWheels(currentSpeed, dt);
            }
        }

        CollisionFlags MoveBody(Vector3 motion)
        {
            walls.BeginMove();
            moving = true;
            CollisionFlags flags = controller.Move(motion);
            moving = false;
            return flags;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (moving && !ram.TryRam(member, config, hit, planarVelocity))
            {
                walls.AddHit(hit);
            }
        }

        void SteerAndDrive(Vector2 moveInput, bool grounded, float dt)
        {
            FeelMath.CameraAxes(ResolveCamera(), transform, out Vector3 camForward, out Vector3 camRight);
            Vector3 wish = Vector3.ClampMagnitude(camForward * moveInput.y + camRight * moveInput.x, 1f);
            Vector3 forward = FeelMath.Flatten(transform.forward, Vector3.forward);
            float topSpeed = config.TopSpeed * SpeedScale;
            float speed = planarVelocity.magnitude;
            bool hasInput = wish.sqrMagnitude > 0.0001f;
            float headingError = hasInput ? Vector3.SignedAngle(forward, wish, Vector3.up) : 0f;
            bool reversing = hasInput && moveInput.y < -0.35f && Mathf.Abs(headingError) >= config.reverseEngageAngle && currentSpeed <= config.reverseEngageSpeed;
            bool braking = hasInput && !reversing && WantsBrake(moveInput, headingError);
            float throttle = reversing ? -Mathf.Clamp01(-moveInput.y) : (hasInput && !braking ? wish.magnitude : 0f);

            // Tracks: nearly stopped, the hull turns on the spot first and then drives off.
            bool pivoting = config.pivotTurnSpeed > 0f && grounded && throttle > 0f && speed < config.pivotMaxSpeed;
            if (pivoting && Mathf.Abs(headingError) > config.pivotDriveAngle)
            {
                throttle = 0f;
            }

            bool drifting = WantsDrift(headingError, throttle, speed, grounded);
            driftAmount = drifting ? 1f : Mathf.MoveTowards(driftAmount, 0f, dt / Mathf.Max(0.01f, config.driftRecoverTime));

            // Pulling straight back brakes in a line, so the car reverses instead of spinning around.
            bool brakingStraight = braking && Mathf.Abs(headingError) >= config.reverseEngageAngle;
            if (hasInput && !reversing && !brakingStraight)
            {
                Turn(headingError, speed / Mathf.Max(0.1f, topSpeed), grounded, pivoting, dt);
                forward = FeelMath.Flatten(transform.forward, Vector3.forward);
            }
            else
            {
                steerRamp = 0f;
            }

            if (!grounded)
            {
                // Airborne: keep momentum, with only a light nudge from the stick.
                if (hasInput)
                {
                    float nudge = topSpeed / Mathf.Max(0.05f, config.accelTime) * config.airControl;
                    planarVelocity = Vector3.MoveTowards(planarVelocity, wish * Mathf.Max(topSpeed, speed), nudge * dt);
                }

                currentSpeed = Vector3.Dot(planarVelocity, forward);
                return;
            }

            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float along = Vector3.Dot(planarVelocity, forward);
            float lateral = Vector3.Dot(planarVelocity, right);
            float grip = Mathf.Lerp(config.lateralGrip, config.driftGrip, driftAmount);
            float gripped = Mathf.MoveTowards(lateral, 0f, grip * dt);
            if (throttle > 0f && along > 0f)
            {
                // Grip steers momentum instead of eating it, so corners never cost speed by themselves.
                along = Mathf.Sqrt(Mathf.Max(0f, along * along + lateral * lateral - gripped * gripped));
            }

            float target = 0f;
            float rate = topSpeed / Mathf.Max(0.05f, braking ? config.brakeTime : config.coastTime);
            if (throttle > 0f)
            {
                float slip = speed > 0.1f ? Mathf.Clamp01(Mathf.Abs(gripped) / speed) : 0f;
                float total = topSpeed * throttle * Mathf.Lerp(1f, config.driftSpeedKeep, slip * driftAmount);
                target = Mathf.Sqrt(Mathf.Max(0f, total * total - gripped * gripped));
                if (LedgeAhead(forward, along))
                {
                    target = Mathf.Min(target, config.ledgeGuardSpeed);
                    rate = topSpeed / Mathf.Max(0.05f, config.brakeTime);
                }

                if (along < target)
                {
                    rate = topSpeed / Mathf.Max(0.05f, config.accelTime) * Mathf.Max(0.05f, config.accelCurve.Evaluate(Mathf.Clamp01(Mathf.Abs(along) / topSpeed)));
                }
            }
            else if (throttle < 0f)
            {
                target = config.reverseSpeed * SpeedScale * throttle;
                rate = topSpeed / Mathf.Max(0.05f, along > 0f ? config.brakeTime : config.accelTime);
            }

            along = Mathf.MoveTowards(along, target, rate * dt);
            planarVelocity = forward * along + right * gripped;
            currentSpeed = along;
        }

        /// <summary>Only pulling back close to straight behind the car brakes. Back diagonals are hard turns.</summary>
        bool WantsBrake(Vector2 moveInput, float headingError)
        {
            return moveInput.y < -0.35f && Mathf.Abs(headingError) >= config.brakeInputAngle && currentSpeed > config.reverseEngageSpeed;
        }

        bool WantsDrift(float headingError, float throttle, float speed, bool grounded)
        {
            float angle = Mathf.Abs(headingError);
            if (!config.driftEnabled || !grounded || throttle <= 0f)
            {
                autoDrifting = false;
                return false;
            }

            // Starts on a sharp angle and ends on a shallow one, so it never flickers in between.
            bool fastEnough = speed >= config.driftMinSpeed;
            bool sharpEnough = autoDrifting ? angle > Mathf.Min(config.autoDriftExitAngle, config.autoDriftAngle) : fastEnough && angle >= config.autoDriftAngle;
            autoDrifting = config.driftMode != DriftMode.Button && sharpEnough;
            bool held = config.driftMode != DriftMode.Automatic && input.DescendHeld && fastEnough && (driftAmount > 0f || angle > 4f);
            return autoDrifting || held;
        }

        void Turn(float headingError, float speed01, bool grounded, bool pivoting, float dt)
        {
            float turnRate = config.airYawDegrees;
            if (grounded)
            {
                float fade = Mathf.Clamp01(config.turnFadeCurve.Evaluate(Mathf.Clamp01(speed01)));
                turnRate = config.turnSpeedDegrees * Mathf.Lerp(1f, config.highSpeedTurnScale, fade) * Mathf.Lerp(1f, config.driftTurnMultiplier, driftAmount);
            }

            if (pivoting)
            {
                turnRate = config.pivotTurnSpeed;
            }

            float sign = Mathf.Sign(headingError);
            if (sign != steerSign || Mathf.Abs(headingError) < 0.5f)
            {
                steerRamp = 0f;
                steerSign = sign;
            }

            bool ramped = !input.IsGamepadActive && config.steerResponse > 0f;
            steerRamp = ramped ? Mathf.MoveTowards(steerRamp, 1f, dt / config.steerResponse) : 1f;
            float maxStep = turnRate * steerRamp * dt;
            transform.Rotate(0f, Mathf.Clamp(headingError, -maxStep, maxStep), 0f, Space.World);
        }

        bool LedgeAhead(Vector3 forward, float speed)
        {
            if (!config.LedgeGuardActive || speed <= 0f)
            {
                return false;
            }

            Vector3 origin = transform.position + forward * (controller.radius + config.ledgeGuardProbe) + Vector3.up * 0.8f;
            return !Physics.Raycast(origin, Vector3.down, 0.8f + config.ledgeGuardDrop, ~0, QueryTriggerInteraction.Ignore);
        }

        void UpdateVerticalVelocity(bool grounded, float dt)
        {
            if (grounded && verticalVelocity <= 0f)
            {
                verticalVelocity = config.groundedStickForce;
                return;
            }

            verticalVelocity += (config.gravity - Mathf.Abs(config.downforce)) * dt;
        }

        /// <summary>Follows small bumps and slope crests. Anything deeper counts as a real ledge.</summary>
        bool SnapToGround()
        {
            float radius = controller.radius * 0.8f;
            Vector3 origin = transform.position + Vector3.up * (radius + 0.1f);
            if (!Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, 0.1f + config.groundSnapDistance, ~0, QueryTriggerInteraction.Ignore)
                || Vector3.Angle(hit.normal, Vector3.up) > controller.slopeLimit)
            {
                return false;
            }

            return (controller.Move(Vector3.down * (hit.distance + 0.02f)) & CollisionFlags.Below) != 0;
        }

        bool ProbeRoad()
        {
            if (controller == null || config == null)
            {
                return false;
            }

            float probe = Mathf.Max(0.08f, config.groundProbeDistance);
            Vector3 origin = transform.position + Vector3.up * (controller.radius + 0.08f);
            float radius = Mathf.Max(0.12f, controller.radius * 0.55f);
            if (!Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, probe + controller.radius, ~0, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            return hit.collider != null && hit.transform != transform && !hit.transform.IsChildOf(transform);
        }

        /// <summary>Tilts and bounces the visible car only. The collider stays upright and simple.</summary>
        void UpdateBody(float dt)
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

            float topSpeed = Mathf.Max(0.1f, config.maxSpeed);
            float corner = Mathf.Clamp(yawRate / config.turnSpeedDegrees * (currentSpeed / topSpeed), -1f, 1f);
            float surge = Mathf.Clamp(forwardAcceleration * config.accelTime / topSpeed, -1f, 1f);
            float blend = FeelMath.Smooth(config.leanResponse, dt);
            leanRoll = Mathf.Lerp(leanRoll, corner * config.bodyRollDegrees, blend);
            leanPitch = Mathf.Lerp(leanPitch, -surge * config.bodyPitchDegrees, blend);

            SampleTerrain(out float pitch, out float roll, out float ride);
            terrainPitch = Mathf.Lerp(terrainPitch, pitch, blend);
            terrainRoll = Mathf.Lerp(terrainRoll, roll, blend);

            float depth = config.suspensionDepth;
            float omega = 2f * Mathf.PI * config.suspensionFrequency;
            for (float left = dt; left > 0f; left -= 0.008f)
            {
                float step = Mathf.Min(left, 0.008f);
                bodyOffsetVelocity += (-omega * omega * (bodyOffset - ride) - 2f * config.suspensionDamping * omega * bodyOffsetVelocity) * step;
                bodyOffset += bodyOffsetVelocity * step;
            }

            if (Mathf.Abs(bodyOffset) > depth)
            {
                bodyOffset = Mathf.Clamp(bodyOffset, -depth, depth);
                bodyOffsetVelocity = 0f;
            }

            leanRoot.localPosition = leanRestPosition + Vector3.up * bodyOffset;
            leanRoot.localRotation = Quaternion.Euler(terrainPitch, 0f, terrainRoll) * Quaternion.Euler(leanPitch, 0f, leanRoll);
            if (visualBlend != null && !visualBlend.IsBlending)
            {
                for (int i = 0; i < wheelHeights.Length; i++)
                {
                    visualBlend.SetWheelOffset(i, Mathf.Clamp(wheelHeights[i] - bodyOffset, -depth, depth));
                }
            }
        }

        /// <summary>Casts down at each wheel, then splits the result into body tilt and per-wheel travel.</summary>
        void SampleTerrain(out float pitch, out float roll, out float ride)
        {
            pitch = 0f;
            roll = 0f;
            ride = 0f;
            int count = visualBlend != null ? Mathf.Min(visualBlend.WheelCount, wheelHeights.Length) : 0;
            for (int i = 0; i < wheelHeights.Length; i++)
            {
                wheelHeights[i] = 0f;
            }

            if (count < 4 || groundedTimer <= 0f)
            {
                return;
            }

            float front = 0f, rear = 0f, left = 0f, right = 0f, length = 0f, width = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector3 rest = visualBlend.WheelRestPosition(i);
                Vector3 origin = transform.TransformPoint(new Vector3(rest.x, 0.9f, rest.z));
                float height = 0f;
                if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 2.2f, ~0, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(transform) && hit.normal.y > 0.5f)
                {
                    height = Mathf.Clamp(hit.point.y - transform.position.y, -1.2f, 0.8f);
                }

                wheelHeights[i] = height;
                front += rest.z > 0f ? height * 0.5f : 0f;
                rear += rest.z > 0f ? 0f : height * 0.5f;
                right += rest.x > 0f ? height * 0.5f : 0f;
                left += rest.x > 0f ? 0f : height * 0.5f;
                length += Mathf.Abs(rest.z) * 0.5f;
                width += Mathf.Abs(rest.x) * 0.5f;
            }

            float limit = config.maxTerrainTilt;
            pitch = Mathf.Clamp(-Mathf.Atan2(front - rear, Mathf.Max(0.1f, length)) * Mathf.Rad2Deg, -limit, limit);
            roll = Mathf.Clamp(Mathf.Atan2(right - left, Mathf.Max(0.1f, width)) * Mathf.Rad2Deg, -limit, limit);
            float mean = (front + rear) * 0.5f;
            ride = Mathf.Clamp(mean, -config.suspensionDepth, config.suspensionDepth);
            for (int i = 0; i < count; i++)
            {
                Vector3 rest = visualBlend.WheelRestPosition(i);
                float plane = mean + (front - rear) * rest.z / Mathf.Max(0.1f, length) + (right - left) * rest.x / Mathf.Max(0.1f, width);
                wheelHeights[i] = wheelHeights[i] - plane + ride;
            }
        }

        void UpdateDust(Vector2 moveInput)
        {
            if (config.dustRate <= 0f)
            {
                FeelVisuals.SetRate(dust, 0f);
                return;
            }

            if (dust == null)
            {
                dust = FeelVisuals.CreateDust(transform, new Vector3(0f, 0.15f, -1.4f), config.dustColor);
            }

            float speed01 = Mathf.Clamp01(planarVelocity.magnitude / Mathf.Max(0.1f, config.maxSpeed));
            bool hardStop = moveInput.y < -0.35f && currentSpeed > config.reverseEngageSpeed;
            float boost = 1f + driftAmount * 1.5f + (hardStop ? 1f : 0f);
            FeelVisuals.SetRate(dust, groundedTimer > 0f && speed01 > 0.15f ? config.dustRate * speed01 * boost : 0f);
        }

        void ResetLean()
        {
            leanRoll = 0f;
            leanPitch = 0f;
            terrainRoll = 0f;
            terrainPitch = 0f;
            bodyOffset = 0f;
            bodyOffsetVelocity = 0f;
            if (leanRoot != null && leanRestCached)
            {
                leanRoot.localPosition = leanRestPosition;
                leanRoot.localRotation = Quaternion.identity;
            }
        }

        Transform ResolveCamera()
        {
            return cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
        }
    }
}
