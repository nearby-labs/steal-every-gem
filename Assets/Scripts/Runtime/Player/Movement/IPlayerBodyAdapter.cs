#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Player.Movement
{
    [Flags]
    public enum PlayerCollisionFlags
    {
        None = 0,
        Sides = 1 << 0,
        Above = 1 << 1,
        Below = 1 << 2
    }

    /// <summary>
    /// Collision/body adapter used by the deterministic motor. Unity implementations wrap CharacterController;
    /// tests can supply a small analytic body without a scene.
    /// </summary>
    public interface IPlayerBodyAdapter
    {
        Vector3 Position { get; }

        bool IsGrounded { get; }

        PlayerCollisionFlags Move(Vector3 displacement);

        void Teleport(Vector3 position);

        void SetCrouchAmount(float crouchAmount);
    }
}
