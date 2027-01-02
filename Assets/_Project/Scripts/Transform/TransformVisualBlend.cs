using System.Collections.Generic;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Procedural greybox transformation: robot parts tuck/fold, then either Torque's car
    /// or Kestrel's recon jet unfolds, with a short energy burst so the swap reads without final art.
    /// </summary>
    [DefaultExecutionOrder(80)]
    public sealed class TransformVisualBlend : MonoBehaviour
    {
        struct PartPose
        {
            public Transform transform;
            public Vector3 robotPosition;
            public Quaternion robotRotation;
            public Vector3 robotScale;
            public Vector3 tuckPosition;
            public Quaternion tuckRotation;
            public Vector3 tuckScale;
            public Renderer renderer;
        }

        struct VehiclePart
        {
            public Transform transform;
            public Vector3 restPosition;
            public Quaternion restRotation;
            public Vector3 restScale;
            public Vector3 tuckPosition;
            public Quaternion tuckRotation;
            public Vector3 tuckScale;
            public Renderer renderer;
            public bool wheel;
        }

        [SerializeField] float burstDuration = 0.22f;
        [SerializeField] Color burstColor = new Color(0.45f, 0.92f, 1f, 1f);
        [SerializeField] AltModeKind altMode = AltModeKind.GroundVehicle;

        readonly List<PartPose> robotParts = new List<PartPose>(16);
        readonly List<VehiclePart> vehicleParts = new List<VehiclePart>(16);
        readonly List<Transform> wheels = new List<Transform>(4);
        readonly List<Vector3> wheelRestPositions = new List<Vector3>(4);
        readonly List<Transform> thrusters = new List<Transform>(2);
        readonly List<Vector3> thrusterRestScales = new List<Vector3>(2);

        Transform vehicleRoot;
        Transform leanRoot;
        CharacterForm displayedForm = CharacterForm.Robot;
        CharacterForm targetForm = CharacterForm.Robot;
        float blend;
        float blendDuration = 0.36f;
        bool blending;
        Transform burst;
        Renderer burstRenderer;
        Material burstMaterial;
        float burstTimer;
        float wheelSpin;
        float thrusterPulse;

        public Transform VehicleLeanRoot => leanRoot;
        public Transform VehicleMuzzleLeft { get; private set; }
        public Transform VehicleMuzzleRight { get; private set; }
        public bool IsBlending => blending;
        public AltModeKind AltMode => altMode;

        void Awake()
        {
            EnsureAltRig();
            CacheRobotParts();
            SnapTo(CharacterForm.Robot);
        }

        public void SetAltMode(AltModeKind mode)
        {
            altMode = mode;
            if (mode == AltModeKind.AirVehicle)
            {
                burstColor = new Color(0.35f, 0.95f, 1f, 1f);
            }
        }

        public void Bind(GroundVehicleController vehicle)
        {
            altMode = AltModeKind.GroundVehicle;
            EnsureAltRig();
        }

        public void BindAir(AirVehicleController airVehicle)
        {
            altMode = AltModeKind.AirVehicle;
            burstColor = new Color(0.35f, 0.95f, 1f, 1f);
            EnsureAltRig();
        }

        public void SnapTo(CharacterForm form)
        {
            EnsureAltRig();
            CacheRobotParts();
            displayedForm = form;
            targetForm = form;
            blending = false;
            blend = IsAltForm(form) ? 1f : 0f;
            ApplyBlend(blend);
        }

        public void PlayTo(CharacterForm form, float duration)
        {
            EnsureAltRig();
            CacheRobotParts();
            targetForm = form;
            blendDuration = Mathf.Clamp(duration, 0.02f, 0.6f);
            blending = true;
            TriggerBurst();
        }

        public int WheelCount => wheels.Count;

        public Vector3 WheelRestPosition(int index)
        {
            return wheelRestPositions[index];
        }

        /// <summary>Suspension travel, up or down from the wheel's resting place.</summary>
        public void SetWheelOffset(int index, float offset)
        {
            if (index < wheels.Count && wheels[index] != null)
            {
                wheels[index].localPosition = wheelRestPositions[index] + Vector3.up * offset;
            }
        }

        public void SpinWheels(float speed, float deltaTime)
        {
            if (displayedForm != CharacterForm.GroundVehicle && targetForm != CharacterForm.GroundVehicle)
            {
                return;
            }

            wheelSpin += speed * deltaTime * 140f;
            for (int i = 0; i < wheels.Count; i++)
            {
                if (wheels[i] != null)
                {
                    wheels[i].localRotation = Quaternion.Euler(wheelSpin, 0f, 90f);
                }
            }
        }

        void LateUpdate()
        {
            TickBurst();
            if (!blending)
            {
                return;
            }

            float target = IsAltForm(targetForm) ? 1f : 0f;
            float step = blendDuration <= 0.0001f ? 1f : Time.deltaTime / blendDuration;
            blend = Mathf.MoveTowards(blend, target, step);
            ApplyBlend(Ease(blend));
            if (Mathf.Abs(blend - target) <= 0.0001f)
            {
                blending = false;
                displayedForm = targetForm;
                ApplyBlend(target);
            }
        }

        void ApplyBlend(float t)
        {
            float robotWeight = 1f - t;
            float vehicleWeight = t;
            float robotFold = FoldCurve(t);
            float vehicleUnfold = UnfoldCurve(t);

            for (int i = 0; i < robotParts.Count; i++)
            {
                PartPose part = robotParts[i];
                if (part.transform == null)
                {
                    continue;
                }

                Vector3 tuckedPos = Vector3.Lerp(part.robotPosition, part.tuckPosition, robotFold);
                Quaternion tuckedRot = Quaternion.Slerp(part.robotRotation, part.tuckRotation, robotFold);
                Vector3 tuckedScale = Vector3.Lerp(part.robotScale, part.tuckScale, robotFold);
                part.transform.localPosition = tuckedPos;
                part.transform.localRotation = tuckedRot;
                part.transform.localScale = tuckedScale;
                SetVisible(part.renderer, robotWeight > 0.04f);
            }

            if (vehicleRoot != null)
            {
                vehicleRoot.gameObject.SetActive(vehicleWeight > 0.02f);
            }

            for (int i = 0; i < vehicleParts.Count; i++)
            {
                VehiclePart part = vehicleParts[i];
                if (part.transform == null)
                {
                    continue;
                }

                part.transform.localPosition = Vector3.Lerp(part.tuckPosition, part.restPosition, vehicleUnfold);
                part.transform.localRotation = Quaternion.Slerp(part.tuckRotation, part.restRotation, vehicleUnfold);
                part.transform.localScale = Vector3.Lerp(part.tuckScale, part.restScale, vehicleUnfold);
                SetVisible(part.renderer, vehicleWeight > 0.04f);
            }
        }

        static float FoldCurve(float t)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.55f));
        }

        static float UnfoldCurve(float t)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.28f) / 0.72f));
        }

        static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static bool IsAltForm(CharacterForm form)
        {
            return form == CharacterForm.GroundVehicle || form == CharacterForm.AirVehicle;
        }

        void EnsureAltRig()
        {
            if (altMode == AltModeKind.AirVehicle)
            {
                EnsureAirRig();
            }
            else
            {
                EnsureVehicleRig();
            }
        }

        void CacheRobotParts()
        {
            if (robotParts.Count > 0)
            {
                return;
            }

            if (altMode == AltModeKind.AirVehicle)
            {
                CacheAirRobotParts();
                return;
            }

            CacheRobotPart("Pelvis", new Vector3(0f, 0.72f, 0.05f), Quaternion.Euler(78f, 0f, 0f), new Vector3(1.35f, 0.28f, 1.55f));
            CacheRobotPart("Torso", new Vector3(0f, 0.92f, 0.18f), Quaternion.Euler(82f, 0f, 0f), new Vector3(1.45f, 0.32f, 1.7f));
            CacheRobotPart("Head", new Vector3(0f, 0.78f, 0.72f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.42f, 0.18f, 0.42f));
            CacheRobotPart("Visor", new Vector3(0f, 0.8f, 0.95f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.5f, 0.08f, 0.12f));
            CacheRobotPart("Shoulder_L", new Vector3(-0.72f, 0.7f, 0.05f), Quaternion.Euler(0f, 0f, 78f), new Vector3(0.28f, 0.22f, 0.7f));
            CacheRobotPart("Shoulder_R", new Vector3(0.72f, 0.7f, 0.05f), Quaternion.Euler(0f, 0f, -78f), new Vector3(0.28f, 0.22f, 0.7f));
            CacheRobotPart("Arm_L", new Vector3(-0.78f, 0.55f, 0.1f), Quaternion.Euler(90f, 0f, 18f), new Vector3(0.22f, 0.7f, 0.22f));
            CacheRobotPart("Arm_R", new Vector3(0.78f, 0.55f, 0.1f), Quaternion.Euler(90f, 0f, -18f), new Vector3(0.22f, 0.7f, 0.22f));
            CacheRobotPart("Leg_L", new Vector3(-0.55f, 0.38f, 0.15f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.42f, 0.42f, 0.42f));
            CacheRobotPart("Leg_R", new Vector3(0.55f, 0.38f, 0.15f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.42f, 0.42f, 0.42f));
            CacheRobotPart("Weapon_R", new Vector3(0.55f, 0.62f, 0.35f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.16f, 0.16f, 0.55f));
        }

        void CacheRobotPart(string name, Vector3 tuckPosition, Quaternion tuckRotation, Vector3 tuckScale)
        {
            Transform found = transform.Find(name);
            if (found == null)
            {
                return;
            }

            robotParts.Add(new PartPose
            {
                transform = found,
                robotPosition = found.localPosition,
                robotRotation = found.localRotation,
                robotScale = found.localScale,
                tuckPosition = tuckPosition,
                tuckRotation = tuckRotation,
                tuckScale = tuckScale,
                renderer = found.GetComponent<Renderer>()
            });
        }

        void EnsureVehicleRig()
        {
            if (vehicleRoot != null)
            {
                EnsureHoodBlasters();
                return;
            }

            Transform existing = transform.Find("VehicleRig");
            if (existing != null)
            {
                vehicleRoot = existing;
                leanRoot = existing.Find("LeanRoot");
                if (leanRoot == null)
                {
                    leanRoot = existing;
                }

                CollectExistingVehicleParts();
                EnsureHoodBlasters();
                EnsureHoodMuzzles();
                if (vehicleParts.Count > 0)
                {
                    vehicleRoot.gameObject.SetActive(false);
                    return;
                }
            }

            Material body = FindMaterial("Torque_Body", new Color(0.55f, 0.58f, 0.62f));
            Material accent = FindMaterial("Torque_Accent", new Color(0.78f, 0.16f, 0.16f));
            Material visor = FindMaterial("Torque_Visor", new Color(0.2f, 0.75f, 0.95f));
            Material dark = FindMaterial("Torque_Wheel", new Color(0.12f, 0.12f, 0.14f));
            Material headlight = FindMaterial("Torque_Headlight", new Color(0.75f, 0.95f, 1f));
            Material taillight = FindMaterial("Torque_Taillight", new Color(1f, 0.18f, 0.12f));

            if (vehicleRoot == null)
            {
                var rigObject = new GameObject("VehicleRig");
                vehicleRoot = rigObject.transform;
                vehicleRoot.SetParent(transform, false);
            }

            if (leanRoot == null)
            {
                var leanObject = new GameObject("LeanRoot");
                leanRoot = leanObject.transform;
                leanRoot.SetParent(vehicleRoot, false);
            }

            AddVehiclePart("Chassis", PrimitiveType.Cube, new Vector3(0f, 0.52f, 0.05f), Quaternion.identity, new Vector3(1.85f, 0.42f, 3.35f), body, false);
            AddVehiclePart("Hood", PrimitiveType.Cube, new Vector3(0f, 0.7f, 1.05f), Quaternion.identity, new Vector3(1.55f, 0.22f, 1.15f), accent, false);
            AddVehiclePart("Cabin", PrimitiveType.Cube, new Vector3(0f, 0.92f, -0.15f), Quaternion.identity, new Vector3(1.35f, 0.38f, 1.15f), body, false);
            AddVehiclePart("Spoiler", PrimitiveType.Cube, new Vector3(0f, 1.05f, -1.55f), Quaternion.identity, new Vector3(1.7f, 0.1f, 0.38f), accent, false);
            AddVehiclePart("Thruster_L", PrimitiveType.Cube, new Vector3(-0.48f, 0.58f, -1.72f), Quaternion.identity, new Vector3(0.32f, 0.28f, 0.42f), visor, false);
            AddVehiclePart("Thruster_R", PrimitiveType.Cube, new Vector3(0.48f, 0.58f, -1.72f), Quaternion.identity, new Vector3(0.32f, 0.28f, 0.42f), visor, false);
            AddVehiclePart("Wheel_FL", PrimitiveType.Cylinder, new Vector3(-0.92f, 0.38f, 1.05f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.72f, 0.18f, 0.72f), dark, true);
            AddVehiclePart("Wheel_FR", PrimitiveType.Cylinder, new Vector3(0.92f, 0.38f, 1.05f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.72f, 0.18f, 0.72f), dark, true);
            AddVehiclePart("Wheel_RL", PrimitiveType.Cylinder, new Vector3(-0.92f, 0.38f, -1.12f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.76f, 0.2f, 0.76f), dark, true);
            AddVehiclePart("Wheel_RR", PrimitiveType.Cylinder, new Vector3(0.92f, 0.38f, -1.12f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.76f, 0.2f, 0.76f), dark, true);
            AddVehiclePart("Headlight_L", PrimitiveType.Cube, new Vector3(-0.52f, 0.62f, 1.68f), Quaternion.identity, new Vector3(0.32f, 0.14f, 0.1f), headlight, false);
            AddVehiclePart("Headlight_R", PrimitiveType.Cube, new Vector3(0.52f, 0.62f, 1.68f), Quaternion.identity, new Vector3(0.32f, 0.14f, 0.1f), headlight, false);
            AddVehiclePart("Taillight_L", PrimitiveType.Cube, new Vector3(-0.58f, 0.62f, -1.64f), Quaternion.identity, new Vector3(0.3f, 0.12f, 0.08f), taillight, false);
            AddVehiclePart("Taillight_R", PrimitiveType.Cube, new Vector3(0.58f, 0.62f, -1.64f), Quaternion.identity, new Vector3(0.3f, 0.12f, 0.08f), taillight, false);
            AddVehiclePart("HoodBlaster_L", PrimitiveType.Cube, new Vector3(-0.42f, 0.78f, 1.52f), Quaternion.identity, new Vector3(0.16f, 0.1f, 0.38f), accent, false);
            AddVehiclePart("HoodBlaster_R", PrimitiveType.Cube, new Vector3(0.42f, 0.78f, 1.52f), Quaternion.identity, new Vector3(0.16f, 0.1f, 0.38f), accent, false);
            EnsureHoodMuzzles();
            vehicleRoot.gameObject.SetActive(false);
        }

        public void EnsureHoodMuzzles()
        {
            if (altMode == AltModeKind.AirVehicle)
            {
                EnsureWingMuzzles();
                return;
            }

            EnsureVehicleRig();
            if (leanRoot == null)
            {
                return;
            }

            EnsureHoodBlasters();
            VehicleMuzzleLeft = EnsureMuzzle("VehicleMuzzle_L", new Vector3(-0.42f, 0.78f, 1.74f));
            VehicleMuzzleRight = EnsureMuzzle("VehicleMuzzle_R", new Vector3(0.42f, 0.78f, 1.74f));
        }

        void EnsureHoodBlasters()
        {
            if (leanRoot == null)
            {
                return;
            }

            Material accent = FindMaterial("Torque_Accent", new Color(0.78f, 0.16f, 0.16f));
            EnsureHoodBlaster("HoodBlaster_L", new Vector3(-0.42f, 0.78f, 1.52f), accent);
            EnsureHoodBlaster("HoodBlaster_R", new Vector3(0.42f, 0.78f, 1.52f), accent);
        }

        void EnsureHoodBlaster(string name, Vector3 localPosition, Material material)
        {
            if (leanRoot.Find(name) != null)
            {
                return;
            }

            AddVehiclePart(name, PrimitiveType.Cube, localPosition, Quaternion.identity, new Vector3(0.16f, 0.1f, 0.38f), material, false);
        }

        Transform EnsureMuzzle(string name, Vector3 localPosition)
        {
            Transform existing = leanRoot.Find(name);
            if (existing != null)
            {
                existing.localPosition = localPosition;
                existing.localRotation = Quaternion.identity;
                return existing;
            }

            var muzzleObject = new GameObject(name);
            muzzleObject.transform.SetParent(leanRoot, false);
            muzzleObject.transform.localPosition = localPosition;
            muzzleObject.transform.localRotation = Quaternion.identity;
            return muzzleObject.transform;
        }

        public void PulseThrusters(float speed, float deltaTime)
        {
            if (altMode != AltModeKind.AirVehicle)
            {
                return;
            }

            thrusterPulse += deltaTime * (8f + speed * 0.35f);
            float glow = 1f + Mathf.Sin(thrusterPulse) * 0.12f + Mathf.Clamp01(speed / 20f) * 0.28f;
            for (int i = 0; i < thrusters.Count; i++)
            {
                if (thrusters[i] == null)
                {
                    continue;
                }

                Vector3 rest = i < thrusterRestScales.Count ? thrusterRestScales[i] : thrusters[i].localScale;
                thrusters[i].localScale = new Vector3(rest.x * glow, rest.y * glow, rest.z * (0.9f + glow * 0.25f));
            }
        }

        void CacheAirRobotParts()
        {
            CacheRobotPart("Pelvis", new Vector3(0f, 0.62f, 0.08f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.95f, 0.22f, 1.7f));
            CacheRobotPart("Torso", new Vector3(0f, 0.78f, 0.22f), Quaternion.Euler(86f, 0f, 0f), new Vector3(1.05f, 0.24f, 1.85f));
            CacheRobotPart("Head", new Vector3(0f, 0.7f, 0.95f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.32f, 0.14f, 0.38f));
            CacheRobotPart("Visor", new Vector3(0f, 0.72f, 1.15f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.4f, 0.06f, 0.1f));
            CacheRobotPart("Shoulder_L", new Vector3(-0.85f, 0.68f, 0.05f), Quaternion.Euler(0f, 18f, 82f), new Vector3(1.15f, 0.08f, 0.42f));
            CacheRobotPart("Shoulder_R", new Vector3(0.85f, 0.68f, 0.05f), Quaternion.Euler(0f, -18f, -82f), new Vector3(1.15f, 0.08f, 0.42f));
            CacheRobotPart("Arm_L", new Vector3(-0.42f, 0.52f, 0.12f), Quaternion.Euler(90f, 0f, 12f), new Vector3(0.16f, 0.55f, 0.16f));
            CacheRobotPart("Arm_R", new Vector3(0.42f, 0.52f, 0.12f), Quaternion.Euler(90f, 0f, -12f), new Vector3(0.16f, 0.55f, 0.16f));
            CacheRobotPart("Leg_L", new Vector3(-0.22f, 0.42f, -0.55f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.22f, 0.55f, 0.22f));
            CacheRobotPart("Leg_R", new Vector3(0.22f, 0.42f, -0.55f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.22f, 0.55f, 0.22f));
            CacheRobotPart("Weapon_R", new Vector3(0.28f, 0.58f, 0.55f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.1f, 0.1f, 0.7f));
        }

        void EnsureAirRig()
        {
            if (vehicleRoot != null)
            {
                EnsureWingMuzzles();
                return;
            }

            Transform existing = transform.Find("AirRig");
            if (existing != null)
            {
                vehicleRoot = existing;
                leanRoot = existing.Find("LeanRoot");
                if (leanRoot == null)
                {
                    leanRoot = existing;
                }

                CollectExistingVehicleParts();
                EnsureWingMuzzles();
                if (vehicleParts.Count > 0)
                {
                    vehicleRoot.gameObject.SetActive(false);
                    return;
                }
            }

            Material body = FindMaterial("Kestrel_Body", new Color(0.42f, 0.48f, 0.56f));
            Material accent = FindMaterial("Kestrel_Accent", new Color(0.18f, 0.82f, 0.95f));
            Material white = FindMaterial("Kestrel_White", new Color(0.92f, 0.95f, 0.98f));
            Material visor = FindMaterial("Kestrel_Visor", new Color(0.25f, 0.9f, 1f));
            Material thruster = FindMaterial("Kestrel_Thruster", new Color(0.35f, 0.95f, 1f));
            Material dark = FindMaterial("Kestrel_Dark", new Color(0.12f, 0.14f, 0.18f));

            if (vehicleRoot == null)
            {
                var rigObject = new GameObject("AirRig");
                vehicleRoot = rigObject.transform;
                vehicleRoot.SetParent(transform, false);
            }

            if (leanRoot == null)
            {
                var leanObject = new GameObject("LeanRoot");
                leanRoot = leanObject.transform;
                leanRoot.SetParent(vehicleRoot, false);
            }

            AddVehiclePart("Fuselage", PrimitiveType.Cube, new Vector3(0f, 0.62f, 0.05f), Quaternion.identity, new Vector3(0.85f, 0.42f, 3.15f), body, false);
            AddVehiclePart("Nose", PrimitiveType.Cube, new Vector3(0f, 0.58f, 1.72f), Quaternion.identity, new Vector3(0.48f, 0.28f, 0.7f), white, false);
            AddVehiclePart("Cockpit", PrimitiveType.Cube, new Vector3(0f, 0.88f, 0.55f), Quaternion.identity, new Vector3(0.52f, 0.28f, 0.85f), visor, false);
            AddVehiclePart("Wing_L", PrimitiveType.Cube, new Vector3(-1.35f, 0.58f, -0.05f), Quaternion.Euler(0f, 18f, 0f), new Vector3(1.85f, 0.08f, 0.72f), accent, false);
            AddVehiclePart("Wing_R", PrimitiveType.Cube, new Vector3(1.35f, 0.58f, -0.05f), Quaternion.Euler(0f, -18f, 0f), new Vector3(1.85f, 0.08f, 0.72f), accent, false);
            AddVehiclePart("Tail", PrimitiveType.Cube, new Vector3(0f, 0.7f, -1.55f), Quaternion.identity, new Vector3(0.7f, 0.1f, 0.42f), white, false);
            AddVehiclePart("Fin", PrimitiveType.Cube, new Vector3(0f, 1.05f, -1.48f), Quaternion.identity, new Vector3(0.08f, 0.62f, 0.38f), accent, false);
            AddVehiclePart("Thruster_L", PrimitiveType.Cube, new Vector3(-0.28f, 0.58f, -1.72f), Quaternion.identity, new Vector3(0.28f, 0.28f, 0.42f), thruster, false);
            AddVehiclePart("Thruster_R", PrimitiveType.Cube, new Vector3(0.28f, 0.58f, -1.72f), Quaternion.identity, new Vector3(0.28f, 0.28f, 0.42f), thruster, false);
            AddVehiclePart("WingBlaster_L", PrimitiveType.Cube, new Vector3(-2.15f, 0.58f, 0.22f), Quaternion.identity, new Vector3(0.18f, 0.12f, 0.48f), dark, false);
            AddVehiclePart("WingBlaster_R", PrimitiveType.Cube, new Vector3(2.15f, 0.58f, 0.22f), Quaternion.identity, new Vector3(0.18f, 0.12f, 0.48f), dark, false);
            EnsureWingMuzzles();
            vehicleRoot.gameObject.SetActive(false);
        }

        public void EnsureWingMuzzles()
        {
            if (altMode != AltModeKind.AirVehicle)
            {
                return;
            }

            if (vehicleRoot == null)
            {
                Transform existing = transform.Find("AirRig");
                if (existing != null)
                {
                    vehicleRoot = existing;
                    leanRoot = existing.Find("LeanRoot") ?? existing;
                }
            }

            if (leanRoot == null)
            {
                return;
            }

            VehicleMuzzleLeft = EnsureMuzzle("WingMuzzle_L", new Vector3(-2.15f, 0.58f, 0.5f));
            VehicleMuzzleRight = EnsureMuzzle("WingMuzzle_R", new Vector3(2.15f, 0.58f, 0.5f));
        }

        void CollectExistingVehicleParts()
        {
            vehicleParts.Clear();
            wheels.Clear();
            wheelRestPositions.Clear();
            thrusters.Clear();
            thrusterRestScales.Clear();
            if (leanRoot == null)
            {
                return;
            }

            for (int i = 0; i < leanRoot.childCount; i++)
            {
                Transform child = leanRoot.GetChild(i);
                if (child.name.StartsWith("VehicleMuzzle_") || child.name.StartsWith("WingMuzzle_"))
                {
                    continue;
                }

                bool wheel = child.name.StartsWith("Wheel_");
                bool thruster = child.name.StartsWith("Thruster_");
                vehicleParts.Add(new VehiclePart
                {
                    transform = child,
                    restPosition = child.localPosition,
                    restRotation = child.localRotation,
                    restScale = child.localScale,
                    tuckPosition = Vector3.Lerp(child.localPosition, new Vector3(0f, 0.7f, 0f), 0.65f),
                    tuckRotation = child.localRotation * Quaternion.Euler(wheel ? 0f : 25f, 0f, 0f),
                    tuckScale = child.localScale * 0.18f,
                    renderer = child.GetComponent<Renderer>(),
                    wheel = wheel
                });
                if (wheel)
                {
                    wheels.Add(child);
                    wheelRestPositions.Add(child.localPosition);
                }

                if (thruster)
                {
                    thrusters.Add(child);
                    thrusterRestScales.Add(child.localScale);
                }
            }
        }

        void AddVehiclePart(string name, PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 scale, Material material, bool wheel)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(leanRoot, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            vehicleParts.Add(new VehiclePart
            {
                transform = part.transform,
                restPosition = position,
                restRotation = rotation,
                restScale = scale,
                tuckPosition = Vector3.Lerp(position, new Vector3(0f, 0.85f, 0f), 0.7f),
                tuckRotation = rotation * Quaternion.Euler(wheel ? 0f : 35f, wheel ? 0f : 12f, 0f),
                tuckScale = scale * 0.16f,
                renderer = renderer,
                wheel = wheel
            });

            if (wheel)
            {
                wheels.Add(part.transform);
                wheelRestPositions.Add(position);
            }

            if (name.StartsWith("Thruster_"))
            {
                thrusters.Add(part.transform);
                thrusterRestScales.Add(scale);
            }
        }

        Material FindMaterial(string materialName, Color fallback)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material shared = renderers[i] != null ? renderers[i].sharedMaterial : null;
                if (shared != null && shared.name.Contains(materialName))
                {
                    return shared;
                }
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            material.name = materialName;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", fallback);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", fallback);
            }

            if (material.HasProperty("_EmissionColor") && (materialName.Contains("Headlight") || materialName.Contains("Taillight") || materialName.Contains("Visor") || materialName.Contains("Thruster")))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", fallback * 1.8f);
            }

            return material;
        }

        void TriggerBurst()
        {
            if (burst == null)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = "TransformBurst";
                Collider collider = sphere.GetComponent<Collider>();
                if (collider != null)
                {
                    Destroy(collider);
                }

                burst = sphere.transform;
                burst.SetParent(transform, false);
                burst.localPosition = new Vector3(0f, 1.1f, 0f);
                burstRenderer = sphere.GetComponent<Renderer>();
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                {
                    shader = Shader.Find("Unlit/Color");
                }

                burstMaterial = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
                if (burstMaterial.HasProperty("_BaseColor"))
                {
                    burstMaterial.SetColor("_BaseColor", burstColor);
                }

                if (burstMaterial.HasProperty("_Color"))
                {
                    burstMaterial.SetColor("_Color", burstColor);
                }

                burstRenderer.sharedMaterial = burstMaterial;
            }

            burst.gameObject.SetActive(true);
            burst.localScale = Vector3.one * 0.4f;
            burstTimer = burstDuration;
        }

        void TickBurst()
        {
            if (burst == null || burstTimer <= 0f)
            {
                return;
            }

            burstTimer -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(burstTimer / Mathf.Max(0.01f, burstDuration));
            burst.localScale = Vector3.one * Mathf.Lerp(0.45f, 3.4f, t);
            if (burstRenderer != null)
            {
                Color color = burstColor;
                color.a = 1f - t;
                if (burstMaterial != null)
                {
                    if (burstMaterial.HasProperty("_BaseColor"))
                    {
                        burstMaterial.SetColor("_BaseColor", color);
                    }

                    if (burstMaterial.HasProperty("_Color"))
                    {
                        burstMaterial.SetColor("_Color", color);
                    }
                }
            }

            if (burstTimer <= 0f)
            {
                burst.gameObject.SetActive(false);
            }
        }

        static void SetVisible(Renderer renderer, bool visible)
        {
            if (renderer != null)
            {
                renderer.enabled = visible;
            }
        }
    }
}
