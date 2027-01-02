#nullable enable

using System;
using System.Linq;
using NUnit.Framework;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.QA
{
    public sealed class MultiChamberProgressionQaTests
    {
        [Test]
        public void ChamberLedgers_MatchExactCatalogTotalsAndTopDownMultiLayerExtraction()
        {
            var vault = new VaultLedger();
            var extracted = new GemCountSet();

            Assert.AreEqual(1_000_000UL, vault.Remaining(ChamberId.Vault));
            Assert.AreEqual(10_000_000UL, vault.Remaining(ChamberId.Strongroom));
            Assert.AreEqual(100_000_000UL, vault.Remaining(ChamberId.Hoard));

            // Strongroom multi-layer extraction: 3,000,000 Topaz + 2,500,000 Aquamarine + 1 Garnet.
            ulong srTaken = vault.ExtractInto(ChamberId.Strongroom, 5_500_001UL, extracted);
            Assert.AreEqual(5_500_001UL, srTaken);
            Assert.AreEqual(3_000_000UL, extracted[GemTypeId.Topaz]);
            Assert.AreEqual(2_500_000UL, extracted[GemTypeId.Aquamarine]);
            Assert.AreEqual(1UL, extracted[GemTypeId.Garnet]);
            Assert.AreEqual(0UL, extracted[GemTypeId.Tanzanite]);
            Assert.AreEqual(4_499_999UL, vault.Remaining(ChamberId.Strongroom));
            Assert.AreEqual(GemTypeId.Garnet, vault.GetExposedType(ChamberId.Strongroom));
            Assert.AreEqual(2, vault.GetExposedLayerIndex(ChamberId.Strongroom));
            // Vault and Hoard must remain completely untouched.
            Assert.AreEqual(1_000_000UL, vault.Remaining(ChamberId.Vault));
            Assert.AreEqual(100_000_000UL, vault.Remaining(ChamberId.Hoard));

            // Hoard multi-layer extraction: 30M Peridot + 25M Spinel + 1 FireOpal.
            ulong hoardTaken = vault.ExtractInto(ChamberId.Hoard, 55_000_001UL, extracted);
            Assert.AreEqual(55_000_001UL, hoardTaken);
            Assert.AreEqual(30_000_000UL, extracted[GemTypeId.Peridot]);
            Assert.AreEqual(25_000_000UL, extracted[GemTypeId.Spinel]);
            Assert.AreEqual(1UL, extracted[GemTypeId.FireOpal]);
            Assert.AreEqual(0UL, extracted[GemTypeId.BlackDiamond]);
            Assert.AreEqual(44_999_999UL, vault.Remaining(ChamberId.Hoard));
            Assert.AreEqual(GemTypeId.FireOpal, vault.GetExposedType(ChamberId.Hoard));
        }

        [Test]
        public void ChamberDescent_OneWayGatingAndFullFencedCompletionExactness()
        {
            var sim = new GameSimulation();
            Assert.AreEqual(ChamberId.Vault, sim.CurrentChamber);
            Assert.IsFalse(sim.IsHatchOpen(ChamberId.Vault));
            Assert.IsFalse(sim.IsHatchOpen(ChamberId.Strongroom));
            Assert.IsFalse(sim.IsHatchOpen(ChamberId.Hoard));

            // Excavating Vault into bag without fencing keeps hatch sealed.
            var scratch = new GemCountSet();
            Assert.AreEqual(1_000_000UL, sim.Vault.ExtractInto(ChamberId.Vault, 1_000_000UL, scratch));
            sim.Economy.BagCounts.Add(scratch);
            Assert.IsTrue(sim.Vault.IsExcavated(ChamberId.Vault));
            Assert.IsFalse(sim.IsHatchOpen(ChamberId.Vault));
            Assert.IsFalse(sim.TryDescend());

            // Fence all Vault gems -> exact payout without overflow, hatch opens, descend to Strongroom.
            SaleReceipt vaultReceipt = sim.FenceBag();
            long expectedVaultCents =
                300_000L * 1_000L +
                250_000L * 1_900L +
                200_000L * 3_300L +
                150_000L * 5_600L +
                100_000L * 9_000L;
            Assert.AreEqual(expectedVaultCents, vaultReceipt.TotalCents);
            Assert.IsTrue(sim.IsHatchOpen(ChamberId.Vault));
            Assert.IsTrue(sim.TryDescend());
            Assert.AreEqual(ChamberId.Strongroom, sim.CurrentChamber);
            Assert.IsFalse(sim.TryDescend(), "Strongroom hatch must be closed immediately after descent.");

            // Fence 9,999,999 Strongroom gems -> hatch still sealed.
            Assert.AreEqual(10_000_000UL, sim.Vault.ExtractInto(ChamberId.Strongroom, 10_000_000UL, scratch));
            sim.Economy.BagCounts.Add(scratch);
            sim.Economy.BagCounts[GemTypeId.Alexandrite] -= 1UL;
            sim.FenceBag();
            Assert.IsFalse(sim.IsHatchOpen(ChamberId.Strongroom));
            Assert.IsFalse(sim.TryDescend());

            // Fence final Strongroom gem -> hatch opens, descend to Hoard.
            sim.Economy.BagCounts[GemTypeId.Alexandrite] = 1UL;
            sim.FenceBag();
            Assert.IsTrue(sim.IsHatchOpen(ChamberId.Strongroom));
            Assert.IsTrue(sim.TryDescend());
            Assert.AreEqual(ChamberId.Hoard, sim.CurrentChamber);

            // Fence all 100,000,000 Hoard gems -> completion state reached, TryDescend remains false.
            Assert.AreEqual(100_000_000UL, sim.Vault.ExtractInto(ChamberId.Hoard, 100_000_000UL, scratch));
            sim.Economy.BagCounts.Add(scratch);
            SaleReceipt hoardReceipt = sim.FenceBag();
            long expectedHoardCents =
                30_000_000L * 214_000L +
                25_000_000L * 406_000L +
                20_000_000L * 770_000L +
                15_000_000L * 1_460_000L +
                10_000_000L * 2_772_000L;
            Assert.AreEqual(expectedHoardCents, hoardReceipt.TotalCents);
            Assert.IsTrue(sim.IsHatchOpen(ChamberId.Hoard));
            Assert.IsFalse(sim.TryDescend(), "Cannot descend past the final Hoard chamber.");
            Assert.AreEqual(ChamberId.Hoard, sim.CurrentChamber);
            Assert.AreEqual(111_000_000UL, sim.Economy.FencedCounts.Total);
        }

        [Test]
        public void ClickCooldownAndFractionalProgress_PersistAcrossChamberTransitionsAndStayToolIndependent()
        {
            var sim = new GameSimulation();
            EquipOwnedUpTo(sim, ToolId.CargoNet, bagIndex: 14); // 54,000 capacity

            // Expose Vault Diamond (hardness 5). Bucket (power 2) has diff -3 -> 25% of 9 = 2.25 gems/click.
            var clearTop = new GemCountSet();
            sim.Vault.ExtractInto(ChamberId.Vault, 900_000UL, clearTop);
            sim.Economy.FencedCounts.Add(clearTop);
            Assert.AreEqual(GemTypeId.Diamond, sim.Vault.GetExposedType(ChamberId.Vault));

            Assert.IsTrue(sim.Economy.TryEquip(ToolId.Bucket));
            Assert.AreEqual(2UL, sim.ExtractBurst(), "First Bucket click on Vault Diamond yields 2 gems + 0.25 carry.");
            long cooldownBeforeDescent = sim.MicrosecondsUntilNextBurstUse;
            Assert.Greater(cooldownBeforeDescent, 0L);

            // Finish fencing Vault so we can descend while Bucket cooldown & 0.25 fraction are still live.
            var clearDiamonds = new GemCountSet();
            sim.Vault.ExtractInto(ChamberId.Vault, sim.Vault.Remaining(ChamberId.Vault), clearDiamonds);
            sim.Economy.FencedCounts.Add(clearDiamonds);
            sim.FenceBag();
            Assert.IsTrue(sim.TryDescend());
            Assert.AreEqual(ChamberId.Strongroom, sim.CurrentChamber);

            // Descending must NOT clear Bucket cooldown.
            Assert.AreEqual(cooldownBeforeDescent, sim.MicrosecondsUntilNextBurstUse);
            Assert.AreEqual(0UL, sim.ExtractBurst(), "Bucket must remain on cooldown immediately after descending to Strongroom.");

            // Independent per-tool cooldown: BareHands (power 1) on Strongroom Topaz (hardness 4 -> diff -3 -> 25% of 3 = 0.75)
            // can fire immediately even while Bucket is on cooldown, and consumes its own cooldown on fractional grab!
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.BareHands));
            Assert.AreEqual(0L, sim.MicrosecondsUntilNextBurstUse);
            Assert.AreEqual(0UL, sim.ExtractBurst(), "First BareHands click on Topaz accumulates 0.75 (< 1 whole gem).");
            Assert.Greater(sim.MicrosecondsUntilNextBurstUse, 0L, "Fractional grab must still consume BareHands cooldown.");

            // Switch back to Bucket, wait for Bucket cooldown (0.40s = 24 ticks -> 24 * 16666 = 399984 < 400000, so 25 ticks).
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.Bucket));
            sim.Tick(25);
            Assert.AreEqual(0L, sim.MicrosecondsUntilNextBurstUse);

            // Bucket on Strongroom Topaz (hardness 4, power 2 -> diff -2 -> 50% of 9 = 4.50).
            // With 0.25 carried from Vault Diamond -> 4.75 -> 4 whole gems (0.75 carry).
            Assert.AreEqual(4UL, sim.ExtractBurst());
            // Next Bucket click after cooldown: 0.75 + 4.50 = 5.25 -> 5 whole gems!
            // If the 0.25 Vault fraction had been lost on descent, this would have been 4.50 + 4.50 = 9 (4 then 5),
            // so verify one more click: 0.25 + 4.50 = 4.75 -> 4 (proving exact 0.25 carry persisted across chambers).
            sim.Tick(25);
            Assert.AreEqual(5UL, sim.ExtractBurst());
            sim.Tick(25);
            Assert.AreEqual(4UL, sim.ExtractBurst());
            Assert.AreEqual(13UL, sim.Economy.BagTotal);
        }

        [Test]
        public void ChamberToolPurchases_AreEnforcedByCoreProgressionNotOnlyHud()
        {
            var sim = new GameSimulation();
            sim.Economy.RestoreWallet(1_000_000_000_000L, 0L);
            for (int i = 1; i <= (int)ToolId.CargoNet; i++)
            {
                Assert.IsTrue(sim.Economy.TryPurchaseTool((ToolId)i), $"Expected Vault tool {(ToolId)i} to purchase.");
            }

            Assert.IsFalse(sim.Economy.CanPurchaseTool(ToolId.NetLauncher));
            Assert.IsFalse(sim.Economy.TryPurchaseTool(ToolId.NetLauncher));

            FenceChamberAndDescend(sim, ChamberId.Vault);
            Assert.IsTrue(sim.Economy.CanPurchaseTool(ToolId.NetLauncher));
            Assert.IsTrue(sim.Economy.TryPurchaseTool(ToolId.NetLauncher));
            Assert.IsTrue(sim.Economy.TryPurchaseTool(ToolId.TubeLance));
            Assert.IsFalse(sim.Economy.CanPurchaseTool(ToolId.LaserPointer), "LaserPointer must remain locked in Strongroom even when it is sequentially next.");
        }

        [Test]
        public void ChamberToolUnlockMetadata_MatchesProgressionTiersAndIsMonotonic()
        {
            Assert.AreEqual(ChamberId.Vault, EconomyCatalog.GetTool(ToolId.BareHands).UnlockChamber);
            Assert.AreEqual(ChamberId.Vault, EconomyCatalog.GetTool(ToolId.Bucket).UnlockChamber);
            Assert.AreEqual(ChamberId.Vault, EconomyCatalog.GetTool(ToolId.Suitcase).UnlockChamber);
            Assert.AreEqual(ChamberId.Vault, EconomyCatalog.GetTool(ToolId.GemVac).UnlockChamber);
            Assert.AreEqual(ChamberId.Vault, EconomyCatalog.GetTool(ToolId.BackpackVac).UnlockChamber);
            Assert.AreEqual(ChamberId.Vault, EconomyCatalog.GetTool(ToolId.CargoNet).UnlockChamber);
            Assert.AreEqual(ChamberId.Strongroom, EconomyCatalog.GetTool(ToolId.NetLauncher).UnlockChamber);
            Assert.AreEqual(ChamberId.Strongroom, EconomyCatalog.GetTool(ToolId.TubeLance).UnlockChamber);
            Assert.AreEqual(ChamberId.Hoard, EconomyCatalog.GetTool(ToolId.LaserPointer).UnlockChamber);

            ChamberId previousUnlock = ChamberId.Vault;
            for (int i = 0; i < EconomyCatalog.ToolCount; i++)
            {
                ToolDefinition tool = EconomyCatalog.GetTool((ToolId)i);
                Assert.GreaterOrEqual(tool.UnlockChamber, previousUnlock, $"Tool {tool.Id} unlock chamber regressed.");
                previousUnlock = tool.UnlockChamber;
            }
        }

        [Test]
        public void HoardAndStrongroomTools_ExtractWithExactHardnessScalingInTargetChambers()
        {
            var sim = new GameSimulation();
            EquipOwnedUpTo(sim, ToolId.LaserPointer, bagIndex: 25); // 360,000 capacity

            // Fast-forward to Strongroom and test NetLauncher (Click, power 7, 9055 burst, 5s cooldown) on Topaz (hardness 4 -> diff +3 -> 55%).
            FenceChamberAndDescend(sim, ChamberId.Vault);
            Assert.AreEqual(ChamberId.Strongroom, sim.CurrentChamber);
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.NetLauncher));
            // 9055 * 5500 / 10000 = 4980.25 -> 4980 gems on click 1, 5.0s cooldown.
            Assert.AreEqual(4_980UL, sim.ExtractBurst());
            Assert.AreEqual(5_000_000L, sim.MicrosecondsUntilNextBurstUse);

            // TubeLance (Hold, power 8, 700/s) on Topaz (hardness 4 -> diff +4 -> 55% -> 385/s).
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.TubeLance));
            sim.SetToolActive(true);
            sim.RunForSeconds(1);
            Assert.AreEqual(4_980UL + 385UL, sim.Economy.BagTotal);
            sim.SetToolActive(false);

            // Descend into Hoard and test LaserPointer (Hold, power 10, 3000/s) on Peridot (hardness 7 -> diff +3 -> 55% -> 1650/s).
            sim.FenceBag();
            FenceChamberAndDescend(sim, ChamberId.Strongroom);
            Assert.AreEqual(ChamberId.Hoard, sim.CurrentChamber);
            Assert.IsTrue(sim.Economy.TryEquip(ToolId.LaserPointer));
            sim.SetToolActive(true);
            sim.RunForSeconds(1);
            Assert.AreEqual(1_650UL, sim.Economy.BagTotal);
        }

        private static void FenceChamberAndDescend(GameSimulation sim, ChamberId chamber)
        {
            var clear = new GemCountSet();
            sim.Vault.ExtractInto(chamber, sim.Vault.Remaining(chamber), clear);
            sim.Economy.FencedCounts.Add(clear);
            Assert.IsTrue(sim.TryDescend(), $"Expected descent out of {chamber} to succeed.");
        }

        private static void EquipOwnedUpTo(GameSimulation simulation, ToolId highestOwned, int bagIndex)
        {
            var ownership = new bool[EconomyCatalog.ToolCount];
            for (int i = 0; i <= (int)highestOwned; i++)
            {
                ownership[i] = true;
            }

            simulation.Economy.RestoreProgress(bagIndex, ownership, highestOwned);
        }
    }
}
