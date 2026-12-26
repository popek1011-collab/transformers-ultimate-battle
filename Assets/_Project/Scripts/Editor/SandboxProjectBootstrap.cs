using UnityEditor;
using UnityEngine;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>
    /// First-open helper: if the sandbox scene is missing, rebuild it from the greybox tools.
    /// </summary>
    [InitializeOnLoad]
    static class SandboxProjectBootstrap
    {
        const string SessionKey = "TUB.SandboxBootstrap.Ran";

        static SandboxProjectBootstrap()
        {
            EditorApplication.delayCall += TryBootstrap;
        }

        static void TryBootstrap()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (SessionState.GetBool(SessionKey, false))
            {
                return;
            }

            SessionState.SetBool(SessionKey, true);

            bool sceneMissing = AssetDatabase.LoadAssetAtPath<SceneAsset>(SandboxArenaBuilder.ScenePath) == null;
            bool prefabMissing = AssetDatabase.LoadAssetAtPath<GameObject>(SandboxArenaBuilder.PrefabPath) == null;
            bool kestrelMissing = AssetDatabase.LoadAssetAtPath<GameObject>(SandboxArenaBuilder.KestrelPrefabPath) == null;
            bool enemyMissing = AssetDatabase.LoadAssetAtPath<GameObject>(SandboxArenaBuilder.EnemyPrefabPath) == null;
            if (sceneMissing || prefabMissing || kestrelMissing || enemyMissing)
            {
                Debug.Log("Transformers Ultimate Battle: rebuilding sandbox arena assets.");
                SandboxArenaBuilder.BuildAll();
            }
            else
            {
                SandboxArenaBuilder.ConfigureBuildScenes();
            }
        }

        public static void BuildFromCommandLine()
        {
            SandboxArenaBuilder.BuildAll();
            EditorApplication.Exit(0);
        }
    }
}
