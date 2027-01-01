using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// One input-independent control sample. Runtime input adapters fill this struct;
    /// gameplay logic and tests can supply it directly without the Unity Input System.
    /// </summary>
    public struct PlayerInputFrame
    {
        public Vector2 Move;
        public Vector2 MouseLookDelta;
        public Vector2 StickLook;
        public bool JumpPressed;
        public bool JumpHeld;
        public bool SprintHeld;
        public bool InteractPressed;
        public bool InteractHeld;
        public bool InteractReleased;

        /// <summary>Zero means no direct selection. Values 1-9 select a one-based hotbar slot.</summary>
        public int HotbarSelect;

        /// <summary>Positive cycles forward through the hotbar, negative cycles backward.</summary>
        public int HotbarDelta;

        public static PlayerInputFrame Empty => new PlayerInputFrame();
    }
}
