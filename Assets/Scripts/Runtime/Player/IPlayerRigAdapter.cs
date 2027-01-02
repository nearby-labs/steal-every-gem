#nullable enable

using StealEveryGem.Player.Input;
using StealEveryGem.Player.Movement;
using UnityEngine;

namespace StealEveryGem.Player
{
    /// <summary>
    /// Scene/presentation adapter driven by PlayerRuntimeService. Implementations supply body collision, camera pose,
    /// input samples, and tool output anchors while deterministic gameplay state remains in the service.
    /// </summary>
    public interface IPlayerRigAdapter
    {
        int PlayerIndex { get; }

        bool InputEnabled { get; }

        IPlayerInputSource InputSource { get; }

        IPlayerBodyAdapter Body { get; }

        Vector3 EyePosition { get; }

        Vector3 EyeForward { get; }

        Vector3 ToolOutputPosition { get; }

        void ApplyLookAngles(float yawDegrees, float pitchDegrees);

        void SetCrouchAmount(float crouchAmount);

        void SetPresentationMotion(Vector2 moveInput, Vector2 lookDegrees, float planarSpeed, bool grounded, float crouchAmount);
    }
}
