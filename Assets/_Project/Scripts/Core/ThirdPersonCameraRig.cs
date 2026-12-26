using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Over-the-shoulder third-person camera with smooth follow and wall-collision pullback.
    /// Uses transforms and raycasts only — no Cinemachine dependency.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class ThirdPersonCameraRig : MonoBehaviour
    {
        [SerializeField] Transform followTarget = null;
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] Vector3 pivotOffset = new Vector3(0f, 3.35f, 0f);
        [SerializeField] Vector3 shoulderOffset = new Vector3(0.85f, 0.35f, -5.4f);
        [SerializeField] float mouseSensitivity = 0.12f;
        [SerializeField] float gamepadSensitivity = 140f;
        [SerializeField] float minPitch = -35f;
        [SerializeField] float maxPitch = 65f;
        [SerializeField] float followSmoothTime = 0.06f;
        [SerializeField] float collisionRadius = 0.22f;
        [SerializeField] float collisionBuffer = 0.18f;
        [SerializeField] float minDistance = 0.7f;
        [SerializeField] LayerMask collisionMask = ~0;
        [SerializeField] bool invertY = false;

        float yaw;
        float pitch = 12f;
        Vector3 followVelocity;
        Vector3 currentPivot;

        public Transform FollowTarget => followTarget;

        void Start()
        {
            if (followTarget == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    followTarget = player.transform;
                }
            }

            if (input == null && followTarget != null)
            {
                input = followTarget.GetComponent<PlayerInputRouter>();
            }

            if (followTarget != null)
            {
                yaw = followTarget.eulerAngles.y;
                currentPivot = followTarget.position + pivotOffset;
            }
        }

        void LateUpdate()
        {
            if (followTarget == null)
            {
                return;
            }

            ApplyLook();

            Vector3 desiredPivot = followTarget.position + pivotOffset;
            currentPivot = Vector3.SmoothDamp(currentPivot, desiredPivot, ref followVelocity, followSmoothTime);

            Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desiredPosition = currentPivot + orbit * shoulderOffset;
            Vector3 resolvedPosition = ResolveCollision(currentPivot, desiredPosition);

            transform.position = resolvedPosition;
            transform.rotation = Quaternion.LookRotation((currentPivot + orbit * new Vector3(shoulderOffset.x, shoulderOffset.y, 0f)) - resolvedPosition, Vector3.up);
        }

        void ApplyLook()
        {
            if (input == null)
            {
                return;
            }

            Vector2 look = input.Look;
            float invert = invertY ? -1f : 1f;

            if (input.LookIsPointerDelta)
            {
                yaw += look.x * mouseSensitivity;
                pitch -= look.y * mouseSensitivity * invert;
            }
            else
            {
                yaw += look.x * gamepadSensitivity * Time.deltaTime;
                pitch -= look.y * gamepadSensitivity * Time.deltaTime * invert;
            }

            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        Vector3 ResolveCollision(Vector3 pivot, Vector3 desiredPosition)
        {
            Vector3 toCamera = desiredPosition - pivot;
            float distance = toCamera.magnitude;
            if (distance < 0.001f)
            {
                return desiredPosition;
            }

            Vector3 direction = toCamera / distance;
            RaycastHit[] hits = Physics.SphereCastAll(pivot, collisionRadius, direction, distance, collisionMask, QueryTriggerInteraction.Ignore);
            float nearest = distance;
            bool blocked = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                if (followTarget != null && (hit.transform == followTarget || hit.transform.IsChildOf(followTarget)))
                {
                    continue;
                }

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    blocked = true;
                }
            }

            if (blocked)
            {
                float pulled = Mathf.Max(minDistance, nearest - collisionBuffer);
                return pivot + direction * pulled;
            }

            return desiredPosition;
        }

        public void SetFollowTarget(Transform target)
        {
            followTarget = target;
            if (target != null)
            {
                input = target.GetComponent<PlayerInputRouter>();
                currentPivot = target.position + pivotOffset;
            }
        }
    }
}
