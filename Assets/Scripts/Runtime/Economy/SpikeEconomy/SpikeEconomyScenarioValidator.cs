using System;
using System.Collections.Generic;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public static class SpikeEconomyScenarioValidator
    {
        public static EconomyScenarioReport RunOpeningLoop()
        {
            var steps = new List<string>();
            try
            {
                var session = new EconomySession();
                Check(session.Wallet.Balance == Money.Zero, "new wallet starts empty");
                Check(session.Bag.Capacity == 30L, "starting bag capacity is 30");
                steps.Add("wallet $0, bag 0/30");

                long accepted = session.DepositCollectedGems(GemType.Sapphire, 30L);
                Check(accepted == 30L && session.Bag.IsFull, "starting bag fills with 30 sapphire");
                steps.Add("collected SAPPHIRE x30");

                FenceIntake intake = session.LoadBagIntoFence();
                Check(intake.GemCount == 30L, "fence intake count matches bag contents");
                Check(intake.QuotedValue == Money.FromWholeDollars(300L), "sapphire intake quotes $300");
                Check(intake.BatchCount == 1, "small intake forms one fence batch");
                steps.Add("fence intake quoted $300 in 1 batch");

                FenceSettlementSummary settlement = session.ProcessAllFenceBatches();
                Check(settlement.GemsFenced == 30L, "all intake gems are fenced");
                Check(session.Wallet.Balance == Money.FromWholeDollars(300L), "wallet receives fence proceeds");
                Check(session.LifetimeGemsFenced == 30L, "lifetime fencing counter advances");
                steps.Add("fenced first bag for $300");

                string firstUpgradeId = SpikeEconomyTuning.CreateBagItemId(1);
                MarketItemState state = session.EvaluateMarketItem(firstUpgradeId);
                Check(state.Status == MarketPurchaseStatus.Available, "first bag upgrade unlocks after first sale");
                MarketPurchaseResult purchase = session.TryPurchase(firstUpgradeId);
                Check(purchase.Succeeded, "first bag upgrade purchase succeeds");
                Check(session.Bag.Capacity == 38L, "first upgraded bag capacity is 38");
                Check(session.Wallet.Balance == Money.FromWholeDollars(50L), "purchase price leaves $50");
                steps.Add("bought Belt Pouch: wallet $50, capacity 38");

                session.DepositCollectedGems(new[]
                {
                    new GemStack(GemType.Emerald, 5L),
                    new GemStack(GemType.Sapphire, 10L)
                });
                Check(session.Bag.TotalCount == 15L, "mixed inventory fills upgraded bag");
                Check(session.Bag.GetCount(GemType.Sapphire) == 10L, "bag tracks sapphire composition");
                Check(session.Bag.GetCount(GemType.Emerald) == 5L, "bag tracks emerald composition");
                steps.Add("mixed inventory composition is exact");

                EconomySession restored = EconomySession.Restore(session.CreateSnapshot());
                Check(restored.Wallet.Balance == session.Wallet.Balance, "snapshot restores wallet");
                Check(restored.Bag.TotalCount == session.Bag.TotalCount, "snapshot restores bag count");
                Check(restored.CurrentBagItem.Id == session.CurrentBagItem.Id, "snapshot restores bag tier");
                steps.Add("snapshot restore round-trips opening economy state");

                return new EconomyScenarioReport(true, steps);
            }
            catch (Exception exception)
            {
                steps.Add("FAIL: " + exception.Message);
                return new EconomyScenarioReport(false, steps);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException("Economy scenario check failed: " + message);
            }
        }
    }
}
