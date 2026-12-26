using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Grounded CharacterController locomotion: camera-relative walk, smooth turn, jump, gravity, no residual slide.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputRouter))]
    public sealed class BasicLocomotion : MonoBehaviour
    {
        [SerializeField] PlayerInputRouter input = null;
        [SerializeField] Transform cameraTransform = null;
        [SerializeField] float walkSpeed = 7.5f;
        [SerializeField] float turnSpeedDegrees = 720f;
        [SerializeField] float jumpHeight = 1.6f;
        [SerializeField] float gravity = -28f;
        [SerializeField] float groundedStickForce = -4f;
        [SerializeField] float moveDeadzone = 0.12f;

        CharacterController controller;
        float verticalVelocity;
        Vector3 planarVelocity;

        public bool IsGrounded => controller != null && controller.isGrounded;
        public Vector3 PlanarVelocity => planarVelocity;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (input == null)
            {
                input = GetComponent<PlayerInputRouter>();
            }
        }

        void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        void Update()
        {
            if (controller == null || input == null)
            {
                return;
            }

            Vector2 moveInput = input.Move;
            if (moveInput.magnitude < moveDeadzone)
            {
                moveInput = Vector2.zero;
            }
            else
            {
                moveInput = Vector2.ClampMagnitude(moveInput, 1f);
            }

            Vector3 wish = CameraRelativeWish(moveInput);
            planarVelocity = wish * walkSpeed;

            if (wish.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(wish, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    turnSpeedDegrees * Time.deltaTime);
            }

            bool grounded = controller.isGrounded;
            if (grounded && verticalVelocity < 0f)
            {
                verticalVelocity = groundedStickForce;
            }

            if (grounded && input.JumpPressedThisFrame)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            verticalVelocity += gravity * Time.deltaTime;

            Vector3 motion = planarVelocity;
            motion.y = verticalVelocity;
            CollisionFlags flags = controller.Move(motion * Time.deltaTime);

            if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
            {
                verticalVelocity = groundedStickForce;
            }

            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            {
                verticalVelocity = 0f;
            }

            if (moveInput.sqrMagnitude < 0.0001f && controller.isGrounded)
            {
                planarVelocity = Vector3.zero;
            }
        }

        Vector3 CameraRelativeWish(Vector2 moveInput)
        {
            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;

            Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            if (cam != null)
            {
                forward = cam.forward;
                right = cam.right;
            }

            forward.y = 0f;
            right.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = transform.forward;
                forward.y = 0f;
            }

            forward.Normalize();
            right.Normalize();
            return Vector3.ClampMagnitude(forward * moveInput.y + right * moveInput.x, 1f);
        }
    }
}
