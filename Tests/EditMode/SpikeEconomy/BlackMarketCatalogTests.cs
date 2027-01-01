using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class BlackMarketCatalogTests
    {
        [Test]
        public void DefaultCatalogContainsNineToolsAndFortyFourBagsWithUniqueIds()
        {
            BlackMarketCatalog catalog = BlackMarketCatalog.CreateDefault();
            Assert.AreEqual(9, catalog.Items.Count(item => item.Category == MarketCategory.Tool));
            Assert.AreEqual(44, catalog.Items.Count(item => item.Category == MarketCategory.Bag));

            var ids = new HashSet<string>();
            foreach (MarketItemDefinition item in catalog.Items)
            {
                Assert.IsTrue(ids.Add(item.Id), "Duplicate catalog id: " + item.Id);
            }
        }

        [Test]
        public void ToolPricesMatchConfirmedStartingTuningAnchors()
        {
            BlackMarketCatalog catalog = BlackMarketCatalog.CreateDefault();
            Assert.AreEqual(Money.FromWholeDollars(4000L), catalog.GetRequiredItem("tool.bucket").Price);
            Assert.AreEqual(Money.FromWholeDollars(12000L), catalog.GetRequiredItem("tool.suitcase").Price);
            Assert.AreEqual(Money.FromWholeDollars(150000L), catalog.GetRequiredItem("tool.gem_vac").Price);
            Assert.AreEqual(Money.FromWholeDollars(1500000L), catalog.GetRequiredItem("tool.backpack_vac").Price);
            Assert.AreEqual(Money.FromWholeDollars(10000000L), catalog.GetRequiredItem("tool.cargo_net").Price);
            Assert.AreEqual(Money.FromWholeDollars(160000000L), catalog.GetRequiredItem("tool.net_launcher").Price);
            Assert.AreEqual(Money.FromWholeDollars(680000000L), catalog.GetRequiredItem("tool.tube_lance").Price);
        }

        [Test]
        public void ToolTuningEscalatesAndKeepsConfirmedNetLauncherRateRange()
        {
            BlackMarketCatalog catalog = BlackMarketCatalog.CreateDefault();
            MarketItemDefinition netLauncher = catalog.GetRequiredItem("tool.net_launcher");
            Assert.AreEqual(1168L, netLauncher.Tool.BaseGemsPerSecond);
            Assert.AreEqual(1811L, netLauncher.Tool.FullyFacetedGemsPerSecond);
            Assert.AreEqual("Extracts 1,168-1,811 gems/sec", netLauncher.CreateCapabilitySummary());

            var orderedTools = catalog.Items
                .Where(item => item.Category == MarketCategory.Tool)
                .OrderBy(item => item.Tool.HotbarOrder)
                .ToArray();
            for (int i = 1; i < orderedTools.Length; i++)
            {
                Assert.Greater(
                    orderedTools[i].Tool.BaseGemsPerSecond,
                    orderedTools[i - 1].Tool.BaseGemsPerSecond,
                    "Tool collection rates should escalate in hotbar order.");
                Assert.GreaterOrEqual(
                    orderedTools[i].Tool.FullyFacetedGemsPerSecond,
                    orderedTools[i].Tool.BaseGemsPerSecond,
                    "Faceted rate caps should never be below base rates.");
            }
        }

        [Test]
        public void FortyFourBagProgressionIsStrictlyIncreasingAndPinsReferenceCapacities()
        {
            var bags = BlackMarketCatalog.CreateDefault().Items
                .Where(item => item.Category == MarketCategory.Bag)
                .OrderBy(item => item.Bag.TierIndex)
                .ToArray();

            Assert.AreEqual(44, bags.Length);
            Assert.AreEqual(30L, bags[0].Bag.Capacity);
            Assert.AreEqual(Money.Zero, bags[0].Price);
            Assert.AreEqual(6358L, bags[22].Bag.Capacity);
            Assert.AreEqual(29137L, bags[28].Bag.Capacity);
            Assert.AreEqual(52675L, bags[31].Bag.Capacity);
            Assert.AreEqual(314887L, bags[38].Bag.Capacity);
            Assert.AreEqual(1000000L, bags[43].Bag.Capacity);

            for (int i = 1; i < bags.Length; i++)
            {
                Assert.AreEqual(i, bags[i].Bag.TierIndex);
                Assert.Greater(bags[i].Bag.Capacity, bags[i - 1].Bag.Capacity);
                Assert.Greater(bags[i].Price.Cents, bags[i - 1].Price.Cents);
            }
        }

        [Test]
        public void UnlockRulesFormSequentialToolAndBagChains()
        {
            BlackMarketCatalog catalog = BlackMarketCatalog.CreateDefault();
            var tools = catalog.Items.Where(item => item.Category == MarketCategory.Tool).OrderBy(item => item.Tool.HotbarOrder).ToArray();
            for (int i = 1; i < tools.Length; i++)
            {
                Assert.IsTrue(tools[i].UnlockConditions.Any(condition =>
                    condition.ConditionType == MarketUnlockConditionType.OwnsItem &&
                    condition.RequiredItemId == tools[i - 1].Id));
            }

            var bags = catalog.Items.Where(item => item.Category == MarketCategory.Bag).OrderBy(item => item.Bag.TierIndex).ToArray();
            for (int i = 1; i < bags.Length; i++)
            {
                Assert.IsTrue(bags[i].UnlockConditions.Any(condition =>
                    condition.ConditionType == MarketUnlockConditionType.OwnsItem &&
                    condition.RequiredItemId == bags[i - 1].Id));
            }
        }

        [Test]
        public void LateMarketEntriesUseChamberUnlockRules()
        {
            BlackMarketCatalog catalog = BlackMarketCatalog.CreateDefault();
            Assert.IsTrue(catalog.GetRequiredItem("tool.net_launcher").UnlockConditions.Any(condition =>
                condition.ConditionType == MarketUnlockConditionType.HighestChamberAtLeast &&
                condition.RequiredChamber == VaultChamber.Strongroom));
            Assert.IsTrue(catalog.GetRequiredItem("tool.laser_pointer").UnlockConditions.Any(condition =>
                condition.ConditionType == MarketUnlockConditionType.HighestChamberAtLeast &&
                condition.RequiredChamber == VaultChamber.Hoard));

            string strongroomBagId = SpikeEconomyTuning.CreateBagItemId(32);
            string hoardBagId = SpikeEconomyTuning.CreateBagItemId(40);
            Assert.IsTrue(catalog.GetRequiredItem(strongroomBagId).UnlockConditions.Any(condition =>
                condition.ConditionType == MarketUnlockConditionType.HighestChamberAtLeast &&
                condition.RequiredChamber == VaultChamber.Strongroom));
            Assert.IsTrue(catalog.GetRequiredItem(hoardBagId).UnlockConditions.Any(condition =>
                condition.ConditionType == MarketUnlockConditionType.HighestChamberAtLeast &&
                condition.RequiredChamber == VaultChamber.Hoard));
        }
    }
}
