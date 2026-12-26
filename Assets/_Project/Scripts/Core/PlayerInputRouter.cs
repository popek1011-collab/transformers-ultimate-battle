using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;

namespace TransformersUltimateBattle
{
    public enum ActiveInputDeviceKind
    {
        KeyboardMouse,
        Gamepad
    }

    /// <summary>
    /// Unified Controller + Keyboard/Mouse reader for Prototype v1.
    /// Primary fire and reload drive robot shooting; transform toggles Robot/Car; abilities stay stubbed.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerInputRouter : MonoBehaviour
    {
        const string PlayerMapName = "Player";

        [SerializeField] InputActionAsset controls = null;
        [SerializeField] bool lockCursorOnPlay = true;

        InputActionMap playerMap;
        InputAction moveAction;
        InputAction lookAction;
        InputAction jumpAction;
        InputAction descendAction;
        InputAction primaryFireAction;
        InputAction reloadAction;
        InputAction transformAction;
        InputAction ability1Action;
        InputAction ability2Action;

        public InputActionAsset Controls => controls;
        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool JumpPressedThisFrame { get; private set; }
        public bool JumpReleasedThisFrame { get; private set; }
        public bool JumpHeld { get; private set; }
        public bool DescendHeld { get; private set; }
        public bool PrimaryFireHeld { get; private set; }
        public bool ReloadPressedThisFrame { get; private set; }
        public ActiveInputDeviceKind ActiveDevice { get; private set; } = ActiveInputDeviceKind.KeyboardMouse;
        public bool IsGamepadActive => ActiveDevice == ActiveInputDeviceKind.Gamepad;
        public bool LookIsPointerDelta { get; private set; } = true;
        public bool GameplayEnabled { get; private set; } = true;

        public event Action PrimaryFirePerformed;
        public event Action TransformPerformed;
        public event Action Ability1Performed;
        public event Action Ability2Performed;
        public event Action<ActiveInputDeviceKind> ActiveDeviceChanged;

        public void SetGameplayEnabled(bool enabled)
        {
            GameplayEnabled = enabled;
            if (!enabled)
            {
                Move = Vector2.zero;
                JumpPressedThisFrame = false;
                JumpReleasedThisFrame = false;
                JumpHeld = false;
                DescendHeld = false;
                PrimaryFireHeld = false;
                ReloadPressedThisFrame = false;
            }
        }

        void Awake()
        {
            if (controls == null)
            {
                Debug.LogError("PlayerInputRouter is missing PlayerControls.inputactions.", this);
                enabled = false;
                return;
            }

            playerMap = controls.FindActionMap(PlayerMapName, throwIfNotFound: true);
            moveAction = playerMap.FindAction("Move", throwIfNotFound: true);
            lookAction = playerMap.FindAction("Look", throwIfNotFound: true);
            jumpAction = playerMap.FindAction("Jump", throwIfNotFound: true);
            descendAction = playerMap.FindAction("Descend", throwIfNotFound: false);
            primaryFireAction = playerMap.FindAction("PrimaryFire", throwIfNotFound: true);
            reloadAction = playerMap.FindAction("Reload", throwIfNotFound: true);
            transformAction = playerMap.FindAction("Transform", throwIfNotFound: true);
            ability1Action = playerMap.FindAction("Ability1", throwIfNotFound: true);
            ability2Action = playerMap.FindAction("Ability2", throwIfNotFound: true);
        }

        void OnEnable()
        {
            if (playerMap == null)
            {
                return;
            }

            playerMap.Enable();
            primaryFireAction.performed += OnPrimaryFire;
            transformAction.performed += OnTransform;
            ability1Action.performed += OnAbility1;
            ability2Action.performed += OnAbility2;
            InputSystem.onActionChange += OnActionChange;

            if (lockCursorOnPlay && Application.isPlaying)
            {
                SetCursorLocked(true);
            }
        }

        void OnDisable()
        {
            if (playerMap == null)
            {
                return;
            }

            primaryFireAction.performed -= OnPrimaryFire;
            transformAction.performed -= OnTransform;
            ability1Action.performed -= OnAbility1;
            ability2Action.performed -= OnAbility2;
            InputSystem.onActionChange -= OnActionChange;
            playerMap.Disable();
            SetCursorLocked(false);
        }

        void Update()
        {
            if (playerMap == null)
            {
                return;
            }

            LookIsPointerDelta = IsPointerDelta(lookAction.activeControl);

            if (GamePauseState.IsPaused)
            {
                Look = Vector2.zero;
                Move = Vector2.zero;
                JumpPressedThisFrame = false;
                JumpReleasedThisFrame = false;
                JumpHeld = false;
                DescendHeld = false;
                PrimaryFireHeld = false;
                ReloadPressedThisFrame = false;
            }
            else
            {
                Look = lookAction.ReadValue<Vector2>();

                if (!GameplayEnabled)
                {
                    Move = Vector2.zero;
                    JumpPressedThisFrame = false;
                    JumpReleasedThisFrame = false;
                    JumpHeld = false;
                    DescendHeld = false;
                    PrimaryFireHeld = false;
                    ReloadPressedThisFrame = false;
                }
                else
                {
                    Move = moveAction.ReadValue<Vector2>();
                    JumpPressedThisFrame = jumpAction.WasPressedThisFrame();
                    JumpReleasedThisFrame = jumpAction.WasReleasedThisFrame();
                    JumpHeld = jumpAction.IsPressed();
                    DescendHeld = descendAction != null && descendAction.IsPressed();
                    if (!DescendHeld)
                    {
                        DescendHeld = ReadFallbackDescend();
                    }

                    PrimaryFireHeld = primaryFireAction.IsPressed();
                    ReloadPressedThisFrame = reloadAction.WasPressedThisFrame();
                }
            }

            if (!GamePauseState.IsPaused && lockCursorOnPlay && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                SetCursorLocked(true);
            }
        }

        void OnPrimaryFire(InputAction.CallbackContext context)
        {
            if (GameplayEnabled)
            {
                PrimaryFirePerformed?.Invoke();
            }
        }

        void OnTransform(InputAction.CallbackContext context)
        {
            if (GameplayEnabled)
            {
                TransformPerformed?.Invoke();
            }
        }

        void OnAbility1(InputAction.CallbackContext context)
        {
            if (GameplayEnabled)
            {
                Ability1Performed?.Invoke();
            }
        }

        void OnAbility2(InputAction.CallbackContext context)
        {
            if (GameplayEnabled)
            {
                Ability2Performed?.Invoke();
            }
        }

        void OnActionChange(object obj, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed)
            {
                return;
            }

            if (obj is InputAction action)
            {
                NotifyDevice(action.activeControl);
            }
        }

        void NotifyDevice(InputControl control)
        {
            if (control == null)
            {
                return;
            }

            ActiveInputDeviceKind next = ClassifyDevice(control.device);
            if (next == ActiveDevice)
            {
                return;
            }

            ActiveDevice = next;
            ActiveDeviceChanged?.Invoke(ActiveDevice);
        }

        public static ActiveInputDeviceKind ClassifyDevice(InputDevice device)
        {
            if (device is Gamepad || device is Joystick)
            {
                return ActiveInputDeviceKind.Gamepad;
            }

            return ActiveInputDeviceKind.KeyboardMouse;
        }

        static bool IsPointerDelta(InputControl control)
        {
            if (control == null)
            {
                return Mouse.current != null && Gamepad.current == null;
            }

            return control.device is Mouse || control is DeltaControl || control.parent is DeltaControl;
        }

        static bool ReadFallbackDescend()
        {
            if (Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed))
            {
                return true;
            }

            return Gamepad.current != null && Gamepad.current.buttonEast.isPressed;
        }

        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
