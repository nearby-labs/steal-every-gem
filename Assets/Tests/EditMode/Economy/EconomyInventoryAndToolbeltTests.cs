#nullable enable

using System;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Tests.Economy
{
    public sealed class EconomyInventoryAndToolbeltTests : EconomyTestFixture
    {
        [Test]
        public void Bag_AddIsPartialAtCapacityAndPublishesExactDeltas()
        {
            int filledEvents = 0;
            int contentEvents = 0;
            long lastUsed = 0L;
            Events.Subscribe<BagFilledEvent>(_ => filledEvents++);
            Events.Subscribe<BagContentsChangedEvent>(e =>
            {
                contentEvents++;
                lastUsed = e.UsedCapacity;
            });

            IInventoryBag bag = Inventory.GetOrCreateBag(0, 30L);
            GemTransferResult first = bag.Add(new GemStack(GemId.Sapphire, 25L), BagChangeReason.ExcavationDeposit);
            GemTransferResult second = bag.Add(new GemStack(GemId.Emerald, 10L), BagChangeReason.ExcavationDeposit);

            Assert.IsTrue(first.FullyTransferred);
            Assert.AreEqual(5L, second.Transferred);
            Assert.AreEqual(5L, second.Rejected);
            Assert.AreEqual(30L, bag.UsedCapacity);
            Assert.AreEqual(0L, bag.FreeCapacity);
            Assert.IsTrue(bag.IsFull);
            Assert.AreEqual(1, filledEvents);
            Assert.AreEqual(2, contentEvents);
            Assert.AreEqual(30L, lastUsed);
            Assert.AreEqual(2, bag.Contents.Count);
            Assert.AreEqual(GemId.Sapphire, bag.Contents[0].Gem);
            Assert.AreEqual(GemId.Emerald, bag.Contents[1].Gem);
        }

        [Test]
        public void Bag_RemoveIsPartialAndEmptyReturnsCanonicalComposition()
        {
            int emptiedEvents = 0;
            Events.Subscribe<BagEmptiedEvent>(_ => emptiedEvents++);

            IInventoryBag bag = Inventory.GetOrCreateBag(1, 100L);
            bag.Add(new GemStack(GemId.Emerald, 8L), BagChangeReason.ExcavationDeposit);
            bag.Add(new GemStack(GemId.Sapphire, 12L), BagChangeReason.ExcavationDeposit);

            GemTransferResult removed = bag.Remove(new GemStack(GemId.Sapphire, 20L), BagChangeReason.FenceWithdrawal);
            Assert.AreEqual(12L, removed.Transferred);
            Assert.AreEqual(8L, removed.Rejected);
            Assert.AreEqual(8L, bag.UsedCapacity);

            bag.Add(new GemStack(GemId.Sapphire, 3L), BagChangeReason.ExcavationDeposit);
            GemStack[] emptied = bag.Empty(BagChangeReason.MachineTransfer);
            Assert.AreEqual(2, emptied.Length);
            Assert.AreEqual(GemId.Sapphire, emptied[0].Gem);
            Assert.AreEqual(3L, emptied[0].Count);
            Assert.AreEqual(GemId.Emerald, emptied[1].Gem);
            Assert.AreEqual(8L, emptied[1].Count);
            Assert.AreEqual(0L, bag.UsedCapacity);
            Assert.AreEqual(1, emptiedEvents);
        }

        [Test]
        public void Bag_CapacityCannotDropBelowCarriedCount()
        {
            IInventoryBag bag = Inventory.GetOrCreateBag(0, 30L);
            bag.Add(new GemStack(GemId.Sapphire, 20L), BagChangeReason.ExcavationDeposit);
            Assert.Throws<InvalidOperationException>(() => bag.SetCapacity(19L));
            Assert.AreEqual(30L, bag.Capacity);
            bag.SetCapacity(20L);
            Assert.IsTrue(bag.IsFull);
        }

        [Test]
        public void InventorySnapshot_RoundTripsAndRejectsInvalidRestoreAtomically()
        {
            IInventoryBag bag = Inventory.GetOrCreateBag(2, 30L);
            bag.Add(new GemStack(GemId.Ruby, 7L), BagChangeReason.ExcavationDeposit);
            bag.Add(new GemStack(GemId.Sapphire, 5L), BagChangeReason.ExcavationDeposit);
            InventoryServiceSnapshot snapshot = Inventory.CaptureState();

            Inventory.RestoreState(snapshot);
            IInventoryBag restored;
            Assert.IsTrue(Inventory.TryGetBag(2, out restored));
            Assert.AreEqual(30L, restored.Capacity);
            Assert.AreEqual(12L, restored.UsedCapacity);
            Assert.AreEqual(2, restored.Contents.Count);
            Assert.AreEqual(GemId.Sapphire, restored.Contents[0].Gem);
            Assert.AreEqual(GemId.Ruby, restored.Contents[1].Gem);

            var invalid = new InventoryServiceSnapshot
            {
                Bags = new[]
                {
                    new InventoryBagSnapshot
                    {
                        PlayerIndex = 2,
                        Capacity = 2L,
                        Contents = new[] { new GemStack(GemId.Sapphire, 3L) }
                    }
                }
            };
            Assert.Throws<InvalidOperationException>(() => Inventory.RestoreState(invalid));
            Assert.IsTrue(Inventory.TryGetBag(2, out restored));
            Assert.AreEqual(12L, restored.UsedCapacity);
        }

        [Test]
        public void Toolbelt_UnlockSelectAndSnapshotRoundTripAreExact()
        {
            int unlockEvents = 0;
            int activeEvents = 0;
            Events.Subscribe<StealEveryGem.Economy.ToolUnlockedEvent>(_ => unlockEvents++);
            Events.Subscribe<ActiveToolChangedEvent>(_ => activeEvents++);

            IPlayerToolbelt belt = Toolbelts.GetOrCreateToolbelt(0);
            Assert.IsTrue(belt.IsToolUnlocked(ToolId.BareHands));
            Assert.IsFalse(belt.TrySelectTool(ToolId.Suitcase));

            belt.UnlockTool(ToolId.Suitcase);
            Assert.IsTrue(belt.TrySelectTool(ToolId.Suitcase));
            Assert.IsTrue(belt.TrySelectTool(ToolId.Suitcase));
            Assert.AreEqual(1, unlockEvents);
            Assert.AreEqual(1, activeEvents);

            PlayerToolbeltSnapshot snapshot = belt.CaptureState();
            var replacement = new StealEveryGem.Economy.EconomyPlayerToolbelt(0, Events);
            replacement.RestoreState(snapshot);
            Assert.AreEqual(ToolId.Suitcase, replacement.ActiveTool);
            Assert.IsTrue(replacement.IsToolUnlocked(ToolId.Suitcase));
            Assert.IsTrue(replacement.IsToolUnlocked(ToolId.BareHands));
        }
    }
}
