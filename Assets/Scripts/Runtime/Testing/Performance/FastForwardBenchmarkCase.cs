#nullable enable

using System;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Testing.Performance
{
    [Serializable]
    public sealed class FastForwardBenchmarkCase
    {
        public string Name = string.Empty;
        public ulong Seed = 0x51A11CE5EED123UL;
        public double DurationSeconds = 60.0;
        public double FixedDeltaTime = 1.0 / 60.0;
        public int MaxSteps = 100000;
        public int WarmupIterations = 1;
        public int MeasurementIterations = 3;
        public FastForwardStopConditions StopConditions = FastForwardStopConditions.None;
        public ScheduledSimulationCommand[] Commands = Array.Empty<ScheduledSimulationCommand>();
        public PerformanceBudget Budget = new PerformanceBudget();

        public FastForwardRequest CreateRequest()
        {
            return new FastForwardRequest(
                Seed,
                DurationSeconds,
                FixedDeltaTime,
                MaxSteps,
                StopConditions,
                Commands);
        }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                throw new InvalidOperationException("Benchmark case requires a name.");
            }

            if (Seed == 0UL)
            {
                throw new InvalidOperationException("Benchmark case " + Name + " uses a zero seed.");
            }

            if (WarmupIterations < 0)
            {
                throw new InvalidOperationException("Benchmark case " + Name + " has negative warmup iterations.");
            }

            if (MeasurementIterations <= 0)
            {
                throw new InvalidOperationException("Benchmark case " + Name + " must have at least one measurement iteration.");
            }

            if (Budget == null)
            {
                throw new InvalidOperationException("Benchmark case " + Name + " has no performance budget.");
            }
        }
    }
}
