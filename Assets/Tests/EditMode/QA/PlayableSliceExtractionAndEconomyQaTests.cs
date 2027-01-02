#nullable enable

using System;
using System.Linq;
using NUnit.Framework;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.QA
{
    public sealed class PlayableSliceExtractionAndEconomyQaTests
    {
        [Test]
        public void BagCapacity_PartialBurstClampsExactlyWithoutOverfillOrLoss()
        {
            var sim = new GameSimulation();
            // Lining Pockets capacity is 30. Bare Hands bursts 3 gems.
            // Pre-fill bag with 28 Sapphires from the Vault so 2 slots remain.
            var prefill = new GemCountSet();
            ulong taken = sim.Vault.ExtractInto(ChamberId.Vault, 28UL, prefill);
            Assert.AreEqual(28UL, taken);
            Assert.AreEqual(28UL, sim.Economy.AddToBag(prefill));
            Assert.AreEqual(2UL, sim.Economy.RemainingBagCapacity);

            ulong burst = sim.ExtractBurst();
            Assert.AreEqual(2UL, burst);
            Assert.AreEqual(30UL, sim.Economy.BagTotal);
            Assert.AreEqual(0UL, sim.Economy.RemainingBagCapacity);
            Assert.IsTrue(sim.Economy.IsBagFull);
            Assert.AreEqual(1_000_000UL - 30UL, sim.Vault.Remaining(ChamberId.Vault));

            // Subsequent bursts while full must extract 0 and leave Vault untouched.
            sim.Tick(60);
            Assert.AreEqual(0UL, sim.ExtractBurst());
            Assert.AreEqual(1_000_000UL - 30UL, sim.Vault.Remaining(ChamberId.Vault));
        }

        [Test]
        public void BagCapacity_HoldToolStopsAtExactCapacityAcrossManyTicks()
        {
            var sim = new GameSimulation();
            EquipOwnedUpTo(sim, ToolId.GemVac, bagIndex: 1); // Pouch capacity 80
            sim.SetToolActive(true);

            sim.RunForSeconds(5);

            Assert.AreEqual(80UL, sim.Economy.BagTotal);
            Assert.IsTrue(sim.Economy.IsBagFull);
            Assert.AreEqual(0UL, sim.Economy.RemainingBagCapacity);
            Assert.AreEqual(80UL, sim.LifetimeExtractedGems);
            Assert.AreEqual(1_000_000UL - 80UL, sim.Vault.Remaining(ChamberId.Vault));
        }

        [Test]
        public void BagCapacity_RemainingCapacityNeverUnderflowsIfBagExceedsCapacity()
        {
            var economy = new PlayerEconomy();
            economy.BagCounts[GemTypeId.Sapphire] = 50UL; // Exceeds Lining Pockets capacity of 30

            Assert.IsTrue(economy.IsBagFull);
            Assert.AreEqual(0UL, economy.RemainingBagCapacity);

            var extra = new GemCountSet();
            extra[GemTypeId.Sapphire] = 10UL;
            Assert.AreEqual(0UL, economy.AddToBag(extra));
            Assert.AreEqual(10UL, extra[GemTypeId.Sapphire]);
        }

        [Test]
        public void BagCapacity_BasisPointsBonusScalesAndClampsBounds()
        {
            var economy = new PlayerEconomy();
            Assert.AreEqual(30UL, economy.BagCapacity);

            economy.AddBagCapacityBasisPoints(5_000); // 150%
            Assert.AreEqual(15_000, economy.GetBagCapacityBasisPoints());
            Assert.AreEqual(45UL, economy.BagCapacity);

            economy.AddBagCapacityBasisPoints(100_000); // Clamped to 20_000 (200%)
            Assert.AreEqual(20_000, economy.GetBagCapacityBasisPoints());
            Assert.AreEqual(60UL, economy.BagCapacity);

            economy.AddBagCapacityBasisPoints(-100_000); // Clamped to 10_000 (100%)
            Assert.AreEqual(10_000, economy.GetBagCapacityBasisPoints());
            Assert.AreEqual(30UL, economy.BagCapacity);
        }

        [Test]
        public void ClickCooldowns_EnforcedStrictlyForEveryClickTool()
        {
            ToolId[] clickTools =
            {
                ToolId.BareHands,
                ToolId.Bucket,
                ToolId.Suitcase,
                ToolId.CargoNet,
                ToolId.NetLauncher,
            };

            foreach (ToolId toolId in clickTools)
            {
                var sim = new GameSimulation();
                EquipOwnedUpTo(sim, toolId, bagIndex: 14); // 54,000 capacity
                ToolDefinition def = EconomyCatalog.GetTool(toolId);

                ulong first = sim.ExtractBurst();
                Assert.Greater(first, 0UL, $"First burst for {toolId} should extract gems.");
                Assert.Greater(sim.MicrosecondsUntilNextBurstUse, 0L, $"Cooldown should be active for {toolId}.");

                // Spam bursts during cooldown: must return 0 and not mutate bag.
                ulong bagBeforeSpam = sim.Economy.BagTotal;
                for (int i = 0; i < 10; i++)
                {
                    Assert.AreEqual(0UL, sim.ExtractBurst(), $"Spam click during cooldown must be blocked for {toolId}.");
                }

                Assert.AreEqual(bagBeforeSpam, sim.Economy.BagTotal);

                // Tick until 1 tick before cooldown expiry.
                long fixedDeltaUs = GameSimulation.MicrosecondsPerSecond / GameSimulation.FixedTicksPerSecond;
                int ticksNeeded = (int)((sim.MicrosecondsUntilNextBurstUse + fixedDeltaUs - 1L) / fixedDeltaUs);
                if (ticksNeeded > 1)
                {
                    sim.Tick(ticksNeeded - 1);
                    Assert.AreEqual(0UL, sim.ExtractBurst(), $"Click 1 tick early must still be blocked for {toolId}.");
                }

                sim.Tick(1);
                Assert.AreEqual(0L, sim.MicrosecondsUntilNextBurstUse, $"Cooldown should have expired for {toolId}.");
                ulong second = sim.ExtractBurst();
                Assert.Greater(second, 0UL, $"Burst after cooldown expiry must succeed for {toolId}.");
            }
        }

        [Test]
        public void ToolModes_HoldCannotBurstAndClickCannotContinuousExtract()
        {
            var sim = new GameSimulation();
            EquipOwnedUpTo(sim, ToolId.BareHands, bagIndex: 5);
            sim.SetToolActive(true);
            sim.RunForSeconds(3);
            Assert.AreEqual(0UL, sim.Economy.BagTotal, "Click tool must not extract via continuous ticks.");

            EquipOwnedUpTo(sim, ToolId.GemVac, bagIndex: 5);
            sim.SetToolActive(false);
            Assert.AreEqual(0UL, sim.ExtractBurst(), "Hold tool must not extract via ExtractBurst.");
            sim.RunForSeconds(2);
            Assert.AreEqual(0UL, sim.Economy.BagTotal, "Inactive hold tool must not extract.");
        }

        [Test]
        public void ContinuousExtraction_ReleasingToolResetsFractionalAccumulator()
        {
            var sim = new GameSimulation();
            EquipOwnedUpTo(sim, ToolId.GemVac, bagIndex: 5);

            // Pulse tool active for 1 tick (not enough for a whole gem if rate < 60/s? GemVac on Sapphire is 161*0.55 = 88.55/s -> 1.475/tick, so use Diamond where hardness diff = -1 -> 161*0.75 = 120.75/s).
            // Instead test on RedDiamond (hardness 11, GemVac power 4 -> diff -7 -> 15% = 24.15/s -> 0.4025 gems/tick).
            var clearVault = new GemCountSet();
            sim.Vault.ExtractInto(ChamberId.Vault, 1_000_000UL, clearVault);
            var clearStrongroom = new GemCountSet();
            sim.Vault.ExtractInto(ChamberId.Strongroom, 10_000_000UL, clearStrongroom);
            var clearHoardTop = new GemCountSet();
            sim.Vault.ExtractInto(ChamberId.Hoard, 90_000_000UL, clearHoardTop);
            sim.RestoreProgression(ChamberId.Hoard, 0, 0, 0, 0, 0, 0);

            // Each single active tick followed by an inactive tick resets the fractional 0.4025 accumulator -> 0 gems extracted.
            for (int i = 0; i < 20; i++)
            {
                sim.SetToolActive(true);
                sim.Tick(1);
                sim.SetToolActive(false);
                sim.Tick(1);
            }

            Assert.AreEqual(0UL, sim.Economy.BagTotal);

            // Holding continuously for 3 ticks accumulates 3 * 0.4025 = 1.2075 -> 1 gem.
            sim.SetToolActive(true);
            sim.Tick(3);
            Assert.AreEqual(1UL, sim.Economy.BagTotal);
        }

        [Test]
        public void Simulation_NegativeTickAndSecondsThrowAndZeroIsNoOp()
        {
            var sim = new GameSimulation();
            Assert.Throws<ArgumentOutOfRangeException>(() => sim.Tick(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => sim.RunForSeconds(-1));

            sim.Tick(0);
            sim.RunForSeconds(0);
            Assert.AreEqual(0L, sim.ElapsedMicroseconds);
            Assert.AreEqual(0UL, sim.LifetimeExtractedGems);
        }

        [Test]
        public void Fencing_MultiTypeBagPaysExactCentsAndUpdatesLedgersAtomically()
        {
            var economy = new PlayerEconomy();
            economy.RestoreProgress(10, Enumerable.Repeat(true, EconomyCatalog.ToolCount).ToArray(), ToolId.BareHands);
            economy.AddGemValueBasisPoints(GemTypeId.Ruby, 2_500); // 125%

            economy.BagCounts[GemTypeId.Sapphire] = 17UL;
            economy.BagCounts[GemTypeId.Emerald] = 9UL;
            economy.BagCounts[GemTypeId.Ruby] = 4UL;
            economy.BagCounts[GemTypeId.RedDiamond] = 2UL;

            long expectedSapphire = 17L * 1_000L;
            long expectedEmerald = 9L * 1_900L;
            long expectedRuby = 4L * 7_000L; // 5600 * 1.25
            long expectedRedDiamond = 2L * 2_772_000L;
            long expectedTotal = expectedSapphire + expectedEmerald + expectedRuby + expectedRedDiamond;

            SaleReceipt receipt = economy.FenceBag();

            Assert.AreEqual(4, receipt.Lines.Count);
            Assert.AreEqual(expectedTotal, receipt.TotalCents);
            Assert.AreEqual(expectedTotal, economy.WalletCents);
            Assert.AreEqual(expectedTotal, economy.LifetimeFencedCents);
            Assert.IsTrue(economy.BagCounts.IsEmpty);
            Assert.AreEqual(17UL, economy.FencedCounts[GemTypeId.Sapphire]);
            Assert.AreEqual(9UL, economy.FencedCounts[GemTypeId.Emerald]);
            Assert.AreEqual(4UL, economy.FencedCounts[GemTypeId.Ruby]);
            Assert.AreEqual(2UL, economy.FencedCounts[GemTypeId.RedDiamond]);

            // Fencing again while empty must be an exact no-op.
            SaleReceipt emptyReceipt = economy.FenceBag();
            Assert.AreEqual(0, emptyReceipt.Lines.Count);
            Assert.AreEqual(0L, emptyReceipt.TotalCents);
            Assert.AreEqual(expectedTotal, economy.WalletCents);
            Assert.AreEqual(expectedTotal, economy.LifetimeFencedCents);
        }

        [Test]
        public void Fencing_OverflowIsAtomicAndDoesNotMutateBagFencedOrWallet()
        {
            var economy = new PlayerEconomy();
            economy.RestoreWallet(long.MaxValue - 500L, long.MaxValue - 500L);
            economy.BagCounts[GemTypeId.Sapphire] = 2UL; // 2,000 cents -> overflows wallet & lifetime
            economy.BagCounts[GemTypeId.Emerald] = 1UL;  // 1,900 cents

            Assert.Throws<OverflowException>(() => economy.FenceBag());

            // State must be completely untouched on overflow.
            Assert.AreEqual(long.MaxValue - 500L, economy.WalletCents);
            Assert.AreEqual(long.MaxValue - 500L, economy.LifetimeFencedCents);
            Assert.AreEqual(2UL, economy.BagCounts[GemTypeId.Sapphire]);
            Assert.AreEqual(1UL, economy.BagCounts[GemTypeId.Emerald]);
            Assert.AreEqual(0UL, economy.FencedCounts[GemTypeId.Sapphire]);
            Assert.AreEqual(0UL, economy.FencedCounts[GemTypeId.Emerald]);
        }

        [Test]
        public void SequentialPurchases_ToolsEnforceExactOrderFundsAndNoDuplicates()
        {
            var economy = new PlayerEconomy();
            economy.RestoreWallet(10_000_000_000_000L, 0L);

            Assert.IsFalse(economy.CanPurchaseTool(ToolId.BareHands));
            Assert.IsFalse(economy.TryPurchaseTool(ToolId.BareHands));

            for (int nextIndex = 1; nextIndex < EconomyCatalog.ToolCount; nextIndex++)
            {
                // Attempting to skip ahead to any later tool must fail.
                for (int skipIndex = nextIndex + 1; skipIndex < EconomyCatalog.ToolCount; skipIndex++)
                {
                    var skippedTool = (ToolId)skipIndex;
                    Assert.IsFalse(economy.CanPurchaseTool(skippedTool));
                    Assert.IsFalse(economy.TryPurchaseTool(skippedTool));
                    Assert.IsFalse(economy.TryEquip(skippedTool));
                }

                var targetTool = (ToolId)nextIndex;
                ToolDefinition def = EconomyCatalog.GetTool(targetTool);

                if (economy.ReachedChamber < def.UnlockChamber)
                {
                    economy.RestoreWallet(def.PriceCents, 0L);
                    Assert.IsFalse(economy.CanPurchaseTool(targetTool), $"{targetTool} must remain locked before {def.UnlockChamber}.");
                    Assert.IsFalse(economy.TryPurchaseTool(targetTool));
                    economy.ReachedChamber = def.UnlockChamber;
                }

                // Insufficient by 1 cent must fail atomically.
                economy.RestoreWallet(def.PriceCents - 1L, 0L);
                ToolId equippedBefore = economy.EquippedTool;
                Assert.IsFalse(economy.CanPurchaseTool(targetTool));
                Assert.IsFalse(economy.TryPurchaseTool(targetTool));
                Assert.AreEqual(def.PriceCents - 1L, economy.WalletCents);
                Assert.AreEqual(equippedBefore, economy.EquippedTool);

                // Exact price succeeds, deducts exact cents, grants and equips tool.
                economy.RestoreWallet(def.PriceCents, 0L);
                Assert.IsTrue(economy.CanPurchaseTool(targetTool));
                Assert.IsTrue(economy.TryPurchaseTool(targetTool));
                Assert.AreEqual(0L, economy.WalletCents);
                Assert.IsTrue(economy.OwnsTool(targetTool));
                Assert.AreEqual(targetTool, economy.EquippedTool);

                // Repurchase must fail even with ample funds.
                economy.RestoreWallet(def.PriceCents * 2L, 0L);
                Assert.IsFalse(economy.TryPurchaseTool(targetTool));
                Assert.AreEqual(def.PriceCents * 2L, economy.WalletCents);
            }
        }

        [Test]
        public void SequentialPurchases_BagsEnforceExactFundsMonotonicCapacityAndMaxBound()
        {
            var economy = new PlayerEconomy();
            ulong previousCapacity = economy.BagCapacity;

            for (int expectedIndex = 1; expectedIndex < EconomyCatalog.BagCount; expectedIndex++)
            {
                BagDefinition def = EconomyCatalog.GetBag(expectedIndex);

                economy.RestoreWallet(def.PriceCents - 1L, 0L);
                Assert.IsFalse(economy.CanPurchaseNextBag());
                Assert.IsFalse(economy.TryPurchaseNextBag());
                Assert.AreEqual(expectedIndex - 1, economy.BagIndex);
                Assert.AreEqual(def.PriceCents - 1L, economy.WalletCents);

                economy.RestoreWallet(def.PriceCents, 0L);
                Assert.IsTrue(economy.CanPurchaseNextBag());
                Assert.IsTrue(economy.TryPurchaseNextBag());
                Assert.AreEqual(expectedIndex, economy.BagIndex);
                Assert.AreEqual(0L, economy.WalletCents);
                Assert.Greater(economy.BagCapacity, previousCapacity, $"Bag {expectedIndex} capacity must strictly increase.");
                previousCapacity = economy.BagCapacity;
            }

            // At max bag index (44), no further purchase is possible even with max wallet.
            economy.RestoreWallet(long.MaxValue, 0L);
            Assert.IsFalse(economy.CanPurchaseNextBag());
            Assert.IsFalse(economy.TryPurchaseNextBag());
            Assert.AreEqual(EconomyCatalog.BagCount - 1, economy.BagIndex);
            Assert.AreEqual(long.MaxValue, economy.WalletCents);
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
