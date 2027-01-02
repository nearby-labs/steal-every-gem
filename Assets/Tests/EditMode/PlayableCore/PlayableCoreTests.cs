using System;
using System.Linq;
using NUnit.Framework;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.PlayableCore
{
    public sealed class PlayableCoreTests
    {
        [Test]
        public void Catalog_HasExactReferenceStructure()
        {
            Assert.AreEqual(15, GemCatalog.All.Count);
            Assert.AreEqual(3, GemCatalog.AllChambers.Count);
            Assert.AreEqual(9, EconomyCatalog.Tools.Count);
            Assert.AreEqual(45, EconomyCatalog.Bags.Count);
            Assert.AreEqual(80UL, EconomyCatalog.GetBag(1).Capacity);
            Assert.AreEqual(150_000L, EconomyCatalog.GetBag(1).PriceCents);
            Assert.AreEqual(6_220_000UL, EconomyCatalog.GetBag(44).Capacity);
            Assert.AreEqual(11_200_000_000_000L, EconomyCatalog.GetBag(44).PriceCents);
            Assert.AreEqual(1_000_000UL, GemCatalog.GetChamber(ChamberId.Vault).TotalGems);
            Assert.AreEqual(10_000_000UL, GemCatalog.GetChamber(ChamberId.Strongroom).TotalGems);
            Assert.AreEqual(100_000_000UL, GemCatalog.GetChamber(ChamberId.Hoard).TotalGems);
            Assert.AreEqual(111_000_000UL, GemCatalog.AllChambers.Aggregate(0UL, (sum, chamber) => sum + chamber.TotalGems));
            Assert.AreEqual(5, GemCatalog.GetChamber(ChamberId.Vault).Layers.Count);
            Assert.AreEqual(5, GemCatalog.GetChamber(ChamberId.Strongroom).Layers.Count);
            Assert.AreEqual(5, GemCatalog.GetChamber(ChamberId.Hoard).Layers.Count);
            Assert.AreEqual(3L, EconomyCatalog.GetTool(ToolId.BareHands).BurstGemCount);
            Assert.AreEqual(9L, EconomyCatalog.GetTool(ToolId.Bucket).BurstGemCount);
            Assert.AreEqual(48L, EconomyCatalog.GetTool(ToolId.Suitcase).BurstGemCount);
        }

        [Test]
        public void VaultLedger_ExtractsTopDownWithoutSkippingLayers()
        {
            var vault = new VaultLedger();
            var extracted = new GemCountSet();

            ulong amount = vault.ExtractInto(ChamberId.Vault, 300_001, extracted);

            Assert.AreEqual(300_001UL, amount);
            Assert.AreEqual(300_000UL, extracted[GemTypeId.Sapphire]);
            Assert.AreEqual(1UL, extracted[GemTypeId.Emerald]);
            Assert.AreEqual(0UL, extracted[GemTypeId.Amethyst]);
            Assert.AreEqual(699_999UL, vault.Remaining(ChamberId.Vault));
        }

        [Test]
        public void Simulation_HandsUseClickBurstsWithCooldown()
        {
            var simulation = new GameSimulation();
            simulation.SetToolActive(true);
            simulation.RunForSeconds(1);
            Assert.AreEqual(0UL, simulation.Economy.BagTotal);

            Assert.AreEqual(3UL, simulation.ExtractBurst());
            Assert.AreEqual(0UL, simulation.ExtractBurst());
            simulation.Tick(25);
            Assert.AreEqual(0UL, simulation.ExtractBurst());
            simulation.Tick(1);
            Assert.AreEqual(3UL, simulation.ExtractBurst());
            Assert.AreEqual(6UL, simulation.Economy.BagTotal);
            Assert.AreEqual(999_994UL, simulation.Vault.Remaining(ChamberId.Vault));
        }

        [Test]
        public void Simulation_BucketBurstAppliesHardnessWithoutLosingFractionalProgress()
        {
            var simulation = new GameSimulation();
            EquipOnly(simulation, ToolId.Bucket, 2);

            Assert.AreEqual(7UL, simulation.ExtractBurst());
            simulation.Tick(25);
            Assert.AreEqual(8UL, simulation.ExtractBurst());
            Assert.AreEqual(15UL, simulation.Economy.BagTotal);
        }

        [Test]
        public void Simulation_ClickCooldownsAndFractionalProgressArePerTool()
        {
            var simulation = new GameSimulation();
            EquipTools(simulation, ToolId.Bucket, 8, ToolId.Bucket, ToolId.Suitcase);

            Assert.AreEqual(7UL, simulation.ExtractBurst());
            Assert.IsTrue(simulation.Economy.TryEquip(ToolId.Suitcase));
            Assert.AreEqual(33UL, simulation.ExtractBurst());
            Assert.IsTrue(simulation.Economy.TryEquip(ToolId.Bucket));
            Assert.AreEqual(0UL, simulation.ExtractBurst());

            simulation.Tick(25);
            Assert.AreEqual(8UL, simulation.ExtractBurst());

            simulation.Tick(24);
            Assert.IsTrue(simulation.Economy.TryEquip(ToolId.Suitcase));
            Assert.AreEqual(34UL, simulation.ExtractBurst());
        }

        [Test]
        public void Simulation_FractionalClickBurstsStillConsumeCooldown()
        {
            var simulation = new GameSimulation();
            var exposedDiamondOnly = new GemCountSet();
            exposedDiamondOnly[GemTypeId.Diamond] = 100UL;
            simulation.Vault.Restore(ChamberId.Vault, exposedDiamondOnly);

            Assert.AreEqual(0UL, simulation.ExtractBurst());
            Assert.AreEqual(0UL, simulation.ExtractBurst());
            Assert.AreEqual(0UL, simulation.ExtractBurst());

            simulation.Tick(26);
            Assert.AreEqual(0UL, simulation.ExtractBurst());
            simulation.Tick(26);
            Assert.AreEqual(1UL, simulation.ExtractBurst());
            Assert.AreEqual(1UL, simulation.Economy.BagTotal);
        }

        [Test]
        public void Simulation_HoldToolsExtractContinuously()
        {
            var simulation = new GameSimulation();
            EquipOnly(simulation, ToolId.GemVac, 2);
            simulation.SetToolActive(true);

            simulation.RunForSeconds(1);

            Assert.AreEqual(88UL, simulation.Economy.BagTotal);
            Assert.AreEqual(88UL, simulation.LifetimeExtractedGems);
        }

        [Test]
        public void Simulation_BagCapacityIsEnforcedExactly()
        {
            var simulation = new GameSimulation();

            UseHandBursts(simulation, 10);

            Assert.AreEqual(30UL, simulation.Economy.BagCapacity);
            Assert.AreEqual(30UL, simulation.Economy.BagTotal);
            Assert.AreEqual(999_970UL, simulation.Vault.Remaining(ChamberId.Vault));
            Assert.AreEqual(0UL, simulation.ExtractBurst());
        }

        [Test]
        public void Fencing_ClearsBagAndPaysExactIntegerCents()
        {
            var simulation = new GameSimulation();
            UseHandBursts(simulation, 10);

            SaleReceipt receipt = simulation.FenceBag();

            Assert.AreEqual(30UL, receipt.Lines.Aggregate(0UL, (sum, line) => sum + line.Count));
            Assert.AreEqual(30_000L, receipt.TotalCents);
            Assert.AreEqual(30_000L, simulation.Economy.WalletCents);
            Assert.AreEqual(0UL, simulation.Economy.BagTotal);
            Assert.AreEqual(30UL, simulation.Economy.FencedCounts[GemTypeId.Sapphire]);
        }

        [Test]
        public void Hatch_RequiresFencingRatherThanExtraction()
        {
            var simulation = new GameSimulation();
            Assert.IsFalse(simulation.IsHatchOpen(ChamberId.Vault));

            foreach (GemDefinition layer in GemCatalog.GetChamber(ChamberId.Vault).Layers)
            {
                simulation.Economy.FencedCounts[layer.Id] = layer.Count;
            }

            Assert.IsTrue(simulation.IsHatchOpen(ChamberId.Vault));
            Assert.IsTrue(simulation.TryDescend());
            Assert.AreEqual(ChamberId.Strongroom, simulation.CurrentChamber);
            Assert.IsFalse(simulation.TryDescend());
        }

        [Test]
        public void Carats_AreAwardedOnGemThresholds()
        {
            var simulation = new GameSimulation();
            EquipOnly(simulation, ToolId.BareHands, 2);
            UseHandBursts(simulation, 35);

            Assert.AreEqual(105UL, simulation.LifetimeExtractedGems);
            Assert.AreEqual(1UL, simulation.LifetimeCaratsEarned);
            Assert.AreEqual(1UL, simulation.CaratBalance);
            Assert.AreEqual(5UL, simulation.CaratProgressGems);
            Assert.AreEqual(135UL, simulation.CurrentCaratThreshold);
        }

        [Test]
        public void ToolPurchases_AreSequentialAndAtomic()
        {
            var simulation = new GameSimulation();
            Assert.IsFalse(simulation.Economy.CanPurchaseTool(ToolId.Bucket));
            simulation.Economy.RestoreWallet(420_000, 0);

            Assert.IsFalse(simulation.Economy.TryPurchaseTool(ToolId.Suitcase));
            Assert.IsTrue(simulation.Economy.TryPurchaseTool(ToolId.Bucket));
            Assert.AreEqual(0L, simulation.Economy.WalletCents);
            Assert.AreEqual(ToolId.Bucket, simulation.Economy.EquippedTool);
            Assert.IsFalse(simulation.Economy.TryPurchaseTool(ToolId.Bucket));
        }

        [Test]
        public void Conservation_RemainingPlusInventoryPlusFencedNeverChanges()
        {
            var simulation = new GameSimulation();
            UseHandBursts(simulation, 10);
            simulation.FenceBag();
            UseHandBursts(simulation, 7);

            ulong conserved = simulation.Vault.Remaining(ChamberId.Vault)
                + simulation.Economy.BagTotal
                + simulation.Economy.FencedTotalForChamber(ChamberId.Vault);

            Assert.AreEqual(1_000_000UL, conserved);
            Assert.AreEqual(30UL, simulation.Economy.FencedCounts[GemTypeId.Sapphire]);
            Assert.AreEqual(21UL, simulation.Economy.BagTotal);
        }

        [Test]
        public void SaveJson_RoundTripsExactEconomyAndWorldState()
        {
            var simulation = new GameSimulation();
            simulation.Economy.RestoreWallet(420_000, 0);
            Assert.IsTrue(simulation.Economy.TryPurchaseTool(ToolId.Bucket));
            for (int i = 0; i < 3; i++)
            {
                Assert.Greater(simulation.ExtractBurst(), 0UL);
                simulation.Tick(25);
            }

            simulation.FenceBag();

            string json = SaveGameSerializer.CaptureJson(simulation);
            GameSimulation restored = SaveGameSerializer.RestoreJson(json);

            Assert.AreEqual(simulation.Economy.WalletCents, restored.Economy.WalletCents);
            Assert.AreEqual(simulation.Economy.LifetimeFencedCents, restored.Economy.LifetimeFencedCents);
            Assert.AreEqual(simulation.Economy.BagIndex, restored.Economy.BagIndex);
            Assert.AreEqual(simulation.Economy.EquippedTool, restored.Economy.EquippedTool);
            Assert.AreEqual(simulation.LifetimeExtractedGems, restored.LifetimeExtractedGems);
            Assert.AreEqual(simulation.Vault.Remaining(ChamberId.Vault), restored.Vault.Remaining(ChamberId.Vault));
            Assert.AreEqual(simulation.Economy.FencedCounts[GemTypeId.Sapphire], restored.Economy.FencedCounts[GemTypeId.Sapphire]);
        }

        [Test]
        public void SaveJson_RoundTripsClickCooldownAndFractionalBurstProgress()
        {
            var simulation = new GameSimulation();
            EquipOnly(simulation, ToolId.Bucket, 8);
            Assert.AreEqual(7UL, simulation.ExtractBurst());

            string json = SaveGameSerializer.CaptureJson(simulation);
            GameSimulation restored = SaveGameSerializer.RestoreJson(json);

            Assert.AreEqual(0UL, restored.ExtractBurst());
            restored.Tick(25);
            Assert.AreEqual(8UL, restored.ExtractBurst());
            Assert.AreEqual(15UL, restored.Economy.BagTotal);
        }

        private static void UseHandBursts(GameSimulation simulation, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(3UL, simulation.ExtractBurst());
                simulation.Tick(26);
            }
        }

        private static void EquipOnly(GameSimulation simulation, ToolId tool, int bagIndex)
        {
            EquipTools(simulation, tool, bagIndex, tool);
        }

        private static void EquipTools(GameSimulation simulation, ToolId equippedTool, int bagIndex, params ToolId[] ownedTools)
        {
            bool[] ownership = Enumerable.Range(0, EconomyCatalog.ToolCount)
                .Select(index => ownedTools.Contains((ToolId)index))
                .ToArray();
            simulation.Economy.RestoreProgress(bagIndex, ownership, equippedTool);
        }
    }
}
