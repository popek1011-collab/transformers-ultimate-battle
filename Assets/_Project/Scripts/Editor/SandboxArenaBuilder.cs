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
        public const string ControlsPath = "Assets/_Project/Input/PlayerControls.inputactions";

        [MenuItem("Transformers Ultimate Battle/Rebuild Sandbox Arena")]
        public static void RebuildFromMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("Sandbox Arena", "SandboxArena, Torque prefab, and build scene list are ready.", "OK");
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

            GameObject prefabRoot = BuildPlayerPrefab(bodyMat, accentMat, visorMat);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            Object.DestroyImmediate(prefabRoot);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            BuildArena(floorMat, gridMat, lowCoverMat, highCoverMat, platformMat, wallMat);
            WireCameraAndPlayer();
            CreateHud();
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
            CreateFolder("Assets/_Project/Scripts/Editor");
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

        static GameObject BuildPlayerPrefab(Material bodyMat, Material accentMat, Material visorMat)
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

            SerializedObject inputSo = new SerializedObject(input);
            inputSo.FindProperty("controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(ControlsPath);
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject locoSo = new SerializedObject(locomotion);
            locoSo.FindProperty("input").objectReferenceValue = input;
            locoSo.FindProperty("walkSpeed").floatValue = 7.5f;
            locoSo.FindProperty("turnSpeedDegrees").floatValue = 900f;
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

            CreateBox(arena.transform, "Wall_North", new Vector3(0f, 4f, 24.5f), new Vector3(50f, 8f, 1f), wallMat);
            CreateBox(arena.transform, "Wall_South", new Vector3(0f, 4f, -24.5f), new Vector3(50f, 8f, 1f), wallMat);
            CreateBox(arena.transform, "Wall_East", new Vector3(24.5f, 4f, 0f), new Vector3(1f, 8f, 50f), wallMat);
            CreateBox(arena.transform, "Wall_West", new Vector3(-24.5f, 4f, 0f), new Vector3(1f, 8f, 50f), wallMat);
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

            SerializedObject rigSo = new SerializedObject(rig);
            rigSo.FindProperty("followTarget").objectReferenceValue = player.transform;
            rigSo.FindProperty("input").objectReferenceValue = player.GetComponent<PlayerInputRouter>();
            rigSo.ApplyModifiedPropertiesWithoutUndo();
            rig.SetFollowTarget(player.transform);

            BasicLocomotion locomotion = player.GetComponent<BasicLocomotion>();
            SerializedObject locoSo = new SerializedObject(locomotion);
            locoSo.FindProperty("cameraTransform").objectReferenceValue = camera.transform;
            locoSo.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreateHud()
        {
            var hud = new GameObject("InputDeviceHud");
            InputDeviceHud hudComponent = hud.AddComponent<InputDeviceHud>();
            PlayerInputRouter input = Object.FindAnyObjectByType<PlayerInputRouter>();
            SerializedObject so = new SerializedObject(hudComponent);
            so.FindProperty("input").objectReferenceValue = input;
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
