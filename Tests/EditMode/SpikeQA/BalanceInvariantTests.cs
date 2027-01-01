using System;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Testing.SpikeQA;

namespace StealEveryGem.Tests.SpikeQA
{
    [TestFixture]
    public sealed class BalanceInvariantTests
    {
        [Test]
        public void MechanicsMatrixBaselinePassesAllProgressionInvariants()
        {
            ProgressionBalanceSpec spec = ProgressionBalanceSpecFactory.CreateMechanicsMatrixBaseline();
            IReadOnlyList<InvariantViolation> violations = ProgressionBalanceValidator.Validate(spec);

            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
            Assert.That(spec.ChamberGemTotals, Is.EqualTo(new[] { 1_000_000L, 10_000_000L, 100_000_000L }));
            Assert.That(spec.Tools.Count, Is.EqualTo(9));
            Assert.That(spec.Bags.Count, Is.EqualTo(44));
            Assert.That(spec.Bags[0].Capacity, Is.EqualTo(30L));
            Assert.That(spec.Bags[spec.Bags.Count - 1].Capacity, Is.GreaterThanOrEqualTo(300_000L));
        }

        [Test]
        public void ValidatorReportsMultipleSpecificViolations()
        {
            ProgressionBalanceSpec baseline = ProgressionBalanceSpecFactory.CreateMechanicsMatrixBaseline();
            var tools = new List<ToolBalanceDefinition>(baseline.Tools);
            tools[2] = new ToolBalanceDefinition(tools[2].Id, tools[1].CollectionRateGemsPerSecond, tools[2].PriceCents);

            var bags = new List<BagUpgradeDefinition>(baseline.Bags);
            bags[5] = new BagUpgradeDefinition(5, bags[4].Capacity, bags[5].PriceCents);

            var spec = new ProgressionBalanceSpec(
                baseline.ChamberGemTotals,
                baseline.LayerCountsPerChamber,
                tools,
                bags,
                baseline.FacetStones,
                baseline.CaratProgressThresholdGems,
                baseline.CleanGetawayTarget);

            IReadOnlyList<InvariantViolation> violations = ProgressionBalanceValidator.Validate(spec);
            Assert.That(violations, Has.Some.Matches<InvariantViolation>(v => v.Code == "tool-rate-increasing"));
            Assert.That(violations, Has.Some.Matches<InvariantViolation>(v => v.Code == "bag-capacity-increasing"));
        }

        [Test]
        public void ReferenceSimulationMaintainsGemConservationAcrossFastForward()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 555U);
            var simulation = new ReferenceHeistSimulation(config);
            var commands = new List<SimulationCommand>();
            for (int tick = 0; tick < 900; tick++)
            {
                commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.Collect, 1.0, "invariant-test"));
                if ((tick + 1) % 20 == 0)
                {
                    commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.FenceBag, 0.0, "invariant-test"));
                }
            }

            FastForwardReport report = DeterministicFastForward.Run(
                simulation,
                new BufferedSimulationCommandSource(commands),
                new FastForwardSettings(900, checkpointInterval: 100));

            ReferenceHeistSnapshot snapshot = simulation.CaptureSnapshot();
            IReadOnlyList<InvariantViolation> violations = ReferenceHeistInvariantValidator.Validate(snapshot, config);
            Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
            Assert.That(report.CommandsConsumed, Is.GreaterThan(900L));
            Assert.That(snapshot.TotalFencedGems, Is.GreaterThan(0L));
            Assert.That(snapshot.MoneyCents, Is.GreaterThan(0L));
        }

        [Test]
        public void GeodeCommandIsLayerGatedAndDeterministicInSmallFixture()
        {
            ReferenceHeistConfig config = CreateSmallFixtureConfig();
            var simulation = new ReferenceHeistSimulation(config);
            var commands = new List<SimulationCommand>();
            commands.Add(new SimulationCommand(0, ReferenceHeistVerbs.CrackGeode, 0.0, "invariant-test"));
            for (int tick = 0; tick < 220; tick++)
            {
                commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.Collect, 5.0, "invariant-test"));
                if ((tick + 1) % 30 == 0)
                {
                    commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.FenceBag, 0.0, "invariant-test"));
                }

                if (tick >= 120)
                {
                    commands.Add(new SimulationCommand(tick, ReferenceHeistVerbs.CrackGeode, 0.0, "invariant-test"));
                }
            }

            DeterministicFastForward.Run(
                simulation,
                new BufferedSimulationCommandSource(commands),
                new FastForwardSettings(220));

            ReferenceHeistSnapshot snapshot = simulation.CaptureSnapshot();
            Assert.That(snapshot.ActiveLayerIndex, Is.GreaterThanOrEqualTo(5), "The small fixture should reach the second chamber.");
            Assert.That(snapshot.GeodesCracked, Is.GreaterThan(0));
            Assert.That(snapshot.Carats, Is.GreaterThan(0L));
            Assert.That(ReferenceHeistInvariantValidator.Validate(snapshot, config), Is.Empty);
        }

        private static ReferenceHeistConfig CreateSmallFixtureConfig()
        {
            var quotas = new long[15];
            var values = new long[15];
            for (int i = 0; i < 15; i++)
            {
                quotas[i] = 6L;
                values[i] = 1_000L * (i + 1);
            }

            return new ReferenceHeistConfig(
                ProgressionBalanceSpecFactory.CreateMechanicsMatrixBaseline(),
                ticksPerSecond: 30,
                seed: 777U,
                layerGemQuotas: quotas,
                gemUnitValuesCents: values);
        }
    }
}
