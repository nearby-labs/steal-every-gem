using System;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// Integer fixed-step clock. Time is derived from tick count rather than accumulated floating-point deltas,
    /// avoiding drift during million-tick fast-forwards.
    /// </summary>
    public sealed class FixedStepClock
    {
        public FixedStepClock(int ticksPerSecond)
        {
            if (ticksPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), "Ticks per second must be positive.");
            }

            TicksPerSecond = ticksPerSecond;
        }

        public int TicksPerSecond { get; }
        public long CurrentTick { get; private set; }

        public double FixedDeltaTime
        {
            get { return 1.0 / TicksPerSecond; }
        }

        public double TimeSeconds
        {
            get { return CurrentTick / (double)TicksPerSecond; }
        }

        public long Advance()
        {
            checked
            {
                CurrentTick++;
            }

            return CurrentTick;
        }

        public void Reset(long tick = 0)
        {
            if (tick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tick));
            }

            CurrentTick = tick;
        }

        public long TickAtSeconds(double seconds)
        {
            if (seconds < 0.0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                throw new ArgumentOutOfRangeException(nameof(seconds));
            }

            return checked((long)Math.Floor(seconds * TicksPerSecond));
        }
    }
}
