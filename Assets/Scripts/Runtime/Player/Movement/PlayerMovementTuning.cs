#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Player.Movement
{
    /// <summary>Centralized first-person movement tuning. Defaults target a heavy but responsive thief fantasy.</summary>
    [Serializable]
    public sealed class PlayerMovementTuning
    {
        [Min(0.1f)] public float WalkSpeed = 4.6f;
        [Min(0.1f)] public float SprintSpeed = 6.8f;
        [Min(0.1f)] public float CrouchSpeed = 2.25f;
        [Min(0.1f)] public float GroundAcceleration = 34.0f;
        [Min(0.1f)] public float GroundDeceleration = 42.0f;
        [Min(0.1f)] public float AirAcceleration = 9.5f;
        [Min(0.1f)] public float Gravity = 23.0f;
        [Min(0.1f)] public float JumpSpeed = 7.1f;
        [Min(0.0f)] public float TerminalFallSpeed = 42.0f;
        [Min(0.0f)] public float CoyoteSeconds = 0.12f;
        [Min(0.0f)] public float GroundStickVelocity = 2.0f;
        [Min(0.1f)] public float CrouchTransitionSpeed = 7.5f;
        [Range(0.0f, 1.0f)] public float SprintForwardThreshold = 0.15f;
        [Min(0.1f)] public float LandingFeedbackMinSpeed = 5.0f;
        [Min(0.0f)] public float LandingImpulseScale = 0.035f;
        [Min(0.0f)] public float LandingMaxImpulse = 0.55f;

        public static PlayerMovementTuning CreateDefault()
        {
            return new PlayerMovementTuning();
        }

        public bool Validate()
        {
            return Positive(WalkSpeed) && Positive(SprintSpeed) && Positive(CrouchSpeed) &&
                   Positive(GroundAcceleration) && Positive(GroundDeceleration) && Positive(AirAcceleration) &&
                   Positive(Gravity) && Positive(JumpSpeed) && TerminalFallSpeed >= 0.0f && IsFinite(TerminalFallSpeed) &&
                   CoyoteSeconds >= 0.0f && IsFinite(CoyoteSeconds) && GroundStickVelocity >= 0.0f && IsFinite(GroundStickVelocity) &&
                   Positive(CrouchTransitionSpeed) && SprintForwardThreshold >= 0.0f && SprintForwardThreshold <= 1.0f &&
                   Positive(LandingFeedbackMinSpeed) && LandingImpulseScale >= 0.0f && IsFinite(LandingImpulseScale) &&
                   LandingMaxImpulse >= 0.0f && IsFinite(LandingMaxImpulse);
        }

        private static bool Positive(float value)
        {
            return IsFinite(value) && value > 0.0f;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
