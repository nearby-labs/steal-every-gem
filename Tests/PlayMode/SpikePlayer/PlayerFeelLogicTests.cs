using NUnit.Framework;
using StealEveryGem.Player.Spike;
using UnityEngine;

namespace StealEveryGem.Tests.SpikePlayer
{
    public sealed class PlayerFeelLogicTests
    {
        [Test]
        public void LookState_MouseLookClampsPitchAndAppliesYaw()
        {
            PlayerLookState look = new PlayerLookState();
            PlayerLookTuning tuning = new PlayerLookTuning
            {
                MouseDegreesPerPixel = 0.1f,
                StickDegreesPerSecond = 0f,
                MinPitchDegrees = -80f,
                MaxPitchDegrees = 80f
            };
            PlayerInputFrame input = PlayerInputFrame.Empty;
            input.MouseLookDelta = new Vector2(100f, 1000f);

            look.Apply(input, tuning, 1f / 60f);

            Assert.That(look.YawDegrees, Is.EqualTo(10f).Within(0.001f));
            Assert.That(look.PitchDegrees, Is.EqualTo(-80f).Within(0.001f));
            Assert.That(look.LastAppliedDeltaDegrees.x, Is.EqualTo(10f).Within(0.001f));
        }

        [Test]
        public void LookState_StickLookScalesByDeltaTime()
        {
            PlayerLookState look = new PlayerLookState();
            PlayerLookTuning tuning = new PlayerLookTuning
            {
                MouseDegreesPerPixel = 0f,
                StickDegreesPerSecond = 180f
            };
            PlayerInputFrame input = PlayerInputFrame.Empty;
            input.StickLook = Vector2.right;

            look.Apply(input, tuning, 0.5f);

            Assert.That(look.YawDegrees, Is.EqualTo(90f).Within(0.001f));
        }

        [Test]
        public void Locomotion_AcceleratesForwardAndSprintsAlongBodyYaw()
        {
            PlayerLocomotion locomotion = new PlayerLocomotion();
            PlayerLocomotionTuning tuning = new PlayerLocomotionTuning();
            PlayerInputFrame input = PlayerInputFrame.Empty;
            input.Move = Vector2.up;
            input.SprintHeld = true;
            Quaternion yaw = SpikeQuaternionMath.EulerDegrees(0f, 90f, 0f);

            PlayerLocomotionStep lastStep = new PlayerLocomotionStep();
            for (int i = 0; i < 90; i++)
            {
                lastStep = locomotion.Step(input, tuning, yaw, true, 1f / 60f);
                locomotion.NotifyCollision(true, false);
            }

            Assert.That(lastStep.Sprinting, Is.True);
            Assert.That(locomotion.PlanarVelocity.magnitude, Is.GreaterThan(tuning.SprintSpeed * 0.9f));
            Assert.That(locomotion.PlanarVelocity.x, Is.GreaterThan(tuning.SprintSpeed * 0.85f));
            Assert.That(Mathf.Abs(locomotion.PlanarVelocity.z), Is.LessThan(0.2f));
        }

        [Test]
        public void Locomotion_JumpBufferFiresWhenGroundArrives()
        {
            PlayerLocomotion locomotion = new PlayerLocomotion();
            PlayerLocomotionTuning tuning = new PlayerLocomotionTuning();
            PlayerInputFrame pressed = PlayerInputFrame.Empty;
            pressed.JumpPressed = true;

            PlayerLocomotionStep airborneStep = locomotion.Step(pressed, tuning, Quaternion.identity, false, 1f / 60f);
            locomotion.NotifyCollision(false, false);
            Assert.That(airborneStep.JumpStarted, Is.False);

            PlayerLocomotionStep landingStep = locomotion.Step(PlayerInputFrame.Empty, tuning, Quaternion.identity, true, 1f / 60f);
            Assert.That(landingStep.JumpStarted, Is.True);
            Assert.That(locomotion.VerticalVelocity, Is.EqualTo(tuning.JumpVelocity).Within(0.001f));
        }

        [Test]
        public void Locomotion_JumpVelocitySurvivesInitialGroundedControllerFrames()
        {
            PlayerLocomotion locomotion = new PlayerLocomotion();
            PlayerLocomotionTuning tuning = new PlayerLocomotionTuning();
            PlayerInputFrame pressed = PlayerInputFrame.Empty;
            pressed.JumpPressed = true;

            PlayerLocomotionStep jumpStep = locomotion.Step(pressed, tuning, Quaternion.identity, true, 1f / 60f);
            Assert.That(jumpStep.JumpStarted, Is.True);

            for (int i = 0; i < 3; i++)
            {
                locomotion.Step(PlayerInputFrame.Empty, tuning, Quaternion.identity, true, 1f / 60f);
            }

            Assert.That(locomotion.VerticalVelocity, Is.GreaterThan(tuning.JumpVelocity * 0.65f));
        }

        [Test]
        public void CameraFeel_BobAppearsWhileGroundedAndFovMovesTowardSprint()
        {
            PlayerCameraFeel feel = new PlayerCameraFeel();
            PlayerCameraFeelTuning tuning = new PlayerCameraFeelTuning();
            CameraFeelSample sample = new CameraFeelSample();

            for (int i = 0; i < 90; i++)
            {
                sample = feel.Update(4f, true, true, tuning, 1f / 60f);
            }

            Assert.That(sample.BobWeight, Is.GreaterThan(0.8f));
            Assert.That(sample.PositionOffset.magnitude, Is.GreaterThan(0.0001f));
            Assert.That(sample.FieldOfView, Is.GreaterThan(tuning.BaseFieldOfView + tuning.SprintFieldOfViewIncrease * 0.75f));
        }

        [Test]
        public void CameraFeel_KickSpringsBackTowardRest()
        {
            PlayerCameraFeel feel = new PlayerCameraFeel();
            PlayerCameraFeelTuning tuning = new PlayerCameraFeelTuning();
            feel.Update(0f, false, true, tuning, 1f / 60f);
            feel.AddKick(new Vector3(0f, -0.7f, 0f), new Vector3(40f, 0f, 0f), 20f);

            float early = 0f;
            float late = 0f;
            for (int i = 0; i < 180; i++)
            {
                CameraFeelSample sample = feel.Update(0f, false, true, tuning, 1f / 60f);
                if (i == 2)
                {
                    early = sample.PositionOffset.magnitude;
                }

                late = sample.PositionOffset.magnitude;
            }

            Assert.That(early, Is.GreaterThan(0.0001f));
            Assert.That(late, Is.LessThan(early * 0.35f));
        }

        [Test]
        public void ViewmodelMotion_EquipDropRecoversAndUseKickDecays()
        {
            ViewmodelMotionState motion = new ViewmodelMotionState();
            ViewmodelMotionTuning tuning = new ViewmodelMotionTuning();
            motion.BeginEquip();
            ViewmodelMotionSample initial = motion.Update(tuning, 0.0001f);
            Assert.That(initial.PositionOffset.y, Is.LessThan(-tuning.EquipDropDistance * 0.8f));

            ViewmodelMotionSample equipped = new ViewmodelMotionSample();
            for (int i = 0; i < 30; i++)
            {
                equipped = motion.Update(tuning, 1f / 60f);
            }

            Assert.That(equipped.EquipNormalizedTime, Is.EqualTo(1f).Within(0.001f));
            Assert.That(equipped.PositionOffset.y, Is.GreaterThan(initial.PositionOffset.y));

            motion.AddUseKick(tuning, 1f);
            float early = 0f;
            float late = 0f;
            for (int i = 0; i < 180; i++)
            {
                ViewmodelMotionSample sample = motion.Update(tuning, 1f / 60f);
                if (i == 2)
                {
                    early = sample.PositionOffset.magnitude;
                }

                late = sample.PositionOffset.magnitude;
            }

            Assert.That(early, Is.GreaterThan(0.0001f));
            Assert.That(late, Is.LessThan(early * 0.4f));
        }
    }
}
