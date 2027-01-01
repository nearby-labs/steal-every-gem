#nullable enable

using System;

namespace StealEveryGem.Core.Time
{
    public sealed class DeterministicGameClock : IGameClock
    {
        private double _fixedAccumulator;

        public DeterministicGameClock(double fixedDeltaTime = 1.0 / 60.0)
        {
            SetFixedDeltaTime(fixedDeltaTime);
            TimeScale = 1.0;
        }

        public long TickIndex { get; private set; }

        public long FixedStepIndex { get; private set; }

        public double ScaledTime { get; private set; }

        public double UnscaledTime { get; private set; }

        public double DeltaTime { get; private set; }

        public double UnscaledDeltaTime { get; private set; }

        public double TimeScale { get; private set; }

        public double FixedDeltaTime { get; private set; }

        public int LastFixedStepCount { get; private set; }

        public void SetTimeScale(double timeScale)
        {
            if (!IsFinite(timeScale) || timeScale < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(timeScale), "Time scale must be finite and non-negative.");
            }

            TimeScale = timeScale;
        }

        public void SetFixedDeltaTime(double fixedDeltaTime)
        {
            if (!IsFinite(fixedDeltaTime) || fixedDeltaTime <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(fixedDeltaTime), "Fixed delta must be finite and positive.");
            }

            FixedDeltaTime = fixedDeltaTime;
        }

        public int Advance(double unscaledDeltaTime)
        {
            if (!IsFinite(unscaledDeltaTime) || unscaledDeltaTime < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(unscaledDeltaTime), "Delta must be finite and non-negative.");
            }

            TickIndex++;
            UnscaledDeltaTime = unscaledDeltaTime;
            DeltaTime = unscaledDeltaTime * TimeScale;
            UnscaledTime += unscaledDeltaTime;
            ScaledTime += DeltaTime;
            _fixedAccumulator += DeltaTime;

            double exactSteps = _fixedAccumulator / FixedDeltaTime;
            double nearestWholeStep = Math.Round(exactSteps);
            if (Math.Abs(exactSteps - nearestWholeStep) <= 1e-12)
            {
                exactSteps = nearestWholeStep;
            }

            int steps = (int)Math.Floor(exactSteps);
            if (steps > 0)
            {
                _fixedAccumulator -= steps * FixedDeltaTime;
                FixedStepIndex += steps;
            }

            LastFixedStepCount = steps;
            return steps;
        }

        public GameClockState CaptureState()
        {
            return new GameClockState
            {
                TickIndex = TickIndex,
                FixedStepIndex = FixedStepIndex,
                ScaledTime = ScaledTime,
                UnscaledTime = UnscaledTime,
                DeltaTime = DeltaTime,
                UnscaledDeltaTime = UnscaledDeltaTime,
                TimeScale = TimeScale,
                FixedDeltaTime = FixedDeltaTime,
                FixedAccumulator = _fixedAccumulator
            };
        }

        public void RestoreState(GameClockState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            ValidateFiniteNonNegative(state.ScaledTime, nameof(state.ScaledTime));
            ValidateFiniteNonNegative(state.UnscaledTime, nameof(state.UnscaledTime));
            ValidateFiniteNonNegative(state.DeltaTime, nameof(state.DeltaTime));
            ValidateFiniteNonNegative(state.UnscaledDeltaTime, nameof(state.UnscaledDeltaTime));
            ValidateFiniteNonNegative(state.TimeScale, nameof(state.TimeScale));
            if (!IsFinite(state.FixedAccumulator))
            {
                throw new ArgumentOutOfRangeException(nameof(state.FixedAccumulator), "Fixed accumulator must be finite.");
            }

            if (!IsFinite(state.FixedDeltaTime) || state.FixedDeltaTime <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(state.FixedDeltaTime), "Fixed delta must be finite and positive.");
            }

            double tolerance = state.FixedDeltaTime * 1e-9;
            if (state.TickIndex < 0 || state.FixedStepIndex < 0 || state.FixedAccumulator < -tolerance || state.FixedAccumulator >= state.FixedDeltaTime)
            {
                throw new ArgumentOutOfRangeException(nameof(state), "Clock tick indices must be non-negative and the fixed accumulator must be within one fixed step boundary tolerance.");
            }

            TickIndex = state.TickIndex;
            FixedStepIndex = state.FixedStepIndex;
            ScaledTime = state.ScaledTime;
            UnscaledTime = state.UnscaledTime;
            DeltaTime = state.DeltaTime;
            UnscaledDeltaTime = state.UnscaledDeltaTime;
            TimeScale = state.TimeScale;
            FixedDeltaTime = state.FixedDeltaTime;
            _fixedAccumulator = state.FixedAccumulator;
            LastFixedStepCount = 0;
        }

        private static void ValidateFiniteNonNegative(double value, string name)
        {
            if (!IsFinite(value) || value < 0.0)
            {
                throw new ArgumentOutOfRangeException(name, "Value must be finite and non-negative.");
            }
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
