using UnityEngine.TestTools;
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace MetalShift.Tests
{
    /// <summary>
    /// Runs in the Editor before and after the tests. If this computer has no DominationArena yet, it is built with
    /// the game's own builder and removed again afterwards. An arena that already exists is used as it is.
    /// </summary>
    public sealed class QaArenaBuild : IPrebuildSetup, IPostBuildCleanup
    {
        public const string ScenePath = "Assets/_Project/Scenes/DominationArena.unity";

#if UNITY_EDITOR
        const string BuiltKey = "MetalShift.Tests.BuiltArena";
        const string StartSceneKey = "MetalShift.Tests.StartScene";
        const string GameScenes = "Assets/_Project/Scenes/";
#endif

        public void Setup()
        {
#if UNITY_EDITOR
            // The MetalShift menus make Play always start in an arena. Tests have to start in the Test Runner's scene.
            string startScene = StartScenePath();
            if (startScene.StartsWith(GameScenes, StringComparison.Ordinal))
            {
                SessionState.SetString(StartSceneKey, startScene);
                EditorSceneManager.playModeStartScene = null;
            }

            if (!File.Exists(ScenePath))
            {
                BuildArena();
            }
#endif
        }

        public void Cleanup()
        {
#if UNITY_EDITOR
            if (SessionState.GetBool(BuiltKey, false))
            {
                SessionState.EraseBool(BuiltKey);
                AssetDatabase.DeleteAsset(ScenePath);
            }

            string startScene = SessionState.GetString(StartSceneKey, string.Empty);
            SessionState.EraseString(StartSceneKey);
            if (startScene.Length > 0)
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(startScene);
            }
#endif
        }

#if UNITY_EDITOR
        static string StartScenePath()
        {
            SceneAsset scene = EditorSceneManager.playModeStartScene;
            return scene != null ? AssetDatabase.GetAssetPath(scene) : string.Empty;
        }

        static void BuildArena()
        {
            MethodInfo build = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("TransformersUltimateBattle.Editor.DominationArenaBuilder"))
                .FirstOrDefault(type => type != null)
                ?.GetMethod("Build", BindingFlags.Public | BindingFlags.Static);
            if (build == null)
            {
                throw new InvalidOperationException("DominationArenaBuilder.Build was not found. If it was renamed, update QaArenaBuild.");
            }

            // The builder replaces the open scene, so give unsaved work a chance first and put the scenes back after.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                throw new OperationCanceledException("The tests need to build DominationArena, which was canceled.");
            }

            SceneSetup[] openScenes = EditorSceneManager.GetSceneManagerSetup();
            EditorBuildSettingsScene[] buildList = EditorBuildSettings.scenes;
            bool succeeded;
            try
            {
                SessionState.SetBool(BuiltKey, true);
                succeeded = (bool)build.Invoke(null, null);
            }
            finally
            {
                EditorBuildSettings.scenes = buildList;
                EditorSceneManager.playModeStartScene = null;
                if (openScenes.Length > 0 && openScenes.All(scene => !string.IsNullOrEmpty(scene.path)))
                {
                    EditorSceneManager.RestoreSceneManagerSetup(openScenes);
                }
                else
                {
                    EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                }
            }

            if (!succeeded)
            {
                throw new InvalidOperationException("DominationArena was built with missing links. See the red messages in the Console.");
            }
        }
#endif
    }
}
