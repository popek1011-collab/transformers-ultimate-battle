using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Instant Robot <-> GroundVehicle toggle. Zero cooldown, zero energy, spam-safe.
    /// Owns form state, collider swap, momentum handoff, and combat/camera presentation.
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
        [SerializeField] RobotWeaponController weapon = null;
        [SerializeField] TransformVisualBlend visualBlend = null;
        [SerializeField] ThirdPersonCameraRig cameraRig = null;
        [SerializeField] VehicleMovementConfig vehicleConfig = null;
        [SerializeField] float transformDuration = 0.36f;

        CharacterController controller;
        CharacterForm currentForm = CharacterForm.Robot;
        bool subscribed;

        public CharacterForm CurrentForm => currentForm;
        public bool IsRobot => currentForm == CharacterForm.Robot;
        public bool IsVehicle => currentForm == CharacterForm.GroundVehicle;
        public float TransformDuration => transformDuration;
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
            ToggleForm();
        }

        public void ToggleForm()
        {
            CharacterForm next = currentForm == CharacterForm.Robot
                ? CharacterForm.GroundVehicle
                : CharacterForm.Robot;
            SetForm(next);
        }

        public void SetForm(CharacterForm next)
        {
            if (next == currentForm)
            {
                return;
            }

            Vector3 planar = CapturePlanarVelocity();
            float vertical = CaptureVerticalVelocity();
            currentForm = next;
            ApplyCollider(next);
            HandoffMotion(next, planar, vertical);
            ApplySimulationOwners(next);
            if (visualBlend != null)
            {
                visualBlend.PlayTo(next, transformDuration);
            }

            ApplyPresentation(true);
            FormChanged?.Invoke(currentForm);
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
            if (vehicle == null)
            {
                vehicle = GetComponent<GroundVehicleController>();
            }

            if (vehicle == null)
            {
                vehicle = gameObject.AddComponent<GroundVehicleController>();
            }

            if (visualBlend == null)
            {
                visualBlend = GetComponent<TransformVisualBlend>();
            }

            if (visualBlend == null)
            {
                visualBlend = gameObject.AddComponent<TransformVisualBlend>();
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

        Vector3 CapturePlanarVelocity()
        {
            if (currentForm == CharacterForm.GroundVehicle && vehicle != null)
            {
                return vehicle.PlanarVelocity;
            }

            return locomotion != null ? locomotion.PlanarVelocity : Vector3.zero;
        }

        float CaptureVerticalVelocity()
        {
            if (currentForm == CharacterForm.GroundVehicle && vehicle != null)
            {
                return vehicle.VerticalVelocity;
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
                vehicle.SetSimulationEnabled(!robot);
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

            VehicleMovementConfig config = vehicleConfig;
            float height;
            float radius;
            Vector3 center;

            if (form == CharacterForm.GroundVehicle)
            {
                height = config != null ? config.colliderHeight : 1.48f;
                radius = config != null ? config.colliderRadius : 0.92f;
                center = new Vector3(0f, height * 0.5f, 0f);
            }
            else
            {
                height = config != null ? config.robotColliderHeight : 4.8f;
                radius = config != null ? config.robotColliderRadius : 0.85f;
                center = config != null ? config.robotColliderCenter : new Vector3(0f, 2.4f, 0f);
            }

            height = Mathf.Max(height, radius * 2f + 0.02f);
            controller.height = height;
            controller.radius = radius;
            controller.center = center;
            controller.stepOffset = form == CharacterForm.GroundVehicle ? 0.38f : 0.45f;
        }

        void ApplyPresentation(bool punchFov)
        {
            ResolveCameraRig();
            if (cameraRig != null)
            {
                cameraRig.SetVehicleFraming(currentForm == CharacterForm.GroundVehicle);
                if (punchFov)
                {
                    cameraRig.AddFovPunch(3.6f);
                }
            }
        }
    }
}
