#nullable enable

using System;

namespace StealEveryGem.Player.Input
{
    /// <summary>
    /// Button lanes understood by the player runtime. Slots are explicit so keyboard shortcuts and
    /// gamepad chord/radial implementations can share one deterministic input path.
    /// </summary>
    [Flags]
    public enum PlayerInputButtons : uint
    {
        None = 0u,
        Primary = 1u << 0,
        Interact = 1u << 1,
        Jump = 1u << 2,
        Sprint = 1u << 3,
        Crouch = 1u << 4,
        NextTool = 1u << 5,
        PreviousTool = 1u << 6,
        ToolSlot1 = 1u << 7,
        ToolSlot2 = 1u << 8,
        ToolSlot3 = 1u << 9,
        ToolSlot4 = 1u << 10,
        ToolSlot5 = 1u << 11,
        ToolSlot6 = 1u << 12,
        ToolSlot7 = 1u << 13,
        ToolSlot8 = 1u << 14,
        ToolSlot9 = 1u << 15,
        Secondary = 1u << 16,

        ToolSlotMask = ToolSlot1 | ToolSlot2 | ToolSlot3 | ToolSlot4 | ToolSlot5 | ToolSlot6 | ToolSlot7 | ToolSlot8 | ToolSlot9
    }

    public enum PlayerInputDeviceKind
    {
        None = 0,
        KeyboardMouse = 1,
        Gamepad = 2,
        Joystick = 3,
        Touch = 4,
        Simulated = 5
    }

    public static class PlayerInputButtonUtility
    {
        public static readonly PlayerInputButtons[] ToolSlotButtons =
        {
            PlayerInputButtons.ToolSlot1,
            PlayerInputButtons.ToolSlot2,
            PlayerInputButtons.ToolSlot3,
            PlayerInputButtons.ToolSlot4,
            PlayerInputButtons.ToolSlot5,
            PlayerInputButtons.ToolSlot6,
            PlayerInputButtons.ToolSlot7,
            PlayerInputButtons.ToolSlot8,
            PlayerInputButtons.ToolSlot9
        };

        public static bool TryGetToolSlotIndex(PlayerInputButtons button, out int zeroBasedSlot)
        {
            for (int i = 0; i < ToolSlotButtons.Length; i++)
            {
                if (button == ToolSlotButtons[i])
                {
                    zeroBasedSlot = i;
                    return true;
                }
            }

            zeroBasedSlot = -1;
            return false;
        }

        public static bool ContainsAny(PlayerInputButtons value, PlayerInputButtons flags)
        {
            return (value & flags) != PlayerInputButtons.None;
        }
    }
}
