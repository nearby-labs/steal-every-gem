#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Player.Movement
{
    /// <summary>
    /// Allocation-free fixed-step kinematics for the first-person body. Collision resolution is intentionally delegated
    /// to <see cref="IPlayerBodyAdapter"/> so the same motor can be tested without a Unity scene.
    /// </summary>
    public static class FirstPersonMotor
    {
        public static PlayerMotorStepResult Step(
            PlayerMotorState state,
            in PlayerMoveCommand command,
            PlayerMovementTuning tuning,
            double deltaTime)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (tuning == null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            if (!tuning.Validate())
            {
                throw new InvalidOperationException("Player movement tuning is invalid.");
            }

            if (double.IsNaN(deltaTime) || double.IsInfinity(deltaTime) || deltaTime <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), "Fixed delta must be finite and positive.");
            }

            float dt = (float)deltaTime;
            state.YawDegrees = Mathf.Repeat(state.YawDegrees + command.LookDeltaDegrees.x, 360.0f);
            state.PitchDegrees = Mathf.Clamp(state.PitchDegrees + command.LookDeltaDegrees.y, -command.PitchLimitDegrees, command.PitchLimitDegrees);

            float targetCrouch = command.CrouchHeld ? 1.0f : 0.0f;
            state.CrouchAmount = Mathf.MoveTowards(state.CrouchAmount, targetCrouch, tuning.CrouchTransitionSpeed * dt);

            Vector2 move = command.Move;
            if (move.sqrMagnitude > 1.0f)
            {
                move.Normalize();
            }

            float yawRadians = state.YawDegrees * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(yawRadians), 0.0f, Mathf.Cos(yawRadians));
            var right = new Vector3(Mathf.Cos(yawRadians), 0.0f, -Mathf.Sin(yawRadians));
            Vector3 wishDirection = right * move.x + forward * move.y;
            if (wishDirection.sqrMagnitude > 1.0f)
            {
                wishDirection.Normalize();
            }

            bool wantsSprint = command.SprintHeld && move.y >= tuning.SprintForwardThreshold && state.CrouchAmount < 0.5f;
            float speed = state.CrouchAmount >= 0.5f ? tuning.CrouchSpeed : wantsSprint ? tuning.SprintSpeed : tuning.WalkSpeed;
            Vector3 targetHorizontal = wishDirection * speed;

            var horizontalVelocity = new Vector3(state.Velocity.x, 0.0f, state.Velocity.z);
            bool hasMoveInput = move.sqrMagnitude > 0.0001f;
            float acceleration = state.IsGrounded
                ? hasMoveInput ? tuning.GroundAcceleration : tuning.GroundDeceleration
                : tuning.AirAcceleration;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetHorizontal, acceleration * dt);

            if (state.IsGrounded)
            {
                state.TimeSinceGrounded = 0.0;
                if (state.Velocity.y < 0.0f)
                {
                    state.Velocity.y = -tuning.GroundStickVelocity;
                }
            }
            else
            {
                state.TimeSinceGrounded += deltaTime;
            }

            bool jumpStarted = false;
            bool canJump = state.IsGrounded || state.TimeSinceGrounded <= tuning.CoyoteSeconds;
            if (command.JumpPressed && canJump)
            {
                state.Velocity.y = tuning.JumpSpeed;
                state.IsGrounded = false;
                state.TimeSinceGrounded = tuning.CoyoteSeconds + 0.0001;
                state.LastJumpStep = command.FixedStepIndex;
                jumpStarted = true;
            }

            state.Velocity.y -= tuning.Gravity * dt;
            if (state.Velocity.y < -tuning.TerminalFallSpeed)
            {
                state.Velocity.y = -tuning.TerminalFallSpeed;
            }

            state.Velocity.x = horizontalVelocity.x;
            state.Velocity.z = horizontalVelocity.z;
            Vector3 displacement = state.Velocity * dt;
            state.Position += displacement;
            return new PlayerMotorStepResult(displacement, jumpStarted);
        }

        /// <summary>Returns the downward impact speed when this step produced a landing; otherwise zero.</summary>
        public static float CompleteStep(
            PlayerMotorState state,
            PlayerCollisionFlags collisionFlags,
            bool bodyGrounded,
            Vector3 authoritativePosition,
            PlayerMovementTuning tuning,
            long fixedStepIndex)
        {
            float downwardImpact = Mathf.Max(0.0f, -state.Velocity.y);
            bool grounded = bodyGrounded || (collisionFlags & PlayerCollisionFlags.Below) != 0;
            float landingImpact = 0.0f;

            if ((collisionFlags & PlayerCollisionFlags.Above) != 0 && state.Velocity.y > 0.0f)
            {
                state.Velocity.y = 0.0f;
            }

            if (grounded)
            {
                if (!state.IsGrounded && downwardImpact > 0.0f)
                {
                    landingImpact = downwardImpact;
                    state.LastVerticalImpactSpeed = downwardImpact;
                    state.LastLandStep = fixedStepIndex;
                }

                state.IsGrounded = true;
                state.TimeSinceGrounded = 0.0;
                if (state.Velocity.y < 0.0f)
                {
                    state.Velocity.y = -tuning.GroundStickVelocity;
                }
            }
            else
            {
                state.IsGrounded = false;
            }

            state.Position = authoritativePosition;
            return landingImpact;
        }
    }
}
