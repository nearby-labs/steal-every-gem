#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Player.Movement
{
    /// <summary>Serializable deterministic motor state for one player.</summary>
    [Serializable]
    public sealed class PlayerMotorState
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float YawDegrees;
        public float PitchDegrees;
        public bool IsGrounded;
        public double TimeSinceGrounded = 1.0e6;
        public float CrouchAmount;
        public float LastVerticalImpactSpeed;
        public long LastJumpStep = -1L;
        public long LastLandStep = -1L;

        public PlayerMotorState Clone()
        {
            return new PlayerMotorState
            {
                Position = Position,
                Velocity = Velocity,
                YawDegrees = YawDegrees,
                PitchDegrees = PitchDegrees,
                IsGrounded = IsGrounded,
                TimeSinceGrounded = TimeSinceGrounded,
                CrouchAmount = CrouchAmount,
                LastVerticalImpactSpeed = LastVerticalImpactSpeed,
                LastJumpStep = LastJumpStep,
                LastLandStep = LastLandStep
            };
        }

        public void CopyFrom(PlayerMotorState source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            Position = source.Position;
            Velocity = source.Velocity;
            YawDegrees = source.YawDegrees;
            PitchDegrees = source.PitchDegrees;
            IsGrounded = source.IsGrounded;
            TimeSinceGrounded = source.TimeSinceGrounded;
            CrouchAmount = source.CrouchAmount;
            LastVerticalImpactSpeed = source.LastVerticalImpactSpeed;
            LastJumpStep = source.LastJumpStep;
            LastLandStep = source.LastLandStep;
        }
    }

    public readonly struct PlayerMoveCommand
    {
        public PlayerMoveCommand(
            Vector2 move,
            Vector2 lookDeltaDegrees,
            bool jumpPressed,
            bool jumpHeld,
            bool sprintHeld,
            bool crouchHeld,
            long fixedStepIndex,
            float pitchLimitDegrees = 89.0f)
        {
            Move = move;
            LookDeltaDegrees = lookDeltaDegrees;
            JumpPressed = jumpPressed;
            JumpHeld = jumpHeld;
            SprintHeld = sprintHeld;
            CrouchHeld = crouchHeld;
            FixedStepIndex = fixedStepIndex;
            PitchLimitDegrees = pitchLimitDegrees;
        }

        public Vector2 Move { get; }

        public Vector2 LookDeltaDegrees { get; }

        public bool JumpPressed { get; }

        public bool JumpHeld { get; }

        public bool SprintHeld { get; }

        public bool CrouchHeld { get; }

        public long FixedStepIndex { get; }

        public float PitchLimitDegrees { get; }
    }

    public readonly struct PlayerMotorStepResult
    {
        public PlayerMotorStepResult(Vector3 displacement, bool jumpStarted)
        {
            Displacement = displacement;
            JumpStarted = jumpStarted;
        }

        public Vector3 Displacement { get; }

        public bool JumpStarted { get; }
    }
}
