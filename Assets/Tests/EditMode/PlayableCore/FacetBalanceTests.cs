#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.PlayableCore
{
    /// <summary>Balance guardrails. Measured values and their reasons are in docs/progression/FACETS_BALANCE.md.</summary>
    public sealed class FacetBalanceTests
    {
        private static readonly Lazy<ProgressionPacingReport> NoCuts = new Lazy<ProgressionPacingReport>(() => ProgressionPacingSimulator.Run(null));
        private static readonly Lazy<ProgressionPacingReport> Cheapest = new Lazy<ProgressionPacingReport>(() => ProgressionPacingSimulator.Run(_ => 0));

        [Test]
        public void StoneBudgets_StayAtTheDocumentedCarats()
        {
            CollectionAssert.AreEqual(
                new[] { 30, 32, 34, 34, 36, 38, 34, 36, 56, 30, 38, 44, 28, 26, 42, 62, 42, 48, 46, 64 },
                FacetCatalog.Stones.Select(stone => stone.Facets.Sum(facet => (int)facet.CostCarats)).ToArray());
        }

        [TestCase(FacetBoardId.Vault, 7_300, 9_600, 3_800, 4_000)]
        [TestCase(FacetBoardId.Strongroom, 11_100, 13_600, 5_700, 5_300)]
        [TestCase(FacetBoardId.Hoard, 15_650, 16_800, 6_400, 5_300)]
        public void GlobalBonuses_MatchTheReviewedTotals(FacetBoardId lastBoard, int output, int bag, int value, int carats)
        {
            FacetProgression facets = CutThrough(lastBoard).Facets;
            Assert.AreEqual(output, Total(facets, FacetEffectKind.AllToolOutput));
            Assert.AreEqual(bag, facets.BagCapacityBonusBasisPoints);
            Assert.AreEqual(value, Total(facets, FacetEffectKind.AllGemValue));
            Assert.AreEqual(carats, facets.CaratCadenceBonusBasisPoints);
        }

        [Test]
        public void FullBoards_KeepEveryCompoundedModifierInBounds()
        {
            GameSimulation fresh = CutThrough(null);
            GameSimulation full = CutThrough(FacetBoardId.Hoard);
            foreach (ToolDefinition tool in EconomyCatalog.Tools.Where(tool => tool.Id != ToolId.TubeLance))
            {
                // Output and recharge multiply, so check the combined rate rather than either bonus alone.
                decimal gain = Rate(full, tool.Id) / Rate(fresh, tool.Id);
                Assert.That(gain, Is.InRange(2.5m, 4.0m), tool.Id.ToString());
            }

            foreach (GemDefinition gem in GemCatalog.All)
            {
                int value = full.Economy.GetGemValueBasisPoints(gem.Id);
                Assert.That(value, Is.InRange(17_000, 19_000), $"{gem.Id}: 20,000 is the clamp, where further cuts would do nothing.");
            }

            Assert.AreEqual(26_800, full.Economy.GetBagCapacityBasisPoints());
        }

        [Test]
        public void TubeLance_ReachesItsReferenceRateAndHasAJob()
        {
            GameSimulation strongroom = CutThrough(FacetBoardId.Strongroom);
            Assert.That(strongroom.GetToolOutputMicroGems(ToolId.TubeLance), Is.InRange(4_400_000_000L, 4_600_000_000L));
            Assert.Greater(
                ProgressionPacingSimulator.GemsPerSecond(strongroom, ToolId.TubeLance, GemTypeId.Alexandrite),
                ProgressionPacingSimulator.GemsPerSecond(strongroom, ToolId.NetLauncher, GemTypeId.Alexandrite));
            Assert.Greater(
                ProgressionPacingSimulator.GemsPerSecond(strongroom, ToolId.NetLauncher, GemTypeId.Tanzanite),
                ProgressionPacingSimulator.GemsPerSecond(strongroom, ToolId.TubeLance, GemTypeId.Tanzanite));
            Assert.Greater(Cheapest.Value.GemsDugByTool[(int)ToolId.TubeLance], 500_000UL);
        }

        [TestCase(ChamberId.Vault, 35UL)]
        [TestCase(ChamberId.Strongroom, 120UL)]
        [TestCase(ChamberId.Hoard, 650UL)]
        public void CaratInterval_GrowsFasterInLaterChambers(ChamberId chamber, ulong growth)
        {
            GameSimulation simulation = Restored(chamber, 400, 400);
            Assert.AreEqual(100UL + growth * 400UL, simulation.CurrentCaratThreshold);
            GameSimulation reloaded = SaveGameSerializer.RestoreJson(SaveGameSerializer.CaptureJson(simulation));
            Assert.AreEqual(simulation.CurrentCaratThreshold, reloaded.CurrentCaratThreshold);
            Assert.AreEqual(400UL, reloaded.CaratBalance);
        }

        [Test]
        public void CaratIncome_LastsIntoTheHoardAndStillPaysForEveryCut()
        {
            IReadOnlyList<ChamberPacing> chambers = Cheapest.Value.Chambers;
            Assert.That(chambers[0].CaratsEarned, Is.InRange(240UL, 290UL));
            Assert.That(chambers[1].CaratsEarned, Is.InRange(520UL, 599UL));
            Assert.That(chambers[2].CaratsEarned, Is.InRange(840UL, 930UL));
            Assert.AreEqual(FacetCatalog.TotalFacetCount, chambers[2].CutCount);
            Assert.That(Cheapest.Value.LastCutAtGems, Is.InRange(65_000_000UL, 100_000_000UL));
        }

        [Test]
        public void CuttingCaratFacetsLast_StillCompletesEveryBoard()
        {
            ProgressionPacingReport report = ProgressionPacingSimulator.Run(facet => facet.Effect.Kind == FacetEffectKind.CaratCadence ? 1 : 0);
            Assert.AreEqual(FacetCatalog.TotalFacetCount, report.Chambers[2].CutCount);
        }

        [Test]
        public void Pacing_StaysInTheReviewedRangeAndRepeatsExactly()
        {
            IReadOnlyList<ChamberPacing> chambers = Cheapest.Value.Chambers;
            Assert.That(chambers[0].ClearMinutes, Is.InRange(85d, 102d));
            Assert.That(chambers[1].ClearMinutes - chambers[0].ClearMinutes, Is.InRange(58d, 73d));
            Assert.That(chambers[2].ClearMinutes - chambers[1].ClearMinutes, Is.InRange(230d, 280d));
            Assert.That(NoCuts.Value.TotalMinutes / Cheapest.Value.TotalMinutes, Is.InRange(2.3d, 3.0d));

            double previous = 0d;
            foreach (ToolDefinition tool in EconomyCatalog.Tools.Skip(1))
            {
                double bought = Cheapest.Value.ToolMinutes[tool.Id];
                Assert.Greater(bought, previous, tool.Id.ToString());
                previous = bought;
            }

            ProgressionPacingReport again = ProgressionPacingSimulator.Run(_ => 0);
            Assert.AreEqual(Cheapest.Value.TotalMinutes, again.TotalMinutes);
            Assert.AreEqual(Cheapest.Value.Chambers[2].FencedCents, again.Chambers[2].FencedCents);
        }

        [Test]
        public void NoSingleEffectKind_IsADominantOpening()
        {
            double[] totals = Enum.GetValues(typeof(FacetEffectKind)).Cast<FacetEffectKind>()
                .Select(kind => ProgressionPacingSimulator.Run(facet => facet.Effect.Kind == kind ? 0 : 1).TotalMinutes)
                .ToArray();
            Assert.Less(totals.Max() / totals.Min(), 1.08d);
        }

        [Test]
        public void EveryCut_HelpsWhenItsStoneIsPrioritised()
        {
            var wasted = new List<string>();
            foreach (FacetStoneDefinition stone in FacetCatalog.Stones)
            {
                ProgressionPacingReport report = ProgressionPacingSimulator.Run(facet => facet.Stone == stone ? 0 : 1);
                wasted.AddRange(stone.Facets.Where(facet => report.GemsAffectedByCut[facet] == 0UL).Select(facet => facet.Id));
            }

            CollectionAssert.IsEmpty(wasted);
        }

        private static decimal Rate(GameSimulation simulation, ToolId tool)
        {
            return ProgressionPacingSimulator.GemsPerSecond(simulation, tool, GemTypeId.Ruby);
        }

        private static int Total(FacetProgression facets, FacetEffectKind kind) => facets.CurrentBasisPoints(new FacetEffect(kind, 1));

        private static GameSimulation CutThrough(FacetBoardId? lastBoard)
        {
            GameSimulation simulation = Restored(ChamberId.Hoard, 800, 800);
            foreach (FacetDefinition facet in FacetCatalog.Facets.Where(facet => facet.Stone.Board <= lastBoard))
            {
                Assert.IsTrue(simulation.TryCutFacet(facet), facet.Id);
            }

            return simulation;
        }

        private static GameSimulation Restored(ChamberId chamber, ulong balance, ulong lifetime)
        {
            var simulation = new GameSimulation();
            var clearedGems = new GemCountSet();
            for (ChamberId cleared = ChamberId.Vault; cleared < chamber; cleared++)
            {
                simulation.Vault.ExtractInto(cleared, GemCatalog.GetChamber(cleared).TotalGems, clearedGems);
                simulation.Economy.FencedCounts.Add(clearedGems);
            }

            simulation.Economy.RestoreProgress(0, Enumerable.Repeat(true, EconomyCatalog.ToolCount).ToArray(), ToolId.BareHands);
            simulation.RestoreProgression(chamber, 0, 0, balance, lifetime, 0, 0);
            return simulation;
        }
    }
}
