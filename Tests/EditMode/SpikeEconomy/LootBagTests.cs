using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class LootBagTests
    {
        [Test]
        public void AddCapsAtCapacityAndReturnsAcceptedCount()
        {
            var bag = new LootBag(10L);
            Assert.AreEqual(7L, bag.Add(GemType.Sapphire, 7L));
            Assert.AreEqual(3L, bag.Add(GemType.Emerald, 5L));

            Assert.IsTrue(bag.IsFull);
            Assert.AreEqual(0L, bag.RemainingCapacity);
            Assert.AreEqual(7L, bag.GetCount(GemType.Sapphire));
            Assert.AreEqual(3L, bag.GetCount(GemType.Emerald));
            Assert.AreEqual(1000, bag.FillPermille);
        }

        [Test]
        public void CompositionIsExactAndUsesGemProgressionOrder()
        {
            var bag = new LootBag(20L);
            bag.Add(GemType.Ruby, 4L);
            bag.Add(GemType.Sapphire, 6L);
            bag.Add(GemType.Emerald, 5L);

            GemStack[] composition = bag.GetComposition().ToArray();
            CollectionAssert.AreEqual(
                new[] { GemType.Sapphire, GemType.Emerald, GemType.Ruby },
                composition.Select(stack => stack.GemType).ToArray());
            CollectionAssert.AreEqual(
                new[] { 6L, 5L, 4L },
                composition.Select(stack => stack.Count).ToArray());
        }

        [Test]
        public void CompositionSlicesProvideDeterministicCapacityPermilleForSegmentedMeter()
        {
            var bag = new LootBag(10L);
            bag.Add(GemType.Emerald, 3L);
            bag.Add(GemType.Sapphire, 2L);

            BagCompositionSlice[] slices = bag.GetCompositionSlices().ToArray();
            Assert.AreEqual(2, slices.Length);
            Assert.AreEqual(GemType.Sapphire, slices[0].GemType);
            Assert.AreEqual(200, slices[0].CapacityPermille);
            Assert.AreEqual(GemType.Emerald, slices[1].GemType);
            Assert.AreEqual(300, slices[1].CapacityPermille);
            Assert.AreEqual(500, bag.FillPermille);
        }

        [Test]
        public void RemoveAllReturnsContentsAndLeavesBagEmpty()
        {
            var bag = new LootBag(10L);
            bag.Add(GemType.Sapphire, 4L);
            bag.Add(GemType.Diamond, 2L);

            IReadOnlyList<GemStack> removed = bag.RemoveAll();
            Assert.AreEqual(2, removed.Count);
            Assert.IsTrue(bag.IsEmpty);
            Assert.AreEqual(0L, bag.TotalCount);
            Assert.AreEqual(0L, bag.GetCount(GemType.Sapphire));
        }

        [Test]
        public void RestoreRejectsNegativeOrOvercapacityContents()
        {
            var negative = new long[GemCatalog.GemTypeCount];
            negative[0] = -1L;
            Assert.Throws<ArgumentOutOfRangeException>(() => LootBag.Restore(10L, negative));

            var overCapacity = new long[GemCatalog.GemTypeCount];
            overCapacity[0] = 11L;
            Assert.Throws<ArgumentException>(() => LootBag.Restore(10L, overCapacity));
        }
    }
}
