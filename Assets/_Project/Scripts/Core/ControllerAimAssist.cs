using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Light gamepad-only aim slowdown and magnetism when the reticle is over a dummy or AI combat bot.
    /// Active in Robot and alt-modes, slightly lighter while driving or flying, and off on Mouse.
    /// </summary>
    public sealed class ControllerAimAssist : MonoBehaviour
    {
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] Camera aimCamera = null;
        [SerializeField] float slowdownRadius = 1.15f;
        [SerializeField] [Range(0.2f, 1f)] float lookSlowdown = 0.58f;
        [SerializeField] float magnetismDegreesPerSecond = 28f;
        [SerializeField] float maxAssistDistance = 70f;
        [SerializeField] LayerMask dummyMask = ~0;

        public bool HasTarget { get; private set; }
        public IDamageableTarget CurrentTarget { get; private set; }

        void Awake()
        {
            if (aimCamera == null)
            {
                aimCamera = GetComponent<Camera>();
            }

            if (aimCamera == null)
            {
                aimCamera = Camera.main;
            }

            RefreshInput();
        }

        public float EvaluateLookScale()
        {
            RefreshInput();
            RefreshTarget();
            if (!IsAssistActive() || !HasTarget)
            {
                return 1f;
            }

            return IsVehicleForm() ? Mathf.Lerp(lookSlowdown, 1f, 0.45f) : lookSlowdown;
        }

        public void ApplyMagnetism(ref float yaw, ref float pitch)
        {
            if (!IsAssistActive() || !HasTarget || CurrentTarget == null || aimCamera == null)
            {
                return;
            }

            Vector3 toTarget = CurrentTarget.AimPoint - aimCamera.transform.position;
            if (toTarget.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion desired = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            Vector3 desiredEuler = desired.eulerAngles;
            float desiredYaw = desiredEuler.y;
            float desiredPitch = desiredEuler.x;
            if (desiredPitch > 180f)
            {
                desiredPitch -= 360f;
            }

            float magnet = IsVehicleForm() ? magnetismDegreesPerSecond * 0.55f : magnetismDegreesPerSecond;
            float step = magnet * Time.deltaTime;
            yaw = Mathf.MoveTowardsAngle(yaw, desiredYaw, step);
            pitch = Mathf.MoveTowards(pitch, desiredPitch, step);
        }

        void RefreshInput()
        {
            if (input != null && input.isActiveAndEnabled)
            {
                return;
            }

            input = FindAnyObjectByType<PlayerInputRouter>();
        }

        void RefreshTarget()
        {
            HasTarget = false;
            CurrentTarget = null;
            if (!IsAssistActive() || aimCamera == null)
            {
                return;
            }

            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            float radius = IsVehicleForm() ? slowdownRadius * 0.82f : slowdownRadius;
            float distance = IsVehicleForm() ? Mathf.Min(maxAssistDistance, 55f) : maxAssistDistance;
            RaycastHit[] hits = Physics.SphereCastAll(ray, radius, distance, dummyMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            IDamageableTarget bestTarget = null;

            for (int i = 0; i < hits.Length; i++)
            {
                IDamageableTarget target = hits[i].collider != null ? hits[i].collider.GetComponentInParent<IDamageableTarget>() : null;
                if (target == null || !target.IsAlive || TeamMember.AreAllies(input, hits[i].collider))
                {
                    continue;
                }

                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                HasTarget = true;
                CurrentTarget = bestTarget;
            }
        }

        bool IsAssistActive()
        {
            if (input == null || !input.IsGamepadActive)
            {
                return false;
            }

            return true;
        }

        bool IsVehicleForm()
        {
            if (input == null)
            {
                return false;
            }

            CharacterFormController form = input.GetComponent<CharacterFormController>();
            return form != null && form.IsAltMode;
        }
    }
}
