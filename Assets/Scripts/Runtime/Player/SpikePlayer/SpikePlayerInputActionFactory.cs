using UnityEngine;
using UnityEngine.InputSystem;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Builds the lane-owned player action asset in code so this spike does not modify
    /// the shared project-level .inputactions asset.
    /// </summary>
    public static class SpikePlayerInputActionFactory
    {
        public const string MapName = "SpikePlayer";
        public const string MoveActionName = "Move";
        public const string MouseLookActionName = "MouseLook";
        public const string StickLookActionName = "StickLook";
        public const string JumpActionName = "Jump";
        public const string SprintActionName = "Sprint";
        public const string InteractActionName = "Interact";
        public const string HotbarScrollActionName = "HotbarScroll";
        public const string HotbarNextActionName = "HotbarNext";
        public const string HotbarPreviousActionName = "HotbarPrevious";
        public const string HotbarSlotActionPrefix = "HotbarSlot";

        public static InputActionAsset CreateAsset()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "SpikePlayerInputActions";
            InputActionMap map = asset.AddActionMap(MapName);

            InputAction move = map.AddAction(MoveActionName, InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");

            map.AddAction(MouseLookActionName, InputActionType.Value, binding: "<Mouse>/delta", expectedControlLayout: "Vector2");
            map.AddAction(StickLookActionName, InputActionType.Value, binding: "<Gamepad>/rightStick", expectedControlLayout: "Vector2");

            InputAction jump = map.AddAction(JumpActionName, InputActionType.Button, binding: "<Keyboard>/space", expectedControlLayout: "Button");
            jump.AddBinding("<Gamepad>/buttonSouth");

            InputAction sprint = map.AddAction(SprintActionName, InputActionType.Button, binding: "<Keyboard>/leftShift", expectedControlLayout: "Button");
            sprint.AddBinding("<Gamepad>/leftStickPress");

            InputAction interact = map.AddAction(InteractActionName, InputActionType.Button, binding: "<Mouse>/leftButton", expectedControlLayout: "Button");
            interact.AddBinding("<Gamepad>/rightTrigger");

            map.AddAction(HotbarScrollActionName, InputActionType.Value, binding: "<Mouse>/scroll", expectedControlLayout: "Vector2");

            InputAction next = map.AddAction(HotbarNextActionName, InputActionType.Button, binding: "<Keyboard>/rightBracket", expectedControlLayout: "Button");
            next.AddBinding("<Gamepad>/rightShoulder");
            InputAction previous = map.AddAction(HotbarPreviousActionName, InputActionType.Button, binding: "<Keyboard>/q", expectedControlLayout: "Button");
            previous.AddBinding("<Gamepad>/leftShoulder");

            for (int slot = 1; slot <= 9; slot++)
            {
                map.AddAction(HotbarSlotActionPrefix + slot, InputActionType.Button, binding: "<Keyboard>/" + slot, expectedControlLayout: "Button");
            }

            return asset;
        }
    }
}
