#nullable enable

using NUnit.Framework;
using StealEveryGem.Player.Input;
using UnityEngine;

namespace StealEveryGem.Tests.Player
{
    public sealed class PlayerInputTests
    {
        [Test]
        public void BufferedPress_ConsumesOnceWithinWindow()
        {
            var buffer = new PlayerInputBuffer(0.2);
            buffer.Submit(Frame(0.10, PlayerInputButtons.Primary, PlayerInputButtons.Primary));

            Assert.IsTrue(buffer.IsPressedWithin(PlayerInputButtons.Primary, 0.25));
            Assert.IsTrue(buffer.ConsumePress(PlayerInputButtons.Primary, 0.25));
            Assert.IsFalse(buffer.ConsumePress(PlayerInputButtons.Primary, 0.25));
        }

        [Test]
        public void BufferedPress_ExpiresAfterConfiguredWindow()
        {
            var buffer = new PlayerInputBuffer(0.1);
            buffer.Submit(Frame(1.0, PlayerInputButtons.Jump, PlayerInputButtons.Jump));

            Assert.IsFalse(buffer.ConsumePress(PlayerInputButtons.Jump, 1.10001));
        }

        [Test]
        public void NewestPress_CanRefreshConsumedLane()
        {
            var buffer = new PlayerInputBuffer(0.2);
            buffer.Submit(Frame(1.0, PlayerInputButtons.Primary, PlayerInputButtons.Primary));
            Assert.IsTrue(buffer.ConsumePress(PlayerInputButtons.Primary, 1.01));
            buffer.Submit(Frame(1.1, PlayerInputButtons.Primary, PlayerInputButtons.Primary));

            Assert.IsTrue(buffer.ConsumePress(PlayerInputButtons.Primary, 1.12));
        }

        [Test]
        public void HeldButtons_AreIndependentFromPressConsumption()
        {
            var buffer = new PlayerInputBuffer(0.2);
            buffer.Submit(Frame(1.0, PlayerInputButtons.Primary, PlayerInputButtons.Primary));
            Assert.IsTrue(buffer.ConsumePress(PlayerInputButtons.Primary, 1.0));

            Assert.IsTrue(buffer.IsHeld(PlayerInputButtons.Primary));
        }

        [Test]
        public void ToolSlotMask_ConsumesOneExplicitSlot()
        {
            var buffer = new PlayerInputBuffer(0.2);
            buffer.Submit(Frame(0.5, PlayerInputButtons.ToolSlot4, PlayerInputButtons.ToolSlot4));

            Assert.IsTrue(buffer.TryConsumeAny(PlayerInputButtons.ToolSlotMask, 0.55, out PlayerInputButtons consumed));
            Assert.AreEqual(PlayerInputButtons.ToolSlot4, consumed);
            Assert.IsTrue(PlayerInputButtonUtility.TryGetToolSlotIndex(consumed, out int slot));
            Assert.AreEqual(3, slot);
        }

        [Test]
        public void GamepadMove_RadialDeadzoneSuppressesSmallDeflection()
        {
            PlayerLookTuning tuning = PlayerLookTuning.CreateDefault();
            Vector2 move = PlayerLookProcessor.ProcessMove(new Vector2(0.1f, 0.05f), PlayerInputDeviceKind.Gamepad, tuning);
            Assert.AreEqual(0.0f, move.x, 0.000001f);
            Assert.AreEqual(0.0f, move.y, 0.000001f);
        }

        [Test]
        public void MouseLook_IsDeltaBasedAndHonorsDefaultYDirection()
        {
            PlayerLookTuning tuning = PlayerLookTuning.CreateDefault();
            Vector2 degrees = PlayerLookProcessor.ProcessLookDelta(new Vector2(10.0f, 5.0f), PlayerInputDeviceKind.KeyboardMouse, 0.02, tuning);

            Assert.AreEqual(0.55f, degrees.x, 0.0001f);
            Assert.AreEqual(-0.275f, degrees.y, 0.0001f);
        }

        [Test]
        public void GamepadLook_IsRateBasedAndDeterministic()
        {
            PlayerLookTuning tuning = PlayerLookTuning.CreateDefault();
            Vector2 first = PlayerLookProcessor.ProcessLookDelta(new Vector2(1.0f, 0.0f), PlayerInputDeviceKind.Gamepad, 0.02, tuning);
            Vector2 second = PlayerLookProcessor.ProcessLookDelta(new Vector2(1.0f, 0.0f), PlayerInputDeviceKind.Gamepad, 0.02, tuning);

            Assert.AreEqual(first.x, second.x, 0.000001f);
            Assert.Greater(first.x, tuning.GamepadDegreesPerSecond * 0.02f);
            Assert.AreEqual(0.0f, first.y, 0.000001f);
        }

        [Test]
        public void QueuedInputSource_RepeatsHeldMoveButNotEdgesAfterQueueEmpty()
        {
            var source = new QueuedPlayerInputSource();
            source.Enqueue(new PlayerInputFrame(
                0,
                0.0,
                Vector2.up,
                Vector2.one,
                PlayerInputButtons.Primary,
                PlayerInputButtons.Primary,
                PlayerInputButtons.None,
                PlayerInputDeviceKind.Simulated));

            PlayerInputFrame first = source.ReadInput(0, 0.0);
            PlayerInputFrame second = source.ReadInput(1, 0.02);

            Assert.IsTrue(first.WasPressed(PlayerInputButtons.Primary));
            Assert.AreEqual(Vector2.up, second.Move);
            Assert.IsTrue(second.IsHeld(PlayerInputButtons.Primary));
            Assert.IsFalse(second.WasPressed(PlayerInputButtons.Primary));
            Assert.AreEqual(Vector2.zero, second.Look);
        }

        private static PlayerInputFrame Frame(double time, PlayerInputButtons held, PlayerInputButtons pressed)
        {
            return new PlayerInputFrame(
                0,
                time,
                Vector2.zero,
                Vector2.zero,
                held,
                pressed,
                PlayerInputButtons.None,
                PlayerInputDeviceKind.Simulated);
        }
    }
}
