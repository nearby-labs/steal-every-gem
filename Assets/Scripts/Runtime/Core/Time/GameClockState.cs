#nullable enable

using System;

namespace StealEveryGem.Core.Time
{
    [Serializable]
    public sealed class GameClockState
    {
        public long TickIndex;
        public long FixedStepIndex;
        public double ScaledTime;
        public double UnscaledTime;
        public double DeltaTime;
        public double UnscaledDeltaTime;
        public double TimeScale;
        public double FixedDeltaTime;
        public double FixedAccumulator;
    }
}
