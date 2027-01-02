using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Transform tuning, stored on each hero's vehicle or flight config.</summary>
    [Serializable]
    public sealed class TransformFeelSettings
    {
        [Tooltip("Share of speed carried into the new form. 1 keeps all of it.")]
        [Range(0f, 1f)] public float momentumKeep = 1f;
        [Tooltip("Seconds for alt-mode speed to settle to walking speed after returning to Robot Mode.")]
        [Min(0.01f)] public float overspeedDecayTime = 0.35f;
        [Tooltip("How fast the stick can bend that extra speed, in degrees per second.")]
        [Min(0f)] public float overspeedTurnRate = 240f;
        [Tooltip("Seconds for the fold animation. The form itself still changes at once.")]
        [Range(0.05f, 0.6f)] public float visualBlendTime = 0.18f;
        [Tooltip("Seconds for the camera to settle into the new form's framing.")]
        [Min(0.01f)] public float framingSmoothTime = 0.18f;
        [Tooltip("Looks for free space before growing into Robot Mode. Never blocks the transform.")]
        public bool transformClearanceCheck = true;
        [Min(0f)] public float transformClearanceRadius = 1f;
    }

    /// <summary>No longer used. CameraAssistConfig now sets this for every character. Kept so the saved movement configs stay unchanged.</summary>
    [Serializable]
    public sealed class CameraRecenterSettings
    {
        [Tooltip("Not used anymore. See Resources/MetalShift/CameraAssistConfig.")]
        public bool enabled = false;
        [Min(0f)] public float delay = 1.5f;
        [Min(0f)] public float degreesPerSecond = 60f;
    }

    /// <summary>What the camera needs to know about the current alt-mode each frame.</summary>
    public struct DriveCameraState
    {
        public Vector3 planarVelocity;
        public float speed01;
        public float fovMin;
        public float fovMax;
        public float fovSmoothTime;
        public float lookAheadMax;
        public float lookAheadSmoothTime;
    }
}
