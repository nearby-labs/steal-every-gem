using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.PlayableCore
{
    public sealed class FacetProgressionTests
    {
        private static readonly FacetBoardDefinition VaultBoard = FacetCatalog.GetBoard(FacetBoardId.Vault);

        [Test]
        public void Catalog_MatchesDocumentedStructureAndBudgets()
        {
            CollectionAssert.AreEqual(new[] { 10, 6, 4 }, FacetCatalog.Boards.Select(board => board.Stones.Count));
            CollectionAssert.AreEqual(new[] { 240, 112, 64 }, FacetCatalog.Boards.Select(board => board.FacetCount));
            CollectionAssert.AreEqual(new[] { 360L, 240L, 200L }, FacetCatalog.Boards.Select(board => board.Stones.Sum(StoneCost)));
            CollectionAssert.AreEqual(
                new[] { 30L, 32L, 34L, 34L, 36L, 38L, 34L, 36L, 56L, 30L, 38L, 44L, 28L, 26L, 42L, 62L, 42L, 48L, 46L, 64L },
                FacetCatalog.Stones.Select(StoneCost));
            Assert.AreEqual(416, FacetCatalog.Facets.Count);
            Assert.AreEqual(416, FacetCatalog.Facets.Select(facet => facet.Id).Distinct().Count());
            Assert.IsTrue(FacetCatalog.Facets.All(facet => facet.CostCarats >= 1));
            Assert.AreEqual(38UL, FacetCatalog.Facets.Last().CostCarats);
            for (int i = 0; i < FacetCatalog.Facets.Count; i++)
            {
                Assert.AreEqual(i, FacetCatalog.Facets[i].Index);
            }
        }

        [Test]
        public void Catalog_FirstVaultRingIsCheapAndEveryVaultFacetHasAnEffect()
        {
            foreach (FacetDefinition facet in VaultBoard.Stones.SelectMany(stone => stone.Facets))
            {
                Assert.IsTrue(Enum.IsDefined(typeof(FacetEffectKind), facet.Effect.Kind), facet.Id);
                Assert.Greater(facet.Effect.BasisPoints, 0, facet.Id);
                if (facet.Ring == 0)
                {
                    Assert.AreEqual(1UL, facet.CostCarats, facet.Id);
                }
            }
        }

        [Test]
        public void Cut_SpendsExactCostOnceAndRejectsUnaffordable()
        {
            FacetDefinition facet = Facet("vault.bag.hidden-pocket.1");
            GameSimulation broke = CreateSimulation(0);
            Assert.AreEqual(FacetStatus.NeedsCarats, broke.GetFacetStatus(facet));
            Assert.IsFalse(broke.TryCutFacet(facet));
            Assert.AreEqual(0, broke.Facets.CutCount);

            GameSimulation simulation = CreateSimulation(5);
            Assert.IsTrue(simulation.TryCutFacet(facet));
            Assert.AreEqual(4UL, simulation.CaratBalance);
            Assert.AreEqual(1UL, simulation.Facets.CaratsSpent);
            Assert.AreEqual(FacetStatus.Cut, simulation.GetFacetStatus(facet));
            Assert.IsFalse(simulation.TryCutFacet(facet));
            Assert.AreEqual(4UL, simulation.CaratBalance);
        }

        [Test]
        public void Cut_RequiresPreviousRingToolAndPlayableBoard()
        {
            GameSimulation simulation = CreateSimulation(1_000, false);
            FacetStoneDefinition hands = VaultBoard.Stones[0];
            Assert.AreEqual(FacetStatus.RingLocked, simulation.GetFacetStatus(hands.Facets[6]));
            for (int i = 0; i < 6; i++)
            {
                Assert.IsFalse(simulation.TryCutFacet(hands.Facets[6]));
                Assert.IsTrue(simulation.TryCutFacet(hands.Facets[i]));
            }

            Assert.IsTrue(simulation.TryCutFacet(hands.Facets[6]));

            FacetDefinition bucket = Facet("vault.bucket.wide-rim.1");
            Assert.AreEqual(FacetStatus.ToolLocked, simulation.GetFacetStatus(bucket));
            simulation.Economy.RestoreWallet(420_000, 0);
            Assert.IsTrue(simulation.Economy.TryPurchaseTool(ToolId.Bucket));
            Assert.IsTrue(simulation.TryCutFacet(bucket));

            ulong balance = simulation.CaratBalance;
            foreach (FacetDefinition locked in FacetCatalog.Facets.Where(facet => facet.Stone.Board != FacetBoardId.Vault))
            {
                Assert.AreEqual(FacetStatus.BoardLocked, simulation.GetFacetStatus(locked));
                Assert.IsFalse(simulation.TryCutFacet(locked));
            }

            Assert.AreEqual(balance, simulation.CaratBalance);
        }

        [Test]
        public void EveryVaultFacet_ChangesAGameplayValueAndBoardCostsExactly360()
        {
            GameSimulation simulation = CreateSimulation(360);
            foreach (FacetDefinition facet in VaultBoard.Stones.SelectMany(stone => stone.Facets))
            {
                long[] before = GameplayValues(simulation);
                Assert.IsTrue(simulation.TryCutFacet(facet), facet.Id);
                CollectionAssert.AreNotEqual(before, GameplayValues(simulation), facet.Id);
            }

            Assert.AreEqual(0UL, simulation.CaratBalance);
            Assert.AreEqual(360UL, simulation.Facets.CaratsSpent);
            Assert.AreEqual(240, simulation.Facets.CutCount);
            Assert.AreEqual(19_600, simulation.Economy.GetBagCapacityBasisPoints());
            Assert.AreEqual(4_000, simulation.Facets.CaratCadenceBonusBasisPoints);
            Assert.AreEqual(71UL, simulation.CurrentCaratThreshold);
        }

        [Test]
        public void BagFacet_AddsCapacityThatExtractionCanFill()
        {
            GameSimulation simulation = CreateSimulation(1, false);
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.bag.hidden-pocket.1")));

            UseBursts(simulation, 11, 26);

            Assert.AreEqual(31UL, simulation.Economy.BagCapacity);
            Assert.AreEqual(31UL, simulation.Economy.BagTotal);
        }

        [Test]
        public void GemValueFacet_ChangesTheFencedPayout()
        {
            GameSimulation simulation = CreateSimulation(1, false);
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.fence.sapphire-buyer.1")));
            UseBursts(simulation, 10, 26);

            Assert.AreEqual(30_600L, simulation.FenceBag().TotalCents);
            Assert.AreEqual(30_600L, simulation.Economy.WalletCents);
            Assert.AreEqual(1_900L, simulation.Economy.GetUnitPriceCents(GemTypeId.Emerald));
        }

        [Test]
        public void OutputFacet_AccumulatesExactFractionalGems()
        {
            GameSimulation simulation = CreateSimulation(1, false);
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.hands.firm-grip.1")));

            Assert.AreEqual(3_150_000L, simulation.GetToolOutputMicroGems(ToolId.BareHands));
            UseBursts(simulation, 7, 26);

            Assert.AreEqual(22UL, simulation.Economy.BagTotal);
        }

        [Test]
        public void OutputFacet_SpeedsUpHoldTools()
        {
            GameSimulation simulation = CreateSimulation(1);
            simulation.Economy.RestoreProgress(4, Enumerable.Repeat(true, EconomyCatalog.ToolCount).ToArray(), ToolId.GemVac);
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.gem-vac.tuned-motor.1")));
            simulation.SetToolActive(true);
            simulation.RunForSeconds(1);

            Assert.AreEqual(92UL, simulation.Economy.BagTotal);
        }

        [Test]
        public void PreviewTotals_IncludeGlobalToolAndGemBonuses()
        {
            GameSimulation simulation = CreateSimulation(2);
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.phantoms.first-echo.1")));
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.drones.gentle-landing.1")));

            Assert.AreEqual(200, simulation.Facets.CurrentBasisPoints(Facet("vault.hands.firm-grip.1").Effect));
            Assert.AreEqual(100, simulation.Facets.CurrentBasisPoints(Facet("vault.fence.sapphire-buyer.1").Effect));
        }

        [Test]
        public void RechargeFacet_ShortensTheClickCooldown()
        {
            GameSimulation simulation = CreateSimulation(1, false);
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.hands.quick-wrists.1")));
            Assert.AreEqual(3UL, simulation.ExtractBurst());
            simulation.Tick(24);
            Assert.AreEqual(0UL, simulation.ExtractBurst());
            simulation.Tick(1);
            Assert.AreEqual(3UL, simulation.ExtractBurst());
        }

        [Test]
        public void CaratFacet_ShortensTheNextCaratInterval()
        {
            GameSimulation simulation = CreateSimulation(1, false);
            Assert.AreEqual(100UL, simulation.CurrentCaratThreshold);
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.hands.keen-eye.1")));
            Assert.AreEqual(99UL, simulation.CurrentCaratThreshold);

            UseBursts(simulation, 10, 26);
            simulation.FenceBag();
            UseBursts(simulation, 10, 26);
            simulation.FenceBag();
            UseBursts(simulation, 10, 26);
            simulation.FenceBag();
            UseBursts(simulation, 3, 26);

            Assert.AreEqual(99UL, simulation.LifetimeExtractedGems);
            Assert.AreEqual(1UL, simulation.CaratBalance);
        }

        [Test]
        public void SaveJson_RoundTripsCutsAndDoesNotStackBonusesOnReload()
        {
            GameSimulation simulation = CreateSimulation(360, lifetimeCarats: 360);
            foreach (FacetDefinition facet in VaultBoard.Stones.SelectMany(stone => stone.Facets).Where(facet => facet.Ring < 2))
            {
                Assert.IsTrue(simulation.TryCutFacet(facet));
            }

            string json = SaveGameSerializer.CaptureJson(simulation);
            GameSimulation restored = SaveGameSerializer.RestoreJson(json);

            Assert.AreEqual(json, SaveGameSerializer.CaptureJson(restored));
            Assert.AreEqual(simulation.CaratBalance, restored.CaratBalance);
            Assert.AreEqual(simulation.Facets.CaratsSpent, restored.Facets.CaratsSpent);
            CollectionAssert.AreEqual(simulation.Facets.CaptureCutIds(), restored.Facets.CaptureCutIds());
            CollectionAssert.AreEqual(GameplayValues(simulation), GameplayValues(restored));
        }

        [Test]
        public void Restore_AcceptsSavesWrittenBeforeFacets()
        {
            var data = JsonSerializer.Deserialize<Dictionary<string, object>>(SaveGameSerializer.CaptureJson(new GameSimulation()));
            Assert.IsTrue(data.Remove(nameof(GameSaveData.CutFacetIds)));

            GameSimulation restored = SaveGameSerializer.RestoreJson(JsonSerializer.Serialize(data));

            Assert.AreEqual(0, restored.Facets.CutCount);
            Assert.AreEqual(30UL, restored.Economy.BagCapacity);
        }

        [TestCase("vault.hands.missing.1")]
        [TestCase("vault.hands.firm-grip.2")]
        [TestCase("vault.bucket.wide-rim.1")]
        [TestCase("strongroom.intakes.deep-intake.1")]
        [TestCase("hoard.swarm.gathering.1")]
        [TestCase("vault.hands.firm-grip.1", "vault.hands.firm-grip.1")]
        public void Restore_RejectsImpossibleCuts(params string[] ids)
        {
            GameSaveData data = JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(new GameSimulation()));
            data.CutFacetIds = ids;
            data.LifetimeCaratsEarned = 800;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(data));
        }

        [Test]
        public void Selection_KeyboardReachesEveryFacetOnEveryBoard()
        {
            foreach (FacetBoardDefinition board in FacetCatalog.Boards)
            {
                var selection = new FacetBoardSelection();
                selection.SelectBoard((int)board.Id);
                var seen = new HashSet<FacetDefinition> { selection.Facet };
                var pending = new Queue<FacetDefinition>(seen);
                while (pending.Count > 0)
                {
                    FacetDefinition from = pending.Dequeue();
                    foreach ((int x, int y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        selection.Focus(from);
                        if (selection.Move(x, y) && seen.Add(selection.Facet))
                        {
                            pending.Enqueue(selection.Facet);
                        }
                    }
                }

                Assert.AreEqual(board.FacetCount, seen.Count);
            }
        }

        [Test]
        public void Selection_BoardTabsWrap()
        {
            var selection = new FacetBoardSelection();
            selection.CycleBoard(-1);
            Assert.AreEqual(FacetBoardId.Hoard, selection.Board.Id);
            selection.CycleBoard(1);
            Assert.AreEqual(FacetBoardId.Vault, selection.Board.Id);
            Assert.IsFalse(selection.Move(-1, 0));
        }

        private static long StoneCost(FacetStoneDefinition stone) => stone.Facets.Sum(facet => (long)facet.CostCarats);

        private static FacetDefinition Facet(string id)
        {
            Assert.IsTrue(FacetCatalog.TryGetFacet(id, out FacetDefinition facet), id);
            return facet;
        }

        private static GameSimulation CreateSimulation(ulong carats, bool ownAllTools = true, ulong lifetimeCarats = 0)
        {
            GameSaveData data = JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(new GameSimulation()));
            data.CaratBalance = carats;
            data.LifetimeCaratsEarned = lifetimeCarats;
            if (ownAllTools)
            {
                data.OwnedTools = Enumerable.Repeat(true, EconomyCatalog.ToolCount).ToArray();
            }

            return SaveGameSerializer.Restore(data);
        }

        private static void UseBursts(GameSimulation simulation, int count, int ticksBetween)
        {
            for (int i = 0; i < count; i++)
            {
                Assert.Greater(simulation.ExtractBurst(), 0UL);
                simulation.Tick(ticksBetween);
            }
        }

        private static long[] GameplayValues(GameSimulation simulation)
        {
            var values = new List<long>
            {
                (long)simulation.Economy.BagCapacity,
                simulation.Facets.CaratCadenceBonusBasisPoints,
            };
            foreach (ToolDefinition tool in EconomyCatalog.Tools)
            {
                values.Add(simulation.GetToolOutputMicroGems(tool.Id));
                values.Add(simulation.GetToolRechargeMicroseconds(tool.Id));
            }

            values.AddRange(GemCatalog.All.Select(gem => simulation.Economy.GetUnitPriceCents(gem.Id)));
            return values.ToArray();
        }
    }
}
