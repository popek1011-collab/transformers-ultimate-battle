using UnityEditor;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>Unity cannot build or open scenes while playing, so MetalShift menu items ask for Play to be stopped first.</summary>
    static class PlayModeGuard
    {
        public static bool Blocks()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return false;
            }

            EditorUtility.DisplayDialog("MetalShift", "The game is still playing. Press the Play button to stop it, then try this again.", "OK");
            return true;
        }
    }
}
