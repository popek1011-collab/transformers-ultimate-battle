using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Elevated over-the-shoulder third-person camera with smooth follow and wall-collision pullback.
    /// Uses transforms and raycasts only — no Cinemachine dependency.
    /// Robot Mode sits high and pitched down so the torso never blocks Target Dummies.
    /// Car Mode pulls into a higher chase vantage for courtyard sightlines.
    /// Air Mode uses a wider centered chase so the jet, ground, and elevated dummies stay readable.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class ThirdPersonCameraRig : MonoBehaviour
    {
        [SerializeField] Transform followTarget = null;
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] Vector3 pivotOffset = new Vector3(0f, 4.65f, 0f);
        [SerializeField] Vector3 shoulderOffset = new Vector3(0.7f, 0.95f, -6.4f);
        [SerializeField] float mouseSensitivity = 0.12f;
        [SerializeField] float gamepadSensitivity = 140f;
        [SerializeField] float defaultPitch = 22f;
        [SerializeField] float minPitch = -42f;
        [SerializeField] float maxPitch = 72f;
        [SerializeField] float followSmoothTime = 0.06f;
        [SerializeField] float collisionRadius = 0.22f;
        [SerializeField] float collisionBuffer = 0.18f;
        [SerializeField] float minDistance = 0.7f;
        [SerializeField] LayerMask collisionMask = ~0;
        [SerializeField] bool invertY = false;
        [SerializeField] ControllerAimAssist aimAssist = null;
        [SerializeField] float recoilRecoverSpeed = 9.5f;
        [SerializeField] float recoilMaxPitch = 4.5f;
        [SerializeField] Vector3 vehiclePivotOffset = new Vector3(0f, 3.45f, 0f);
        [SerializeField] Vector3 vehicleShoulderOffset = new Vector3(0f, 1.35f, -8.8f);
        [SerializeField] float vehiclePitchBias = 7f;
        [SerializeField] float robotFov = 60f;
        [SerializeField] Vector3 airPivotOffset = new Vector3(0f, 2.85f, 0f);
        [SerializeField] Vector3 airShoulderOffset = new Vector3(0f, 1.55f, -9.6f);
        [SerializeField] float airPitchBias = 4f;
        [SerializeField] float fovPunchRecover = 10f;

        float yaw;
        float pitch = 22f;
        float recoilPitch;
        float recoilYaw;
        Vector3 followVelocity;
        Vector3 currentPivot;
        Camera rigCamera;
        float vehicleFraming;
        float vehicleFramingVelocity;
        bool vehicleFramingTarget;
        float airFraming;
        float airFramingVelocity;
        bool airFramingTarget;
        float fovPunch;
        float framingSmoothTime = 0.18f;
        CharacterFormController form;
        float driveFov = 64f;
        float driveFovVelocity;
        Vector3 lookAhead;
        Vector3 lookAheadVelocity;
        float idleLookTimer;
        float trauma;
        float traumaDecay = 1f;
        float shakeDegrees;
        float shakeFrequency;
        Quaternion aimRotation = Quaternion.identity;
        bool aimReady;
        bool seesThrough;

        public Transform FollowTarget => followTarget;

        void Start()
        {
            if (followTarget == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    followTarget = player.transform;
                }
            }

            if (input == null && followTarget != null)
            {
                input = followTarget.GetComponent<PlayerInputRouter>();
            }

            if (aimAssist == null)
            {
                aimAssist = GetComponent<ControllerAimAssist>();
            }

            rigCamera = GetComponent<Camera>();
            if (rigCamera != null)
            {
                robotFov = rigCamera.fieldOfView;
            }

            pitch = defaultPitch;

            if (followTarget != null)
            {
                form = followTarget.GetComponent<CharacterFormController>();
                yaw = followTarget.eulerAngles.y;
                currentPivot = followTarget.position + pivotOffset;
            }
        }

        void LateUpdate()
        {
            if (followTarget == null)
            {
                return;
            }

            ApplyLook();
            RecoverRecoil();
            TickDriveCamera();
            TickFraming();

            Vector3 groundPivot = Vector3.Lerp(pivotOffset, vehiclePivotOffset, vehicleFraming);
            Vector3 groundShoulder = Vector3.Lerp(shoulderOffset, vehicleShoulderOffset, vehicleFraming);
            Vector3 activePivotOffset = Vector3.Lerp(groundPivot, airPivotOffset, airFraming);
            Vector3 activeShoulder = Vector3.Lerp(groundShoulder, airShoulderOffset, airFraming);
            Vector3 desiredPivot = followTarget.position + activePivotOffset + lookAhead;
            currentPivot = Vector3.SmoothDamp(currentPivot, desiredPivot, ref followVelocity, followSmoothTime);

            float groundBias = Mathf.Lerp(0f, vehiclePitchBias, vehicleFraming);
            float framedPitch = pitch + recoilPitch + Mathf.Lerp(groundBias, airPitchBias, airFraming);
            Quaternion orbit = Quaternion.Euler(framedPitch, yaw + recoilYaw, 0f);
            Vector3 desiredPosition = currentPivot + orbit * activeShoulder;
            Vector3 resolvedPosition = ResolveCollision(currentPivot, desiredPosition);

            transform.position = resolvedPosition;
            aimRotation = Quaternion.LookRotation((currentPivot + orbit * new Vector3(activeShoulder.x, activeShoulder.y, 0f)) - resolvedPosition, Vector3.up);
            aimReady = true;
            transform.rotation = aimRotation * ShakeOffset();
        }

        /// <summary>
        /// Crosshair ray without camera shake, so shake never moves a shot. Starts level with the hero while the
        /// camera looks through a bridge, so shots do not land on the bridge behind them.
        /// </summary>
        public Ray AimRay
        {
            get
            {
                Vector3 forward = (aimReady ? aimRotation : transform.rotation) * Vector3.forward;
                float skip = seesThrough ? Mathf.Max(0f, Vector3.Dot(currentPivot - transform.position, forward)) : 0f;
                return new Ray(transform.position + forward * skip, forward);
            }
        }

        /// <summary>Adds a short rumble. Strength follows the square of the remaining trauma.</summary>
        public void AddTrauma(float amount, float decayPerSecond, float maxDegrees, float frequency)
        {
            trauma = Mathf.Clamp01(trauma + Mathf.Max(0f, amount));
            traumaDecay = Mathf.Max(0.1f, decayPerSecond);
            shakeDegrees = Mathf.Max(0f, maxDegrees);
            shakeFrequency = frequency;
        }

        Quaternion ShakeOffset()
        {
            if (trauma <= 0f)
            {
                return Quaternion.identity;
            }

            float strength = trauma * trauma * shakeDegrees;
            trauma = Mathf.Max(0f, trauma - traumaDecay * Time.deltaTime);
            float t = Time.time * shakeFrequency;
            return Quaternion.Euler(
                (Mathf.PerlinNoise(t, 0.3f) * 2f - 1f) * strength,
                (Mathf.PerlinNoise(0.7f, t) * 2f - 1f) * strength,
                (Mathf.PerlinNoise(t, t + 5.1f) * 2f - 1f) * strength);
        }

        /// <summary>Speed-based view width, a small lead ahead of the car, and optional controller recentering.</summary>
        void TickDriveCamera()
        {
            Vector3 lead = Vector3.zero;
            float leadSmoothTime = 0.15f;
            bool firing = input != null && input.PrimaryFireHeld;
            if (form != null && form.TryGetDriveCamera(out DriveCameraState drive))
            {
                driveFov = Mathf.SmoothDamp(driveFov, Mathf.Lerp(drive.fovMin, drive.fovMax, drive.speed01), ref driveFovVelocity, drive.fovSmoothTime);
                if (drive.lookAheadSmoothTime > 0f)
                {
                    leadSmoothTime = drive.lookAheadSmoothTime;
                }

                if (!firing)
                {
                    lead = Vector3.ClampMagnitude(drive.planarVelocity, 1f) * (drive.lookAheadMax * drive.speed01);
                }

                TickRecenter(drive, firing);
            }
            else
            {
                idleLookTimer = 0f;
            }

            lookAhead = Vector3.SmoothDamp(lookAhead, lead, ref lookAheadVelocity, leadSmoothTime);
        }

        void TickRecenter(DriveCameraState drive, bool firing)
        {
            bool idle = drive.recenter && !GamePauseState.IsPaused && input != null && input.IsGamepadActive && !firing && input.Look.sqrMagnitude < 0.0025f;
            idleLookTimer = idle ? idleLookTimer + Time.deltaTime : 0f;
            if (idle && idleLookTimer >= drive.recenterDelay && input.Move.y > 0.3f && drive.speed01 > 0.2f)
            {
                float heading = Mathf.Atan2(drive.planarVelocity.x, drive.planarVelocity.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, heading, drive.recenterSpeed * Time.deltaTime);
            }
        }

        void ApplyLook()
        {
            if (input == null || GamePauseState.IsPaused)
            {
                return;
            }

            Vector2 look = input.Look;
            float invert = invertY ? -1f : 1f;
            float lookScale = 1f;
            if (aimAssist != null)
            {
                lookScale = aimAssist.EvaluateLookScale();
            }

            if (input.LookIsPointerDelta)
            {
                yaw += look.x * mouseSensitivity;
                pitch -= look.y * mouseSensitivity * invert;
            }
            else
            {
                yaw += look.x * gamepadSensitivity * lookScale * Time.deltaTime;
                pitch -= look.y * gamepadSensitivity * lookScale * Time.deltaTime * invert;
            }

            if (aimAssist != null)
            {
                aimAssist.ApplyMagnetism(ref yaw, ref pitch);
            }

            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        public void AddRecoil(float pitchKick, float yawJitter)
        {
            recoilPitch = Mathf.Min(recoilMaxPitch, recoilPitch + Mathf.Max(0f, pitchKick));
            recoilYaw += Random.Range(-Mathf.Abs(yawJitter), Mathf.Abs(yawJitter));
        }

        public void SetVehicleFraming(bool vehicle)
        {
            SetFormFraming(vehicle ? CharacterForm.GroundVehicle : CharacterForm.Robot);
        }

        public void SetFormFraming(CharacterForm nextForm, float smoothTime = 0.18f)
        {
            framingSmoothTime = Mathf.Max(0.01f, smoothTime);
            vehicleFramingTarget = nextForm == CharacterForm.GroundVehicle;
            airFramingTarget = nextForm == CharacterForm.AirVehicle;
        }

        public void AddFovPunch(float amount)
        {
            fovPunch = Mathf.Max(fovPunch, Mathf.Abs(amount));
        }

        void TickFraming()
        {
            float vehicleTarget = vehicleFramingTarget ? 1f : 0f;
            float airTarget = airFramingTarget ? 1f : 0f;
            vehicleFraming = Mathf.SmoothDamp(vehicleFraming, vehicleTarget, ref vehicleFramingVelocity, framingSmoothTime);
            airFraming = Mathf.SmoothDamp(airFraming, airTarget, ref airFramingVelocity, framingSmoothTime);
            fovPunch = Mathf.MoveTowards(fovPunch, 0f, fovPunchRecover * Time.deltaTime);
            if (rigCamera == null)
            {
                rigCamera = GetComponent<Camera>();
            }

            if (rigCamera != null)
            {
                rigCamera.fieldOfView = Mathf.Lerp(robotFov, driveFov, Mathf.Max(vehicleFraming, airFraming)) + fovPunch;
            }
        }

        void RecoverRecoil()
        {
            recoilPitch = Mathf.MoveTowards(recoilPitch, 0f, recoilRecoverSpeed * Time.deltaTime);
            recoilYaw = Mathf.MoveTowards(recoilYaw, 0f, recoilRecoverSpeed * Time.deltaTime);
        }

        Vector3 ResolveCollision(Vector3 pivot, Vector3 desiredPosition)
        {
            seesThrough = false;
            Vector3 toCamera = desiredPosition - pivot;
            float distance = toCamera.magnitude;
            if (distance < 0.001f)
            {
                return desiredPosition;
            }

            Vector3 direction = toCamera / distance;
            RaycastHit[] hits = Physics.SphereCastAll(pivot, collisionRadius, direction, distance, collisionMask, QueryTriggerInteraction.Ignore);
            float nearest = distance;
            float nearestSeeThrough = float.MaxValue;
            bool blocked = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                if (followTarget != null && (hit.transform == followTarget || hit.transform.IsChildOf(followTarget)))
                {
                    continue;
                }

                // In team matches the camera looks past other units instead of jumping in front of them.
                if (hit.collider.GetComponentInParent<TeamMember>() != null)
                {
                    continue;
                }

                if (hit.collider.TryGetComponent(out CameraSeeThrough cover))
                {
                    cover.Fade();
                    nearestSeeThrough = Mathf.Min(nearestSeeThrough, hit.distance);
                    continue;
                }

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    blocked = true;
                }
            }

            seesThrough = nearestSeeThrough <= nearest;
            if (blocked)
            {
                float pulled = Mathf.Max(minDistance, nearest - collisionBuffer);
                return pivot + direction * pulled;
            }

            return desiredPosition;
        }

        public void SetFollowTarget(Transform target)
        {
            followTarget = target;
            if (target != null)
            {
                input = target.GetComponent<PlayerInputRouter>();
                form = target.GetComponent<CharacterFormController>();
                lookAhead = Vector3.zero;
                lookAheadVelocity = Vector3.zero;
                currentPivot = target.position + Vector3.Lerp(pivotOffset, airPivotOffset, airFraming);
            }
        }

        public void GetLookAngles(out float currentYaw, out float currentPitch)
        {
            currentYaw = yaw;
            currentPitch = pitch;
        }

        public void SetLookAngles(float currentYaw, float currentPitch)
        {
            yaw = currentYaw;
            pitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
        }
    }
}
