#nullable enable

using System;
using UnityEngine.InputSystem;

namespace StealEveryGem.Player.Input
{
    /// <summary>
    /// Programmatic gameplay action map. Creating it in code keeps this lane independent of the shared template
    /// .inputactions asset while still exposing ordinary InputSystem actions for future rebinding UI.
    /// </summary>
    public sealed class PlayerInputActionSet : IDisposable
    {
        private readonly InputActionMap _gameplayMap;
        private readonly InputAction[] _toolSlotActions;
        private bool _enabled;

        public PlayerInputActionSet()
        {
            _gameplayMap = new InputActionMap("PlayerFeel");

            MoveKeyboard = _gameplayMap.AddAction("MoveKeyboard", InputActionType.Value, expectedControlLayout: "Vector2");
            MoveKeyboard.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            MoveKeyboard.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            MoveGamepad = _gameplayMap.AddAction("MoveGamepad", InputActionType.Value, expectedControlLayout: "Vector2");
            MoveGamepad.AddBinding("<Gamepad>/leftStick");
            MoveGamepad.AddBinding("<Joystick>/stick");

            LookMouse = _gameplayMap.AddAction("LookMouse", InputActionType.Value, expectedControlLayout: "Vector2");
            LookMouse.AddBinding("<Mouse>/delta");
            LookMouse.AddBinding("<Pen>/delta");

            LookGamepad = _gameplayMap.AddAction("LookGamepad", InputActionType.Value, expectedControlLayout: "Vector2");
            LookGamepad.AddBinding("<Gamepad>/rightStick");
            LookGamepad.AddBinding("<Joystick>/{Hatswitch}");

            Primary = AddButton("Primary",
                "<Mouse>/leftButton",
                "<Gamepad>/rightTrigger",
                "<Gamepad>/buttonWest",
                "<Joystick>/trigger");
            Secondary = AddButton("Secondary", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            Interact = AddButton("Interact", "<Keyboard>/e", "<Gamepad>/buttonNorth");
            Jump = AddButton("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Sprint = AddButton("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            Crouch = AddButton("Crouch", "<Keyboard>/c", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");
            NextTool = AddButton("NextTool", "<Keyboard>/period", "<Keyboard>/rightBracket", "<Gamepad>/rightShoulder");
            PreviousTool = AddButton("PreviousTool", "<Keyboard>/comma", "<Keyboard>/leftBracket", "<Gamepad>/leftShoulder");

            MouseScroll = _gameplayMap.AddAction("MouseScroll", InputActionType.Value, expectedControlLayout: "Axis");
            MouseScroll.AddBinding("<Mouse>/scroll/y");

            _toolSlotActions = new InputAction[9];
            for (int i = 0; i < _toolSlotActions.Length; i++)
            {
                int slot = i + 1;
                InputAction action = _gameplayMap.AddAction("ToolSlot" + slot, InputActionType.Button);
                action.AddBinding("<Keyboard>/" + slot);
                action.AddBinding("<Keyboard>/numpad" + slot);
                _toolSlotActions[i] = action;
            }
        }

        public InputActionMap GameplayMap => _gameplayMap;

        public InputAction MoveKeyboard { get; }

        public InputAction MoveGamepad { get; }

        public InputAction LookMouse { get; }

        public InputAction LookGamepad { get; }

        public InputAction Primary { get; }

        public InputAction Secondary { get; }

        public InputAction Interact { get; }

        public InputAction Jump { get; }

        public InputAction Sprint { get; }

        public InputAction Crouch { get; }

        public InputAction NextTool { get; }

        public InputAction PreviousTool { get; }

        public InputAction MouseScroll { get; }

        public IReadOnlyListAdapter Slots => new IReadOnlyListAdapter(_toolSlotActions);

        public InputAction GetToolSlotAction(int zeroBasedSlot)
        {
            if (zeroBasedSlot < 0 || zeroBasedSlot >= _toolSlotActions.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(zeroBasedSlot));
            }

            return _toolSlotActions[zeroBasedSlot];
        }

        public void Enable()
        {
            if (_enabled)
            {
                return;
            }

            _gameplayMap.Enable();
            _enabled = true;
        }

        public void Disable()
        {
            if (!_enabled)
            {
                return;
            }

            _gameplayMap.Disable();
            _enabled = false;
        }

        public void Dispose()
        {
            Disable();
            _gameplayMap.Dispose();
        }

        private InputAction AddButton(string name, params string[] bindings)
        {
            InputAction action = _gameplayMap.AddAction(name, InputActionType.Button);
            for (int i = 0; i < bindings.Length; i++)
            {
                action.AddBinding(bindings[i]);
            }

            return action;
        }

        /// <summary>Small adapter prevents exposing the mutable array while keeping the type allocation-free after construction.</summary>
        public readonly struct IReadOnlyListAdapter
        {
            private readonly InputAction[] _actions;

            public IReadOnlyListAdapter(InputAction[] actions)
            {
                _actions = actions;
            }

            public int Count => _actions.Length;

            public InputAction this[int index] => _actions[index];
        }
    }
}
