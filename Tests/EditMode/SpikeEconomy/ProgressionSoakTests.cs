using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class ProgressionSoakTests
    {
        [Test]
        [Timeout(10000)]
        public void UniformLayerFillCanMechanicallyCompleteFullToolAndBagTrackWithinExactGemBudget()
        {
            var session = new EconomySession();
            int safety = 10000;

            while (safety-- > 0 && session.LifetimeGemsFenced < 111000000L)
            {
                long chamberStart;
                long chamberEnd;
                int gemOffset;
                if (session.HighestChamber == VaultChamber.Vault)
                {
                    chamberStart = 0L;
                    chamberEnd = 1000000L;
                    gemOffset = 0;
                }
                else if (session.HighestChamber == VaultChamber.Strongroom)
                {
                    chamberStart = 1000000L;
                    chamberEnd = 11000000L;
                    gemOffset = 5;
                }
                else
                {
                    chamberStart = 11000000L;
                    chamberEnd = 111000000L;
                    gemOffset = 10;
                }

                long chamberSize = chamberEnd - chamberStart;
                long layerSize = chamberSize / 5L;
                long inChamber = session.LifetimeGemsFenced - chamberStart;
                int layer = (int)System.Math.Min(4L, inChamber / layerSize);
                long layerEnd = layer == 4 ? chamberEnd : chamberStart + ((layer + 1L) * layerSize);
                var gemType = (GemType)(gemOffset + layer);
                long chunk = System.Math.Min(session.Bag.RemainingCapacity, layerEnd - session.LifetimeGemsFenced);

                session.DepositCollectedGems(gemType, chunk);
                session.LoadBagIntoFence();
                session.ProcessAllFenceBatches();

                if (session.LifetimeGemsFenced >= 1000000L && session.HighestChamber == VaultChamber.Vault)
                {
                    session.SetHighestChamber(VaultChamber.Strongroom);
                }

                if (session.LifetimeGemsFenced >= 11000000L && session.HighestChamber == VaultChamber.Strongroom)
                {
                    session.SetHighestChamber(VaultChamber.Hoard);
                }

                PurchaseEverythingAvailable(session);
            }

            Assert.Greater(safety, 0, "Uniform progression soak exhausted its safety iteration limit.");
            Assert.AreEqual(111000000L, session.LifetimeGemsFenced);
            Assert.AreEqual(53, session.CreateSortedOwnedItemArray().Length);
            Assert.AreEqual(Money.FromWholeDollars(787867000000L), session.Wallet.LifetimeEarned);
            Assert.AreEqual(Money.FromWholeDollars(268847876490L), session.Wallet.LifetimeSpent);
            Assert.AreEqual(Money.FromWholeDollars(519019123510L), session.Wallet.Balance);
            Assert.AreEqual(SpikeEconomyTuning.CreateBagItemId(43), session.CurrentBagItem.Id);
            Assert.AreEqual("tool.laser_pointer", session.ActiveTool.Id);
        }

        [Test]
        [Timeout(10000)]
        public void RichestPossibleFillCanMechanicallyCompleteFullToolAndBagTrack()
        {
            var session = new EconomySession();
            int trips = 0;
            int safety = 10000;

            while (safety-- > 0 && session.LifetimeGemsFenced < 111000000L)
            {
                long chamberEnd;
                GemType richestGem;
                if (session.HighestChamber == VaultChamber.Vault)
                {
                    chamberEnd = 1000000L;
                    richestGem = GemType.Diamond;
                }
                else if (session.HighestChamber == VaultChamber.Strongroom)
                {
                    chamberEnd = 11000000L;
                    richestGem = GemType.Alexandrite;
                }
                else
                {
                    chamberEnd = 111000000L;
                    richestGem = GemType.RedDiamond;
                }

                long remainingInChamber = chamberEnd - session.LifetimeGemsFenced;
                long chunk = System.Math.Min(session.Bag.RemainingCapacity, remainingInChamber);
                if (chunk > 0L)
                {
                    session.DepositCollectedGems(richestGem, chunk);
                    session.LoadBagIntoFence();
                    session.ProcessAllFenceBatches();
                    trips++;
                }

                if (session.LifetimeGemsFenced >= 1000000L && session.HighestChamber == VaultChamber.Vault)
                {
                    session.SetHighestChamber(VaultChamber.Strongroom);
                }

                if (session.LifetimeGemsFenced >= 11000000L && session.HighestChamber == VaultChamber.Strongroom)
                {
                    session.SetHighestChamber(VaultChamber.Hoard);
                }

                PurchaseEverythingAvailable(session);
            }

            Assert.Greater(safety, 0, "Progression soak exhausted its safety iteration limit.");
            Assert.AreEqual(111000000L, session.LifetimeGemsFenced);
            Assert.AreEqual(53, session.CreateSortedOwnedItemArray().Length, "Expected all nine tools and all 44 bags to be owned.");
            Assert.AreEqual(SpikeEconomyTuning.CreateBagItemId(43), session.CurrentBagItem.Id);
            Assert.AreEqual(1000000L, session.Bag.Capacity);
            Assert.AreEqual("tool.laser_pointer", session.ActiveTool.Id);
            Assert.GreaterOrEqual(session.Wallet.Balance.Cents, 0L);
            Assert.Less(trips, 1000, "Richest-fill upper-bound soak should complete in a bounded number of carry trips.");
        }

        private static void PurchaseEverythingAvailable(EconomySession session)
        {
            bool purchased = true;
            while (purchased)
            {
                purchased = false;
                foreach (MarketItemDefinition item in session.Catalog.Items)
                {
                    if (session.EvaluateMarketItem(item.Id).Status == MarketPurchaseStatus.Available)
                    {
                        Assert.IsTrue(session.TryPurchase(item.Id).Succeeded, "Purchase should succeed after evaluation: " + item.Id);
                        purchased = true;
                    }
                }
            }
        }
    }
}
