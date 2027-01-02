using System;
using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Controller camera help for one form. A mouse never gets any of it.</summary>
    [Serializable]
    public sealed class CameraAssistValues
    {
        [Header("Turn Behind Movement (ignored in Robot Mode, where it would turn the aim)")]
        public bool recenterYaw = false;
        [Tooltip("Seconds the look stick must rest first. Firing or aiming at a target holds this timer.")]
        [Min(0f)] public float recenterDelay = 0.6f;
        [Tooltip("Fastest turn, in degrees per second.")]
        [Range(0f, 180f)] public float recenterSpeed = 120f;
        [Tooltip("The move stick must be pushed forward more than this.")]
        [Range(0f, 1f)] public float forwardGate = 0.3f;
        [Tooltip("Share of top speed needed.")]
        [Range(0f, 1f)] public float minSpeed = 0.15f;

        [Header("Tilt Back to the Normal Height (Robot Mode only)")]
        public bool returnPitch = false;
        [Min(0f)] public float pitchDelay = 1f;
        [Tooltip("Fastest tilt, in degrees per second.")]
        [Range(0f, 180f)] public float pitchSpeed = 30f;

        [Header("Look Stick")]
        [Tooltip("How far the real stick must move before the view turns. The controls asset already ignores 0.15, so lower values change nothing.")]
        [Range(0.15f, 0.6f)] public float lookDeadZone = PlayerInputRouter.LookBindingDeadZone;
        [Tooltip("1 is even. Higher is gentler near the center, and full tilt stays full.")]
        [Range(1f, 3f)] public float lookCurve = 1f;
        [Tooltip("Multiplies the camera's 140 degrees per second. 0.82 is about 115.")]
        [Range(0.2f, 2f)] public float lookSpeedScale = 1f;

        [Header("Aim Assist (multiplies the ControllerAimAssist values)")]
        [Tooltip("Look speed on a target. Lower slows down more. 0.78 turns 0.58 into about 0.45.")]
        [Range(0.2f, 1.5f)] public float aimSlowdownScale = 1f;
        [Tooltip("Pull toward a target. 1.43 turns 28 degrees per second into about 40.")]
        [Range(0f, 3f)] public float aimMagnetismScale = 1f;
        [Range(0.5f, 2f)] public float aimRadiusScale = 1f;

        public static CameraAssistValues Kid()
        {
            return new CameraAssistValues
            {
                recenterDelay = 0.3f,
                recenterSpeed = 150f,
                forwardGate = 0.2f,
                minSpeed = 0.1f,
                lookDeadZone = 0.25f,
                lookCurve = 1.6f,
                lookSpeedScale = 0.82f,
                aimSlowdownScale = 0.78f,
                aimMagnetismScale = 1.43f,
                aimRadiusScale = 1.25f
            };
        }
    }

    [Serializable]
    public sealed class CameraAssistForm
    {
        [Tooltip("Used while Kid Assist is off.")]
        public CameraAssistValues standard = new CameraAssistValues();
        [Tooltip("Used while Kid Assist is on.")]
        public CameraAssistValues kid = CameraAssistValues.Kid();
    }

    /// <summary>
    /// Controller camera help for every character and every form. It lives in one place because characters are runtime
    /// copies of two movement configs, and Robot Mode has none. Changes apply at once, also during Play.
    /// </summary>
    [CreateAssetMenu(fileName = "CameraAssistConfig", menuName = "MetalShift/Camera Assist Config")]
    public sealed class CameraAssistConfig : ScriptableObject
    {
        /// <summary>Where Resources.Load finds the asset.</summary>
        public const string ResourcePath = "MetalShift/CameraAssistConfig";

        static CameraAssistConfig active;

        [Header("Switches")]
        [Tooltip("Off stops every automatic camera movement: turning behind the car or aircraft, and tilting back in Robot Mode.")]
        public bool autoRecenter = true;
        [Tooltip("Gentler look stick, stronger aim assist, and quicker camera help. Camera only: driving and melee have their own Kid Assist.")]
        public bool kidAssist = false;

        [Header("Shared Smoothing")]
        [Tooltip("Seconds for an automatic movement to reach full speed.")]
        [Min(0.01f)] public float easeInTime = 0.25f;
        [Tooltip("The turn slows down over its last degrees.")]
        [Min(0.1f)] public float yawEaseOutDegrees = 30f;
        [Min(0.1f)] public float pitchEaseOutDegrees = 8f;
        [Tooltip("Seconds of smoothing on the movement direction, so drifts do not shake the view.")]
        [Min(0.01f)] public float velocitySmoothTime = 0.15f;

        [Header("Forms")]
        public CameraAssistForm robot = new CameraAssistForm { kid = RobotKid() };
        public CameraAssistForm ground = new CameraAssistForm
        {
            standard = new CameraAssistValues { recenterYaw = true },
            kid = AltKid(150f)
        };
        public CameraAssistForm air = new CameraAssistForm
        {
            standard = new CameraAssistValues { recenterYaw = true, recenterSpeed = 100f },
            kid = AltKid(130f)
        };

        /// <summary>The project's settings. Default values if the asset is missing.</summary>
        public static CameraAssistConfig Active
        {
            get
            {
                if (active == null)
                {
                    active = Resources.Load<CameraAssistConfig>(ResourcePath);
                }

                if (active == null)
                {
                    Debug.LogError("Resources/" + ResourcePath + ".asset is missing, so the camera uses default values.");
                    active = CreateInstance<CameraAssistConfig>();
                }

                return active;
            }
        }

        public CameraAssistValues For(CharacterForm form)
        {
            CameraAssistForm block = form == CharacterForm.GroundVehicle ? ground : form == CharacterForm.AirVehicle ? air : robot;
            return kidAssist ? block.kid : block.standard;
        }

        static CameraAssistValues RobotKid()
        {
            CameraAssistValues values = CameraAssistValues.Kid();
            values.returnPitch = true;
            return values;
        }

        static CameraAssistValues AltKid(float speed)
        {
            CameraAssistValues values = CameraAssistValues.Kid();
            values.recenterYaw = true;
            values.recenterSpeed = speed;
            return values;
        }
    }
}
