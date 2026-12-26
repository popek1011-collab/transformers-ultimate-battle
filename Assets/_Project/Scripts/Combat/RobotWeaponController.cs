using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Dual-form blaster: Robot Mode uses the character's primary gun, alt-mode uses weaker twin barrels.
    /// Torque: Robot Cannon / Car Blasters. Kestrel: Marksman Rifle / Jet Blasters.
    /// Camera-center aim, muzzle convergence, auto fire, reload, tracers, and recoil stay shared.
    /// Per-form magazines keep transforming mid-fire or mid-reload from jamming the next shot.
    /// </summary>
    [DefaultExecutionOrder(70)]
    [RequireComponent(typeof(PlayerInputRouter))]
    public sealed class RobotWeaponController : MonoBehaviour
    {
        struct FormAmmoState
        {
            public int ammo;
            public bool reloading;
            public float reloadTimer;
            public float currentSpread;
            public float nextFireTime;
            public bool initialized;
        }

        [SerializeField] WeaponConfig config = null;
        [SerializeField] WeaponConfig vehicleConfig = null;
        [SerializeField] WeaponConfig airConfig = null;
        [SerializeField] string robotWeaponLabel = "ROBOT CANNON";
        [SerializeField] string altWeaponLabel = "CAR BLASTERS";
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] CharacterFormController form = null;
        [SerializeField] Transform muzzle = null;
        [SerializeField] Transform vehicleMuzzleLeft = null;
        [SerializeField] Transform vehicleMuzzleRight = null;
        [SerializeField] Camera aimCamera = null;
        [SerializeField] ThirdPersonCameraRig cameraRig = null;
        [SerializeField] LayerMask hitMask = ~0;
        [SerializeField] Color tracerColor = new Color(1f, 0.82f, 0.28f, 1f);
        [SerializeField] Color muzzleFlashColor = new Color(1f, 0.72f, 0.22f, 1f);
        [SerializeField] Color vehicleTracerColor = new Color(1f, 0.62f, 0.22f, 1f);
        [SerializeField] Color vehicleMuzzleFlashColor = new Color(1f, 0.7f, 0.28f, 1f);

        WeaponConfig robotConfig;
        WeaponConfig runtimeVehicleConfig;
        WeaponConfig runtimeAirConfig;
        FormAmmoState robotState;
        FormAmmoState vehicleState;
        CharacterForm activeForm = CharacterForm.Robot;
        int ammo;
        float currentSpread;
        float nextFireTime;
        float reloadTimer;
        bool reloading;
        bool nextVehicleShotIsRight;
        LineRenderer tracer;
        Transform muzzleFlash;
        Renderer muzzleFlashRenderer;
        float tracerTimer;
        float flashTimer;
        Material tracerMaterial;
        Material flashMaterial;
        bool combatEnabled = true;

        public WeaponConfig Config => config;
        public WeaponConfig RobotConfig => robotConfig != null ? robotConfig : config;
        public WeaponConfig VehicleConfig => AltWeaponConfig;
        public WeaponConfig AirConfig => airConfig != null ? airConfig : runtimeAirConfig;
        WeaponConfig AltWeaponConfig
        {
            get
            {
                if (IsAirCharacter)
                {
                    return airConfig != null ? airConfig : runtimeAirConfig;
                }

                return vehicleConfig != null ? vehicleConfig : runtimeVehicleConfig;
            }
        }

        bool IsAirCharacter
        {
            get
            {
                if (form == null)
                {
                    form = GetComponent<CharacterFormController>();
                }

                return form != null && form.AllowedAltMode == AltModeKind.AirVehicle;
            }
        }
        public int Ammo => ammo;
        public int MagazineSize => config != null ? config.magazineSize : 0;
        public bool IsReloading => reloading;
        public float ReloadNormalized => config == null || config.reloadTime <= 0f ? 0f : 1f - Mathf.Clamp01(reloadTimer / config.reloadTime);
        public float CurrentSpreadDegrees => currentSpread;
        public bool CombatEnabled => combatEnabled;
        public bool IsVehicleWeapon => activeForm == CharacterForm.GroundVehicle || activeForm == CharacterForm.AirVehicle;
        public bool IsAirWeapon => activeForm == CharacterForm.AirVehicle;
        public string WeaponModeLabel => IsVehicleWeapon
            ? (string.IsNullOrEmpty(altWeaponLabel) ? (IsAirWeapon ? "JET BLASTERS" : "CAR BLASTERS") : altWeaponLabel)
            : (string.IsNullOrEmpty(robotWeaponLabel) ? (IsAirCharacter ? "MARKSMAN RIFLE" : "ROBOT CANNON") : robotWeaponLabel);

        public void BindCamera(Camera cam, ThirdPersonCameraRig rig)
        {
            if (cam != null)
            {
                aimCamera = cam;
            }

            if (rig != null)
            {
                cameraRig = rig;
            }
        }

        public void SetCombatEnabled(bool enabled)
        {
            combatEnabled = enabled;
            if (!enabled)
            {
                HidePresentation();
            }
        }

        public void RefillMagazines()
        {
            if (robotConfig == null)
            {
                robotConfig = config;
            }

            EnsureAltConfig();
            robotState = CreateFreshState(robotConfig);
            vehicleState = CreateFreshState(AltWeaponConfig);
            bool alt = activeForm != CharacterForm.Robot;
            config = alt ? AltWeaponConfig : robotConfig;
            ApplyState(alt ? vehicleState : robotState);
            HidePresentation();
        }

        public void HandleFormChanged(CharacterForm nextForm)
        {
            if (robotConfig == null)
            {
                return;
            }

            SwitchForm(nextForm);
        }

        public float SpreadNormalized
        {
            get
            {
                if (config == null)
                {
                    return 0f;
                }

                float span = Mathf.Max(0.01f, config.maxSpreadDegrees - config.spreadDegrees);
                return Mathf.Clamp01((currentSpread - config.spreadDegrees) / span);
            }
        }

        void Awake()
        {
            if (input == null)
            {
                input = GetComponent<PlayerInputRouter>();
            }

            if (form == null)
            {
                form = GetComponent<CharacterFormController>();
            }

            if (muzzle == null)
            {
                Transform found = transform.Find("Muzzle");
                muzzle = found != null ? found : transform;
            }

            robotConfig = config;
            EnsureAltConfig();
            robotState = CreateFreshState(robotConfig);
            vehicleState = CreateFreshState(AltWeaponConfig);
            ApplyState(robotState);
            config = robotConfig;
            activeForm = CharacterForm.Robot;
            BuildPresentation();
        }

        void Start()
        {
            if (aimCamera == null && Camera.main != null)
            {
                aimCamera = Camera.main;
            }

            if (cameraRig == null && aimCamera != null)
            {
                cameraRig = aimCamera.GetComponent<ThirdPersonCameraRig>();
            }

            if (form == null)
            {
                form = GetComponent<CharacterFormController>();
            }

            EnsureAltMuzzles();
            SyncFormFromController();
        }

        void LateUpdate()
        {
            if (input == null)
            {
                return;
            }

            SyncFormFromController();
            if (config == null)
            {
                return;
            }

            RecoverSpread();
            TickReload();
            TickPresentation();
            SaveActiveState();

            if (!combatEnabled)
            {
                return;
            }

            if (activeForm == CharacterForm.Robot)
            {
                BasicLocomotion locomotion = GetComponent<BasicLocomotion>();
                if (locomotion != null)
                {
                    locomotion.AlignToCameraNow();
                }
            }

            if (input.ReloadPressedThisFrame)
            {
                TryStartReload();
            }

            if (reloading)
            {
                SaveActiveState();
                return;
            }

            if (ammo <= 0)
            {
                TryStartReload();
                SaveActiveState();
                return;
            }

            if (input.PrimaryFireHeld && Time.time >= nextFireTime)
            {
                Fire();
                SaveActiveState();
            }
        }

        void SyncFormFromController()
        {
            if (form == null)
            {
                form = GetComponent<CharacterFormController>();
            }

            CharacterForm desired = form != null ? form.CurrentForm : CharacterForm.Robot;
            if (desired != activeForm)
            {
                SwitchForm(desired);
            }
        }

        void SwitchForm(CharacterForm nextForm)
        {
            if (nextForm == activeForm && config != null)
            {
                ApplyPresentationForForm();
                return;
            }

            SaveActiveState();
            HidePresentation();
            activeForm = nextForm;
            EnsureAltConfig();
            bool alt = nextForm != CharacterForm.Robot;
            config = alt ? AltWeaponConfig : robotConfig;
            FormAmmoState restored = alt ? vehicleState : robotState;
            if (!restored.initialized)
            {
                restored = CreateFreshState(config);
            }

            ApplyState(restored);
            if (config != null)
            {
                ammo = Mathf.Clamp(ammo, 0, config.magazineSize);
                currentSpread = Mathf.Clamp(currentSpread, config.spreadDegrees, config.maxSpreadDegrees);
            }

            if (reloading && (config == null || reloadTimer <= 0f))
            {
                reloading = false;
                reloadTimer = 0f;
                if (config != null)
                {
                    ammo = config.magazineSize;
                    currentSpread = config.spreadDegrees;
                }
            }

            if (!reloading && ammo <= 0)
            {
                TryStartReload();
            }

            ApplyPresentationForForm();
            SaveActiveState();
        }

        void Fire()
        {
            nextFireTime = Time.time + (1f / Mathf.Max(0.1f, config.fireRate));
            ammo = Mathf.Max(0, ammo - 1);

            Transform shotMuzzle = ResolveActiveMuzzle();
            Camera cam = aimCamera != null ? aimCamera : Camera.main;
            float fallbackHeight = IsAirWeapon ? 0.62f : (IsVehicleWeapon ? 0.78f : 2.4f);
            Vector3 muzzleOrigin = shotMuzzle != null ? shotMuzzle.position : transform.position + Vector3.up * fallbackHeight;
            Vector3 aimPoint = muzzleOrigin + transform.forward * config.range;
            Vector3 shotDirection = transform.forward;
            RaycastHit hit = default;
            bool didHit = false;

            if (cam != null)
            {
                Ray cameraRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                shotDirection = ApplySpread(cameraRay.direction, currentSpread);
                didHit = RaycastIgnoringOwner(cameraRay.origin, shotDirection, config.range, out hit);
                aimPoint = didHit ? hit.point : cameraRay.origin + shotDirection * config.range;
            }

            Vector3 tracerEnd = aimPoint;
            Vector3 muzzleToAim = aimPoint - muzzleOrigin;
            if (muzzleToAim.sqrMagnitude > 0.0001f)
            {
                shotDirection = muzzleToAim.normalized;
            }

            if (didHit)
            {
                IDamageableTarget target = hit.collider != null ? hit.collider.GetComponentInParent<IDamageableTarget>() : null;
                if (target != null)
                {
                    target.ApplyDamage(config.damage);
                }
            }

            ShowTracer(muzzleOrigin, tracerEnd);
            ShowMuzzleFlash(shotMuzzle);
            currentSpread = Mathf.Min(config.maxSpreadDegrees, currentSpread + config.spreadIncreasePerShot);

            if (cameraRig != null)
            {
                cameraRig.AddRecoil(config.recoilPitchKick, config.recoilYawJitter);
            }

            if (IsVehicleWeapon)
            {
                nextVehicleShotIsRight = !nextVehicleShotIsRight;
            }

            if (ammo <= 0)
            {
                TryStartReload();
            }
        }

        Transform ResolveActiveMuzzle()
        {
            if (!IsVehicleWeapon)
            {
                return muzzle;
            }

            EnsureAltMuzzles();
            Transform chosen = nextVehicleShotIsRight ? vehicleMuzzleRight : vehicleMuzzleLeft;
            if (chosen != null)
            {
                return chosen;
            }

            return vehicleMuzzleLeft != null ? vehicleMuzzleLeft : (vehicleMuzzleRight != null ? vehicleMuzzleRight : muzzle);
        }

        void EnsureAltMuzzles()
        {
            EnsureVehicleMuzzles();
        }

        void EnsureVehicleMuzzles()
        {
            TransformVisualBlend blend = GetComponent<TransformVisualBlend>();
            if (blend != null)
            {
                blend.EnsureHoodMuzzles();
                if (vehicleMuzzleLeft == null)
                {
                    vehicleMuzzleLeft = blend.VehicleMuzzleLeft;
                }

                if (vehicleMuzzleRight == null)
                {
                    vehicleMuzzleRight = blend.VehicleMuzzleRight;
                }
            }

            if (vehicleMuzzleLeft == null)
            {
                vehicleMuzzleLeft = FindDeepChild(transform, "VehicleMuzzle_L");
            }

            if (vehicleMuzzleRight == null)
            {
                vehicleMuzzleRight = FindDeepChild(transform, "VehicleMuzzle_R");
            }

            if (vehicleMuzzleLeft == null)
            {
                vehicleMuzzleLeft = FindDeepChild(transform, "WingMuzzle_L");
            }

            if (vehicleMuzzleRight == null)
            {
                vehicleMuzzleRight = FindDeepChild(transform, "WingMuzzle_R");
            }
        }

        void EnsureAltConfig()
        {
            if (IsAirCharacter)
            {
                EnsureAirConfig();
                return;
            }

            EnsureVehicleConfig();
        }

        void EnsureAirConfig()
        {
            if (airConfig != null)
            {
                return;
            }

            if (runtimeAirConfig == null)
            {
                runtimeAirConfig = ScriptableObject.CreateInstance<WeaponConfig>();
                runtimeAirConfig.name = "Weapon_Kestrel_Air_Runtime";
                runtimeAirConfig.fireRate = 10f;
                runtimeAirConfig.damage = 5f;
                runtimeAirConfig.spreadDegrees = 2.4f;
                runtimeAirConfig.maxSpreadDegrees = 6.8f;
                runtimeAirConfig.spreadIncreasePerShot = 0.38f;
                runtimeAirConfig.spreadRecoveryRate = 6.2f;
                runtimeAirConfig.range = 60f;
                runtimeAirConfig.magazineSize = 40;
                runtimeAirConfig.reloadTime = 1.2f;
                runtimeAirConfig.recoilPitchKick = 0.12f;
                runtimeAirConfig.recoilYawJitter = 0.05f;
                runtimeAirConfig.tracerDuration = 0.05f;
                runtimeAirConfig.muzzleFlashDuration = 0.03f;
            }

            airConfig = runtimeAirConfig;
        }

        void EnsureVehicleConfig()
        {
            if (vehicleConfig != null)
            {
                return;
            }

            if (runtimeVehicleConfig == null)
            {
                runtimeVehicleConfig = ScriptableObject.CreateInstance<WeaponConfig>();
                runtimeVehicleConfig.name = "Weapon_Torque_Vehicle_Runtime";
                runtimeVehicleConfig.fireRate = 9f;
                runtimeVehicleConfig.damage = 5f;
                runtimeVehicleConfig.spreadDegrees = 2.2f;
                runtimeVehicleConfig.maxSpreadDegrees = 6.5f;
                runtimeVehicleConfig.spreadIncreasePerShot = 0.42f;
                runtimeVehicleConfig.spreadRecoveryRate = 6.5f;
                runtimeVehicleConfig.range = 55f;
                runtimeVehicleConfig.magazineSize = 36;
                runtimeVehicleConfig.reloadTime = 1.35f;
                runtimeVehicleConfig.recoilPitchKick = 0.16f;
                runtimeVehicleConfig.recoilYawJitter = 0.06f;
                runtimeVehicleConfig.tracerDuration = 0.055f;
                runtimeVehicleConfig.muzzleFlashDuration = 0.035f;
            }

            vehicleConfig = runtimeVehicleConfig;
        }

        static FormAmmoState CreateFreshState(WeaponConfig weaponConfig)
        {
            return new FormAmmoState
            {
                ammo = weaponConfig != null ? weaponConfig.magazineSize : 0,
                reloading = false,
                reloadTimer = 0f,
                currentSpread = weaponConfig != null ? weaponConfig.spreadDegrees : 0f,
                nextFireTime = 0f,
                initialized = true
            };
        }

        void ApplyState(FormAmmoState state)
        {
            ammo = state.ammo;
            reloading = state.reloading;
            reloadTimer = state.reloadTimer;
            currentSpread = state.currentSpread;
            nextFireTime = state.nextFireTime;
        }

        void SaveActiveState()
        {
            var state = new FormAmmoState
            {
                ammo = ammo,
                reloading = reloading,
                reloadTimer = reloadTimer,
                currentSpread = currentSpread,
                nextFireTime = nextFireTime,
                initialized = true
            };

            if (activeForm != CharacterForm.Robot)
            {
                vehicleState = state;
            }
            else
            {
                robotState = state;
            }
        }

        void TryStartReload()
        {
            if (config == null || reloading || ammo >= config.magazineSize)
            {
                return;
            }

            reloading = true;
            reloadTimer = config.reloadTime;
        }

        void TickReload()
        {
            if (!reloading)
            {
                return;
            }

            reloadTimer -= Time.deltaTime;
            if (reloadTimer <= 0f)
            {
                ammo = config.magazineSize;
                reloading = false;
                reloadTimer = 0f;
                currentSpread = config.spreadDegrees;
            }
        }

        void RecoverSpread()
        {
            if (config == null)
            {
                return;
            }

            currentSpread = Mathf.MoveTowards(currentSpread, config.spreadDegrees, config.spreadRecoveryRate * Time.deltaTime);
        }

        bool RaycastIgnoringOwner(Vector3 origin, Vector3 direction, float range, out RaycastHit bestHit)
        {
            bestHit = default;
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, range, hitMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }

            return found;
        }

        static Vector3 ApplySpread(Vector3 direction, float spreadDegrees)
        {
            if (spreadDegrees <= 0.001f)
            {
                return direction.normalized;
            }

            Vector2 disk = Random.insideUnitCircle * spreadDegrees;
            Quaternion yaw = Quaternion.AngleAxis(disk.x, Vector3.up);
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            if (right.sqrMagnitude < 0.0001f)
            {
                right = Vector3.right;
            }

            Quaternion pitch = Quaternion.AngleAxis(disk.y, right.normalized);
            return (yaw * pitch * direction).normalized;
        }

        void BuildPresentation()
        {
            var tracerObject = new GameObject("WeaponTracer");
            tracerObject.transform.SetParent(transform, false);
            tracer = tracerObject.AddComponent<LineRenderer>();
            tracer.positionCount = 2;
            tracer.startWidth = 0.045f;
            tracer.endWidth = 0.012f;
            tracer.useWorldSpace = true;
            tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tracer.receiveShadows = false;
            tracer.enabled = false;
            tracerMaterial = CreateUnlitMaterial(tracerColor);
            tracer.material = tracerMaterial;
            tracer.startColor = tracerColor;
            tracer.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0.15f);

            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            Collider flashCollider = flash.GetComponent<Collider>();
            if (flashCollider != null)
            {
                Destroy(flashCollider);
            }

            flash.transform.SetParent(transform, false);
            flash.transform.localPosition = Vector3.zero;
            flash.transform.localScale = Vector3.one * 0.28f;
            muzzleFlash = flash.transform;
            muzzleFlashRenderer = flash.GetComponent<Renderer>();
            flashMaterial = CreateUnlitMaterial(muzzleFlashColor);
            muzzleFlashRenderer.sharedMaterial = flashMaterial;
            muzzleFlashRenderer.enabled = false;
            ApplyPresentationForForm();
        }

        void ApplyPresentationForForm()
        {
            bool vehicle = IsVehicleWeapon;
            Color robotTracer = IsAirCharacter ? new Color(0.45f, 0.95f, 1f, 1f) : tracerColor;
            Color robotFlash = IsAirCharacter ? new Color(0.55f, 0.98f, 1f, 1f) : muzzleFlashColor;
            Color activeTracer = vehicle ? vehicleTracerColor : robotTracer;
            Color activeFlash = vehicle ? vehicleMuzzleFlashColor : robotFlash;

            if (tracer != null)
            {
                tracer.startWidth = vehicle ? 0.022f : 0.045f;
                tracer.endWidth = vehicle ? 0.006f : 0.012f;
                tracer.startColor = activeTracer;
                tracer.endColor = new Color(activeTracer.r, activeTracer.g, activeTracer.b, 0.15f);
                ApplyMaterialColor(tracerMaterial, activeTracer);
            }

            ApplyMaterialColor(flashMaterial, activeFlash);
        }

        void ShowTracer(Vector3 start, Vector3 end)
        {
            if (tracer == null)
            {
                return;
            }

            tracer.enabled = true;
            tracer.SetPosition(0, start);
            tracer.SetPosition(1, end);
            tracerTimer = config.tracerDuration;
        }

        void ShowMuzzleFlash(Transform shotMuzzle)
        {
            if (muzzleFlashRenderer == null)
            {
                return;
            }

            muzzleFlashRenderer.enabled = true;
            if (muzzleFlash != null)
            {
                muzzleFlash.position = shotMuzzle != null ? shotMuzzle.position : transform.position;
                float minScale = IsVehicleWeapon ? 0.12f : 0.22f;
                float maxScale = IsVehicleWeapon ? 0.2f : 0.34f;
                muzzleFlash.localScale = Vector3.one * Random.Range(minScale, maxScale);
            }

            flashTimer = config.muzzleFlashDuration;
        }

        void TickPresentation()
        {
            if (tracer != null && tracer.enabled)
            {
                tracerTimer -= Time.deltaTime;
                if (tracerTimer <= 0f)
                {
                    tracer.enabled = false;
                }
            }

            if (muzzleFlashRenderer != null && muzzleFlashRenderer.enabled)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                {
                    muzzleFlashRenderer.enabled = false;
                }
            }
        }

        void HidePresentation()
        {
            if (tracer != null)
            {
                tracer.enabled = false;
            }

            if (muzzleFlashRenderer != null)
            {
                muzzleFlashRenderer.enabled = false;
            }
        }

        static Transform FindDeepChild(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        static void ApplyMaterialColor(Material material, Color color)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
        }

        static Material CreateUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            var material = new Material(shader);
            ApplyMaterialColor(material, color);
            return material;
        }
    }
}
