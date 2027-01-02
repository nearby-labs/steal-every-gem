#nullable enable

using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StealEveryGem.Player.Input
{
    /// <summary>
    /// InputSystem-backed source. Pointer deltas and press edges are emitted only once per Unity frame even when the
    /// deterministic accumulator executes several fixed steps in that frame; held state remains repeatable.
    /// </summary>
    public sealed class UnityPlayerInputSource : IPlayerInputSource, IDisposable
    {
        private readonly PlayerInputActionSet _actions;
        private readonly bool _ownsActions;
        private PlayerInputButtons _previousHeld;
        private PlayerInputDeviceKind _lastDeviceKind = PlayerInputDeviceKind.None;
        private Vector2 _lastMove;
        private int _lastUnityFrame = -1;

        public UnityPlayerInputSource()
            : this(new PlayerInputActionSet(), true)
        {
        }

        public UnityPlayerInputSource(PlayerInputActionSet actions, bool ownsActions)
        {
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
            _ownsActions = ownsActions;
            _actions.Enable();
        }

        public PlayerInputActionSet Actions => _actions;

        public PlayerInputFrame ReadInput(long sampleIndex, double sampleTime)
        {
            bool freshUnityFrame = Time.frameCount != _lastUnityFrame;
            Vector2 move = ReadMove(out bool gamepadMove);
            PlayerInputButtons held = ReadHeldButtons(out bool gamepadButton);

            Vector2 look = Vector2.zero;
            PlayerInputButtons pressed = PlayerInputButtons.None;
            PlayerInputButtons released = PlayerInputButtons.None;
            PlayerInputDeviceKind deviceKind = _lastDeviceKind;

            if (freshUnityFrame)
            {
                _lastUnityFrame = Time.frameCount;
                Vector2 mouseLook = _actions.LookMouse.ReadValue<Vector2>();
                Vector2 gamepadLook = _actions.LookGamepad.ReadValue<Vector2>();
                bool useGamepadLook = gamepadLook.sqrMagnitude > 0.0001f && mouseLook.sqrMagnitude <= 0.0001f;
                look = useGamepadLook ? gamepadLook : mouseLook;

                float scroll = _actions.MouseScroll.ReadValue<float>();
                if (scroll > 0.05f)
                {
                    pressed |= PlayerInputButtons.NextTool;
                }
                else if (scroll < -0.05f)
                {
                    pressed |= PlayerInputButtons.PreviousTool;
                }

                pressed |= held & ~_previousHeld;
                released |= ~held & _previousHeld;
                deviceKind = ResolveDeviceKind(gamepadMove, gamepadButton, useGamepadLook, mouseLook, move);
                _previousHeld = held;
                _lastMove = move;
                _lastDeviceKind = deviceKind;
            }
            else
            {
                move = _lastMove;
                deviceKind = _lastDeviceKind;
            }

            return new PlayerInputFrame(sampleIndex, sampleTime, move, look, held, pressed, released, deviceKind);
        }

        public void Dispose()
        {
            if (_ownsActions)
            {
                _actions.Dispose();
            }
            else
            {
                _actions.Disable();
            }
        }

        private Vector2 ReadMove(out bool gamepadMove)
        {
            Vector2 keyboard = _actions.MoveKeyboard.ReadValue<Vector2>();
            Vector2 gamepad = _actions.MoveGamepad.ReadValue<Vector2>();
            gamepadMove = gamepad.sqrMagnitude > keyboard.sqrMagnitude && gamepad.sqrMagnitude > 0.0001f;
            return gamepadMove ? gamepad : keyboard;
        }

        private PlayerInputButtons ReadHeldButtons(out bool gamepadButton)
        {
            PlayerInputButtons held = PlayerInputButtons.None;
            gamepadButton = false;
            PollButton(_actions.Primary, PlayerInputButtons.Primary, ref held, ref gamepadButton);
            PollButton(_actions.Secondary, PlayerInputButtons.Secondary, ref held, ref gamepadButton);
            PollButton(_actions.Interact, PlayerInputButtons.Interact, ref held, ref gamepadButton);
            PollButton(_actions.Jump, PlayerInputButtons.Jump, ref held, ref gamepadButton);
            PollButton(_actions.Sprint, PlayerInputButtons.Sprint, ref held, ref gamepadButton);
            PollButton(_actions.Crouch, PlayerInputButtons.Crouch, ref held, ref gamepadButton);
            PollButton(_actions.NextTool, PlayerInputButtons.NextTool, ref held, ref gamepadButton);
            PollButton(_actions.PreviousTool, PlayerInputButtons.PreviousTool, ref held, ref gamepadButton);
            for (int i = 0; i < PlayerInputButtonUtility.ToolSlotButtons.Length; i++)
            {
                PollButton(_actions.GetToolSlotAction(i), PlayerInputButtonUtility.ToolSlotButtons[i], ref held, ref gamepadButton);
            }

            return held;
        }

        private static void PollButton(InputAction action, PlayerInputButtons button, ref PlayerInputButtons held, ref bool gamepadButton)
        {
            if (!action.IsPressed())
            {
                return;
            }

            held |= button;
            InputControl control = action.activeControl;
            if (control != null && (control.device is Gamepad || control.device is Joystick))
            {
                gamepadButton = true;
            }
        }

        private PlayerInputDeviceKind ResolveDeviceKind(
            bool gamepadMove,
            bool gamepadButton,
            bool useGamepadLook,
            Vector2 mouseLook,
            Vector2 move)
        {
            if (gamepadButton || gamepadMove || useGamepadLook)
            {
                return PlayerInputDeviceKind.Gamepad;
            }

            if (mouseLook.sqrMagnitude > 0.0001f || move.sqrMagnitude > 0.0001f || _previousHeld != PlayerInputButtons.None)
            {
                return PlayerInputDeviceKind.KeyboardMouse;
            }

            return _lastDeviceKind;
        }
    }
}
