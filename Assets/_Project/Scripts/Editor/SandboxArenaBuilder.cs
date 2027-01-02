using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>
    /// Rebuilds the greybox sandbox, player prefab wiring, and Windows startup scene list.
    /// Safe to run after opening the project if serialized scene references need a refresh.
    /// </summary>
    public static class SandboxArenaBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/SandboxArena.unity";
        public const string PrefabPath = "Assets/_Project/Prefabs/Player_Torque_Greybox.prefab";
        public const string KestrelPrefabPath = "Assets/_Project/Prefabs/Player_Kestrel_Greybox.prefab";
        public const string DummyPrefabPath = "Assets/_Project/Prefabs/TargetDummy_Greybox.prefab";
        public const string ControlsPath = "Assets/_Project/Input/PlayerControls.inputactions";
        public const string WeaponPath = "Assets/_Project/Data/Weapons/Weapon_Torque_Robot.asset";
        public const string VehicleWeaponPath = "Assets/_Project/Data/Weapons/Weapon_Torque_Vehicle.asset";
        public const string VehicleConfigPath = "Assets/_Project/Data/Characters/Torque_VehicleConfig.asset";
        public const string KestrelRobotWeaponPath = "Assets/_Project/Data/Weapons/Weapon_Kestrel_Robot.asset";
        public const string KestrelAirWeaponPath = "Assets/_Project/Data/Weapons/Weapon_Kestrel_Air.asset";
        public const string SecondaryWeaponPath = "Assets/_Project/Data/Weapons/Weapon_Torque_Secondary.asset";
        public const string KestrelSecondaryWeaponPath = "Assets/_Project/Data/Weapons/Weapon_Kestrel_Secondary.asset";
        public const string MeleeConfigPath = "Assets/_Project/Data/Combat/Melee_Torque.asset";
        public const string KestrelMeleeConfigPath = "Assets/_Project/Data/Combat/Melee_Kestrel.asset";
        public const string FlightConfigPath = "Assets/_Project/Data/Characters/Kestrel_FlightConfig.asset";
        public const string EnemyPrefabPath = "Assets/_Project/Prefabs/EnemyBot_Greybox.prefab";
        public const string EnemyConfigPath = "Assets/_Project/Data/Combat/EnemyBotConfig.asset";

        [MenuItem("Transformers Ultimate Battle/Rebuild Sandbox Arena")]
        public static void RebuildFromMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Sandbox Arena", "SandboxArena, Torque/Kestrel prefabs, and build scene list are ready.", "OK");
        }

        public static void BuildAll()
        {
            EnsureFolders();
            Material floorMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Greybox_Floor.mat", new Color(0.18f, 0.20f, 0.24f), 0.15f);
            Material gridMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Greybox_Grid.mat", new Color(0.78f, 0.82f, 0.88f), 0.25f);
            Material lowCoverMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Greybox_LowCover.mat", new Color(0.92f, 0.62f, 0.18f), 0.2f);
            Material highCoverMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Greybox_HighCover.mat", new Color(0.20f, 0.55f, 0.86f), 0.2f);
            Material platformMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Greybox_Platform.mat", new Color(0.36f, 0.78f, 0.62f), 0.2f);
            Material wallMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Greybox_Wall.mat", new Color(0.12f, 0.13f, 0.16f), 0.1f);
            Material bodyMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Torque_Body.mat", new Color(0.55f, 0.58f, 0.62f), 0.35f);
            Material accentMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Torque_Accent.mat", new Color(0.78f, 0.16f, 0.16f), 0.4f);
            Material visorMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Torque_Visor.mat", new Color(0.20f, 0.75f, 0.95f), 0.7f);
            Material wheelMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Torque_Wheel.mat", new Color(0.12f, 0.12f, 0.14f), 0.2f);
            Material headlightMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Torque_Headlight.mat", new Color(0.75f, 0.95f, 1f), 0.85f);
            Material taillightMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Torque_Taillight.mat", new Color(1f, 0.18f, 0.12f), 0.7f);
            Material dummyBodyMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Dummy_Body.mat", new Color(0.86f, 0.28f, 0.22f), 0.25f);
            Material dummyAccentMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Dummy_Accent.mat", new Color(0.18f, 0.18f, 0.20f), 0.3f);
            Material dummyVisorMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Dummy_Visor.mat", new Color(0.95f, 0.82f, 0.22f), 0.7f);
            Material kestrelBodyMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Kestrel_Body.mat", new Color(0.42f, 0.48f, 0.56f), 0.42f);
            Material kestrelAccentMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Kestrel_Accent.mat", new Color(0.18f, 0.82f, 0.95f), 0.55f);
            Material kestrelWhiteMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Kestrel_White.mat", new Color(0.92f, 0.95f, 0.98f), 0.5f);
            Material kestrelVisorMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Kestrel_Visor.mat", new Color(0.25f, 0.9f, 1f), 0.75f);
            Material kestrelThrusterMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Kestrel_Thruster.mat", new Color(0.35f, 0.95f, 1f), 0.85f);
            Material kestrelDarkMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Kestrel_Dark.mat", new Color(0.12f, 0.14f, 0.18f), 0.25f);
            Material enemyBodyMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Enemy_Body.mat", new Color(0.16f, 0.17f, 0.22f), 0.28f);
            Material enemyAccentMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Enemy_Accent.mat", new Color(0.46f, 0.16f, 0.62f), 0.42f);
            Material enemyVisorMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Enemy_Visor.mat", new Color(1f, 0.16f, 0.22f), 0.78f);
            Material enemyDarkMat = GetOrCreateMaterial("Assets/_Project/Art/Materials/Enemy_Dark.mat", new Color(0.08f, 0.08f, 0.1f), 0.2f);
            WeaponConfig weapon = GetOrCreateWeaponConfig();
            WeaponConfig vehicleWeapon = GetOrCreateVehicleWeaponConfig();
            VehicleMovementConfig vehicleConfig = GetOrCreateVehicleConfig();
            WeaponConfig kestrelRobotWeapon = GetOrCreateKestrelRobotWeaponConfig();
            WeaponConfig kestrelAirWeapon = GetOrCreateKestrelAirWeaponConfig();
            AirFlightConfig flightConfig = GetOrCreateFlightConfig();
            EnemyBotConfig enemyConfig = GetOrCreateEnemyConfig();

            GameObject prefabRoot = BuildPlayerPrefab(bodyMat, accentMat, visorMat, wheelMat, headlightMat, taillightMat, weapon, LoadTuning<WeaponConfig>(SecondaryWeaponPath), vehicleWeapon, vehicleConfig, LoadTuning<MeleeConfig>(MeleeConfigPath));
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            Object.DestroyImmediate(prefabRoot);

            GameObject kestrelRoot = BuildKestrelPrefab(kestrelBodyMat, kestrelAccentMat, kestrelWhiteMat, kestrelVisorMat, kestrelThrusterMat, kestrelDarkMat, kestrelRobotWeapon, LoadTuning<WeaponConfig>(KestrelSecondaryWeaponPath), kestrelAirWeapon, flightConfig, LoadTuning<MeleeConfig>(KestrelMeleeConfigPath));
            PrefabUtility.SaveAsPrefabAsset(kestrelRoot, KestrelPrefabPath);
            Object.DestroyImmediate(kestrelRoot);

            GameObject dummyRoot = BuildDummyPrefab(dummyBodyMat, dummyAccentMat, dummyVisorMat);
            PrefabUtility.SaveAsPrefabAsset(dummyRoot, DummyPrefabPath);
            Object.DestroyImmediate(dummyRoot);

            GameObject enemyRoot = BuildEnemyPrefab(enemyBodyMat, enemyAccentMat, enemyVisorMat, enemyDarkMat, enemyConfig);
            PrefabUtility.SaveAsPrefabAsset(enemyRoot, EnemyPrefabPath);
            Object.DestroyImmediate(enemyRoot);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            BuildArena(floorMat, gridMat, lowCoverMat, highCoverMat, platformMat, wallMat);
            WireCameraAndPlayer();
            PlaceTargetDummies();
            PlaceEnemyBots();
            CreateHeroSpawnAndHealth();
            CreateHud();
            CreateCrosshairHud();
            CreateCombatStatusHud();
            EditorSceneManager.SaveScene(scene, ScenePath);
            ConfigureBuildScenes();
            ConfigurePlayModeStartScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void EnsureFolders()
        {
            CreateFolder("Assets/_Project");
            CreateFolder("Assets/_Project/Art");
            CreateFolder("Assets/_Project/Art/Materials");
            CreateFolder("Assets/_Project/Input");
            CreateFolder("Assets/_Project/Prefabs");
            CreateFolder("Assets/_Project/Scenes");
            CreateFolder("Assets/_Project/Scripts");
            CreateFolder("Assets/_Project/Scripts/Character");
            CreateFolder("Assets/_Project/Scripts/Core");
            CreateFolder("Assets/_Project/Scripts/Combat");
            CreateFolder("Assets/_Project/Scripts/UI");
            CreateFolder("Assets/_Project/Scripts/Editor");
            CreateFolder("Assets/_Project/Scripts/Transform");
            CreateFolder("Assets/_Project/Data");
            CreateFolder("Assets/_Project/Data/Weapons");
            CreateFolder("Assets/_Project/Data/Characters");
            CreateFolder("Assets/_Project/Data/Combat");
            CreateFolder("Assets/Settings/Build Profiles");
        }

        static void CreateFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                CreateFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, name);
        }

        static Material GetOrCreateMaterial(string path, Color color, float smoothness)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        static WeaponConfig GetOrCreateWeaponConfig()
        {
            WeaponConfig weapon = AssetDatabase.LoadAssetAtPath<WeaponConfig>(WeaponPath);
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponConfig>();
                AssetDatabase.CreateAsset(weapon, WeaponPath);
            }

            weapon.fireRate = 12f;
            weapon.damage = 12f;
            weapon.spreadDegrees = 0.35f;
            weapon.maxSpreadDegrees = 3.2f;
            weapon.spreadIncreasePerShot = 0.28f;
            weapon.spreadRecoveryRate = 8f;
            weapon.range = 80f;
            weapon.magazineSize = 36;
            weapon.reloadTime = 1.35f;
            weapon.recoilPitchKick = 0.55f;
            weapon.recoilYawJitter = 0.18f;
            weapon.tracerDuration = 0.07f;
            weapon.muzzleFlashDuration = 0.045f;
            EditorUtility.SetDirty(weapon);
            return weapon;
        }

        static WeaponConfig GetOrCreateVehicleWeaponConfig()
        {
            WeaponConfig weapon = AssetDatabase.LoadAssetAtPath<WeaponConfig>(VehicleWeaponPath);
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponConfig>();
                AssetDatabase.CreateAsset(weapon, VehicleWeaponPath);
            }

            weapon.fireRate = 9f;
            weapon.damage = 5f;
            weapon.spreadDegrees = 2.2f;
            weapon.maxSpreadDegrees = 6.5f;
            weapon.spreadIncreasePerShot = 0.42f;
            weapon.spreadRecoveryRate = 6.5f;
            weapon.range = 55f;
            weapon.magazineSize = 36;
            weapon.reloadTime = 1.35f;
            weapon.recoilPitchKick = 0.16f;
            weapon.recoilYawJitter = 0.06f;
            weapon.tracerDuration = 0.055f;
            weapon.muzzleFlashDuration = 0.035f;
            EditorUtility.SetDirty(weapon);
            return weapon;
        }

        static VehicleMovementConfig GetOrCreateVehicleConfig()
        {
            VehicleMovementConfig config = AssetDatabase.LoadAssetAtPath<VehicleMovementConfig>(VehicleConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<VehicleMovementConfig>();
                AssetDatabase.CreateAsset(config, VehicleConfigPath);
            }

            config.maxSpeed = 17f;
            config.reverseSpeed = 5.5f;
            config.acceleration = 46f;
            config.brakeDeceleration = 86f;
            config.coastDeceleration = 38f;
            config.brakeInputDeceleration = 98f;
            config.moveDeadzone = 0.12f;
            config.turnSpeedDegrees = 268f;
            config.highSpeedTurnScale = 0.74f;
            config.steerAlignDegrees = 6f;
            config.reverseEngageAngle = 128f;
            config.reverseEngageSpeed = 3.2f;
            config.gravity = -56f;
            config.groundedStickForce = -32f;
            config.downforce = 28f;
            config.groundProbeDistance = 0.42f;
            config.slopeSlideSpeed = 3.5f;
            config.lateralGrip = 48f;
            config.airControl = 0.16f;
            config.wallSlideRetain = 0.78f;
            config.colliderHeight = 1.48f;
            config.colliderRadius = 0.92f;
            config.bodyRollDegrees = 10f;
            config.bodyPitchDegrees = 6f;
            config.leanRecover = 12f;
            config.leanResponse = 16f;
            config.robotColliderHeight = 4.8f;
            config.robotColliderRadius = 0.85f;
            config.robotColliderCenter = new Vector3(0f, 2.4f, 0f);
            EditorUtility.SetDirty(config);
            return config;
        }

        static WeaponConfig GetOrCreateKestrelRobotWeaponConfig()
        {
            WeaponConfig weapon = AssetDatabase.LoadAssetAtPath<WeaponConfig>(KestrelRobotWeaponPath);
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponConfig>();
                AssetDatabase.CreateAsset(weapon, KestrelRobotWeaponPath);
            }

            weapon.fireRate = 4.5f;
            weapon.damage = 24f;
            weapon.spreadDegrees = 0.15f;
            weapon.maxSpreadDegrees = 1.2f;
            weapon.spreadIncreasePerShot = 0.12f;
            weapon.spreadRecoveryRate = 9.5f;
            weapon.range = 95f;
            weapon.magazineSize = 18;
            weapon.reloadTime = 1.55f;
            weapon.recoilPitchKick = 0.72f;
            weapon.recoilYawJitter = 0.08f;
            weapon.tracerDuration = 0.08f;
            weapon.muzzleFlashDuration = 0.04f;
            EditorUtility.SetDirty(weapon);
            return weapon;
        }

        static WeaponConfig GetOrCreateKestrelAirWeaponConfig()
        {
            WeaponConfig weapon = AssetDatabase.LoadAssetAtPath<WeaponConfig>(KestrelAirWeaponPath);
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponConfig>();
                AssetDatabase.CreateAsset(weapon, KestrelAirWeaponPath);
            }

            weapon.fireRate = 10f;
            weapon.damage = 5f;
            weapon.spreadDegrees = 2.4f;
            weapon.maxSpreadDegrees = 6.8f;
            weapon.spreadIncreasePerShot = 0.38f;
            weapon.spreadRecoveryRate = 6.2f;
            weapon.range = 60f;
            weapon.magazineSize = 40;
            weapon.reloadTime = 1.2f;
            weapon.recoilPitchKick = 0.12f;
            weapon.recoilYawJitter = 0.05f;
            weapon.tracerDuration = 0.05f;
            weapon.muzzleFlashDuration = 0.03f;
            EditorUtility.SetDirty(weapon);
            return weapon;
        }

        static AirFlightConfig GetOrCreateFlightConfig()
        {
            AirFlightConfig config = AssetDatabase.LoadAssetAtPath<AirFlightConfig>(FlightConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<AirFlightConfig>();
                AssetDatabase.CreateAsset(config, FlightConfigPath);
            }

            config.maxSpeed = 20f;
            config.reverseSpeed = 8.5f;
            config.strafeSpeed = 14f;
            config.acceleration = 46f;
            config.hoverDamping = 9.5f;
            config.verticalSpeed = 12.5f;
            config.moveDeadzone = 0.12f;
            config.yawTurnSpeed = 220f;
            config.cameraAimWeight = 1f;
            config.bankRollDegrees = 28f;
            config.pitchTiltDegrees = 16f;
            config.leanResponse = 12f;
            config.minGroundClearance = 1.2f;
            config.softCeiling = 11f;
            config.hardCeiling = 11.5f;
            config.arenaHalfExtent = 22.4f;
            config.ceilingSoftness = 1.5f;
            config.wallSoftness = 1.4f;
            config.wallSlideRetain = 0.9f;
            config.colliderHeight = 1.35f;
            config.colliderRadius = 1.05f;
            config.robotColliderHeight = 4.4f;
            config.robotColliderRadius = 0.68f;
            config.robotColliderCenter = new Vector3(0f, 2.2f, 0f);
            EditorUtility.SetDirty(config);
            return config;
        }

        /// <summary>Loads a hand-tuned asset as is. A rebuild must not reset designer values.</summary>
        static T LoadTuning<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                Debug.LogWarning("Missing tuning asset, creating one with default values: " + path);
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        static void AddMelee(GameObject root, MeleeConfig config, PlayerInputRouter input, CharacterFormController form, BasicLocomotion locomotion, RobotWeaponController weapon)
        {
            SerializedObject so = new SerializedObject(root.AddComponent<RobotMeleeController>());
            so.FindProperty("config").objectReferenceValue = config;
            so.FindProperty("input").objectReferenceValue = input;
            so.FindProperty("form").objectReferenceValue = form;
            so.FindProperty("locomotion").objectReferenceValue = locomotion;
            so.FindProperty("weapon").objectReferenceValue = weapon;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject BuildPlayerPrefab(Material bodyMat, Material accentMat, Material visorMat, Material wheelMat, Material headlightMat, Material taillightMat, WeaponConfig weapon, WeaponConfig secondaryWeapon, WeaponConfig vehicleWeapon, VehicleMovementConfig vehicleConfig, MeleeConfig meleeConfig)
        {
            var root = new GameObject("Player_Torque_Greybox");
            root.tag = "Player";

            CharacterController controller = root.AddComponent<CharacterController>();
            controller.height = 4.8f;
            controller.radius = 0.85f;
            controller.center = new Vector3(0f, 2.4f, 0f);
            controller.slopeLimit = 45f;
            controller.stepOffset = 0.45f;
            controller.skinWidth = 0.08f;
            controller.minMoveDistance = 0f;

            PlayerInputRouter input = root.AddComponent<PlayerInputRouter>();
            BasicLocomotion locomotion = root.AddComponent<BasicLocomotion>();
            RobotWeaponController weaponController = root.AddComponent<RobotWeaponController>();
            GroundVehicleController vehicle = root.AddComponent<GroundVehicleController>();
            TransformVisualBlend visualBlend = root.AddComponent<TransformVisualBlend>();
            CharacterFormController form = root.AddComponent<CharacterFormController>();

            SerializedObject inputSo = new SerializedObject(input);
            inputSo.FindProperty("controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(ControlsPath);
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject locoSo = new SerializedObject(locomotion);
            locoSo.FindProperty("input").objectReferenceValue = input;
            locoSo.FindProperty("walkSpeed").floatValue = 7.5f;
            locoSo.FindProperty("turnSpeedDegrees").floatValue = 900f;
            locoSo.FindProperty("faceCameraForward").boolValue = true;
            locoSo.FindProperty("facingSnapDegrees").floatValue = 0.08f;
            locoSo.FindProperty("groundAcceleration").floatValue = 95f;
            locoSo.FindProperty("groundDeceleration").floatValue = 140f;
            locoSo.FindProperty("moveDeadzone").floatValue = 0.12f;
            locoSo.FindProperty("airControl").floatValue = 0.38f;
            locoSo.FindProperty("jumpHeight").floatValue = 4.25f;
            locoSo.FindProperty("gravity").floatValue = -34f;
            locoSo.FindProperty("fallGravityMultiplier").floatValue = 1.55f;
            locoSo.FindProperty("apexGravityMultiplier").floatValue = 1.35f;
            locoSo.FindProperty("apexSpeedThreshold").floatValue = 2.4f;
            locoSo.FindProperty("jumpCutMultiplier").floatValue = 0.42f;
            locoSo.FindProperty("groundedStickForce").floatValue = -12f;
            locoSo.ApplyModifiedPropertiesWithoutUndo();

            CreateVisual(root.transform, "Pelvis", PrimitiveType.Cube, new Vector3(0f, 1.7f, 0f), new Vector3(1.5f, 0.7f, 0.9f), bodyMat);
            CreateVisual(root.transform, "Torso", PrimitiveType.Cube, new Vector3(0f, 2.7f, 0f), new Vector3(1.8f, 1.4f, 1.0f), accentMat);
            CreateVisual(root.transform, "Head", PrimitiveType.Cube, new Vector3(0f, 3.85f, 0.05f), new Vector3(0.85f, 0.7f, 0.8f), bodyMat);
            CreateVisual(root.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 3.9f, 0.42f), new Vector3(0.7f, 0.22f, 0.12f), visorMat);
            CreateVisual(root.transform, "Shoulder_L", PrimitiveType.Cube, new Vector3(-1.2f, 3.15f, 0f), new Vector3(0.7f, 0.55f, 0.8f), bodyMat);
            CreateVisual(root.transform, "Shoulder_R", PrimitiveType.Cube, new Vector3(1.2f, 3.15f, 0f), new Vector3(0.7f, 0.55f, 0.8f), bodyMat);
            CreateVisual(root.transform, "Arm_L", PrimitiveType.Cube, new Vector3(-1.25f, 2.15f, 0f), new Vector3(0.4f, 1.5f, 0.4f), bodyMat);
            CreateVisual(root.transform, "Arm_R", PrimitiveType.Cube, new Vector3(1.25f, 2.15f, 0f), new Vector3(0.4f, 1.5f, 0.4f), bodyMat);
            CreateVisual(root.transform, "Leg_L", PrimitiveType.Cube, new Vector3(-0.4f, 0.75f, 0f), new Vector3(0.5f, 1.5f, 0.55f), bodyMat);
            CreateVisual(root.transform, "Leg_R", PrimitiveType.Cube, new Vector3(0.4f, 0.75f, 0f), new Vector3(0.5f, 1.5f, 0.55f), bodyMat);
            CreateVisual(root.transform, "Weapon_R", PrimitiveType.Cube, new Vector3(1.25f, 2.38f, 0.42f), new Vector3(0.28f, 0.28f, 0.95f), accentMat);

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(1.25f, 2.55f, 0.72f);

            BuildVehicleRig(root.transform, bodyMat, accentMat, visorMat, wheelMat, headlightMat, taillightMat);
            Transform vehicleMuzzleLeft = root.transform.Find("VehicleRig/LeanRoot/VehicleMuzzle_L");
            Transform vehicleMuzzleRight = root.transform.Find("VehicleRig/LeanRoot/VehicleMuzzle_R");

            SerializedObject weaponSo = new SerializedObject(weaponController);
            weaponSo.FindProperty("config").objectReferenceValue = weapon;
            weaponSo.FindProperty("secondaryConfig").objectReferenceValue = secondaryWeapon;
            weaponSo.FindProperty("vehicleConfig").objectReferenceValue = vehicleWeapon;
            weaponSo.FindProperty("input").objectReferenceValue = input;
            weaponSo.FindProperty("form").objectReferenceValue = form;
            weaponSo.FindProperty("muzzle").objectReferenceValue = muzzle.transform;
            weaponSo.FindProperty("vehicleMuzzleLeft").objectReferenceValue = vehicleMuzzleLeft;
            weaponSo.FindProperty("vehicleMuzzleRight").objectReferenceValue = vehicleMuzzleRight;
            weaponSo.ApplyModifiedPropertiesWithoutUndo();
            AddMelee(root, meleeConfig, input, form, locomotion, weaponController);

            SerializedObject vehicleSo = new SerializedObject(vehicle);
            vehicleSo.FindProperty("input").objectReferenceValue = input;
            vehicleSo.FindProperty("config").objectReferenceValue = vehicleConfig;
            vehicleSo.FindProperty("visualBlend").objectReferenceValue = visualBlend;
            vehicleSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject formSo = new SerializedObject(form);
            formSo.FindProperty("input").objectReferenceValue = input;
            formSo.FindProperty("locomotion").objectReferenceValue = locomotion;
            formSo.FindProperty("vehicle").objectReferenceValue = vehicle;
            formSo.FindProperty("weapon").objectReferenceValue = weaponController;
            formSo.FindProperty("visualBlend").objectReferenceValue = visualBlend;
            formSo.FindProperty("vehicleConfig").objectReferenceValue = vehicleConfig;
            formSo.FindProperty("allowedAltMode").enumValueIndex = (int)AltModeKind.GroundVehicle;
            formSo.FindProperty("characterDisplayName").stringValue = "Torque";
            formSo.FindProperty("characterRoleLabel").stringValue = "Ground";
            formSo.FindProperty("transformDuration").floatValue = 0.36f;
            formSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject blendSo = new SerializedObject(visualBlend);
            blendSo.FindProperty("altMode").enumValueIndex = (int)AltModeKind.GroundVehicle;
            blendSo.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        static GameObject BuildKestrelPrefab(Material bodyMat, Material accentMat, Material whiteMat, Material visorMat, Material thrusterMat, Material darkMat, WeaponConfig robotWeapon, WeaponConfig secondaryWeapon, WeaponConfig airWeapon, AirFlightConfig flightConfig, MeleeConfig meleeConfig)
        {
            var root = new GameObject("Player_Kestrel_Greybox");
            root.tag = "Player";

            CharacterController controller = root.AddComponent<CharacterController>();
            controller.height = 4.4f;
            controller.radius = 0.68f;
            controller.center = new Vector3(0f, 2.2f, 0f);
            controller.slopeLimit = 45f;
            controller.stepOffset = 0.4f;
            controller.skinWidth = 0.08f;
            controller.minMoveDistance = 0f;

            PlayerInputRouter input = root.AddComponent<PlayerInputRouter>();
            BasicLocomotion locomotion = root.AddComponent<BasicLocomotion>();
            RobotWeaponController weaponController = root.AddComponent<RobotWeaponController>();
            AirVehicleController air = root.AddComponent<AirVehicleController>();
            TransformVisualBlend visualBlend = root.AddComponent<TransformVisualBlend>();
            CharacterFormController form = root.AddComponent<CharacterFormController>();

            SerializedObject inputSo = new SerializedObject(input);
            inputSo.FindProperty("controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(ControlsPath);
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject locoSo = new SerializedObject(locomotion);
            locoSo.FindProperty("input").objectReferenceValue = input;
            locoSo.FindProperty("walkSpeed").floatValue = 7.5f;
            locoSo.FindProperty("turnSpeedDegrees").floatValue = 980f;
            locoSo.FindProperty("faceCameraForward").boolValue = true;
            locoSo.FindProperty("jumpHeight").floatValue = 4.05f;
            locoSo.ApplyModifiedPropertiesWithoutUndo();

            CreateVisual(root.transform, "Pelvis", PrimitiveType.Cube, new Vector3(0f, 1.62f, 0f), new Vector3(1.05f, 0.58f, 0.72f), bodyMat);
            CreateVisual(root.transform, "Torso", PrimitiveType.Cube, new Vector3(0f, 2.52f, 0f), new Vector3(1.22f, 1.22f, 0.78f), accentMat);
            CreateVisual(root.transform, "Head", PrimitiveType.Cube, new Vector3(0f, 3.52f, 0.04f), new Vector3(0.62f, 0.58f, 0.62f), whiteMat);
            CreateVisual(root.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 3.56f, 0.34f), new Vector3(0.52f, 0.16f, 0.1f), visorMat);
            CreateVisual(root.transform, "Shoulder_L", PrimitiveType.Cube, new Vector3(-0.86f, 2.95f, 0f), new Vector3(0.48f, 0.38f, 0.58f), bodyMat);
            CreateVisual(root.transform, "Shoulder_R", PrimitiveType.Cube, new Vector3(0.86f, 2.95f, 0f), new Vector3(0.48f, 0.38f, 0.58f), bodyMat);
            CreateVisual(root.transform, "Arm_L", PrimitiveType.Cube, new Vector3(-0.9f, 2.05f, 0f), new Vector3(0.28f, 1.35f, 0.28f), bodyMat);
            CreateVisual(root.transform, "Arm_R", PrimitiveType.Cube, new Vector3(0.9f, 2.05f, 0f), new Vector3(0.28f, 1.35f, 0.28f), bodyMat);
            CreateVisual(root.transform, "Leg_L", PrimitiveType.Cube, new Vector3(-0.28f, 0.72f, 0f), new Vector3(0.34f, 1.44f, 0.4f), bodyMat);
            CreateVisual(root.transform, "Leg_R", PrimitiveType.Cube, new Vector3(0.28f, 0.72f, 0f), new Vector3(0.34f, 1.44f, 0.4f), bodyMat);
            CreateVisual(root.transform, "Weapon_R", PrimitiveType.Cube, new Vector3(0.9f, 2.28f, 0.48f), new Vector3(0.16f, 0.16f, 1.25f), whiteMat);

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0.9f, 2.4f, 1.12f);

            BuildAirRig(root.transform, bodyMat, accentMat, whiteMat, visorMat, thrusterMat, darkMat);
            Transform wingMuzzleLeft = root.transform.Find("AirRig/LeanRoot/WingMuzzle_L");
            Transform wingMuzzleRight = root.transform.Find("AirRig/LeanRoot/WingMuzzle_R");

            SerializedObject weaponSo = new SerializedObject(weaponController);
            weaponSo.FindProperty("config").objectReferenceValue = robotWeapon;
            weaponSo.FindProperty("secondaryConfig").objectReferenceValue = secondaryWeapon;
            weaponSo.FindProperty("airConfig").objectReferenceValue = airWeapon;
            weaponSo.FindProperty("robotWeaponLabel").stringValue = "MARKSMAN RIFLE";
            weaponSo.FindProperty("altWeaponLabel").stringValue = "JET BLASTERS";
            weaponSo.FindProperty("input").objectReferenceValue = input;
            weaponSo.FindProperty("form").objectReferenceValue = form;
            weaponSo.FindProperty("muzzle").objectReferenceValue = muzzle.transform;
            weaponSo.FindProperty("vehicleMuzzleLeft").objectReferenceValue = wingMuzzleLeft;
            weaponSo.FindProperty("vehicleMuzzleRight").objectReferenceValue = wingMuzzleRight;
            weaponSo.ApplyModifiedPropertiesWithoutUndo();
            AddMelee(root, meleeConfig, input, form, locomotion, weaponController);

            SerializedObject airSo = new SerializedObject(air);
            airSo.FindProperty("input").objectReferenceValue = input;
            airSo.FindProperty("config").objectReferenceValue = flightConfig;
            airSo.FindProperty("visualBlend").objectReferenceValue = visualBlend;
            airSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject blendSo = new SerializedObject(visualBlend);
            blendSo.FindProperty("altMode").enumValueIndex = (int)AltModeKind.AirVehicle;
            blendSo.FindProperty("burstColor").colorValue = new Color(0.35f, 0.95f, 1f, 1f);
            blendSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject formSo = new SerializedObject(form);
            formSo.FindProperty("input").objectReferenceValue = input;
            formSo.FindProperty("locomotion").objectReferenceValue = locomotion;
            formSo.FindProperty("airVehicle").objectReferenceValue = air;
            formSo.FindProperty("weapon").objectReferenceValue = weaponController;
            formSo.FindProperty("visualBlend").objectReferenceValue = visualBlend;
            formSo.FindProperty("flightConfig").objectReferenceValue = flightConfig;
            formSo.FindProperty("allowedAltMode").enumValueIndex = (int)AltModeKind.AirVehicle;
            formSo.FindProperty("characterDisplayName").stringValue = "Kestrel";
            formSo.FindProperty("characterRoleLabel").stringValue = "Air";
            formSo.FindProperty("transformDuration").floatValue = 0.36f;
            formSo.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        static void BuildAirRig(Transform parent, Material bodyMat, Material accentMat, Material whiteMat, Material visorMat, Material thrusterMat, Material darkMat)
        {
            var rig = new GameObject("AirRig");
            rig.transform.SetParent(parent, false);
            var lean = new GameObject("LeanRoot");
            lean.transform.SetParent(rig.transform, false);

            CreateVisual(lean.transform, "Fuselage", PrimitiveType.Cube, new Vector3(0f, 0.62f, 0.05f), new Vector3(0.85f, 0.42f, 3.15f), bodyMat);
            CreateVisual(lean.transform, "Nose", PrimitiveType.Cube, new Vector3(0f, 0.58f, 1.72f), new Vector3(0.48f, 0.28f, 0.7f), whiteMat);
            CreateVisual(lean.transform, "Cockpit", PrimitiveType.Cube, new Vector3(0f, 0.88f, 0.55f), new Vector3(0.52f, 0.28f, 0.85f), visorMat);
            CreateVisualRotated(lean.transform, "Wing_L", PrimitiveType.Cube, new Vector3(-1.35f, 0.58f, -0.05f), Quaternion.Euler(0f, 18f, 0f), new Vector3(1.85f, 0.08f, 0.72f), accentMat);
            CreateVisualRotated(lean.transform, "Wing_R", PrimitiveType.Cube, new Vector3(1.35f, 0.58f, -0.05f), Quaternion.Euler(0f, -18f, 0f), new Vector3(1.85f, 0.08f, 0.72f), accentMat);
            CreateVisual(lean.transform, "Tail", PrimitiveType.Cube, new Vector3(0f, 0.7f, -1.55f), new Vector3(0.7f, 0.1f, 0.42f), whiteMat);
            CreateVisual(lean.transform, "Fin", PrimitiveType.Cube, new Vector3(0f, 1.05f, -1.48f), new Vector3(0.08f, 0.62f, 0.38f), accentMat);
            CreateVisual(lean.transform, "Thruster_L", PrimitiveType.Cube, new Vector3(-0.28f, 0.58f, -1.72f), new Vector3(0.28f, 0.28f, 0.42f), thrusterMat);
            CreateVisual(lean.transform, "Thruster_R", PrimitiveType.Cube, new Vector3(0.28f, 0.58f, -1.72f), new Vector3(0.28f, 0.28f, 0.42f), thrusterMat);
            CreateVisual(lean.transform, "WingBlaster_L", PrimitiveType.Cube, new Vector3(-2.15f, 0.58f, 0.22f), new Vector3(0.18f, 0.12f, 0.48f), darkMat);
            CreateVisual(lean.transform, "WingBlaster_R", PrimitiveType.Cube, new Vector3(2.15f, 0.58f, 0.22f), new Vector3(0.18f, 0.12f, 0.48f), darkMat);
            CreateMuzzle(lean.transform, "WingMuzzle_L", new Vector3(-2.15f, 0.58f, 0.5f));
            CreateMuzzle(lean.transform, "WingMuzzle_R", new Vector3(2.15f, 0.58f, 0.5f));
            rig.SetActive(false);
        }

        static void CreateVisualRotated(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material)
        {
            GameObject visual = GameObject.CreatePrimitive(type);
            visual.name = name;
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = localPosition;
            visual.transform.localRotation = localRotation;
            visual.transform.localScale = localScale;
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static void BuildVehicleRig(Transform parent, Material bodyMat, Material accentMat, Material visorMat, Material wheelMat, Material headlightMat, Material taillightMat)
        {
            var rig = new GameObject("VehicleRig");
            rig.transform.SetParent(parent, false);
            var lean = new GameObject("LeanRoot");
            lean.transform.SetParent(rig.transform, false);

            CreateVisual(lean.transform, "Chassis", PrimitiveType.Cube, new Vector3(0f, 0.52f, 0.05f), new Vector3(1.85f, 0.42f, 3.35f), bodyMat);
            CreateVisual(lean.transform, "Hood", PrimitiveType.Cube, new Vector3(0f, 0.7f, 1.05f), new Vector3(1.55f, 0.22f, 1.15f), accentMat);
            CreateVisual(lean.transform, "Cabin", PrimitiveType.Cube, new Vector3(0f, 0.92f, -0.15f), new Vector3(1.35f, 0.38f, 1.15f), bodyMat);
            CreateVisual(lean.transform, "Spoiler", PrimitiveType.Cube, new Vector3(0f, 1.05f, -1.55f), new Vector3(1.7f, 0.1f, 0.38f), accentMat);
            CreateVisual(lean.transform, "Thruster_L", PrimitiveType.Cube, new Vector3(-0.48f, 0.58f, -1.72f), new Vector3(0.32f, 0.28f, 0.42f), visorMat);
            CreateVisual(lean.transform, "Thruster_R", PrimitiveType.Cube, new Vector3(0.48f, 0.58f, -1.72f), new Vector3(0.32f, 0.28f, 0.42f), visorMat);
            CreateWheel(lean.transform, "Wheel_FL", new Vector3(-0.92f, 0.38f, 1.05f), new Vector3(0.72f, 0.18f, 0.72f), wheelMat);
            CreateWheel(lean.transform, "Wheel_FR", new Vector3(0.92f, 0.38f, 1.05f), new Vector3(0.72f, 0.18f, 0.72f), wheelMat);
            CreateWheel(lean.transform, "Wheel_RL", new Vector3(-0.92f, 0.38f, -1.12f), new Vector3(0.76f, 0.2f, 0.76f), wheelMat);
            CreateWheel(lean.transform, "Wheel_RR", new Vector3(0.92f, 0.38f, -1.12f), new Vector3(0.76f, 0.2f, 0.76f), wheelMat);
            CreateVisual(lean.transform, "Headlight_L", PrimitiveType.Cube, new Vector3(-0.52f, 0.62f, 1.68f), new Vector3(0.32f, 0.14f, 0.1f), headlightMat);
            CreateVisual(lean.transform, "Headlight_R", PrimitiveType.Cube, new Vector3(0.52f, 0.62f, 1.68f), new Vector3(0.32f, 0.14f, 0.1f), headlightMat);
            CreateVisual(lean.transform, "Taillight_L", PrimitiveType.Cube, new Vector3(-0.58f, 0.62f, -1.64f), new Vector3(0.3f, 0.12f, 0.08f), taillightMat);
            CreateVisual(lean.transform, "Taillight_R", PrimitiveType.Cube, new Vector3(0.58f, 0.62f, -1.64f), new Vector3(0.3f, 0.12f, 0.08f), taillightMat);
            CreateVisual(lean.transform, "HoodBlaster_L", PrimitiveType.Cube, new Vector3(-0.42f, 0.78f, 1.52f), new Vector3(0.16f, 0.1f, 0.38f), accentMat);
            CreateVisual(lean.transform, "HoodBlaster_R", PrimitiveType.Cube, new Vector3(0.42f, 0.78f, 1.52f), new Vector3(0.16f, 0.1f, 0.38f), accentMat);
            CreateMuzzle(lean.transform, "VehicleMuzzle_L", new Vector3(-0.42f, 0.78f, 1.74f));
            CreateMuzzle(lean.transform, "VehicleMuzzle_R", new Vector3(0.42f, 0.78f, 1.74f));
            rig.SetActive(false);
        }

        static void CreateMuzzle(Transform parent, string name, Vector3 localPosition)
        {
            var muzzle = new GameObject(name);
            muzzle.transform.SetParent(parent, false);
            muzzle.transform.localPosition = localPosition;
            muzzle.transform.localRotation = Quaternion.identity;
        }

        static void CreateWheel(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = name;
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = localPosition;
            visual.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            visual.transform.localScale = localScale;
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static EnemyBotConfig GetOrCreateEnemyConfig()
        {
            EnemyBotConfig config = AssetDatabase.LoadAssetAtPath<EnemyBotConfig>(EnemyConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<EnemyBotConfig>();
                AssetDatabase.CreateAsset(config, EnemyConfigPath);
            }

            config.groundMaxHealth = 84f;
            config.airMaxHealth = 72f;
            config.respawnDelay = 5f;
            config.sightRange = 42f;
            config.fireRange = 34f;
            config.loseSightGrace = 0.55f;
            config.groundMoveSpeed = 4.2f;
            config.groundTurnSpeed = 240f;
            config.strafeDistance = 3.4f;
            config.strafeInterval = 1.35f;
            config.waypointArriveDistance = 1.15f;
            config.airCruiseSpeed = 6.4f;
            config.airTurnSpeed = 160f;
            config.airMinAltitude = 5f;
            config.airMaxAltitude = 8f;
            config.airArenaHalfExtent = 18.5f;
            config.airBobAmplitude = 0.35f;
            config.airBobSpeed = 1.15f;
            config.projectileSpeed = 28f;
            config.projectileLifetime = 2.8f;
            config.projectileRadius = 0.16f;
            config.groundDamage = 9f;
            config.airDamage = 7f;
            config.groundBurstCount = 3;
            config.airBurstCount = 4;
            config.burstShotInterval = 0.18f;
            config.telegraphDuration = 0.38f;
            config.burstPause = 1.15f;
            config.aimErrorDegrees = 2.4f;
            EditorUtility.SetDirty(config);
            return config;
        }

        static GameObject BuildEnemyPrefab(Material bodyMat, Material accentMat, Material visorMat, Material darkMat, EnemyBotConfig config)
        {
            GameObject root = EnemyBotFactory.Create("EnemyBot_Greybox", EnemyBotRole.GroundTrooper, Vector3.zero, config, EnemyBotFactory.DefaultPatrol(EnemyBotRole.GroundTrooper, Vector3.zero));
            _ = bodyMat;
            _ = accentMat;
            _ = visorMat;
            _ = darkMat;
            return root;
        }

        static GameObject BuildDummyPrefab(Material bodyMat, Material accentMat, Material visorMat)
        {
            var root = new GameObject("TargetDummy_Greybox");
            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 0.55f;
            capsule.height = 2.4f;
            capsule.center = new Vector3(0f, 1.2f, 0f);
            root.AddComponent<TargetDummy>();
            CreateVisual(root.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 1.15f, 0f), new Vector3(0.95f, 1.3f, 0.7f), bodyMat);
            CreateVisual(root.transform, "Head", PrimitiveType.Cube, new Vector3(0f, 2.05f, 0f), new Vector3(0.62f, 0.5f, 0.55f), accentMat);
            CreateVisual(root.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 2.08f, 0.28f), new Vector3(0.42f, 0.14f, 0.08f), visorMat);
            return root;
        }

        static void CreateVisual(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject visual = GameObject.CreatePrimitive(type);
            visual.name = name;
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = localPosition;
            visual.transform.localScale = localScale;
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static void BuildArena(Material floorMat, Material gridMat, Material lowCoverMat, Material highCoverMat, Material platformMat, Material wallMat)
        {
            var arena = new GameObject("SandboxArena");

            CreateBox(arena.transform, "Floor", new Vector3(0f, -0.25f, 0f), new Vector3(48f, 0.5f, 48f), floorMat);

            for (int i = -5; i <= 5; i++)
            {
                CreateBox(arena.transform, $"Grid_X_{i}", new Vector3(i * 4f, 0.01f, 0f), new Vector3(0.12f, 0.02f, 48f), gridMat);
                CreateBox(arena.transform, $"Grid_Z_{i}", new Vector3(0f, 0.01f, i * 4f), new Vector3(48f, 0.02f, 0.12f), gridMat);
            }

            CreateBox(arena.transform, "LowCover_A", new Vector3(-6f, 0.7f, 4f), new Vector3(3.2f, 1.4f, 1.2f), lowCoverMat);
            CreateBox(arena.transform, "LowCover_B", new Vector3(7f, 0.7f, -3f), new Vector3(2.4f, 1.4f, 2.4f), lowCoverMat);
            CreateBox(arena.transform, "LowCover_C", new Vector3(-2f, 0.7f, -8f), new Vector3(4.0f, 1.4f, 1.1f), lowCoverMat);
            CreateBox(arena.transform, "HighCover_A", new Vector3(4f, 1.7f, 7f), new Vector3(1.6f, 3.4f, 3.6f), highCoverMat);
            CreateBox(arena.transform, "HighCover_B", new Vector3(-9f, 1.7f, -5f), new Vector3(3.4f, 3.4f, 1.6f), highCoverMat);
            CreateBox(arena.transform, "Platform_Low", new Vector3(-14f, 1.1f, 12f), new Vector3(8f, 2.2f, 8f), platformMat);
            CreateBox(arena.transform, "Platform_High", new Vector3(14f, 2.0f, -12f), new Vector3(8f, 4.0f, 8f), platformMat);

            CreateBox(arena.transform, "Wall_North", new Vector3(0f, 16f, 24.5f), new Vector3(50f, 32f, 1f), wallMat);
            CreateBox(arena.transform, "Wall_South", new Vector3(0f, 16f, -24.5f), new Vector3(50f, 32f, 1f), wallMat);
            CreateBox(arena.transform, "Wall_East", new Vector3(24.5f, 16f, 0f), new Vector3(1f, 32f, 50f), wallMat);
            CreateBox(arena.transform, "Wall_West", new Vector3(-24.5f, 16f, 0f), new Vector3(1f, 32f, 50f), wallMat);
        }

        static void CreateBox(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(box, StaticEditorFlags.BatchingStatic);
        }

        static void WireCameraAndPlayer()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.transform.position = new Vector3(0f, 0.05f, 0f);
            player.transform.rotation = Quaternion.identity;

            GameObject kestrelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KestrelPrefabPath);
            GameObject kestrel = kestrelPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(kestrelPrefab) : null;
            if (kestrel != null)
            {
                kestrel.transform.position = new Vector3(0f, 0.05f, 0f);
                kestrel.transform.rotation = Quaternion.identity;
                kestrel.SetActive(false);
            }

            Camera camera = Camera.main;
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }

            camera.nearClipPlane = 0.12f;
            camera.fieldOfView = 60f;
            ThirdPersonCameraRig rig = camera.GetComponent<ThirdPersonCameraRig>();
            if (rig == null)
            {
                rig = camera.gameObject.AddComponent<ThirdPersonCameraRig>();
            }

            ControllerAimAssist aimAssist = camera.GetComponent<ControllerAimAssist>();
            if (aimAssist == null)
            {
                aimAssist = camera.gameObject.AddComponent<ControllerAimAssist>();
            }

            SerializedObject assistSo = new SerializedObject(aimAssist);
            assistSo.FindProperty("input").objectReferenceValue = player.GetComponent<PlayerInputRouter>();
            assistSo.FindProperty("aimCamera").objectReferenceValue = camera;
            assistSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject rigSo = new SerializedObject(rig);
            rigSo.FindProperty("followTarget").objectReferenceValue = player.transform;
            rigSo.FindProperty("input").objectReferenceValue = player.GetComponent<PlayerInputRouter>();
            rigSo.FindProperty("aimAssist").objectReferenceValue = aimAssist;
            rigSo.FindProperty("pivotOffset").vector3Value = new Vector3(0f, 4.65f, 0f);
            rigSo.FindProperty("shoulderOffset").vector3Value = new Vector3(0.7f, 0.95f, -6.4f);
            rigSo.FindProperty("defaultPitch").floatValue = 22f;
            rigSo.FindProperty("minPitch").floatValue = -42f;
            rigSo.FindProperty("maxPitch").floatValue = 72f;
            rigSo.FindProperty("vehiclePivotOffset").vector3Value = new Vector3(0f, 3.45f, 0f);
            rigSo.FindProperty("vehicleShoulderOffset").vector3Value = new Vector3(0f, 1.35f, -8.8f);
            rigSo.FindProperty("vehiclePitchBias").floatValue = 7f;
            rigSo.FindProperty("robotFov").floatValue = 60f;
            rigSo.FindProperty("vehicleFov").floatValue = 70f;
            rigSo.FindProperty("airPivotOffset").vector3Value = new Vector3(0f, 2.85f, 0f);
            rigSo.FindProperty("airShoulderOffset").vector3Value = new Vector3(0f, 1.55f, -9.6f);
            rigSo.FindProperty("airPitchBias").floatValue = 4f;
            rigSo.FindProperty("airFov").floatValue = 74f;
            rigSo.FindProperty("framingSmoothTime").floatValue = 0.18f;
            rigSo.FindProperty("fovPunchRecover").floatValue = 10f;
            rigSo.ApplyModifiedPropertiesWithoutUndo();
            rig.SetFollowTarget(player.transform);

            RobotWeaponController weapon = player.GetComponent<RobotWeaponController>();
            if (weapon != null)
            {
                SerializedObject weaponSo = new SerializedObject(weapon);
                weaponSo.FindProperty("aimCamera").objectReferenceValue = camera;
                weaponSo.FindProperty("cameraRig").objectReferenceValue = rig;
                weaponSo.FindProperty("form").objectReferenceValue = player.GetComponent<CharacterFormController>();
                weaponSo.FindProperty("vehicleConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<WeaponConfig>(VehicleWeaponPath);
                weaponSo.ApplyModifiedPropertiesWithoutUndo();
            }

            BasicLocomotion locomotion = player.GetComponent<BasicLocomotion>();
            SerializedObject locoSo = new SerializedObject(locomotion);
            locoSo.FindProperty("cameraTransform").objectReferenceValue = camera.transform;
            locoSo.ApplyModifiedPropertiesWithoutUndo();

            GroundVehicleController vehicle = player.GetComponent<GroundVehicleController>();
            if (vehicle != null)
            {
                SerializedObject vehicleSo = new SerializedObject(vehicle);
                vehicleSo.FindProperty("cameraTransform").objectReferenceValue = camera.transform;
                vehicleSo.ApplyModifiedPropertiesWithoutUndo();
            }

            CharacterFormController form = player.GetComponent<CharacterFormController>();
            if (form != null)
            {
                SerializedObject formSo = new SerializedObject(form);
                formSo.FindProperty("cameraRig").objectReferenceValue = rig;
                formSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (kestrel != null)
            {
                RobotWeaponController kestrelWeapon = kestrel.GetComponent<RobotWeaponController>();
                if (kestrelWeapon != null)
                {
                    SerializedObject kestrelWeaponSo = new SerializedObject(kestrelWeapon);
                    kestrelWeaponSo.FindProperty("aimCamera").objectReferenceValue = camera;
                    kestrelWeaponSo.FindProperty("cameraRig").objectReferenceValue = rig;
                    kestrelWeaponSo.ApplyModifiedPropertiesWithoutUndo();
                }

                BasicLocomotion kestrelLoco = kestrel.GetComponent<BasicLocomotion>();
                if (kestrelLoco != null)
                {
                    SerializedObject kestrelLocoSo = new SerializedObject(kestrelLoco);
                    kestrelLocoSo.FindProperty("cameraTransform").objectReferenceValue = camera.transform;
                    kestrelLocoSo.ApplyModifiedPropertiesWithoutUndo();
                }

                AirVehicleController kestrelAir = kestrel.GetComponent<AirVehicleController>();
                if (kestrelAir != null)
                {
                    SerializedObject kestrelAirSo = new SerializedObject(kestrelAir);
                    kestrelAirSo.FindProperty("cameraTransform").objectReferenceValue = camera.transform;
                    kestrelAirSo.ApplyModifiedPropertiesWithoutUndo();
                }

                CharacterFormController kestrelForm = kestrel.GetComponent<CharacterFormController>();
                if (kestrelForm != null)
                {
                    SerializedObject kestrelFormSo = new SerializedObject(kestrelForm);
                    kestrelFormSo.FindProperty("cameraRig").objectReferenceValue = rig;
                    kestrelFormSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            var switcherObject = new GameObject("SandboxCharacterSwitcher");
            SandboxCharacterSwitcher switcher = switcherObject.AddComponent<SandboxCharacterSwitcher>();
            SerializedObject switcherSo = new SerializedObject(switcher);
            switcherSo.FindProperty("torquePlayer").objectReferenceValue = player;
            switcherSo.FindProperty("kestrelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(KestrelPrefabPath);
            switcherSo.FindProperty("kestrelPlayer").objectReferenceValue = kestrel;
            switcherSo.FindProperty("cameraRig").objectReferenceValue = rig;
            switcherSo.FindProperty("aimCamera").objectReferenceValue = camera;
            switcherSo.FindProperty("aimAssist").objectReferenceValue = aimAssist;
            switcherSo.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreateHud()
        {
            var hud = new GameObject("InputDeviceHud");
            InputDeviceHud hudComponent = hud.AddComponent<InputDeviceHud>();
            PlayerInputRouter input = Object.FindAnyObjectByType<PlayerInputRouter>();
            SerializedObject so = new SerializedObject(hudComponent);
            so.FindProperty("input").objectReferenceValue = input;
            so.FindProperty("form").objectReferenceValue = input != null ? input.GetComponent<CharacterFormController>() : null;
            so.FindProperty("weapon").objectReferenceValue = input != null ? input.GetComponent<RobotWeaponController>() : null;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreateHeroSpawnAndHealth()
        {
            var spawn = new GameObject("HeroSpawnPoint");
            spawn.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.identity);

            var healthObject = new GameObject("PlayerHealth");
            PlayerHealth health = healthObject.AddComponent<PlayerHealth>();
            SerializedObject healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 120f;
            healthSo.FindProperty("regenDelay").floatValue = 4f;
            healthSo.FindProperty("regenPerSecond").floatValue = 18f;
            healthSo.FindProperty("respawnDelay").floatValue = 3f;
            healthSo.FindProperty("heroSpawnPoint").objectReferenceValue = spawn.transform;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var bootstrapObject = new GameObject("CombatSandboxBootstrap");
            CombatSandboxBootstrap bootstrap = bootstrapObject.AddComponent<CombatSandboxBootstrap>();
            SerializedObject bootstrapSo = new SerializedObject(bootstrap);
            bootstrapSo.FindProperty("config").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EnemyBotConfig>(EnemyConfigPath);
            bootstrapSo.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreateCombatStatusHud()
        {
            var hud = new GameObject("CombatStatusHUD");
            hud.AddComponent<CombatStatusHUD>();
        }

        static void PlaceEnemyBots()
        {
            EnemyBotConfig config = AssetDatabase.LoadAssetAtPath<EnemyBotConfig>(EnemyConfigPath);
            PlaceEnemyBot("EnemyBot_Trooper_NorthWest", EnemyBotRole.GroundTrooper, new Vector3(-12f, 0.05f, 17.5f), config);
            PlaceEnemyBot("EnemyBot_Trooper_NorthEast", EnemyBotRole.GroundTrooper, new Vector3(12.5f, 0.05f, 16.5f), config);
            PlaceEnemyBot("EnemyBot_Trooper_SouthWest", EnemyBotRole.GroundTrooper, new Vector3(-13.5f, 0.05f, -11.5f), config);
            PlaceEnemyBot("EnemyBot_AirSkirmisher", EnemyBotRole.AirSkirmisher, new Vector3(1.5f, 6.5f, 8.5f), config);
        }

        static void PlaceEnemyBot(string name, EnemyBotRole role, Vector3 position, EnemyBotConfig config)
        {
            GameObject bot = EnemyBotFactory.Create(name, role, position, config, EnemyBotFactory.DefaultPatrol(role, position));
            bot.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
        }

        static void CreateCrosshairHud()
        {
            var hud = new GameObject("CrosshairHUD");
            CrosshairHUD hudComponent = hud.AddComponent<CrosshairHUD>();
            RobotWeaponController weapon = Object.FindAnyObjectByType<RobotWeaponController>();
            SerializedObject so = new SerializedObject(hudComponent);
            so.FindProperty("weapon").objectReferenceValue = weapon;
            so.FindProperty("form").objectReferenceValue = weapon != null ? weapon.GetComponent<CharacterFormController>() : null;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void PlaceTargetDummies()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
            PlaceDummy(prefab, "Dummy_Stationary_Close", new Vector3(0f, 0f, 10f), false);
            PlaceDummy(prefab, "Dummy_Stationary_Mid", new Vector3(8f, 0f, 16f), false);
            PlaceDummy(prefab, "Dummy_Stationary_LowPlatform", new Vector3(-14f, 2.2f, 12f), false);
            PlaceDummy(prefab, "Dummy_Stationary_HighPlatform", new Vector3(14f, 4f, -12f), false);
            PlaceDummy(prefab, "Dummy_Strafe_Left", new Vector3(-8f, 0f, 14f), true);
            PlaceDummy(prefab, "Dummy_Strafe_Right", new Vector3(10f, 0f, -8f), true);
        }

        static void PlaceDummy(GameObject prefab, string name, Vector3 position, bool strafing)
        {
            GameObject dummy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            dummy.name = name;
            dummy.transform.position = position;
            TargetDummy target = dummy.GetComponent<TargetDummy>();
            SerializedObject so = new SerializedObject(target);
            so.FindProperty("strafing").boolValue = strafing;
            if (strafing)
            {
                so.FindProperty("strafeAmplitude").floatValue = 5.2f;
                so.FindProperty("strafeSpeed").floatValue = 1.45f;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureBuildScenes()
        {
            string sandboxGuid = AssetDatabase.AssetPathToGUID(ScenePath);
            string sampleGuid = AssetDatabase.AssetPathToGUID("Assets/Scenes/SampleScene.unity");

            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            if (!string.IsNullOrEmpty(sampleGuid))
            {
                scenes.Add(new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", false));
            }

            EditorBuildSettings.scenes = scenes.ToArray();

            var controls = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(ControlsPath);
            if (controls != null)
            {
                EditorBuildSettings.AddConfigObject("com.unity.input.settings.actions", controls, true);
            }

            TryActivateWindowsProfile();
            _ = sandboxGuid;
        }

        static void TryActivateWindowsProfile()
        {
            const string profilePath = "Assets/Settings/Build Profiles/Windows.asset";
            UnityEngine.Object profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(profilePath);
            if (profile == null)
            {
                return;
            }

            System.Type buildProfileType = System.Type.GetType("UnityEditor.Build.Profile.BuildProfile, UnityEditor");
            if (buildProfileType == null)
            {
                return;
            }

            var setActive = typeof(EditorUserBuildSettings).Assembly
                .GetType("UnityEditor.Build.Profile.BuildProfile")
                ?.GetMethod("SetActiveBuildProfile", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            setActive?.Invoke(null, new object[] { profile });
        }

        static void ConfigurePlayModeStartScene()
        {
            SceneAsset sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (sceneAsset != null)
            {
                EditorSceneManager.playModeStartScene = sceneAsset;
            }
        }
    }
}
