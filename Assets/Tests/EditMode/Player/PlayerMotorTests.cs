#nullable enable

using NUnit.Framework;
using StealEveryGem.Player.Movement;
using UnityEngine;

namespace StealEveryGem.Tests.Player
{
    public sealed class PlayerMotorTests
    {
        [Test]
        public void ForwardMove_UsesYawRelativeDirection()
        {
            PlayerMovementTuning tuning = PlayerMovementTuning.CreateDefault();
            var state = new PlayerMotorState { IsGrounded = true, YawDegrees = 90.0f };
            var command = new PlayerMoveCommand(Vector2.up, Vector2.zero, false, false, false, false, 0, 89.0f);

            FirstPersonMotor.Step(state, command, tuning, 0.02);

            Assert.Greater(state.Velocity.x, 0.0f);
            Assert.AreEqual(0.0f, state.Velocity.z, 0.000001f);
        }

        [Test]
        public void GroundAcceleration_ApproachesWalkSpeedDeterministically()
        {
            PlayerMovementTuning tuning = PlayerMovementTuning.CreateDefault();
            var state = new PlayerMotorState { IsGrounded = true };
            var command = new PlayerMoveCommand(Vector2.up, Vector2.zero, false, false, false, false, 0, 89.0f);

            for (int i = 0; i < 60; i++)
            {
                FirstPersonMotor.Step(state, command, tuning, 0.02);
                FirstPersonMotor.CompleteStep(state, PlayerCollisionFlags.None, true, state.Position, tuning, i);
            }

            Assert.AreEqual(tuning.WalkSpeed, state.Velocity.z, 0.0001f);
        }

        [Test]
        public void Jump_StartsUpwardAndSuppressesImmediateSecondJumpWhenAirborne()
        {
            PlayerMovementTuning tuning = PlayerMovementTuning.CreateDefault();
            var state = new PlayerMotorState { IsGrounded = true };
            var jump = new PlayerMoveCommand(Vector2.zero, Vector2.zero, true, true, false, false, 7, 89.0f);

            PlayerMotorStepResult first = FirstPersonMotor.Step(state, jump, tuning, 0.02);
            Assert.IsTrue(first.JumpStarted);
            Assert.Greater(state.Velocity.y, 0.0f);
            Assert.IsFalse(state.IsGrounded);

            state.TimeSinceGrounded = tuning.CoyoteSeconds + 0.01;
            PlayerMotorStepResult second = FirstPersonMotor.Step(state, jump, tuning, 0.02);
            Assert.IsFalse(second.JumpStarted);
        }

        [Test]
        public void CoyoteJump_RemainsAvailableImmediatelyAfterLeavingGround()
        {
            PlayerMovementTuning tuning = PlayerMovementTuning.CreateDefault();
            var state = new PlayerMotorState
            {
                IsGrounded = false,
                TimeSinceGrounded = tuning.CoyoteSeconds * 0.5
            };
            var jump = new PlayerMoveCommand(Vector2.zero, Vector2.zero, true, true, false, false, 11, 89.0f);

            PlayerMotorStepResult result = FirstPersonMotor.Step(state, jump, tuning, 0.02);

            Assert.IsTrue(result.JumpStarted);
            Assert.AreEqual(11, state.LastJumpStep);
        }

        [Test]
        public void Landing_ReportsDownwardImpactOnce()
        {
            PlayerMovementTuning tuning = PlayerMovementTuning.CreateDefault();
            var state = new PlayerMotorState
            {
                IsGrounded = false,
                Velocity = new Vector3(0.0f, -10.0f, 0.0f)
            };
            var idle = new PlayerMoveCommand(Vector2.zero, Vector2.zero, false, false, false, false, 20, 89.0f);
            FirstPersonMotor.Step(state, idle, tuning, 0.02);

            float impact = FirstPersonMotor.CompleteStep(state, PlayerCollisionFlags.Below, true, state.Position, tuning, 20);

            Assert.GreaterOrEqual(impact, 10.0f);
            Assert.IsTrue(state.IsGrounded);
            Assert.AreEqual(20, state.LastLandStep);
            float repeat = FirstPersonMotor.CompleteStep(state, PlayerCollisionFlags.Below, true, state.Position, tuning, 21);
            Assert.AreEqual(0.0f, repeat, 0.000001f);
        }

        [Test]
        public void Pitch_UsesCommandSpecificLimit()
        {
            PlayerMovementTuning tuning = PlayerMovementTuning.CreateDefault();
            var state = new PlayerMotorState();
            var look = new PlayerMoveCommand(Vector2.zero, new Vector2(0.0f, 200.0f), false, false, false, false, 0, 45.0f);

            FirstPersonMotor.Step(state, look, tuning, 0.02);

            Assert.AreEqual(45.0f, state.PitchDegrees, 0.0001f);
        }

        [Test]
        public void CrouchHeld_BlendsCrouchAmountAndReducesTargetSpeed()
        {
            PlayerMovementTuning tuning = PlayerMovementTuning.CreateDefault();
            var state = new PlayerMotorState { IsGrounded = true };
            var crouchMove = new PlayerMoveCommand(Vector2.up, Vector2.zero, false, false, false, true, 0, 89.0f);

            for (int i = 0; i < 30; i++)
            {
                FirstPersonMotor.Step(state, crouchMove, tuning, 0.02);
                FirstPersonMotor.CompleteStep(state, PlayerCollisionFlags.None, true, state.Position, tuning, i);
            }

            Assert.Greater(state.CrouchAmount, 0.5f);
            Assert.LessOrEqual(state.Velocity.z, tuning.CrouchSpeed + 0.001f);
        }
    }
}
