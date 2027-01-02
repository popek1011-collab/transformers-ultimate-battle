using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Small frame-rate-independent helpers shared by every movement form.</summary>
    public static class FeelMath
    {
        /// <summary>Blend factor for Lerp that behaves the same at any frame rate.</summary>
        public static float Smooth(float sharpness, float deltaTime)
        {
            return 1f - Mathf.Exp(-Mathf.Max(0f, sharpness) * deltaTime);
        }

        /// <summary>Rescales input outside the deadzone, then softens it near center. Full tilt stays full.</summary>
        public static Vector2 ShapeStick(Vector2 raw, float deadzone, float exponent)
        {
            float magnitude = raw.magnitude;
            deadzone = Mathf.Clamp(deadzone, 0f, 0.9f);
            if (magnitude <= deadzone || magnitude < 0.0001f)
            {
                return Vector2.zero;
            }

            float scaled = Mathf.Clamp01((magnitude - deadzone) / (1f - deadzone));
            return raw / magnitude * Mathf.Pow(scaled, Mathf.Max(0.1f, exponent));
        }

        public static Vector3 Flatten(Vector3 value, Vector3 fallback)
        {
            value.y = 0f;
            return value.sqrMagnitude > 0.0001f ? value.normalized : fallback;
        }

        /// <summary>Camera forward and right with the pitch removed, so looking down never pushes a hero down.</summary>
        public static void CameraAxes(Transform cam, Transform body, out Vector3 forward, out Vector3 right)
        {
            Vector3 bodyForward = Flatten(body.forward, Vector3.forward);
            forward = cam != null ? Flatten(cam.forward, bodyForward) : bodyForward;
            right = Vector3.Cross(Vector3.up, forward);
        }
    }

    /// <summary>
    /// Wall sliding fed by OnControllerColliderHit. Removes only the speed going into a wall,
    /// and charges the scrape loss once per impact instead of every frame.
    /// </summary>
    public sealed class WallSlide
    {
        const float WallNormalMaxY = 0.35f;
        const float ReleaseTime = 0.15f;
        const float MinImpactSpeed = 1f;

        readonly Vector3[] normals = new Vector3[4];
        int count;
        float contactTimer;

        public bool Touching => contactTimer > 0f;

        public void BeginMove()
        {
            count = 0;
        }

        public void AddHit(ControllerColliderHit hit)
        {
            if (count >= normals.Length || Mathf.Abs(hit.normal.y) > WallNormalMaxY)
            {
                return;
            }

            normals[count] = FeelMath.Flatten(hit.normal, Vector3.zero);
            count++;
        }

        /// <summary>Returns true when a wall changed the velocity this frame.</summary>
        public bool Resolve(ref Vector3 planar, float retainPerImpact, float deltaTime)
        {
            bool wasTouching = contactTimer > 0f;
            contactTimer = Mathf.Max(0f, contactTimer - deltaTime);
            float impact = 0f;
            for (int i = 0; i < count; i++)
            {
                float into = -Vector3.Dot(planar, normals[i]);
                if (into <= 0f)
                {
                    continue;
                }

                planar += normals[i] * into;
                impact = Mathf.Max(impact, into);
            }

            if (count > 0)
            {
                contactTimer = ReleaseTime;
            }

            if (!wasTouching && impact > MinImpactSpeed)
            {
                planar *= retainPerImpact;
            }

            return impact > 0f;
        }
    }
}
