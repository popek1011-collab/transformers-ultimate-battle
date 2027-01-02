using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>
    /// Builds and wires DominationArena.unity from scratch. Uses the existing hero prefabs and tuning assets as they
    /// are, and never touches the sandbox. Building again replaces the scene, so nothing is ever duplicated.
    /// </summary>
    public static class DominationArenaBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/DominationArena.unity";
        public const string ConfigPath = "Assets/_Project/Data/Domination/DominationConfig.asset";
        internal const string SquadFolder = "Assets/_Project/Data/Domination/Squad/";
        const string PveConfigPath = "Assets/_Project/Data/Domination/Pve/PveConfig.asset";
        const string PvePrefabFolder = "Assets/_Project/Prefabs/Pve";
        /// <summary>Unity's built-in Ignore Raycast layer. Game rays pass their own masks, so only the camera skips it.</summary>
        internal const int PveLayer = 2;
        const string BotPrefabPath = "Assets/_Project/Prefabs/Squad/SquadBot_Greybox.prefab";
        const string MaterialFolder = "Assets/_Project/Art/Materials/";

        internal static readonly string[] SquadNames =
        {
            "Mossback", "Flicker", "Torque", "Clank", "Kestrel",
            "Dreadnought", "Shredline", "Grindstone", "Siphon", "Razorwing"
        };

        static int wiringErrors;

        [MenuItem("MetalShift/Build Domination Arena")]
        public static void BuildFromMenu()
        {
            if (PlayModeGuard.Blocks())
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            bool succeeded = Build();
            EditorUtility.DisplayDialog(
                "Domination Arena",
                succeeded
                    ? "DominationArena is built and wired. Press Play to start a match."
                    : "DominationArena was built, but some links are missing. Check the red messages in the Console.",
                "OK");
        }

        [MenuItem("MetalShift/Open Domination Arena")]
        public static void OpenDomination()
        {
            if (PlayModeGuard.Blocks())
            {
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                BuildFromMenu();
                return;
            }

            Open(ScenePath);
        }

        [MenuItem("MetalShift/Open Sandbox Arena")]
        public static void OpenSandbox()
        {
            Open(SandboxArenaBuilder.ScenePath);
        }

        public static void BuildFromCommandLine()
        {
            EditorApplication.Exit(Build() ? 0 : 1);
        }

        static void Open(string scenePath)
        {
            if (!PlayModeGuard.Blocks() && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                SandboxArenaBuilder.SetPlayModeStartScene(scenePath);
            }
        }

        /// <summary>Returns false if anything could not be wired. Details go to the Console.</summary>
        public static bool Build()
        {
            wiringErrors = 0;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Load assets only after the new scene exists. Opening a scene unloads every asset nothing uses yet,
            // which would turn a config loaded earlier into an empty link.
            DominationConfig config = LoadOrCreate<DominationConfig>(ConfigPath);
            BuildArena();

            TeamSpawnZone vanguardSpawn = BuildSpawnZone(Team.Vanguard);
            TeamSpawnZone syndicateSpawn = BuildSpawnZone(Team.Syndicate);
            Transform heroSpawn = vanguardSpawn.GetSpawnPoint(0);
            SandboxCharacterSwitcher switcher = SandboxArenaBuilder.WireCameraAndPlayer(heroSpawn.position, heroSpawn.rotation);
            GameObject[] heroes = AssignHeroes(switcher);
            PlayerHealth health = BuildHealth(heroSpawn, switcher);
            FluxCoreCache[] caches = BuildCaches(config);

            DominationMatchController match = new GameObject("DominationMatch").AddComponent<DominationMatchController>();
            var matchLinks = new SerializedObject(match);
            Link(matchLinks, "config", config);
            LinkArray(matchLinks, "caches", caches);
            Link(matchLinks, "vanguardSpawn", vanguardSpawn);
            Link(matchLinks, "syndicateSpawn", syndicateSpawn);
            Link(matchLinks, "playerHealth", health);
            LinkArray(matchLinks, "heroes", heroes);
            matchLinks.ApplyModifiedPropertiesWithoutUndo();
            SquadMatchSetup squad = BuildSquads(match, switcher, health);
            PveDirector pve = BuildPve(match, squad);

            SandboxArenaBuilder.CreateHud();
            SandboxArenaBuilder.CreateCrosshairHud();
            SandboxArenaBuilder.CreateCombatStatusHud();
            new GameObject("PauseControlsOverlay").AddComponent<PauseControlsOverlay>();
            var hudLinks = new SerializedObject(new GameObject("DominationHUD").AddComponent<DominationHUD>());
            Link(hudLinks, "match", match);
            hudLinks.ApplyModifiedPropertiesWithoutUndo();
            var pveHudLinks = new SerializedObject(new GameObject("PveHUD").AddComponent<PveHud>());
            Link(pveHudLinks, "director", pve);
            pveHudLinks.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Report("Could not save " + ScenePath + ".");
                return false;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            AddToBuildList();
            SandboxArenaBuilder.SetPlayModeStartScene(ScenePath);

            // Checks the file that Play will use, not the copy still in memory.
            wiringErrors += DominationArenaCheck.Run(EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single));
            if (wiringErrors == 0)
            {
                Debug.Log("MetalShift: DominationArena is built and every link is wired.");
            }

            return wiringErrors == 0;
        }

        /// <summary>Adds the arena after the sandbox if it is missing, or turns it on. Every other scene stays as it was.</summary>
        static void AddToBuildList()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var entry = new EditorBuildSettingsScene(ScenePath, true);
            int index = scenes.FindIndex(scene => scene.path == ScenePath);
            if (index >= 0)
            {
                // Replaced rather than kept, so the entry picks up the ID of the scene that was just saved.
                scenes[index] = entry;
            }
            else
            {
                scenes.Insert(Mathf.Min(1, scenes.Count), entry);
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>
        /// Loads a tuning asset as is. If the file is there but does not load, it is imported again. Its values are
        /// never replaced; defaults are only written when there is no file at all.
        /// </summary>
        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            if (File.Exists(path))
            {
                Debug.LogWarning("Domination builder: " + path + " did not load, so it was imported again.");
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset == null)
                {
                    Report(path + " still does not load. Fix any script errors in the Console and build again. To start over with default values, delete that file first.");
                }

                return asset;
            }

            Debug.LogWarning("Domination builder: " + path + " was missing, so it was created with default values.");
            SandboxArenaBuilder.CreateFolder(Path.GetDirectoryName(path).Replace("\\", "/"));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void BuildArena()
        {
            Material floor = LoadMaterial("Greybox_Floor");
            Material grid = LoadMaterial("Greybox_Grid");
            Material wall = LoadMaterial("Greybox_Wall");
            Material vanguard = LoadMaterial("Team_Vanguard");
            Material syndicate = LoadMaterial("Team_Syndicate");
            var kinds = new Dictionary<GreyboxKind, Material>
            {
                { GreyboxKind.LowCover, LoadMaterial("Greybox_LowCover") },
                { GreyboxKind.HighCover, LoadMaterial("Greybox_HighCover") },
                { GreyboxKind.Platform, LoadMaterial("Greybox_Platform") },
                { GreyboxKind.LaneWall, LoadMaterial("Greybox_LaneWall") },
                { GreyboxKind.Bridge, LoadMaterial("Greybox_Bridge") }
            };

            Material bridgeFaded = LoadMaterial("Greybox_Bridge_Faded");

            Transform arena = new GameObject("DominationArena").transform;
            const float half = DominationArenaLayout.HalfSize;
            const float full = half * 2f;
            const float height = DominationArenaLayout.WallHeight;
            SandboxArenaBuilder.CreateBox(arena, "Floor", new Vector3(0f, -0.25f, 0f), new Vector3(full, 0.5f, full), floor);
            for (int i = -4; i <= 4; i++)
            {
                CreateDecal(arena, "Grid_X_" + i, new Vector3(i * 10f, 0.01f, 0f), new Vector3(0.12f, 0.02f, full), grid);
                CreateDecal(arena, "Grid_Z_" + i, new Vector3(0f, 0.01f, i * 10f), new Vector3(full, 0.02f, 0.12f), grid);
            }

            SandboxArenaBuilder.CreateBox(arena, "Wall_North", new Vector3(0f, height * 0.5f, half + 0.5f), new Vector3(full + 2f, height, 1f), wall);
            SandboxArenaBuilder.CreateBox(arena, "Wall_South", new Vector3(0f, height * 0.5f, -half - 0.5f), new Vector3(full + 2f, height, 1f), wall);
            SandboxArenaBuilder.CreateBox(arena, "Wall_East", new Vector3(half + 0.5f, height * 0.5f, 0f), new Vector3(1f, height, full + 2f), wall);
            SandboxArenaBuilder.CreateBox(arena, "Wall_West", new Vector3(-half - 0.5f, height * 0.5f, 0f), new Vector3(1f, height, full + 2f), wall);

            List<GreyboxPiece> pieces = DominationArenaLayout.BuildCover();
            for (int i = 0; i < pieces.Count; i++)
            {
                GreyboxPiece piece = pieces[i];
                GameObject box = SandboxArenaBuilder.CreateBox(arena, piece.name, piece.center, piece.size, kinds[piece.kind]);
                box.transform.rotation = Quaternion.Euler(piece.pitch, piece.yaw, 0f);
                if (piece.kind == GreyboxKind.Bridge)
                {
                    // The chase camera sits above the bridges, so they turn see-through when they hide the hero.
                    var fade = new SerializedObject(box.AddComponent<CameraSeeThrough>());
                    Link(fade, "fadedMaterial", bridgeFaded);
                    fade.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            MarkBase(arena, "Base_Vanguard", -1f, vanguard);
            MarkBase(arena, "Base_Syndicate", 1f, syndicate);
        }

        /// <summary>A colored floor pad and wall stripe, so each base is recognizable at a glance.</summary>
        static void MarkBase(Transform arena, string name, float side, Material material)
        {
            const float half = DominationArenaLayout.HalfSize;
            CreateDecal(arena, name + "_Pad", new Vector3(0f, 0.02f, side * DominationArenaLayout.BaseDepth), new Vector3(24f, 0.03f, 10f), material);
            CreateDecal(arena, name + "_Stripe", new Vector3(0f, 6f, side * (half - 0.05f)), new Vector3(60f, 1.5f, 0.1f), material);
        }

        static void CreateDecal(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject decal = SandboxArenaBuilder.CreateBox(parent, name, position, scale, material);
            Object.DestroyImmediate(decal.GetComponent<Collider>());
        }

        static TeamSpawnZone BuildSpawnZone(Team team)
        {
            float side = team == Team.Vanguard ? 1f : -1f;
            Transform root = new GameObject("SpawnZone_" + team).transform;
            root.position = new Vector3(0f, 0f, -DominationArenaLayout.BaseDepth * side);
            root.rotation = Quaternion.LookRotation(Vector3.forward * side, Vector3.up);
            var points = new Transform[DominationArenaLayout.SpawnPointsPerTeam];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 position = DominationArenaLayout.VanguardSpawn(i);
                points[i] = new GameObject("SpawnPoint_" + (i + 1)).transform;
                points[i].SetParent(root, false);
                points[i].SetPositionAndRotation(new Vector3(position.x * side, position.y, position.z * side), root.rotation);
            }

            TeamSpawnZone zone = root.gameObject.AddComponent<TeamSpawnZone>();
            var links = new SerializedObject(zone);
            Property(links, "team").enumValueIndex = (int)team;
            LinkArray(links, "spawnPoints", points);
            links.ApplyModifiedPropertiesWithoutUndo();
            return zone;
        }

        static GameObject[] AssignHeroes(SandboxCharacterSwitcher switcher)
        {
            var links = new SerializedObject(switcher);
            var heroes = new[]
            {
                Property(links, "torquePlayer").objectReferenceValue as GameObject,
                Property(links, "kestrelPlayer").objectReferenceValue as GameObject
            };
            for (int i = 0; i < heroes.Length; i++)
            {
                AssignTeam(heroes[i], Team.Vanguard);
            }

            return heroes;
        }

        static void AssignTeam(GameObject member, Team team)
        {
            if (member == null)
            {
                Report("A hero is missing, so it has no team.");
                return;
            }

            var links = new SerializedObject(member.AddComponent<TeamMember>());
            Property(links, "team").enumValueIndex = (int)team;
            links.ApplyModifiedPropertiesWithoutUndo();
        }

        static PlayerHealth BuildHealth(Transform heroSpawn, SandboxCharacterSwitcher switcher)
        {
            PlayerHealth health = new GameObject("PlayerHealth").AddComponent<PlayerHealth>();
            var links = new SerializedObject(health);
            Link(links, "heroSpawnPoint", heroSpawn);
            Link(links, "characterSwitcher", switcher);
            links.ApplyModifiedPropertiesWithoutUndo();
            return health;
        }

        static FluxCoreCache[] BuildCaches(DominationConfig config)
        {
            var caches = new FluxCoreCache[DominationArenaLayout.CachePositions.Length];
            for (int i = 0; i < caches.Length; i++)
            {
                string letter = DominationArenaLayout.CacheLetters[i];
                var cacheObject = new GameObject("FluxCoreCache_" + letter);
                cacheObject.transform.position = DominationArenaLayout.CachePositions[i];
                caches[i] = cacheObject.AddComponent<FluxCoreCache>();
                var links = new SerializedObject(caches[i]);
                Property(links, "letter").stringValue = letter;
                Link(links, "config", config);
                links.ApplyModifiedPropertiesWithoutUndo();
            }

            return caches;
        }

        /// <summary>Loads the 5v5 tuning and wires the match setup. The bots themselves are created when a match starts.</summary>
        static SquadMatchSetup BuildSquads(DominationMatchController match, SandboxCharacterSwitcher switcher, PlayerHealth health)
        {
            var setupObject = new GameObject("SquadMatch");
            SquadWaypointGraph graph = setupObject.AddComponent<SquadWaypointGraph>();
            List<Vector3> nodes = DominationArenaLayout.BuildWaypoints();
            List<int> routes = DominationArenaLayout.BuildRoutes(nodes);
            var graphLinks = new SerializedObject(graph);
            SerializedProperty nodeArray = Property(graphLinks, "nodes");
            nodeArray.arraySize = nodes.Count;
            for (int i = 0; i < nodes.Count; i++)
            {
                nodeArray.GetArrayElementAtIndex(i).vector3Value = nodes[i];
            }

            SerializedProperty linkArray = Property(graphLinks, "links");
            linkArray.arraySize = routes.Count;
            for (int i = 0; i < routes.Count; i++)
            {
                linkArray.GetArrayElementAtIndex(i).intValue = routes[i];
            }

            graphLinks.ApplyModifiedPropertiesWithoutUndo();

            var characters = new SquadCharacterConfig[SquadNames.Length];
            for (int i = 0; i < characters.Length; i++)
            {
                characters[i] = AssetDatabase.LoadAssetAtPath<SquadCharacterConfig>(SquadFolder + "Squad_" + SquadNames[i] + ".asset");
            }

            RosterVisualConfig roster = LoadOrCreate<RosterVisualConfig>(RosterModelTool.ConfigPath);
            if (roster != null)
            {
                RosterModelTool.FillLinks(roster);
            }

            SquadMatchSetup setup = setupObject.AddComponent<SquadMatchSetup>();
            var links = new SerializedObject(setup);
            Link(links, "roster", roster);
            Link(links, "config", LoadOrCreate<SquadMatchConfig>(SquadFolder + "SquadMatchConfig.asset"));
            Link(links, "match", match);
            Link(links, "graph", graph);
            Link(links, "switcher", switcher);
            Link(links, "playerHealth", health);
            Link(links, "botPrefab", LoadOrCreateBotPrefab());
            LinkArray(links, "characters", characters);
            links.ApplyModifiedPropertiesWithoutUndo();
            return setup;
        }

        /// <summary>Wires Guardians, trooper waves, and the Warden. The units themselves are created when a match starts.</summary>
        static PveDirector BuildPve(DominationMatchController match, SquadMatchSetup squad)
        {
            PveDirector director = new GameObject("PveMatch").AddComponent<PveDirector>();
            var links = new SerializedObject(director);
            Link(links, "config", LoadOrCreate<PveConfig>(PveConfigPath));
            Link(links, "match", match);
            Link(links, "squad", squad);
            Link(links, "guardianPrefab", LoadOrCreatePvePrefab<PveGuardian>("Guardian_Greybox"));
            Link(links, "trooperPrefab", LoadOrCreatePvePrefab<PveTrooper>("Trooper_Greybox"));
            Link(links, "bossPrefab", LoadOrCreatePvePrefab<PveBoss>("Warden_Greybox"));
            Link(links, "shellMaterial", LoadMaterial("Kestrel_White"));
            links.ApplyModifiedPropertiesWithoutUndo();

            // The chase camera looks past PvE units, the same way it looks past bots.
            ThirdPersonCameraRig rig = Object.FindAnyObjectByType<ThirdPersonCameraRig>();
            if (rig == null)
            {
                Report("The scene has no camera rig.");
                return director;
            }

            var cameraLinks = new SerializedObject(rig);
            Property(cameraLinks, "collisionMask").intValue &= ~(1 << PveLayer);
            cameraLinks.ApplyModifiedPropertiesWithoutUndo();
            return director;
        }

        static T LoadOrCreatePvePrefab<T>(string name) where T : PveUnit
        {
            string path = PvePrefabFolder + "/" + name + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                SandboxArenaBuilder.CreateFolder(PvePrefabFolder);
                var draft = new GameObject(name) { layer = PveLayer };
                draft.AddComponent<CharacterController>();
                draft.AddComponent<T>();
                prefab = PrefabUtility.SaveAsPrefabAsset(draft, path);
                Object.DestroyImmediate(draft);
            }

            return prefab != null ? prefab.GetComponent<T>() : null;
        }

        static SquadBot LoadOrCreateBotPrefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);
            if (prefab == null)
            {
                SandboxArenaBuilder.CreateFolder("Assets/_Project/Prefabs/Squad");
                var draft = new GameObject("SquadBot_Greybox");
                draft.AddComponent<CharacterController>();
                draft.AddComponent<TeamMember>();
                draft.AddComponent<SquadBot>();
                prefab = PrefabUtility.SaveAsPrefabAsset(draft, BotPrefabPath);
                Object.DestroyImmediate(draft);
            }

            return prefab != null ? prefab.GetComponent<SquadBot>() : null;
        }

        static Material LoadMaterial(string name)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + name + ".mat");
            if (material == null)
            {
                Report("Missing material: " + MaterialFolder + name + ".mat");
            }

            return material;
        }

        static SerializedProperty Property(SerializedObject target, string name)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null)
            {
                throw new System.InvalidOperationException("Domination builder: no field called '" + name + "' on " + target.targetObject + ".");
            }

            return property;
        }

        // Empty links are reported once, by DominationArenaCheck, after the scene is saved.
        static void Link(SerializedObject target, string name, Object value)
        {
            Property(target, name).objectReferenceValue = value;
        }

        static void LinkArray(SerializedObject target, string name, Object[] values)
        {
            SerializedProperty array = Property(target, name);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        static void Report(string message)
        {
            wiringErrors++;
            Debug.LogError("Domination builder: " + message);
        }
    }
}
