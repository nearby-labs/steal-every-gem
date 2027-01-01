#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Time;

namespace StealEveryGem.Tests.Core
{
    public sealed class DeterministicGameClockTests
    {
        [Test]
        public void ManualAdvance_AccumulatesExactTicksAndFixedSteps()
        {
            var clock = new DeterministicGameClock(0.5);
            Assert.AreEqual(0, clock.TickIndex);

            int steps = clock.Advance(1.0);

            Assert.AreEqual(1, clock.TickIndex);
            Assert.AreEqual(2, steps);
            Assert.AreEqual(2, clock.FixedStepIndex);
            Assert.AreEqual(1.0, clock.ScaledTime, 0.000001);
        }

        [Test]
        public void TimeScaleZero_PausesScaledAndFixedTimeButNotUnscaledTime()
        {
            var clock = new DeterministicGameClock(0.25);
            clock.SetTimeScale(0.0);
            int steps = clock.Advance(1.0);

            Assert.AreEqual(0, steps);
            Assert.AreEqual(0.0, clock.ScaledTime, 0.000001);
            Assert.AreEqual(1.0, clock.UnscaledTime, 0.000001);
        }

        [Test]
        public void StateRoundTrip_PreservesManualTimeline()
        {
            var clock = new DeterministicGameClock(0.25);
            clock.SetTimeScale(0.5);
            clock.Advance(0.4);
            GameClockState state = clock.CaptureState();

            var restored = new DeterministicGameClock(1.0);
            restored.RestoreState(state);
            Assert.AreEqual(clock.TickIndex, restored.TickIndex);
            Assert.AreEqual(clock.FixedStepIndex, restored.FixedStepIndex);
            Assert.AreEqual(clock.ScaledTime, restored.ScaledTime, 0.000001);
            Assert.AreEqual(clock.TimeScale, restored.TimeScale, 0.000001);

            int leftSteps = clock.Advance(0.1);
            int rightSteps = restored.Advance(0.1);
            Assert.AreEqual(leftSteps, rightSteps);
            Assert.AreEqual(clock.FixedStepIndex, restored.FixedStepIndex);
        }
    }
}
