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
        [SerializeField] float transformDuration = 0.36f;

        CharacterController controller;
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
        public float TransformDuration => transformDuration;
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

            Vector3 planar = CapturePlanarVelocity();
            float vertical = CaptureVerticalVelocity();
            Vector3 world = CaptureWorldVelocity();
            currentForm = next;
            ApplyCollider(next);
            StabilizeCollider();
            HandoffMotion(next, planar, vertical, world);
            ApplySimulationOwners(next);
            if (visualBlend != null)
            {
                visualBlend.PlayTo(next, transformDuration);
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

        Vector3 CaptureWorldVelocity()
        {
            if (currentForm == CharacterForm.AirVehicle && airVehicle != null)
            {
                return airVehicle.WorldVelocity;
            }

            Vector3 planar = CapturePlanarVelocity();
            planar.y = CaptureVerticalVelocity();
            return planar;
        }

        void HandoffMotion(CharacterForm next, Vector3 planar, float vertical, Vector3 world)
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
                    airVehicle.SetWorldVelocity(world);
                    airVehicle.LiftToClearance();
                }
            }
            else if (locomotion != null)
            {
                locomotion.SetPlanarVelocity(planar);
                locomotion.SetVerticalVelocity(vertical);
            }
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

            float height;
            float radius;
            Vector3 center;
            float step;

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
            controller.height = height;
            controller.radius = radius;
            controller.center = center;
            controller.stepOffset = Mathf.Min(step, height - 0.02f);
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
                cameraRig.SetFormFraming(currentForm);
                if (punchFov)
                {
                    cameraRig.AddFovPunch(allowedAltMode == AltModeKind.AirVehicle ? 4.2f : 3.6f);
                }
            }
        }
    }
}
