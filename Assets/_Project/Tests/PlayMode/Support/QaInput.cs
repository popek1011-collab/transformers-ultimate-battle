using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MetalShift.Tests
{
    public enum QaDevice
    {
        Keyboard,
        Gamepad
    }

    public enum QaButton
    {
        Forward,
        Melee,
        Transform,
        Confirm,
        Down
    }

    /// <summary>
    /// A virtual keyboard and controller that send real Input System events. Real devices are switched off while a
    /// test runs, so a bumped mouse cannot change a result. Dispose puts everything back.
    /// </summary>
    sealed class QaInput : IDisposable
    {
        readonly Keyboard keyboard;
        readonly Gamepad gamepad;
        readonly List<InputDevice> switchedOff = new List<InputDevice>();
        readonly HashSet<QaButton> held = new HashSet<QaButton>();
        readonly InputSettings.BackgroundBehavior oldBackground;
#if UNITY_EDITOR
        readonly InputSettings.EditorInputBehaviorInPlayMode oldEditorBehavior;
#endif

        public QaDevice Device { get; set; } = QaDevice.Keyboard;

        public QaInput()
        {
            // Input has to arrive even if the Game view is not the focused window.
            oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            oldEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            foreach (InputDevice device in InputSystem.devices)
            {
                if (device.enabled)
                {
                    switchedOff.Add(device);
                }
            }

            foreach (InputDevice device in switchedOff)
            {
                InputSystem.DisableDevice(device);
            }

            keyboard = InputSystem.AddDevice<Keyboard>("QaKeyboard");
            gamepad = InputSystem.AddDevice<Gamepad>("QaGamepad");
            keyboard.MakeCurrent();
            gamepad.MakeCurrent();
        }

        /// <summary>The game sees the press on the next frame.</summary>
        public void Press(QaButton button)
        {
            held.Add(button);
            Send();
        }

        public void Release(QaButton button)
        {
            held.Remove(button);
            Send();
        }

        void Send()
        {
            if (Device == QaDevice.Keyboard)
            {
                var keys = new List<Key>();
                foreach (QaButton button in held)
                {
                    keys.Add(KeyFor(button));
                }

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));
                return;
            }

            var state = new GamepadState();
            foreach (QaButton button in held)
            {
                if (button == QaButton.Forward)
                {
                    state.leftStick = UnityEngine.Vector2.up;
                }
                else
                {
                    state = state.WithButton(PadButtonFor(button));
                }
            }

            InputSystem.QueueStateEvent(gamepad, state);
        }

        static Key KeyFor(QaButton button)
        {
            switch (button)
            {
                case QaButton.Forward:
                    return Key.W;
                case QaButton.Melee:
                    return Key.F;
                case QaButton.Transform:
                    return Key.E;
                case QaButton.Confirm:
                    return Key.Enter;
                default:
                    return Key.DownArrow;
            }
        }

        static GamepadButton PadButtonFor(QaButton button)
        {
            switch (button)
            {
                case QaButton.Melee:
                    return GamepadButton.RightStick;
                case QaButton.Transform:
                    return GamepadButton.North;
                case QaButton.Confirm:
                    return GamepadButton.South;
                default:
                    return GamepadButton.DpadDown;
            }
        }

        public void Dispose()
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(gamepad);
            foreach (InputDevice device in switchedOff)
            {
                if (device.added)
                {
                    InputSystem.EnableDevice(device);
                }
            }

            InputSystem.settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorBehavior;
#endif
        }
    }
}
