using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>
    /// One-click and batchmode Windows standalone export for the Prototype v1 sandbox.
    /// </summary>
    public static class PrototypeBuildTool
    {
        public const string ScenePath = "Assets/_Project/Scenes/SandboxArena.unity";
        public const string OutputPath = "Builds/Windows/TransformersUltimateBattle.exe";

        public const string DominationOutputPath = "Builds/Windows/Domination/MetalShift.exe";
        const string GameTitle = "MetalShift: Ultimate Battle";

        [MenuItem("Transformers/Build Windows Prototype (.exe)")]
        public static void BuildWindowsFromMenu()
        {
            ShowResult("Windows Prototype", BuildSandboxPlayer(false), OutputPath);
        }

        public static void BuildWindowsCLI()
        {
            ExitBatch(BuildSandboxPlayer(true));
        }

        [MenuItem("MetalShift/Build Domination Windows Prototype (.exe)")]
        public static void BuildDominationFromMenu()
        {
            if (UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                ShowResult("Domination Windows Prototype", BuildDominationPlayer(false), DominationOutputPath);
            }
        }

        public static void BuildDominationWindowsCLI()
        {
            ExitBatch(BuildDominationPlayer(true));
        }

        static bool BuildSandboxPlayer(bool batchMode)
        {
            EnsureSandboxSceneInBuild();
            return BuildWindowsPlayer(batchMode, new[] { ScenePath }, OutputPath);
        }

        static bool BuildDominationPlayer(bool batchMode)
        {
            bool sceneMissing = AssetDatabase.LoadAssetAtPath<SceneAsset>(DominationArenaBuilder.ScenePath) == null;
            if (sceneMissing && !DominationArenaBuilder.Build())
            {
                Debug.LogError("MetalShift Windows build failed: DominationArena could not be built.");
                return false;
            }

            // The window title comes from this project setting, so borrow it for this build only.
            string originalTitle = PlayerSettings.productName;
            try
            {
                PlayerSettings.productName = GameTitle;
                return BuildWindowsPlayer(batchMode, new[] { DominationArenaBuilder.ScenePath, ScenePath }, DominationOutputPath);
            }
            finally
            {
                PlayerSettings.productName = originalTitle;
                AssetDatabase.SaveAssets();
            }
        }

        static void ShowResult(string title, bool succeeded, string outputPath)
        {
            EditorUtility.DisplayDialog(
                title,
                succeeded
                    ? "Standalone build ready:\n" + Path.GetFullPath(outputPath)
                    : "Build failed. Check the Console for details.",
                "OK");
        }

        static void ExitBatch(bool succeeded)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(succeeded ? 0 : 1);
            }
        }

        static bool BuildWindowsPlayer(bool batchMode, string[] scenes, string outputPath)
        {
            string outputFullPath = Path.GetFullPath(outputPath);
            string outputDirectory = Path.GetDirectoryName(outputFullPath);
            if (string.IsNullOrEmpty(outputDirectory))
            {
                Debug.LogError("MetalShift Windows build failed: could not resolve output folder.");
                return false;
            }

            Directory.CreateDirectory(outputDirectory);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log("MetalShift Windows build starting: " + outputFullPath);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("MetalShift Windows build succeeded: " + outputFullPath + " (" + summary.totalSize + " bytes).");
                RevealBuildFolder(outputFullPath, batchMode);
                return true;
            }

            Debug.LogError("MetalShift Windows build failed: " + summary.result + " with " + summary.totalErrors + " error(s).");
            return false;
        }

        static void EnsureSandboxSceneInBuild()
        {
            EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
            bool foundEnabled = false;
            if (current != null)
            {
                for (int i = 0; i < current.Length; i++)
                {
                    if (current[i] != null && current[i].path == ScenePath && current[i].enabled)
                    {
                        foundEnabled = i == 0;
                        break;
                    }
                }
            }

            if (foundEnabled)
            {
                return;
            }

            SandboxArenaBuilder.ConfigureBuildScenes();
            Debug.Log("MetalShift Windows build: SandboxArena.unity is now enabled as Scene 0.");
        }

        static void RevealBuildFolder(string outputFullPath, bool batchMode)
        {
            string folder = Path.GetDirectoryName(outputFullPath);
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

#if UNITY_EDITOR_WIN
            if (!batchMode)
            {
                EditorUtility.RevealInFinder(outputFullPath);
            }
#else
            Debug.Log("MetalShift Windows build folder: " + folder);
            _ = batchMode;
#endif
        }
    }
}
