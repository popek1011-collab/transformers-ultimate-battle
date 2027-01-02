using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Dual-form blaster: Robot Mode uses the character's primary gun, alt-mode uses weaker twin barrels.
    /// Torque: Robot Cannon / Car Blasters. Kestrel: Marksman Rifle / Jet Blasters.
    /// Camera-center aim, muzzle convergence, auto fire, reload, tracers, and recoil stay shared.
    /// Robot Mode carries a primary and a secondary slot with instant swap; alt-modes keep their single gun.
    /// Per-weapon magazines keep transforming mid-fire or mid-reload from jamming the next shot.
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

        const float FireBufferTime = 0.2f;
        const float CancelFireBufferTime = 0.35f;

        [SerializeField] WeaponConfig config = null;
        [SerializeField] WeaponConfig secondaryConfig = null;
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
        FormAmmoState secondaryState;
        FormAmmoState vehicleState;
        CharacterForm activeForm = CharacterForm.Robot;
        int ammo;
        float currentSpread;
        float nextFireTime;
        float reloadTimer;
        bool reloading;
        bool nextVehicleShotIsRight;
        bool secondaryActive;
        int burstRemaining;
        float nextBurstRoundTime;
        float fireBufferTimer;
        RobotMeleeController melee;
        TeamMember teamMember;
        Renderer gunRenderer;
        MaterialPropertyBlock gunTint;
        readonly List<LineRenderer> tracers = new List<LineRenderer>();
        readonly Dictionary<IDamageableTarget, float> shotDamage = new Dictionary<IDamageableTarget, float>();
        Transform muzzleFlash;
        Renderer muzzleFlashRenderer;
        float tracerTimer;
        float flashTimer;
        Material tracerMaterial;
        Material flashMaterial;
        bool combatEnabled = true;
        string beamLabel;
        bool beamActive;
        bool rangeFromMuzzle;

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
        public string WeaponModeLabel => IsBeamActive ? beamLabel : GunLabel;
        string GunLabel => IsVehicleWeapon
            ? (string.IsNullOrEmpty(altWeaponLabel) ? (IsAirWeapon ? "JET BLASTERS" : "CAR BLASTERS") : altWeaponLabel)
            : RobotSlotLabel(secondaryActive);
        public bool HasSecondary => secondaryConfig != null || HasBeam;
        /// <summary>Support characters carry a beam instead of a second gun. Unlike a gun, it also works in alt-mode.</summary>
        public bool HasBeam => !string.IsNullOrEmpty(beamLabel);
        /// <summary>The beam is selected, so Fire drives it and the guns stay quiet.</summary>
        public bool IsBeamActive => beamActive && HasBeam;
        public bool IsSecondaryActive => secondaryActive && !IsVehicleWeapon;
        /// <summary>1 = primary, 2 = secondary, 0 = alt-mode gun.</summary>
        public int ActiveSlot => HasBeam ? (beamActive ? 2 : 1) : IsVehicleWeapon ? 0 : (secondaryActive ? 2 : 1);
        public string StowedWeaponLabel => HasBeam ? (beamActive ? GunLabel : beamLabel) : HasSecondary ? RobotSlotLabel(!secondaryActive) : string.Empty;
        public int StowedAmmo => secondaryActive ? robotState.ammo : secondaryState.ammo;
        WeaponConfig ActiveRobotConfig => secondaryActive ? secondaryConfig : robotConfig;

        public event Action WeaponSwapped;

        string RobotSlotLabel(bool secondary)
        {
            WeaponConfig slot = secondary ? secondaryConfig : RobotConfig;
            if (slot != null && !string.IsNullOrEmpty(slot.displayName))
            {
                return slot.displayName;
            }

            if (secondary)
            {
                return "SECONDARY";
            }

            return string.IsNullOrEmpty(robotWeaponLabel) ? (IsAirCharacter ? "MARKSMAN RIFLE" : "ROBOT CANNON") : robotWeaponLabel;
        }

        /// <summary>
        /// Gives this hero another character's guns for the match. Empty guns keep what the prefab has. A beam label
        /// puts a support beam in slot 2. Robot and alt guns count their range from the muzzle, as bots do.
        /// </summary>
        public void ApplyLoadout(WeaponConfig robot, WeaponConfig alt, string altLabel, string beam)
        {
            beamLabel = beam;
            if (robot != null && alt != null)
            {
                robotConfig = robot;
                secondaryConfig = null;
                altWeaponLabel = altLabel;
                rangeFromMuzzle = true;
                if (IsAirCharacter)
                {
                    airConfig = alt;
                }
                else
                {
                    vehicleConfig = alt;
                }
            }

            RefillMagazines();
        }

        public void SetMuzzles(Transform robot, Transform altLeft, Transform altRight)
        {
            muzzle = robot;
            vehicleMuzzleLeft = altLeft;
            vehicleMuzzleRight = altRight;
        }

        /// <summary>Queues one shot for a transform-to-attack cancel, so a quick tap is never dropped.</summary>
        public void BufferFire()
        {
            fireBufferTimer = CancelFireBufferTime;
        }

        public void KickCamera(float pitch, float yaw)
        {
            if (cameraRig != null)
            {
                cameraRig.AddRecoil(pitch, yaw);
            }
        }

        public void ShakeCamera(float trauma, float decayPerSecond, float maxDegrees, float frequency)
        {
            if (cameraRig != null)
            {
                cameraRig.AddTrauma(trauma, decayPerSecond, maxDegrees, frequency);
            }
        }

        /// <summary>Swaps Primary and Secondary. Robot Mode only; each gun keeps its own ammo and reload.</summary>
        public void SwapWeapon()
        {
            if (HasBeam)
            {
                beamActive = !beamActive;
                burstRemaining = 0;
                fireBufferTimer = 0f;
                HidePresentation();
                WeaponSwapped?.Invoke();
                return;
            }

            if (!HasSecondary || IsVehicleWeapon)
            {
                return;
            }

            SaveActiveState();
            HidePresentation();
            burstRemaining = 0;
            fireBufferTimer = 0f;
            secondaryActive = !secondaryActive;
            config = ActiveRobotConfig;
            ApplyState(secondaryActive ? secondaryState : robotState);
            nextFireTime = Mathf.Max(nextFireTime, Time.time + config.equipTime);
            if (!reloading && ammo <= 0)
            {
                TryStartReload();
            }

            ApplyPresentationForForm();
            SaveActiveState();
            WeaponSwapped?.Invoke();
        }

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
                burstRemaining = 0;
                fireBufferTimer = 0f;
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
            secondaryState = CreateFreshState(secondaryConfig);
            vehicleState = CreateFreshState(AltWeaponConfig);
            secondaryActive = false;
            beamActive = false;
            burstRemaining = 0;
            fireBufferTimer = 0f;
            bool alt = activeForm != CharacterForm.Robot;
            config = alt ? AltWeaponConfig : robotConfig;
            ApplyState(alt ? vehicleState : robotState);
            HidePresentation();
            ApplyPresentationForForm();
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
            secondaryState = CreateFreshState(secondaryConfig);
            vehicleState = CreateFreshState(AltWeaponConfig);
            melee = GetComponent<RobotMeleeController>();
            teamMember = GetComponent<TeamMember>();
            Transform gun = transform.Find("Weapon_R");
            gunRenderer = gun != null ? gun.GetComponent<Renderer>() : null;
            gunTint = new MaterialPropertyBlock();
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

        void OnDisable()
        {
            burstRemaining = 0;
            fireBufferTimer = 0f;
            HidePresentation();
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

            if (GamePauseState.IsPaused)
            {
                fireBufferTimer = 0f;
                return;
            }

            fireBufferTimer = Mathf.Max(0f, fireBufferTimer - Time.deltaTime);
            if (input.PrimaryFirePressedThisFrame)
            {
                fireBufferTimer = Mathf.Max(fireBufferTimer, FireBufferTime);
            }

            if (input.SwapWeaponPressedThisFrame)
            {
                SwapWeapon();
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

            if (IsBeamActive)
            {
                fireBufferTimer = 0f;
                return;
            }

            // A melee swing or stagger always plays out first. Fire still held afterwards shoots right away.
            if (melee != null && melee.IsBusy)
            {
                burstRemaining = 0;
                SaveActiveState();
                return;
            }

            if (reloading)
            {
                burstRemaining = 0;
                SaveActiveState();
                return;
            }

            if (ammo <= 0)
            {
                TryStartReload();
                SaveActiveState();
                return;
            }

            if (burstRemaining > 0)
            {
                if (Time.time >= nextBurstRoundTime)
                {
                    FireRound();
                    SaveActiveState();
                }

                return;
            }

            if ((input.PrimaryFireHeld || fireBufferTimer > 0f) && Time.time >= nextFireTime)
            {
                fireBufferTimer = 0f;
                nextFireTime = Time.time + (1f / Mathf.Max(0.1f, config.fireRate));
                burstRemaining = Mathf.Max(1, config.burstCount);
                FireRound();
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
            burstRemaining = 0;
            fireBufferTimer = 0f;
            activeForm = nextForm;
            EnsureAltConfig();
            bool alt = nextForm != CharacterForm.Robot;
            config = alt ? AltWeaponConfig : ActiveRobotConfig;
            FormAmmoState restored = alt ? vehicleState : (secondaryActive ? secondaryState : robotState);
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

        /// <summary>Spends one round. Shotgun-style guns cast several pellets from it.</summary>
        void FireRound()
        {
            burstRemaining = Mathf.Max(0, burstRemaining - 1);
            nextBurstRoundTime = Time.time + config.burstInterval;
            ammo = Mathf.Max(0, ammo - 1);
            if (teamMember != null)
            {
                teamMember.NotifyAttacked();
            }

            Transform shotMuzzle = ResolveActiveMuzzle();
            Camera cam = aimCamera != null ? aimCamera : Camera.main;
            float fallbackHeight = IsAirWeapon ? 0.62f : (IsVehicleWeapon ? 0.78f : 2.4f);
            Vector3 muzzleOrigin = shotMuzzle != null ? shotMuzzle.position : transform.position + Vector3.up * fallbackHeight;
            shotDamage.Clear();
            int pellets = Mathf.Max(1, config.pelletCount);
            for (int i = 0; i < pellets; i++)
            {
                ShowTracer(i, muzzleOrigin, CastPellet(cam, muzzleOrigin));
            }

            // One hit per target per shot keeps hitmarkers, flash, and KO events clean.
            foreach (KeyValuePair<IDamageableTarget, float> hit in shotDamage)
            {
                hit.Key.ApplyDamage(hit.Value);
            }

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

        Vector3 CastPellet(Camera cam, Vector3 muzzleOrigin)
        {
            if (cam == null)
            {
                return muzzleOrigin + transform.forward * config.range;
            }

            Ray cameraRay = cameraRig != null && cameraRig.gameObject == cam.gameObject
                ? cameraRig.AimRay
                : cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 direction = ApplySpread(cameraRay.direction, currentSpread);

            // The ray starts at the chase camera. Short-range secondaries add that gap back so range means range.
            float range = config.range;
            if (IsSecondaryActive || rangeFromMuzzle)
            {
                range += Vector3.Distance(cameraRay.origin, muzzleOrigin);
            }

            bool found = RaycastIgnoringOwner(cameraRay.origin, direction, range, out RaycastHit hit);
            if (teamMember != null)
            {
                // Starts level with the hero, so a wall between the chase camera and the hero never stops a shot.
                float reach = found ? hit.distance : range;
                float body = Mathf.Clamp(Vector3.Dot(teamMember.AimPoint - cameraRay.origin, direction), 0f, reach);
                float boosted = config.damage * PveDirector.DamageScale(teamMember.Team);
                if (TankShieldWall.TryBlockShot(teamMember.Team, cameraRay.origin + direction * body, cameraRay.origin + direction * reach, boosted, out Vector3 blocked))
                {
                    SquadBot.ReportPlayerHit();
                    return blocked;
                }
            }

            if (!found)
            {
                return cameraRay.origin + direction * range;
            }

            IDamageableTarget target = hit.collider != null ? hit.collider.GetComponentInParent<IDamageableTarget>() : null;
            if (target != null)
            {
                shotDamage.TryGetValue(target, out float total);
                shotDamage[target] = total + config.damage;
            }

            return hit.point;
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
            else if (secondaryActive)
            {
                secondaryState = state;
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

                // Shots pass through teammates.
                if (teamMember != null && TeamMember.AreAllies(teamMember, hit.collider))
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
            tracerMaterial = CreateUnlitMaterial(tracerColor);
            EnsureTracers(1);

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

        void EnsureTracers(int count)
        {
            while (tracers.Count < count)
            {
                var tracerObject = new GameObject("WeaponTracer");
                tracerObject.transform.SetParent(transform, false);
                LineRenderer tracer = tracerObject.AddComponent<LineRenderer>();
                tracer.positionCount = 2;
                tracer.useWorldSpace = true;
                tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tracer.receiveShadows = false;
                tracer.enabled = false;
                tracer.sharedMaterial = tracerMaterial;
                tracers.Add(tracer);
            }
        }

        void ApplyPresentationForForm()
        {
            if (tracerMaterial == null)
            {
                // Not awake yet; BuildPresentation calls back once the visuals exist.
                return;
            }

            bool vehicle = IsVehicleWeapon;
            Color robotTracer = IsAirCharacter ? new Color(0.45f, 0.95f, 1f, 1f) : tracerColor;
            Color robotFlash = IsAirCharacter ? new Color(0.55f, 0.98f, 1f, 1f) : muzzleFlashColor;
            Color activeTracer = vehicle ? vehicleTracerColor : robotTracer;
            Color activeFlash = vehicle ? vehicleMuzzleFlashColor : robotFlash;

            bool secondary = IsSecondaryActive;
            if (secondary)
            {
                activeTracer = config.secondaryTint;
                activeFlash = config.secondaryTint;
            }

            EnsureTracers(config != null ? config.pelletCount : 1);
            for (int i = 0; i < tracers.Count; i++)
            {
                tracers[i].startWidth = vehicle ? 0.022f : 0.045f;
                tracers[i].endWidth = vehicle ? 0.006f : 0.012f;
                tracers[i].startColor = activeTracer;
                tracers[i].endColor = new Color(activeTracer.r, activeTracer.g, activeTracer.b, 0.15f);
            }

            ApplyMaterialColor(tracerMaterial, activeTracer);
            TintGun(secondary);
            ApplyMaterialColor(flashMaterial, activeFlash);
        }

        /// <summary>Greybox stand-in for a gun model swap: the held gun takes the secondary's color.</summary>
        void TintGun(bool secondary)
        {
            if (gunRenderer == null)
            {
                return;
            }

            if (!secondary)
            {
                gunRenderer.SetPropertyBlock(null);
                return;
            }

            gunTint.SetColor("_BaseColor", config.secondaryTint);
            gunTint.SetColor("_Color", config.secondaryTint);
            gunRenderer.SetPropertyBlock(gunTint);
        }

        void ShowTracer(int index, Vector3 start, Vector3 end)
        {
            EnsureTracers(index + 1);
            LineRenderer tracer = tracers[index];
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
            if (tracerTimer > 0f)
            {
                tracerTimer -= Time.deltaTime;
                if (tracerTimer <= 0f)
                {
                    HideTracers();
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

        void HideTracers()
        {
            tracerTimer = 0f;
            for (int i = 0; i < tracers.Count; i++)
            {
                if (tracers[i] != null)
                {
                    tracers[i].enabled = false;
                }
            }
        }

        void HidePresentation()
        {
            HideTracers();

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

        internal static void ApplyMaterialColor(Material material, Color color)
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

        internal static Color ReadMaterialColor(Material material)
        {
            return material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
        }

        internal static Material CreateUnlitMaterial(Color color)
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
