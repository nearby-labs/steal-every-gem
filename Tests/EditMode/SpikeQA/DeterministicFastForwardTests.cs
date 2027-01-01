using System;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Testing.SpikeQA;

namespace StealEveryGem.Tests.SpikeQA
{
    [TestFixture]
    public sealed class DeterministicFastForwardTests
    {
        [Test]
        public void RngSequenceRepeatsAfterSerializedStateRoundTrip()
        {
            var first = new DeterministicRng(42U);
            var second = new DeterministicRng(42U);
            var firstValues = new List<uint>();
            var secondValues = new List<uint>();
            for (int i = 0; i < 32; i++)
            {
                firstValues.Add(first.NextUInt());
                secondValues.Add(second.NextUInt());
            }

            Assert.That(secondValues, Is.EqualTo(firstValues));
            Assert.That(first.SerializeState(), Is.EqualTo(second.SerializeState()));

            DeterministicRng restored = DeterministicRng.FromSerializedState(first.SerializeState());
            for (int i = 0; i < 32; i++)
            {
                Assert.That(restored.NextUInt(), Is.EqualTo(first.NextUInt()));
            }
        }

        [Test]
        public void ReplayVerificationProducesIdenticalHashesAndRestoresInitialState()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 99U);
            var simulation = new ReferenceHeistSimulation(config);
            string initialState = simulation.SerializeState();
            List<SimulationCommand> commands = CreateProgressionCommands(600);
            var settings = new FastForwardSettings(600, checkpointInterval: 30);

            DeterminismVerificationReport report = DeterministicFastForward.VerifyReplayDeterminism(
                simulation,
                () => new BufferedSimulationCommandSource(commands),
                settings);

            Assert.That(report.IsDeterministic, Is.True);
            Assert.That(report.FirstMismatchTick, Is.EqualTo(-1L));
            Assert.That(report.FirstRun.FinalStateHash, Is.EqualTo(report.SecondRun.FinalStateHash));
            Assert.That(report.FirstRun.Checkpoints.Count, Is.EqualTo(20));
            Assert.That(report.FirstRun.CommandsConsumed, Is.GreaterThan(600L));
            Assert.That(simulation.SerializeState(), Is.EqualTo(initialState), "Verification must restore the pre-verification state.");
        }

        [Test]
        public void ReplayVerificationRestoresInitialStateWhenARunThrows()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 98U);
            var simulation = new ReferenceHeistSimulation(config);
            string initialState = simulation.SerializeState();

            Assert.Throws<InvalidOperationException>(() => DeterministicFastForward.VerifyReplayDeterminism(
                simulation,
                () => new ThrowingAfterTickCommandSource(1),
                new FastForwardSettings(5)));

            Assert.That(simulation.SerializeState(), Is.EqualTo(initialState));
        }

        [Test]
        public void RestoreCheckpointAndContinueProducesSameFinalState()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 123U);
            var simulation = new ReferenceHeistSimulation(config);
            List<SimulationCommand> commands = CreateProgressionCommands(240);
            var settings120 = new FastForwardSettings(120, checkpointInterval: 0);
            var settingsContinuation = new FastForwardSettings(120, checkpointInterval: 0);

            DeterministicFastForward.Run(simulation, new BufferedSimulationCommandSource(commands), settings120);
            string checkpoint = simulation.SerializeState();
            DeterministicFastForward.Run(simulation, new BufferedSimulationCommandSource(commands), settingsContinuation);
            string firstFinal = simulation.SerializeState();

            simulation.RestoreState(checkpoint);
            DeterministicFastForward.Run(simulation, new BufferedSimulationCommandSource(commands), settingsContinuation);
            string secondFinal = simulation.SerializeState();

            Assert.That(secondFinal, Is.EqualTo(firstFinal));
        }

        [Test]
        public void FixedPointCollectionAccumulatesExactWholeRatesWithoutDrift()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 77U);
            var simulation = new ReferenceHeistSimulation(config);
            var commands = new List<SimulationCommand>();
            for (int tick = 0; tick < 30; tick++)
            {
                commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.Collect, 1.0, "rate-test"));
            }

            DeterministicFastForward.Run(
                simulation,
                new BufferedSimulationCommandSource(commands),
                new FastForwardSettings(30));

            ReferenceHeistSnapshot snapshot = simulation.CaptureSnapshot();
            long expectedBagCount = 2L + (snapshot.GoldenFistfulCount * 18L);
            Assert.That(snapshot.BagCount, Is.EqualTo(expectedBagCount), "Two gems/second for one simulated second must collect exactly two gems plus deterministic golden-fistful bonuses.");
        }

        [Test]
        public void NonFiniteNumericPayloadFailsFast()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 4U);
            var simulation = new ReferenceHeistSimulation(config);

            Assert.Throws<InvalidOperationException>(() => simulation.Step(new[]
            {
                new SimulationCommand(0, ReferenceHeistVerbs.Collect, double.NaN, "test")
            }));
            Assert.Throws<InvalidOperationException>(() => simulation.Step(new[]
            {
                new SimulationCommand(0, ReferenceHeistVerbs.BuyTool, double.PositiveInfinity, "test")
            }));
        }

        [Test]
        public void CommandAtWrongTickFailsFastInsteadOfBeingMisapplied()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 1U);
            var simulation = new ReferenceHeistSimulation(config);
            var source = new MisalignedCommandSource(new SimulationCommand(1, ReferenceHeistVerbs.Wait));

            Assert.Throws<InvalidOperationException>(() =>
                DeterministicFastForward.Run(simulation, source, new FastForwardSettings(1)));
        }

        private sealed class ThrowingAfterTickCommandSource : ISimulationCommandSource
        {
            private readonly long _throwAtTick;

            public ThrowingAfterTickCommandSource(long throwAtTick)
            {
                _throwAtTick = throwAtTick;
            }

            public IReadOnlyList<SimulationCommand> GetCommandsForTick(long tick)
            {
                if (tick >= _throwAtTick)
                {
                    throw new InvalidOperationException("Injected command-source failure.");
                }

                return new[] { new SimulationCommand(tick, ReferenceHeistVerbs.Collect, 1.0, "failure-test") };
            }
        }

        private sealed class MisalignedCommandSource : ISimulationCommandSource
        {
            private readonly SimulationCommand _command;

            public MisalignedCommandSource(SimulationCommand command)
            {
                _command = command;
            }

            public IReadOnlyList<SimulationCommand> GetCommandsForTick(long tick)
            {
                return new[] { _command };
            }
        }

        private static List<SimulationCommand> CreateProgressionCommands(int ticks)
        {
            var commands = new List<SimulationCommand>(ticks * 2);
            for (int tick = 0; tick < ticks; tick++)
            {
                commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.Collect, 1.0, "scripted"));
                if ((tick + 1) % 30 == 0)
                {
                    commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.FenceBag, 0.0, "scripted"));
                }

                if (tick >= 450 && tick % 30 == 0)
                {
                    commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.BuyTool, 1.0, "scripted"));
                    commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.UpgradeBag, 0.0, "scripted"));
                }
            }

            return commands;
        }
    }
}
