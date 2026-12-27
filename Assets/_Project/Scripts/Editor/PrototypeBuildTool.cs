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

        [MenuItem("Transformers/Build Windows Prototype (.exe)")]
        public static void BuildWindowsFromMenu()
        {
            bool succeeded = BuildWindowsPlayer(false);
            if (succeeded)
            {
                EditorUtility.DisplayDialog(
                    "Windows Prototype",
                    "Standalone build ready:\n" + Path.GetFullPath(OutputPath),
                    "OK");
            }
            else
            {
                EditorUtility.DisplayDialog(
                    "Windows Prototype",
                    "Build failed. Check the Console for details.",
                    "OK");
            }
        }

        public static void BuildWindowsCLI()
        {
            bool succeeded = BuildWindowsPlayer(true);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(succeeded ? 0 : 1);
            }
        }

        static bool BuildWindowsPlayer(bool batchMode)
        {
            EnsureSandboxSceneInBuild();

            string outputFullPath = Path.GetFullPath(OutputPath);
            string outputDirectory = Path.GetDirectoryName(outputFullPath);
            if (string.IsNullOrEmpty(outputDirectory))
            {
                Debug.LogError("Transformers Windows build failed: could not resolve output folder.");
                return false;
            }

            Directory.CreateDirectory(outputDirectory);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log("Transformers Windows build starting: " + outputFullPath);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("Transformers Windows build succeeded: " + outputFullPath + " (" + summary.totalSize + " bytes).");
                RevealBuildFolder(outputFullPath, batchMode);
                return true;
            }

            Debug.LogError("Transformers Windows build failed: " + summary.result + " with " + summary.totalErrors + " error(s).");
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
            Debug.Log("Transformers Windows build: SandboxArena.unity is now enabled as Scene 0.");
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
            Debug.Log("Transformers Windows build folder: " + folder);
            _ = batchMode;
#endif
        }
    }
}
