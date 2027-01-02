#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Testing.Regression
{
    [Serializable]
    public sealed class RegressionScenarioExpectation
    {
        public bool RequireSuccess = true;
        public long MinGemsExcavated;
        public long MinGemsFenced;
        public long MinDollarCents;
        public ChamberId MinimumFurthestChamber = ChamberId.None;
        public string ExpectedDigest = string.Empty;
        public string[] RequiredMarkers = Array.Empty<string>();
    }

    [Serializable]
    public sealed class RegressionScenario
    {
        public string Name = string.Empty;
        public string Description = string.Empty;
        public string[] Tags = Array.Empty<string>();
        public ulong Seed = 0x51A11CE5EED123UL;
        public double DurationSeconds = 30.0;
        public double FixedDeltaTime = 1.0 / 60.0;
        public int MaxSteps = 100000;
        public int ReplayCount = 1;
        public FastForwardStopConditions StopConditions = FastForwardStopConditions.None;
        public ScheduledSimulationCommand[] Commands = Array.Empty<ScheduledSimulationCommand>();
        public RegressionScenarioExpectation Expect = new RegressionScenarioExpectation();

        public FastForwardRequest CreateRequest()
        {
            return new FastForwardRequest(Seed, DurationSeconds, FixedDeltaTime, MaxSteps, StopConditions, Commands);
        }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                throw new InvalidOperationException("Regression scenario requires a name.");
            }

            if (Seed == 0UL)
            {
                throw new InvalidOperationException("Regression scenario " + Name + " uses a zero seed.");
            }

            if (!double.IsFinite(DurationSeconds) || DurationSeconds < 0.0)
            {
                throw new InvalidOperationException("Regression scenario " + Name + " has invalid duration.");
            }

            if (!double.IsFinite(FixedDeltaTime) || FixedDeltaTime <= 0.0)
            {
                throw new InvalidOperationException("Regression scenario " + Name + " has invalid fixed delta.");
            }

            if (MaxSteps <= 0)
            {
                throw new InvalidOperationException("Regression scenario " + Name + " has invalid max steps.");
            }

            if (ReplayCount <= 0)
            {
                throw new InvalidOperationException("Regression scenario " + Name + " must replay at least once.");
            }

            if (Commands == null)
            {
                throw new InvalidOperationException("Regression scenario " + Name + " has a null command array.");
            }

            for (int i = 0; i < Commands.Length; i++)
            {
                ScheduledSimulationCommand command = Commands[i];
                if (command == null || string.IsNullOrWhiteSpace(command.Verb) || !double.IsFinite(command.AtTime) || command.AtTime < 0.0)
                {
                    throw new InvalidOperationException("Regression scenario " + Name + " has an invalid command at index " + i + ".");
                }
            }
        }
    }

    [Serializable]
    public sealed class RegressionScenarioSuite
    {
        public string Name = string.Empty;
        public RegressionScenario[] Scenarios = Array.Empty<RegressionScenario>();
    }
}
