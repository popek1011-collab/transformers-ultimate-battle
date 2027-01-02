using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Instant Robot <-> single alt-mode toggle. Zero cooldown, zero energy, spam-safe.
    /// Torque uses GroundVehicle; Kestrel uses AirVehicle. Never both alt-modes on one character.
    /// </summary>
    [DefaultExecutionOrder(40)]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputRouter))]
    [RequireComponent(typeof(BasicLocomotion))]
    public sealed class CharacterFormController : MonoBehaviour
    {
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] BasicLocomotion locomotion = null;
        [SerializeField] GroundVehicleController vehicle = null;
        [SerializeField] AirVehicleController airVehicle = null;
        [SerializeField] RobotWeaponController weapon = null;
        [SerializeField] TransformVisualBlend visualBlend = null;
        [SerializeField] ThirdPersonCameraRig cameraRig = null;
        [SerializeField] VehicleMovementConfig vehicleConfig = null;
        [SerializeField] AirFlightConfig flightConfig = null;
        [SerializeField] AltModeKind allowedAltMode = AltModeKind.GroundVehicle;
        [SerializeField] string characterDisplayName = "Torque";
        [SerializeField] string characterRoleLabel = "Ground";
        const int MaxClearanceHits = 24;
        const float ClearanceSkin = 0.12f;
        const float RoofDropStep = 0.25f;

        static readonly TransformFeelSettings FallbackFeel = new TransformFeelSettings();

        readonly Collider[] clearanceHits = new Collider[MaxClearanceHits];

        CharacterController controller;
        RobotMeleeController melee;
        VehicleMovementConfig rosterVehicleConfig;
        AirFlightConfig rosterFlightConfig;
        float rosterBlendTime;
        bool transformQueued;
        CharacterForm currentForm = CharacterForm.Robot;
        bool subscribed;

        public CharacterForm CurrentForm => currentForm;
        public AltModeKind AllowedAltMode => allowedAltMode;
        public bool IsRobot => currentForm == CharacterForm.Robot;
        public bool IsVehicle => currentForm == CharacterForm.GroundVehicle;
        public bool IsGroundVehicle => currentForm == CharacterForm.GroundVehicle;
        public bool IsAirVehicle => currentForm == CharacterForm.AirVehicle;
        public bool IsAltMode => currentForm != CharacterForm.Robot;
        public bool IsTransforming => visualBlend != null && visualBlend.IsBlending;
        public TransformFeelSettings Feel
        {
            get
            {
                TransformFeelSettings feel = allowedAltMode == AltModeKind.AirVehicle
                    ? (flightConfig != null ? flightConfig.transformFeel : null)
                    : (vehicleConfig != null ? vehicleConfig.transformFeel : null);
                return feel ?? FallbackFeel;
            }
        }

        public Vector3 PlanarVelocity => CapturePlanarVelocity();
        public string CharacterDisplayName => string.IsNullOrEmpty(characterDisplayName) ? gameObject.name : characterDisplayName;
        public string CharacterRoleLabel => string.IsNullOrEmpty(characterRoleLabel)
            ? (allowedAltMode == AltModeKind.AirVehicle ? "Air" : "Ground")
            : characterRoleLabel;
        public string CharacterHudLabel => "Character: " + CharacterDisplayName + " (" + CharacterRoleLabel + ")";
        public string FormHudLabel
        {
            get
            {
                if (currentForm == CharacterForm.AirVehicle)
                {
                    return "Form: Air";
                }

                if (currentForm == CharacterForm.GroundVehicle)
                {
                    return "Form: Vehicle";
                }

                return "Form: Robot";
            }
        }

        public event Action<CharacterForm> FormChanged;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (input == null)
            {
                input = GetComponent<PlayerInputRouter>();
            }

            if (locomotion == null)
            {
                locomotion = GetComponent<BasicLocomotion>();
            }

            if (weapon == null)
            {
                weapon = GetComponent<RobotWeaponController>();
            }

            melee = GetComponent<RobotMeleeController>();
            EnsureRuntimeCompanions();
            ApplyFormImmediate(CharacterForm.Robot, false);
        }

        void OnEnable()
        {
            Subscribe();
        }

        void Start()
        {
            ResolveCameraRig();
            ApplyPresentation(false);
        }

        void Update()
        {
            if (transformQueued)
            {
                if (input == null || !input.GameplayEnabled)
                {
                    transformQueued = false;
                }
                else if (melee == null || !melee.HoldsTransform)
                {
                    ToggleForm();
                }
            }

            // A fresh press cancels the transform; Fire already held keeps shooting into the new form.
            // Melee does the same from RobotMeleeController, which also covers settled alt-modes.
            if (input != null && input.PrimaryFirePressedThisFrame && IsTransforming)
            {
                CancelIntoRobot();
                if (weapon != null)
                {
                    weapon.BufferFire();
                }
            }
        }

        void OnDisable()
        {
            Unsubscribe();
        }

        void OnDestroy()
        {
            Destroy(rosterVehicleConfig);
            Destroy(rosterFlightConfig);
        }

        /// <summary>
        /// Turns this hero into one of the roster characters for a match: name, size, and alt-mode speed. Works on copies
        /// of the tuning assets made for this match, so the assets never change. Heroes that keep their own tuning
        /// only get a copy if their height was changed.
        /// </summary>
        public void ApplyRoster(SquadCharacterConfig character, RosterEntry entry, float blendTime)
        {
            characterDisplayName = character.displayName;
            characterRoleLabel = character.role.ToString();
            rosterBlendTime = blendTime;
            GetColliderShape(CharacterForm.Robot, out float height, out _, out _, out _);
            if (!entry.keepHeroTuning || Mathf.Abs(height - entry.robotHeight) > 0.01f)
            {
                if (allowedAltMode == AltModeKind.AirVehicle)
                {
                    CopyFlightConfig(character, entry);
                }
                else
                {
                    CopyVehicleConfig(character, entry);
                }
            }

            ApplyCollider(currentForm);
        }

        void CopyVehicleConfig(SquadCharacterConfig character, RosterEntry entry)
        {
            Destroy(rosterVehicleConfig);
            rosterVehicleConfig = Instantiate(vehicleConfig);
            rosterVehicleConfig.name = character.displayName + "_Vehicle (this match)";
            rosterVehicleConfig.robotColliderHeight = entry.robotHeight;
            rosterVehicleConfig.robotColliderCenter = new Vector3(0f, entry.robotHeight * 0.5f, 0f);
            if (!entry.keepHeroTuning)
            {
                rosterVehicleConfig.robotColliderRadius = character.robotRadius;
                rosterVehicleConfig.colliderHeight = character.altHeight;
                rosterVehicleConfig.colliderRadius = character.altRadius;
                rosterVehicleConfig.maxSpeed = character.altSpeed;
            }

            vehicleConfig = rosterVehicleConfig;
            vehicle.Bind(input, vehicleConfig, visualBlend);
        }

        void CopyFlightConfig(SquadCharacterConfig character, RosterEntry entry)
        {
            Destroy(rosterFlightConfig);
            rosterFlightConfig = Instantiate(flightConfig);
            rosterFlightConfig.name = character.displayName + "_Flight (this match)";
            rosterFlightConfig.robotColliderHeight = entry.robotHeight;
            rosterFlightConfig.robotColliderCenter = new Vector3(0f, entry.robotHeight * 0.5f, 0f);
            if (!entry.keepHeroTuning)
            {
                float share = character.altSpeed / Mathf.Max(0.1f, flightConfig.maxSpeed);
                rosterFlightConfig.robotColliderRadius = character.robotRadius;
                rosterFlightConfig.colliderHeight = character.altHeight;
                rosterFlightConfig.colliderRadius = character.altRadius;
                rosterFlightConfig.maxSpeed = character.altSpeed;
                rosterFlightConfig.strafeSpeed *= share;
                rosterFlightConfig.reverseSpeed *= share;
            }

            flightConfig = rosterFlightConfig;
            airVehicle.Bind(input, flightConfig, visualBlend);
        }

        void Subscribe()
        {
            if (subscribed || input == null)
            {
                return;
            }

            input.TransformPerformed += OnTransformPerformed;
            subscribed = true;
        }

        void Unsubscribe()
        {
            if (!subscribed || input == null)
            {
                return;
            }

            input.TransformPerformed -= OnTransformPerformed;
            subscribed = false;
        }

        void OnTransformPerformed()
        {
            if (input != null && !input.GameplayEnabled)
            {
                return;
            }

            if (melee != null && melee.HoldsTransform)
            {
                // Mid-swing: transform the moment the hit window closes. The press is never dropped.
                transformQueued = true;
                return;
            }

            ToggleForm();
        }

        public void ToggleForm()
        {
            CharacterForm next = currentForm == CharacterForm.Robot
                ? AllowedAltForm()
                : CharacterForm.Robot;
            SetForm(next);
        }

        public void SetForm(CharacterForm next)
        {
            if (next == currentForm)
            {
                return;
            }

            if (next != CharacterForm.Robot && next != AllowedAltForm())
            {
                next = AllowedAltForm();
            }

            transformQueued = false;
            Vector3 planar = CapturePlanarVelocity() * Feel.momentumKeep;
            float vertical = CaptureVerticalVelocity();
            currentForm = next;
            if (next == CharacterForm.Robot && Feel.transformClearanceCheck)
            {
                MoveToRobotClearance();
            }

            ApplyCollider(next);
            StabilizeCollider();
            HandoffMotion(next, planar, vertical);
            ApplySimulationOwners(next);
            if (visualBlend != null)
            {
                visualBlend.PlayTo(next, rosterBlendTime > 0f ? rosterBlendTime : Feel.visualBlendTime);
            }

            ApplyPresentation(true);
            FormChanged?.Invoke(currentForm);
        }

        /// <summary>
        /// Transform-to-attack cancel: lands in Robot Mode at once and skips the rest of the animation.
        /// Momentum carries over; there is no cost, cooldown, or invincibility.
        /// </summary>
        public void CancelIntoRobot()
        {
            if (currentForm == CharacterForm.Robot && !IsTransforming)
            {
                return;
            }

            SetForm(CharacterForm.Robot);
            if (visualBlend != null)
            {
                visualBlend.SnapTo(CharacterForm.Robot);
            }
        }

        public void ForceRobotGrounded(Vector3 worldPosition, Quaternion worldRotation)
        {
            if (controller != null)
            {
                controller.enabled = false;
            }

            transform.SetPositionAndRotation(worldPosition, worldRotation);
            if (controller != null)
            {
                controller.enabled = true;
            }

            ApplyFormImmediate(CharacterForm.Robot, true);
            if (locomotion != null)
            {
                locomotion.SetPlanarVelocity(Vector3.zero);
                locomotion.SetVerticalVelocity(-2f);
            }
        }

        CharacterForm AllowedAltForm()
        {
            return allowedAltMode == AltModeKind.AirVehicle ? CharacterForm.AirVehicle : CharacterForm.GroundVehicle;
        }

        void ApplyFormImmediate(CharacterForm form, bool notify)
        {
            currentForm = form;
            ApplyCollider(form);
            ApplySimulationOwners(form);
            if (visualBlend != null)
            {
                visualBlend.SnapTo(form);
            }

            ApplyPresentation(false);
            if (notify)
            {
                FormChanged?.Invoke(currentForm);
            }
        }

        void EnsureRuntimeCompanions()
        {
            if (visualBlend == null)
            {
                visualBlend = GetComponent<TransformVisualBlend>();
            }

            if (visualBlend == null)
            {
                visualBlend = gameObject.AddComponent<TransformVisualBlend>();
            }

            visualBlend.SetAltMode(allowedAltMode);

            if (allowedAltMode == AltModeKind.AirVehicle)
            {
                if (airVehicle == null)
                {
                    airVehicle = GetComponent<AirVehicleController>();
                }

                if (airVehicle == null)
                {
                    airVehicle = gameObject.AddComponent<AirVehicleController>();
                }

                if (flightConfig == null)
                {
                    flightConfig = airVehicle.Config;
                }

                if (flightConfig == null)
                {
                    flightConfig = ScriptableObject.CreateInstance<AirFlightConfig>();
                }

                airVehicle.Bind(input, flightConfig, visualBlend);
                visualBlend.BindAir(airVehicle);
                if (vehicle != null)
                {
                    vehicle.SetSimulationEnabled(false);
                }
            }
            else
            {
                if (vehicle == null)
                {
                    vehicle = GetComponent<GroundVehicleController>();
                }

                if (vehicle == null)
                {
                    vehicle = gameObject.AddComponent<GroundVehicleController>();
                }

                if (vehicleConfig == null)
                {
                    vehicleConfig = vehicle.Config;
                }

                if (vehicleConfig == null)
                {
                    vehicleConfig = ScriptableObject.CreateInstance<VehicleMovementConfig>();
                }

                vehicle.Bind(input, vehicleConfig, visualBlend);
                visualBlend.Bind(vehicle);
            }
        }

        void ResolveCameraRig()
        {
            if (cameraRig != null)
            {
                return;
            }

            if (Camera.main != null)
            {
                cameraRig = Camera.main.GetComponent<ThirdPersonCameraRig>();
            }
        }

        public void BindCameraRig(ThirdPersonCameraRig rig)
        {
            cameraRig = rig;
            ApplyPresentation(false);
        }

        Vector3 CapturePlanarVelocity()
        {
            if (currentForm == CharacterForm.GroundVehicle && vehicle != null)
            {
                return vehicle.PlanarVelocity;
            }

            if (currentForm == CharacterForm.AirVehicle && airVehicle != null)
            {
                return airVehicle.PlanarVelocity;
            }

            return locomotion != null ? locomotion.PlanarVelocity : Vector3.zero;
        }

        float CaptureVerticalVelocity()
        {
            if (currentForm == CharacterForm.GroundVehicle && vehicle != null)
            {
                return vehicle.VerticalVelocity;
            }

            if (currentForm == CharacterForm.AirVehicle && airVehicle != null)
            {
                return airVehicle.VerticalVelocity;
            }

            return locomotion != null ? locomotion.VerticalVelocity : 0f;
        }

        void HandoffMotion(CharacterForm next, Vector3 planar, float vertical)
        {
            planar.y = 0f;
            if (next == CharacterForm.GroundVehicle)
            {
                if (vehicle != null)
                {
                    vehicle.SetPlanarVelocity(planar);
                    vehicle.SetVerticalVelocity(vertical);
                }
            }
            else if (next == CharacterForm.AirVehicle)
            {
                if (airVehicle != null)
                {
                    airVehicle.SetWorldVelocity(planar + Vector3.up * vertical);
                    airVehicle.BeginTakeoff();
                }
            }
            else if (locomotion != null)
            {
                locomotion.SetPlanarVelocity(planar);
                locomotion.SetVerticalVelocity(vertical);
                locomotion.BeginOverspeed(Feel.overspeedDecayTime, Feel.overspeedTurnRate);
            }
        }

        /// <summary>Camera feedback for the current alt-mode. False in Robot Mode.</summary>
        public bool TryGetDriveCamera(out DriveCameraState state)
        {
            state = default;
            CameraRecenterSettings recenter;
            if (currentForm == CharacterForm.GroundVehicle && vehicle != null && vehicleConfig != null)
            {
                state.planarVelocity = vehicle.PlanarVelocity;
                state.speed01 = state.planarVelocity.magnitude / Mathf.Max(0.1f, vehicleConfig.maxSpeed);
                state.fovMin = vehicleConfig.vehicleFovMin;
                state.fovMax = vehicleConfig.vehicleFovMax;
                state.fovSmoothTime = vehicleConfig.fovSmoothTime;
                state.lookAheadMax = vehicleConfig.lookAheadMax;
                state.lookAheadSmoothTime = vehicleConfig.lookAheadSmoothTime;
                state.recenter = vehicleConfig.kidAssist;
                recenter = vehicleConfig.cameraRecenter;
            }
            else if (currentForm == CharacterForm.AirVehicle && airVehicle != null && flightConfig != null)
            {
                state.planarVelocity = airVehicle.PlanarVelocity;
                state.speed01 = state.planarVelocity.magnitude / Mathf.Max(0.1f, flightConfig.maxSpeed);
                state.fovMin = flightConfig.airFovMin;
                state.fovMax = flightConfig.airFovMax;
                state.fovSmoothTime = flightConfig.fovSmoothTime;
                recenter = flightConfig.cameraRecenter;
            }
            else
            {
                return false;
            }

            state.speed01 = Mathf.Clamp01(state.speed01);
            state.recenter |= recenter.enabled;
            state.recenterDelay = recenter.delay;
            state.recenterSpeed = recenter.degreesPerSecond;
            return true;
        }

        /// <summary>
        /// Robot Mode is much taller than either alt-mode. If it would grow into something, step to the nearest free spot.
        /// Transforming is always allowed: with no free spot nearby, the hero stays put.
        /// </summary>
        void MoveToRobotClearance()
        {
            if (controller == null)
            {
                return;
            }

            Vector3 start = transform.position;
            if (RobotFits(start))
            {
                return;
            }

            float reach = Feel.transformClearanceRadius;
            for (int ring = 1; ring <= 4; ring++)
            {
                float distance = reach * ring / 4f;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 direction = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                    if (TryClearance(start, direction * distance))
                    {
                        return;
                    }
                }

                // Down helps under a roof while hovering; up helps on uneven ground.
                if (TryClearance(start, Vector3.down * distance) || TryClearance(start, Vector3.up * distance))
                {
                    return;
                }
            }

            // Hovering right under a bridge: the tall robot unfolds downward instead of sticking through it.
            GetColliderShape(CharacterForm.Robot, out float robotHeight, out _, out _, out _);
            for (float drop = reach + RoofDropStep; drop <= robotHeight; drop += RoofDropStep)
            {
                if (TryClearance(start, Vector3.down * drop))
                {
                    return;
                }
            }
        }

        bool TryClearance(Vector3 start, Vector3 offset)
        {
            // The small alt-mode body must be able to travel there, so a hero never pops through a wall.
            Vector3 chest = start + controller.center;
            if (Physics.Linecast(chest, chest + offset, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
            {
                return false;
            }

            if (!RobotFits(start + offset))
            {
                return false;
            }

            controller.enabled = false;
            transform.position = start + offset;
            controller.enabled = true;
            return true;
        }

        bool RobotFits(Vector3 position)
        {
            GetColliderShape(CharacterForm.Robot, out float height, out float radius, out Vector3 center, out _);
            float inner = radius * 0.92f;
            Vector3 middle = position + center;
            float half = Mathf.Max(0f, height * 0.5f - inner - ClearanceSkin);
            int count = Physics.OverlapCapsuleNonAlloc(middle + Vector3.down * half, middle + Vector3.up * half, inner, clearanceHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!clearanceHits[i].transform.IsChildOf(transform))
                {
                    return false;
                }
            }

            return true;
        }

        void ApplySimulationOwners(CharacterForm form)
        {
            bool robot = form == CharacterForm.Robot;
            if (locomotion != null)
            {
                locomotion.SetSimulationEnabled(robot);
            }

            if (vehicle != null)
            {
                vehicle.SetSimulationEnabled(form == CharacterForm.GroundVehicle);
            }

            if (airVehicle != null)
            {
                airVehicle.SetSimulationEnabled(form == CharacterForm.AirVehicle);
            }

            if (weapon != null)
            {
                weapon.SetCombatEnabled(true);
                weapon.HandleFormChanged(form);
            }
        }

        void ApplyCollider(CharacterForm form)
        {
            if (controller == null)
            {
                return;
            }

            GetColliderShape(form, out float height, out float radius, out Vector3 center, out float step);
            controller.height = height;
            controller.radius = radius;
            controller.center = center;
            controller.stepOffset = Mathf.Min(step, height - 0.02f);
        }

        void GetColliderShape(CharacterForm form, out float height, out float radius, out Vector3 center, out float step)
        {
            if (form == CharacterForm.GroundVehicle)
            {
                VehicleMovementConfig config = vehicleConfig;
                height = config != null ? config.colliderHeight : 1.48f;
                radius = config != null ? config.colliderRadius : 0.92f;
                center = new Vector3(0f, height * 0.5f, 0f);
                step = 0.38f;
            }
            else if (form == CharacterForm.AirVehicle)
            {
                AirFlightConfig config = flightConfig;
                height = config != null ? config.colliderHeight : 1.35f;
                radius = config != null ? config.colliderRadius : 1.05f;
                center = new Vector3(0f, height * 0.5f, 0f);
                step = 0.2f;
            }
            else if (allowedAltMode == AltModeKind.AirVehicle)
            {
                AirFlightConfig config = flightConfig;
                height = config != null ? config.robotColliderHeight : 4.4f;
                radius = config != null ? config.robotColliderRadius : 0.68f;
                center = config != null ? config.robotColliderCenter : new Vector3(0f, 2.2f, 0f);
                step = 0.4f;
            }
            else
            {
                VehicleMovementConfig config = vehicleConfig;
                height = config != null ? config.robotColliderHeight : 4.8f;
                radius = config != null ? config.robotColliderRadius : 0.85f;
                center = config != null ? config.robotColliderCenter : new Vector3(0f, 2.4f, 0f);
                step = 0.45f;
            }

            height = Mathf.Max(height, radius * 2f + 0.02f);
        }

        void StabilizeCollider()
        {
            if (controller == null)
            {
                return;
            }

            Vector3 origin = transform.position + Vector3.up * 0.2f;
            if (Physics.SphereCast(origin, Mathf.Max(0.15f, controller.radius * 0.6f), Vector3.down, out RaycastHit hit, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != transform && !hit.transform.IsChildOf(transform) && transform.position.y < hit.point.y + 0.02f)
                {
                    controller.enabled = false;
                    transform.position = new Vector3(transform.position.x, hit.point.y + 0.05f, transform.position.z);
                    controller.enabled = true;
                }
            }
        }

        void ApplyPresentation(bool punchFov)
        {
            ResolveCameraRig();
            if (cameraRig != null)
            {
                cameraRig.SetFormFraming(currentForm, Feel.framingSmoothTime);
                if (punchFov)
                {
                    cameraRig.AddFovPunch(allowedAltMode == AltModeKind.AirVehicle ? 4.2f : 3.6f);
                }
            }
        }
    }
}
