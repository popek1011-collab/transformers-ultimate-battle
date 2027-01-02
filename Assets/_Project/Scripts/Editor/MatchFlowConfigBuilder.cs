using System.IO;
using UnityEditor;
using UnityEngine;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>Creates the match flow tuning asset if it is missing. An existing one is only selected, never changed.</summary>
    public static class MatchFlowConfigBuilder
    {
        public const string AssetPath = "Assets/_Project/Resources/" + MatchFlowConfig.ResourcePath + ".asset";

        [MenuItem("MetalShift/Create Match Flow Config")]
        public static void CreateFromMenu()
        {
            if (PlayModeGuard.Blocks())
            {
                return;
            }

            bool existed = File.Exists(AssetPath);
            MatchFlowConfig config = LoadOrCreate();
            if (config == null)
            {
                EditorUtility.DisplayDialog("Match Flow Config", "The config file is there but does not load. Check the red messages in the Console.", "OK");
                return;
            }

            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            EditorUtility.DisplayDialog(
                "Match Flow Config",
                existed ? "The config already exists, so its values were kept. It is selected in the Project window." : "The config was created with default values. It is selected in the Project window.",
                "OK");
        }

        static MatchFlowConfig LoadOrCreate()
        {
            var config = AssetDatabase.LoadAssetAtPath<MatchFlowConfig>(AssetPath);
            if (config != null)
            {
                return config;
            }

            if (File.Exists(AssetPath))
            {
                AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
                config = AssetDatabase.LoadAssetAtPath<MatchFlowConfig>(AssetPath);
                if (config == null)
                {
                    Debug.LogError("Match flow: " + AssetPath + " does not load. Fix any script errors and try again. To start over with default values, delete that file first.");
                }

                return config;
            }

            SandboxArenaBuilder.CreateFolder(Path.GetDirectoryName(AssetPath).Replace("\\", "/"));
            config = ScriptableObject.CreateInstance<MatchFlowConfig>();
            AssetDatabase.CreateAsset(config, AssetPath);
            AssetDatabase.SaveAssets();
            return config;
        }
    }
}
