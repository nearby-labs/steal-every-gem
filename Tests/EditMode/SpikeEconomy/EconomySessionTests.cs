using System.Linq;
using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class EconomySessionTests
    {
        [Test]
        public void InitialStateMatchesConfirmedOpeningNumbers()
        {
            var session = new EconomySession();

            Assert.AreEqual(Money.Zero, session.Wallet.Balance);
            Assert.AreEqual(30L, session.Bag.Capacity);
            Assert.AreEqual(0L, session.Bag.TotalCount);
            Assert.AreEqual(SpikeEconomyTuning.HandsToolId, session.ActiveTool.Id);
            Assert.AreEqual(VaultChamber.Vault, session.HighestChamber);
            Assert.AreEqual(0L, session.LifetimeGemsFenced);
        }

        [Test]
        public void OpeningLoopValidatorPasses()
        {
            EconomyScenarioReport report = SpikeEconomyScenarioValidator.RunOpeningLoop();
            Assert.IsTrue(report.Success, string.Join("\n", report.Steps.ToArray()));
        }

        [Test]
        public void FirstBagUpgradeUnlocksAfterFencingFirstFullStartingBag()
        {
            var session = new EconomySession();
            string firstUpgradeId = SpikeEconomyTuning.CreateBagItemId(1);

            Assert.AreEqual(MarketPurchaseStatus.Locked, session.EvaluateMarketItem(firstUpgradeId).Status);

            session.DepositCollectedGems(GemType.Sapphire, 30L);
            session.LoadBagIntoFence();
            session.ProcessAllFenceBatches();

            MarketItemState state = session.EvaluateMarketItem(firstUpgradeId);
            Assert.AreEqual(MarketPurchaseStatus.Available, state.Status);

            MarketPurchaseResult purchase = session.TryPurchase(firstUpgradeId);
            Assert.IsTrue(purchase.Succeeded);
            Assert.AreEqual(38L, session.Bag.Capacity);
            Assert.AreEqual(Money.FromWholeDollars(50L), session.Wallet.Balance);
        }

        [Test]
        public void BagUpgradePreservesMixedInventoryComposition()
        {
            var session = new EconomySession();
            session.DepositCollectedGems(GemType.Sapphire, 30L);
            session.LoadBagIntoFence();
            session.ProcessAllFenceBatches();
            Assert.IsTrue(session.TryPurchase(SpikeEconomyTuning.CreateBagItemId(1)).Succeeded);

            session.DepositCollectedGems(GemType.Sapphire, 10L);
            session.DepositCollectedGems(GemType.Emerald, 5L);
            session.Wallet.Deposit(Money.FromWholeDollars(400L));

            Assert.IsTrue(session.TryPurchase(SpikeEconomyTuning.CreateBagItemId(2)).Succeeded);
            Assert.AreEqual(49L, session.Bag.Capacity);
            Assert.AreEqual(10L, session.Bag.GetCount(GemType.Sapphire));
            Assert.AreEqual(5L, session.Bag.GetCount(GemType.Emerald));
            Assert.AreEqual(15L, session.Bag.TotalCount);
        }

        [Test]
        public void ToolPurchasesAutoEquipAndRespectSequentialUnlocks()
        {
            var session = new EconomySession();
            session.Wallet.Deposit(Money.FromWholeDollars(200000L));

            Assert.IsTrue(session.TryPurchase("tool.bucket").Succeeded);
            Assert.AreEqual("tool.bucket", session.ActiveTool.Id);

            Assert.IsTrue(session.TryPurchase("tool.suitcase").Succeeded);
            Assert.AreEqual("tool.suitcase", session.ActiveTool.Id);

            MarketItemState gemVac = session.EvaluateMarketItem("tool.gem_vac");
            Assert.AreEqual(MarketPurchaseStatus.Locked, gemVac.Status);
            Assert.IsTrue(gemVac.MissingConditions.Any(condition =>
                condition.ConditionType == MarketUnlockConditionType.LifetimeGemsFencedAtLeast &&
                condition.RequiredCount == 5000L));

            Assert.IsTrue(session.TryEquipTool("tool.bucket"));
            Assert.AreEqual("tool.bucket", session.ActiveTool.Id);
            Assert.IsFalse(session.TryEquipTool("tool.gem_vac"));
        }

        [Test]
        public void LaserPointerIsLockedUntilHoardEvenWhenToolChainAndMoneyAreReady()
        {
            EconomySession strongroomSession = CreateLateToolSession(VaultChamber.Strongroom);
            MarketItemState locked = strongroomSession.EvaluateMarketItem("tool.laser_pointer");
            Assert.AreEqual(MarketPurchaseStatus.Locked, locked.Status);
            Assert.IsTrue(locked.MissingConditions.Any(condition =>
                condition.ConditionType == MarketUnlockConditionType.HighestChamberAtLeast &&
                condition.RequiredChamber == VaultChamber.Hoard));

            EconomySession hoardSession = CreateLateToolSession(VaultChamber.Hoard);
            MarketPurchaseResult purchase = hoardSession.TryPurchase("tool.laser_pointer");
            Assert.IsTrue(purchase.Succeeded);
            Assert.AreEqual("tool.laser_pointer", hoardSession.ActiveTool.Id);
            Assert.AreEqual(Money.FromWholeDollars(200000000L), hoardSession.Wallet.Balance);
        }

        [Test]
        public void SnapshotRestorePreservesWalletBagCompositionOwnedItemsAndPendingFenceBatches()
        {
            var session = new EconomySession(BlackMarketCatalog.CreateDefault(), GemPriceBook.CreateBase(), 10L);
            session.DepositCollectedGems(GemType.Sapphire, 30L);
            session.LoadBagIntoFence();
            session.ProcessAllFenceBatches();
            Assert.IsTrue(session.TryPurchase(SpikeEconomyTuning.CreateBagItemId(1)).Succeeded);

            session.DepositCollectedGems(GemType.Emerald, 5L);
            session.DepositCollectedGems(GemType.Sapphire, 7L);
            session.LoadBagIntoFence();
            FenceBatchSettlement first;
            Assert.IsTrue(session.TryProcessNextFenceBatch(out first));

            EconomySessionSnapshot snapshot = session.CreateSnapshot();
            EconomySession restored = EconomySession.Restore(snapshot);

            AssertSnapshotsEquivalent(snapshot, restored.CreateSnapshot());
            Assert.AreEqual(session.Wallet.Balance, restored.Wallet.Balance);
            Assert.AreEqual(session.Bag.TotalCount, restored.Bag.TotalCount);
            Assert.AreEqual(session.PendingFenceBatchCount, restored.PendingFenceBatchCount);
            Assert.AreEqual(session.PendingFenceGemCount, restored.PendingFenceGemCount);
        }

        [Test]
        public void RepeatedOpeningLoopProducesIdenticalSnapshots()
        {
            EconomySession first = RunSmallDeterministicSequence();
            EconomySession second = RunSmallDeterministicSequence();
            AssertSnapshotsEquivalent(first.CreateSnapshot(), second.CreateSnapshot());
        }

        private static EconomySession RunSmallDeterministicSequence()
        {
            var session = new EconomySession(BlackMarketCatalog.CreateDefault(), GemPriceBook.CreateBase(), 10L);
            session.DepositCollectedGems(GemType.Sapphire, 30L);
            session.LoadBagIntoFence();
            session.ProcessAllFenceBatches();
            session.TryPurchase(SpikeEconomyTuning.CreateBagItemId(1));
            session.DepositCollectedGems(GemType.Emerald, 5L);
            session.DepositCollectedGems(GemType.Sapphire, 2L);
            return session;
        }

        private static EconomySession CreateLateToolSession(VaultChamber chamber)
        {
            var source = new EconomySession();
            EconomySessionSnapshot snapshot = source.CreateSnapshot();
            string[] toolIds = SpikeEconomyTuning.CreateToolDefinitions()
                .Take(8)
                .Select(tool => tool.Id)
                .Concat(new[] { SpikeEconomyTuning.StartingBagItemId })
                .ToArray();

            snapshot.OwnedItemIds = toolIds;
            snapshot.ActiveToolId = "tool.tube_lance";
            snapshot.HighestChamber = (int)chamber;
            snapshot.Wallet.BalanceCents = Money.FromWholeDollars(3000000000L).Cents;
            snapshot.Wallet.LifetimeEarnedCents = snapshot.Wallet.BalanceCents;
            snapshot.Fence.LifetimeGemsFenced = 11000000L;
            snapshot.Fence.LifetimeMoneyFencedCents = snapshot.Wallet.BalanceCents;
            return EconomySession.Restore(snapshot);
        }

        private static void AssertSnapshotsEquivalent(EconomySessionSnapshot expected, EconomySessionSnapshot actual)
        {
            Assert.AreEqual(expected.Wallet.BalanceCents, actual.Wallet.BalanceCents);
            Assert.AreEqual(expected.Wallet.LifetimeEarnedCents, actual.Wallet.LifetimeEarnedCents);
            Assert.AreEqual(expected.Wallet.LifetimeSpentCents, actual.Wallet.LifetimeSpentCents);
            CollectionAssert.AreEqual(expected.OwnedItemIds, actual.OwnedItemIds);
            Assert.AreEqual(expected.ActiveToolId, actual.ActiveToolId);
            Assert.AreEqual(expected.CurrentBagItemId, actual.CurrentBagItemId);
            Assert.AreEqual(expected.HighestChamber, actual.HighestChamber);
            Assert.AreEqual(expected.BagCapacity, actual.BagCapacity);
            CollectionAssert.AreEqual(expected.BagCounts, actual.BagCounts);
            Assert.AreEqual(expected.Fence.BatchCapacity, actual.Fence.BatchCapacity);
            Assert.AreEqual(expected.Fence.NextBatchSequenceNumber, actual.Fence.NextBatchSequenceNumber);
            Assert.AreEqual(expected.Fence.LifetimeGemsFenced, actual.Fence.LifetimeGemsFenced);
            Assert.AreEqual(expected.Fence.LifetimeMoneyFencedCents, actual.Fence.LifetimeMoneyFencedCents);
            Assert.AreEqual(expected.Fence.PendingBatches.Length, actual.Fence.PendingBatches.Length);
            for (int i = 0; i < expected.Fence.PendingBatches.Length; i++)
            {
                Assert.AreEqual(expected.Fence.PendingBatches[i].SequenceNumber, actual.Fence.PendingBatches[i].SequenceNumber);
                Assert.AreEqual(expected.Fence.PendingBatches[i].Lines.Length, actual.Fence.PendingBatches[i].Lines.Length);
                for (int lineIndex = 0; lineIndex < expected.Fence.PendingBatches[i].Lines.Length; lineIndex++)
                {
                    Assert.AreEqual(expected.Fence.PendingBatches[i].Lines[lineIndex].GemType, actual.Fence.PendingBatches[i].Lines[lineIndex].GemType);
                    Assert.AreEqual(expected.Fence.PendingBatches[i].Lines[lineIndex].Count, actual.Fence.PendingBatches[i].Lines[lineIndex].Count);
                    Assert.AreEqual(expected.Fence.PendingBatches[i].Lines[lineIndex].UnitPriceCents, actual.Fence.PendingBatches[i].Lines[lineIndex].UnitPriceCents);
                }
            }
        }
    }
}
