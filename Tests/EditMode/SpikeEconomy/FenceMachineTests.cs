using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class FenceMachineTests
    {
        [Test]
        public void LoadBagEmptiesBagAndProcessingDepositsEachBatch()
        {
            var machine = new FenceMachine(GemPriceBook.CreateBase(), 10L);
            var wallet = new Wallet();
            var bag = new LootBag(25L);
            bag.Add(GemType.Sapphire, 15L);
            bag.Add(GemType.Emerald, 10L);

            FenceIntake intake = machine.LoadBag(bag);
            Assert.AreEqual(25L, intake.GemCount);
            Assert.AreEqual(Money.FromWholeDollars(350L), intake.QuotedValue);
            Assert.AreEqual(3, intake.BatchCount);
            Assert.AreEqual(2, intake.LedgerLines.Count);
            Assert.AreEqual(GemType.Sapphire, intake.LedgerLines[0].GemType);
            Assert.AreEqual(15L, intake.LedgerLines[0].Count);
            Assert.AreEqual(GemType.Emerald, intake.LedgerLines[1].GemType);
            Assert.AreEqual(10L, intake.LedgerLines[1].Count);
            Assert.IsTrue(bag.IsEmpty);
            Assert.AreEqual(25L, machine.PendingGemCount);
            Assert.AreEqual(3, machine.GetPendingBatches().Count);

            FenceBatchSettlement first;
            Assert.IsTrue(machine.TryProcessNextBatch(wallet, out first));
            Assert.AreEqual(Money.FromWholeDollars(100L), first.Batch.Subtotal);
            Assert.AreEqual(Money.FromWholeDollars(100L), wallet.Balance);

            FenceBatchSettlement second;
            Assert.IsTrue(machine.TryProcessNextBatch(wallet, out second));
            Assert.AreEqual(Money.FromWholeDollars(150L), second.Batch.Subtotal);
            Assert.AreEqual(2, second.Batch.Lines.Count);

            FenceSettlementSummary remainder = machine.ProcessAll(wallet);
            Assert.AreEqual(1, remainder.BatchesProcessed);
            Assert.AreEqual(5L, remainder.GemsFenced);
            Assert.AreEqual(Money.FromWholeDollars(100L), remainder.ValueFenced);
            Assert.AreEqual(Money.FromWholeDollars(350L), wallet.Balance);
            Assert.AreEqual(25L, machine.LifetimeGemsFenced);
            Assert.AreEqual(Money.FromWholeDollars(350L), machine.LifetimeMoneyFenced);
            Assert.IsFalse(machine.HasPendingBatches);
        }

        [Test]
        public void SnapshotRestorePreservesPendingBatchesAndGlobalSequenceNumbers()
        {
            var machine = new FenceMachine(GemPriceBook.CreateBase(), 10L);
            var wallet = new Wallet();
            var firstBag = new LootBag(10L);
            firstBag.Add(GemType.Sapphire, 10L);
            machine.LoadBag(firstBag);

            FenceBatchSettlement first;
            Assert.IsTrue(machine.TryProcessNextBatch(wallet, out first));
            Assert.AreEqual(0, first.Batch.SequenceNumber);

            var secondBag = new LootBag(10L);
            secondBag.Add(GemType.Emerald, 10L);
            machine.LoadBag(secondBag);

            FenceMachineSnapshot snapshot = machine.CreateSnapshot();
            FenceMachine restored = FenceMachine.Restore(snapshot, GemPriceBook.CreateBase());
            Assert.AreEqual(machine.PendingBatchCount, restored.PendingBatchCount);
            Assert.AreEqual(machine.PendingGemCount, restored.PendingGemCount);
            Assert.AreEqual(machine.LifetimeGemsFenced, restored.LifetimeGemsFenced);

            FenceBatchSettlement pending;
            Assert.IsTrue(restored.TryProcessNextBatch(wallet, out pending));
            Assert.AreEqual(1, pending.Batch.SequenceNumber);
            Assert.AreEqual(Money.FromWholeDollars(200L), pending.Batch.Subtotal);
        }

        [Test]
        public void EmptyBagIntakeDoesNotCreateBatchesOrWalletChanges()
        {
            var machine = new FenceMachine(GemPriceBook.CreateBase(), 10L);
            var wallet = new Wallet();
            FenceIntake intake = machine.LoadBag(new LootBag(30L));

            Assert.AreEqual(0L, intake.GemCount);
            Assert.AreEqual(Money.Zero, intake.QuotedValue);
            Assert.AreEqual(0, intake.BatchCount);
            Assert.IsFalse(machine.HasPendingBatches);

            FenceBatchSettlement settlement;
            Assert.IsFalse(machine.TryProcessNextBatch(wallet, out settlement));
            Assert.IsNull(settlement);
            Assert.AreEqual(Money.Zero, wallet.Balance);
        }
    }
}
