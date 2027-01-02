using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.PlayableCore
{
    public sealed class FacetLaterBoardTests
    {
        private static readonly FacetBoardDefinition Strongroom = FacetCatalog.GetBoard(FacetBoardId.Strongroom);
        private static readonly FacetBoardDefinition Hoard = FacetCatalog.GetBoard(FacetBoardId.Hoard);

        [Test]
        public void EveryFacet_HasAValidTargetAndStaysWithinTheCaratCap()
        {
            foreach (FacetDefinition facet in FacetCatalog.Facets)
            {
                FacetEffect effect = facet.Effect;
                Assert.IsTrue(Enum.IsDefined(typeof(FacetEffectKind), effect.Kind), facet.Id);
                Assert.Greater(effect.BasisPoints, 0, facet.Id);
                if (effect.Kind == FacetEffectKind.ToolRecharge)
                {
                    Assert.AreEqual(ToolUseMode.Click, EconomyCatalog.GetTool(effect.Tool).UseMode, facet.Id);
                }
            }

            // ECONOMY_PROGRESSION.md caps the carat interval reduction at 35%.
            int cadence = FacetCatalog.Facets.Where(facet => facet.Effect.Kind == FacetEffectKind.CaratCadence).Sum(facet => facet.Effect.BasisPoints);
            Assert.AreEqual(5_300, cadence);
            Assert.LessOrEqual(1m - 10_000m / (10_000m + cadence), 0.35m);
        }

        [Test]
        public void LaterBoards_NeverTargetGemsFromAnEarlierChamber()
        {
            foreach (FacetDefinition facet in LaterFacets().Where(facet => facet.Effect.Kind == FacetEffectKind.GemValue))
            {
                Assert.AreEqual(
                    FacetCatalog.GetBoard(facet.Stone.Board).UnlockChamber,
                    GemCatalog.Get(facet.Effect.Gem).Chamber,
                    facet.Id);
            }
        }

        [Test]
        public void Capstone_IsTheRedDiamondCut()
        {
            FacetDefinition capstone = FacetCatalog.Facets.Last();
            Assert.AreEqual("hoard.counting-house.crimson-crown.1", capstone.Id);
            Assert.AreEqual(38UL, capstone.CostCarats);
            Assert.AreEqual(GemTypeId.RedDiamond, capstone.Effect.Gem);
            Assert.AreEqual(1_000, capstone.Effect.BasisPoints);
        }

        [Test]
        public void Boards_UnlockByDescendingAndEarlierBoardsStayUsable()
        {
            GameSimulation simulation = Create(ChamberId.Vault, 100);
            FacetDefinition vault = Facet("vault.bag.hidden-pocket.1");
            FacetDefinition strongroom = Facet("strongroom.squad.close-ranks.1");
            FacetDefinition hoard = Facet("hoard.swarm.gathering.1");

            AssertLocked(simulation, strongroom);
            AssertLocked(simulation, hoard);

            FenceChamber(simulation, ChamberId.Vault);
            AssertLocked(simulation, strongroom);
            Assert.IsTrue(simulation.TryDescend());
            Assert.IsTrue(simulation.TryCutFacet(strongroom));
            AssertLocked(simulation, hoard);

            FenceChamber(simulation, ChamberId.Strongroom);
            Assert.IsTrue(simulation.TryDescend());
            Assert.IsTrue(simulation.TryCutFacet(hoard));
            Assert.IsTrue(simulation.TryCutFacet(Facet("strongroom.squad.shared-load.1")));
            Assert.IsTrue(simulation.TryCutFacet(vault));
            Assert.AreEqual(100UL - simulation.Facets.CaratsSpent, simulation.CaratBalance);
        }

        [TestCase("strongroom.launcher.wide-mesh.1", ToolId.NetLauncher, ChamberId.Strongroom)]
        [TestCase("strongroom.lance.wider-bore.1", ToolId.TubeLance, ChamberId.Strongroom)]
        [TestCase("hoard.pointer.tight-beam.1", ToolId.LaserPointer, ChamberId.Hoard)]
        public void ToolStones_RequireTheirTool(string id, ToolId tool, ChamberId chamber)
        {
            Assert.AreEqual(FacetStatus.ToolLocked, Create(chamber, 10, tool - 1).GetFacetStatus(Facet(id)));
            Assert.AreEqual(FacetStatus.Available, Create(chamber, 10, tool).GetFacetStatus(Facet(id)));
        }

        [Test]
        public void EveryLaterFacet_ChangesAGameplayResultAndBoardsCostExactly440()
        {
            GameSimulation simulation = Create(ChamberId.Hoard, 800);
            CutAll(simulation, FacetBoardId.Vault);
            Assert.AreEqual(440UL, simulation.CaratBalance);

            foreach (FacetDefinition facet in LaterFacets())
            {
                ulong balance = simulation.CaratBalance;
                long[] before = Results(simulation);
                Assert.IsTrue(simulation.TryCutFacet(facet), facet.Id);
                Assert.AreEqual(balance - facet.CostCarats, simulation.CaratBalance, facet.Id);
                int changed = before.Zip(Results(simulation), (left, right) => left != right).Count(different => different);
                Assert.AreEqual(ExpectedChanges(facet.Effect), changed, facet.Id);
                Assert.IsFalse(simulation.TryCutFacet(facet), facet.Id);
            }

            Assert.AreEqual(0UL, simulation.CaratBalance);
            Assert.AreEqual(800UL, simulation.Facets.CaratsSpent);
            Assert.AreEqual(416, simulation.Facets.CutCount);
            Assert.AreEqual(26_800, simulation.Economy.GetBagCapacityBasisPoints());
        }

        [Test]
        public void StrongroomOutputFacet_ChangesARealNetThrow()
        {
            GameSimulation simulation = Create(ChamberId.Strongroom, 1);
            Assert.IsTrue(simulation.Economy.TryEquip(ToolId.NetLauncher));
            Assert.IsTrue(simulation.TryCutFacet(Facet("strongroom.launcher.wide-mesh.1")));

            // 9,055 gems +6%, at 55% efficiency against topaz.
            Assert.AreEqual(5_279UL, simulation.ExtractBurst());
            Assert.AreEqual(5_279UL, simulation.Economy.BagCounts[GemTypeId.Topaz]);
        }

        [Test]
        public void StrongroomRechargeFacet_ShortensTheRealCooldown()
        {
            GameSimulation simulation = Create(ChamberId.Strongroom, 1);
            Assert.IsTrue(simulation.Economy.TryEquip(ToolId.NetLauncher));
            Assert.IsTrue(simulation.TryCutFacet(Facet("strongroom.launcher.quick-reload.1")));
            simulation.ExtractBurst();
            Assert.AreEqual(4_750_000L, simulation.MicrosecondsUntilNextBurstUse);
        }

        [Test]
        public void HoardCapstone_ChangesTheFencedPayout()
        {
            GameSimulation simulation = Create(ChamberId.Hoard, 64);
            foreach (FacetDefinition facet in Hoard.Stones.Last().Facets)
            {
                Assert.IsTrue(simulation.TryCutFacet(facet), facet.Id);
            }

            simulation.Economy.BagCounts[GemTypeId.RedDiamond] = 10;
            // +9% buyer, +3% final tally, +10% capstone.
            Assert.AreEqual(10L * 2_772_000L * 122L / 100L, simulation.FenceBag().TotalCents);
        }

        [TestCase(ChamberId.Strongroom)]
        [TestCase(ChamberId.Hoard)]
        public void SaveJson_RoundTripsEveryReachableCut(ChamberId chamber)
        {
            GameSimulation simulation = Create(chamber, 800);
            foreach (FacetBoardDefinition board in FacetCatalog.Boards.Where(board => board.UnlockChamber <= chamber))
            {
                CutAll(simulation, board.Id);
            }

            string json = SaveGameSerializer.CaptureJson(simulation);
            GameSimulation restored = SaveGameSerializer.RestoreJson(json);

            Assert.AreEqual(json, SaveGameSerializer.CaptureJson(restored));
            Assert.AreEqual(simulation.Facets.CutCount, restored.Facets.CutCount);
            CollectionAssert.AreEqual(Results(simulation), Results(restored));
        }

        [Test]
        public void SaveJson_KeepsCutsAcrossDescent()
        {
            GameSimulation simulation = Create(ChamberId.Strongroom, 100);
            Assert.IsTrue(simulation.TryCutFacet(Facet("vault.bag.hidden-pocket.1")));
            Assert.IsTrue(simulation.TryCutFacet(Facet("strongroom.intakes.deep-intake.1")));
            FenceChamber(simulation, ChamberId.Strongroom);

            simulation = SaveGameSerializer.RestoreJson(SaveGameSerializer.CaptureJson(simulation));
            AssertLocked(simulation, Facet("hoard.swarm.gathering.1"));
            Assert.IsTrue(simulation.TryDescend());
            simulation = SaveGameSerializer.RestoreJson(SaveGameSerializer.CaptureJson(simulation));

            CollectionAssert.AreEqual(
                new[] { "vault.bag.hidden-pocket.1", "strongroom.intakes.deep-intake.1" },
                simulation.Facets.CaptureCutIds());
            Assert.IsTrue(simulation.TryCutFacet(Facet("hoard.swarm.gathering.1")));
        }

        [TestCase(ChamberId.Vault, "strongroom.intakes.deep-intake.1")]
        [TestCase(ChamberId.Vault, "hoard.swarm.gathering.1")]
        [TestCase(ChamberId.Strongroom, "hoard.swarm.gathering.1")]
        [TestCase(ChamberId.Strongroom, "strongroom.intakes.deep-intake.2")]
        [TestCase(ChamberId.Strongroom, "strongroom.intakes.cut.1")]
        [TestCase(ChamberId.Hoard, "hoard.counting-house.crimson-crown.1")]
        public void Restore_RejectsImpossibleLaterCuts(ChamberId chamber, string id)
        {
            GameSaveData data = Data(chamber, 800, ToolId.LaserPointer);
            data.CutFacetIds = new[] { id };
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(data));
        }

        [Test]
        public void Restore_RejectsLaterCutsWithoutTheTool()
        {
            GameSaveData data = Data(ChamberId.Strongroom, 800, ToolId.CargoNet);
            data.CutFacetIds = new[] { "strongroom.launcher.wide-mesh.1" };
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(data));
        }

        [Test]
        public void Restore_RejectsCutsThatCostMoreThanWasEverEarned()
        {
            GameSaveData data = Data(ChamberId.Hoard, 0, ToolId.LaserPointer);
            data.CutFacetIds = FacetCatalog.Facets.Select(facet => facet.Id).ToArray();
            data.LifetimeCaratsEarned = 799;
            Assert.Throws<InvalidOperationException>(() => SaveGameSerializer.Restore(data));
            data.LifetimeCaratsEarned = 800;
            Assert.AreEqual(416, SaveGameSerializer.Restore(data).Facets.CutCount);
        }

        [Test]
        public void Labels_SeparateBoardLockedFromEveryOtherState()
        {
            FacetDefinition facet = Facet("strongroom.launcher.wide-mesh.1");
            GameSimulation locked = Create(ChamberId.Vault, 10);
            Assert.AreEqual("THE STRONGROOM · LOCKED", FacetLabels.Tab(locked, Strongroom));
            Assert.AreEqual("REACH THE STRONGROOM TO UNLOCK", FacetLabels.StoneLock(locked, facet.Stone));
            Assert.AreEqual("REACH THE STRONGROOM FIRST", FacetLabels.Action(locked, facet));

            GameSimulation noTool = Create(ChamberId.Strongroom, 10, ToolId.CargoNet);
            Assert.AreEqual("BUY AT BLACK MARKET", FacetLabels.StoneLock(noTool, facet.Stone));
            Assert.AreEqual("BUY THE TOOL FIRST", FacetLabels.Action(noTool, facet));
            Assert.AreEqual("NEED 1 MORE CT", FacetLabels.Action(Create(ChamberId.Strongroom, 0), facet));

            GameSimulation open = Create(ChamberId.Strongroom, 10);
            Assert.AreEqual(string.Empty, FacetLabels.StoneLock(open, facet.Stone));
            Assert.AreEqual("CUT FOR 1 CT", FacetLabels.Action(open, facet));
            Assert.AreEqual("CUT 6 MORE HERE FIRST", FacetLabels.Action(open, facet.Stone.Facets[6]));
            Assert.IsTrue(open.TryCutFacet(facet));
            Assert.AreEqual("CUT", FacetLabels.Action(open, facet));
            Assert.AreEqual("THE STRONGROOM · 1/112", FacetLabels.Tab(open, Strongroom));
            Assert.AreEqual("THE HOARD · LOCKED", FacetLabels.Tab(open, Hoard));
        }

        [Test]
        public void Labels_WarnOnlyWhenTheGemIsSoldOut()
        {
            GameSimulation simulation = Create(ChamberId.Strongroom, 0);
            FacetEffect topaz = Facet("strongroom.strongroom.topaz-buyer.1").Effect;
            Assert.IsFalse(FacetLabels.IsSoldOut(simulation, topaz));
            FenceChamber(simulation, ChamberId.Strongroom);
            Assert.IsTrue(FacetLabels.IsSoldOut(simulation, topaz));
            Assert.IsFalse(FacetLabels.IsSoldOut(simulation, Facet("strongroom.squad.united-front.1").Effect));
        }

        private static IEnumerable<FacetDefinition> LaterFacets() =>
            FacetCatalog.Facets.Where(facet => facet.Stone.Board != FacetBoardId.Vault);

        private static FacetDefinition Facet(string id)
        {
            Assert.IsTrue(FacetCatalog.TryGetFacet(id, out FacetDefinition facet), id);
            return facet;
        }

        private static void AssertLocked(GameSimulation simulation, FacetDefinition facet)
        {
            ulong balance = simulation.CaratBalance;
            Assert.AreEqual(FacetStatus.BoardLocked, simulation.GetFacetStatus(facet));
            Assert.IsFalse(simulation.TryCutFacet(facet));
            Assert.AreEqual(balance, simulation.CaratBalance);
        }

        private static void CutAll(GameSimulation simulation, FacetBoardId board)
        {
            foreach (FacetDefinition facet in FacetCatalog.GetBoard(board).Stones.SelectMany(stone => stone.Facets))
            {
                Assert.IsTrue(simulation.TryCutFacet(facet), facet.Id);
            }
        }

        private static void FenceChamber(GameSimulation simulation, ChamberId chamber)
        {
            var extracted = new GemCountSet();
            simulation.Vault.ExtractInto(chamber, simulation.Vault.Remaining(chamber), extracted);
            simulation.Economy.FencedCounts.Add(extracted);
        }

        private static GameSaveData Data(ChamberId chamber, ulong carats, ToolId bestTool)
        {
            GameSaveData data = JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(new GameSimulation()));
            data.CurrentChamber = (int)chamber;
            data.CaratBalance = carats;
            data.LifetimeCaratsEarned = carats;
            data.BagIndex = 14;
            data.OwnedTools = Enumerable.Range(0, EconomyCatalog.ToolCount).Select(tool => tool <= (int)bestTool).ToArray();
            for (ChamberId previous = ChamberId.Vault; previous < chamber; previous++)
            {
                foreach (GemDefinition gem in GemCatalog.GetChamber(previous).Layers)
                {
                    data.FencedCounts[(int)gem.Id] = gem.Count;
                    if (previous == ChamberId.Vault)
                    {
                        data.VaultRemaining[(int)gem.Id] = 0UL;
                    }
                    else if (previous == ChamberId.Strongroom)
                    {
                        data.StrongroomRemaining[(int)gem.Id] = 0UL;
                    }
                }
            }

            return data;
        }

        private static GameSimulation Create(ChamberId chamber, ulong carats, ToolId bestTool = ToolId.LaserPointer)
        {
            GameSimulation simulation = SaveGameSerializer.Restore(Data(chamber, carats, bestTool));
            for (ChamberId previous = ChamberId.Vault; previous < chamber; previous++)
            {
                FenceChamber(simulation, previous);
            }

            return simulation;
        }

        private static int ExpectedChanges(FacetEffect effect) => effect.Kind switch
        {
            FacetEffectKind.AllToolOutput => EconomyCatalog.ToolCount,
            FacetEffectKind.AllGemValue => GemCatalog.GemTypeCount,
            _ => 1,
        };

        private static long[] Results(GameSimulation simulation)
        {
            var values = new List<long> { (long)simulation.Economy.BagCapacity, (long)simulation.CurrentCaratThreshold };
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
