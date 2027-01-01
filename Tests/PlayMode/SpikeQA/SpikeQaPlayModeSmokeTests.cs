using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Testing.SpikeQA;
using UnityEngine.TestTools;

namespace StealEveryGem.Tests.SpikeQA
{
    [TestFixture]
    public sealed class SpikeQaPlayModeSmokeTests
    {
        [UnityTest]
        public IEnumerator FastForwardHarnessExecutesAcrossPlayModeFrames()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 9090U);
            var simulation = new ReferenceHeistSimulation(config);
            var commands = new List<SimulationCommand>();
            for (int tick = 0; tick < 90; tick++)
            {
                commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.Collect, 1.0, "playmode-smoke"));
                if ((tick + 1) % 30 == 0)
                {
                    commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.FenceBag, 0.0, "playmode-smoke"));
                }
            }

            FastForwardReport report = DeterministicFastForward.Run(
                simulation,
                new BufferedSimulationCommandSource(commands),
                new FastForwardSettings(45, checkpointInterval: 15));
            string checkpointHash = simulation.CaptureStateHash();

            yield return null;

            Assert.That(simulation.CaptureStateHash(), Is.EqualTo(checkpointHash), "Simulation state changed across a PlayMode frame without being stepped.");

            DeterministicFastForward.Run(
                simulation,
                new BufferedSimulationCommandSource(commands),
                new FastForwardSettings(45, checkpointInterval: 15));

            Assert.That(report.TicksExecuted, Is.EqualTo(45L));
            Assert.That(simulation.CurrentTick, Is.EqualTo(90L));
            Assert.That(simulation.CaptureSnapshot().TotalFencedGems, Is.GreaterThan(0L));
            Assert.That(ReferenceHeistInvariantValidator.Validate(simulation.CaptureSnapshot(), config), Is.Empty);
            Assert.That(checkpointHash, Is.Not.Null.And.Not.Empty);
        }

        [UnityTest]
        public IEnumerator BenchmarkHarnessExecutesInPlayMode()
        {
            BenchmarkCaseResult result = BenchmarkRunner.Run(ReferenceBenchmarks.CreateReferenceHeistFastForwardCase(
                ticksPerIteration: 90,
                warmupIterations: 0,
                measuredIterations: 3));

            yield return null;

            Assert.That(result.Measurement.MeasuredIterations, Is.EqualTo(3));
            Assert.That(result.Measurement.OperationsPerIteration, Is.EqualTo(90L));
            Assert.That(result.Measurement.Checksum, Is.Not.EqualTo(0L));
        }

        [Test]
        public void ReflectionEnvironmentCaptureIsNonThrowingInPlayMode()
        {
            BenchmarkEnvironment environment = UnityReflectionBenchmarkProbe.Capture();

            Assert.That(environment.Values.ContainsKey("os"), Is.True);
            Assert.That(environment.Values.ContainsKey("processor-count"), Is.True);
        }
    }
}
