using System;
using System.Collections.Generic;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// Ready-to-run domain benchmarks for Unity EditMode/PlayMode harnesses. Cases prebuild their command schedules
    /// so measurements focus on deterministic restore + simulation stepping rather than test setup.
    /// </summary>
    public static class ReferenceBenchmarks
    {
        public static BenchmarkCase CreateReferenceHeistFastForwardCase(
            int ticksPerIteration = 900,
            int warmupIterations = 1,
            int measuredIterations = 5,
            BenchmarkBudget budget = null)
        {
            if (ticksPerIteration <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerIteration));
            }

            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 0xbeef123U);
            var simulation = new ReferenceHeistSimulation(config);
            string initialState = simulation.SerializeState();
            BufferedSimulationCommandSource commands = CreateProgressionCommandSource(ticksPerIteration);
            var settings = new FastForwardSettings(ticksPerIteration, checkpointInterval: 0);
            FastForwardReport lastReport = null;

            return new BenchmarkCase(
                "reference-heist-fastforward-" + ticksPerIteration.ToString(System.Globalization.CultureInfo.InvariantCulture) + "t",
                iteration =>
                {
                    simulation.RestoreState(initialState);
                    lastReport = DeterministicFastForward.Run(simulation, commands, settings);
                },
                new BenchmarkOptions(
                    warmupIterations,
                    measuredIterations,
                    ticksPerIteration,
                    forceGarbageCollectionBeforeMeasurement: true,
                    memoryProbe: UnityReflectionBenchmarkProbe.TryGetTotalAllocatedMemoryBytes),
                checksumProbe: () => HashToInt64(lastReport == null ? simulation.CaptureStateHash() : lastReport.FinalStateHash),
                budget: budget);
        }

        public static BenchmarkReport RunReferenceFastForwardSuite(DateTimeOffset? generatedUtc = null)
        {
            return BenchmarkSuiteRunner.Run(
                new[]
                {
                    CreateReferenceHeistFastForwardCase(300, warmupIterations: 1, measuredIterations: 3),
                    CreateReferenceHeistFastForwardCase(900, warmupIterations: 1, measuredIterations: 3),
                    CreateReferenceHeistFastForwardCase(2700, warmupIterations: 1, measuredIterations: 3)
                },
                generatedUtc);
        }

        private static BufferedSimulationCommandSource CreateProgressionCommandSource(int ticks)
        {
            var commands = new List<SimulationCommand>(ticks * 2);
            for (int tick = 0; tick < ticks; tick++)
            {
                commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.Collect, 1.0, "benchmark"));
                if ((tick + 1) % 30 == 0)
                {
                    commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.FenceBag, 0.0, "benchmark"));
                }
            }

            return new BufferedSimulationCommandSource(commands);
        }

        private static long HashToInt64(string hash)
        {
            if (string.IsNullOrEmpty(hash) || hash.Length < 8)
            {
                return 0L;
            }

            return unchecked((long)Convert.ToUInt64(hash.Substring(0, 8), 16));
        }
    }
}
