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
        public void Simulation_HandsCollectExactlySevenGemsInOneSecond()
        {
            var simulation = new GameSimulation();
            simulation.SetToolActive(true);

            simulation.RunForSeconds(1);

            Assert.AreEqual(7UL, simulation.Economy.BagTotal);
            Assert.AreEqual(7UL, simulation.LifetimeExtractedGems);
            Assert.AreEqual(999_993UL, simulation.Vault.Remaining(ChamberId.Vault));
        }

        [Test]
        public void Simulation_BagCapacityIsEnforcedExactly()
        {
            var simulation = new GameSimulation();
            simulation.SetToolActive(true);

            simulation.RunForSeconds(10);

            Assert.AreEqual(30UL, simulation.Economy.BagCapacity);
            Assert.AreEqual(30UL, simulation.Economy.BagTotal);
            Assert.AreEqual(999_970UL, simulation.Vault.Remaining(ChamberId.Vault));
        }

        [Test]
        public void Fencing_ClearsBagAndPaysExactIntegerCents()
        {
            var simulation = new GameSimulation();
            simulation.SetToolActive(true);
            simulation.RunForSeconds(5);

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
            bool[] ownership = Enumerable.Range(0, EconomyCatalog.ToolCount)
                .Select(index => index == (int)ToolId.BareHands)
                .ToArray();
            simulation.Economy.RestoreProgress(2, ownership, ToolId.BareHands);
            simulation.SetToolActive(true);

            simulation.RunForSeconds(15);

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
            simulation.SetToolActive(true);
            simulation.RunForSeconds(5);
            simulation.FenceBag();
            simulation.RunForSeconds(3);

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
            simulation.SetToolActive(true);
            simulation.RunForSeconds(2);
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
    }
}
