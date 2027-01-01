using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class BlackMarketCatalog
    {
        private readonly ReadOnlyCollection<MarketItemDefinition> _items;
        private readonly Dictionary<string, MarketItemDefinition> _itemsById;

        private BlackMarketCatalog(List<MarketItemDefinition> items)
        {
            _items = new ReadOnlyCollection<MarketItemDefinition>(items);
            _itemsById = new Dictionary<string, MarketItemDefinition>(StringComparer.Ordinal);
            foreach (MarketItemDefinition item in items)
            {
                if (_itemsById.ContainsKey(item.Id))
                {
                    throw new InvalidOperationException("Duplicate black-market item id: " + item.Id);
                }

                _itemsById.Add(item.Id, item);
            }

            ValidateReferences();
        }

        public IReadOnlyList<MarketItemDefinition> Items => _items;

        public static BlackMarketCatalog CreateDefault()
        {
            var items = new List<MarketItemDefinition>();
            ToolDefinition[] tools = SpikeEconomyTuning.CreateToolDefinitions();
            for (int i = 0; i < tools.Length; i++)
            {
                items.Add(new MarketItemDefinition(
                    tools[i].Id,
                    tools[i].DisplayName,
                    MarketCategory.Tool,
                    SpikeEconomyTuning.GetToolPrice(i),
                    i,
                    tools[i],
                    null,
                    CreateToolUnlockConditions(i, tools)));
            }

            BagDefinition[] bags = SpikeEconomyTuning.CreateBagDefinitions();
            for (int i = 0; i < bags.Length; i++)
            {
                items.Add(new MarketItemDefinition(
                    bags[i].Id,
                    bags[i].DisplayName,
                    MarketCategory.Bag,
                    SpikeEconomyTuning.GetBagPrice(i),
                    100 + i,
                    null,
                    bags[i],
                    CreateBagUnlockConditions(i, bags)));
            }

            return new BlackMarketCatalog(items);
        }

        public bool TryGetItem(string itemId, out MarketItemDefinition item)
        {
            if (itemId == null)
            {
                item = null;
                return false;
            }

            return _itemsById.TryGetValue(itemId, out item);
        }

        public MarketItemDefinition GetRequiredItem(string itemId)
        {
            MarketItemDefinition item;
            if (!TryGetItem(itemId, out item))
            {
                throw new ArgumentException("Unknown black-market item id: " + itemId, nameof(itemId));
            }

            return item;
        }

        public MarketItemState Evaluate(string itemId, EconomyProgressionContext context, Money walletBalance)
        {
            MarketItemDefinition item = GetRequiredItem(itemId);
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.OwnsItem(item.Id))
            {
                return new MarketItemState(item, MarketPurchaseStatus.AlreadyOwned, null, walletBalance);
            }

            var missing = new List<MarketUnlockCondition>();
            foreach (MarketUnlockCondition condition in item.UnlockConditions)
            {
                if (!condition.IsSatisfiedBy(context))
                {
                    missing.Add(condition);
                }
            }

            if (missing.Count > 0)
            {
                return new MarketItemState(item, MarketPurchaseStatus.Locked, missing, walletBalance);
            }

            if (walletBalance < item.Price)
            {
                return new MarketItemState(item, MarketPurchaseStatus.CannotAfford, null, walletBalance);
            }

            return new MarketItemState(item, MarketPurchaseStatus.Available, null, walletBalance);
        }

        private static IList<MarketUnlockCondition> CreateToolUnlockConditions(int toolIndex, ToolDefinition[] tools)
        {
            var conditions = new List<MarketUnlockCondition>();
            if (toolIndex == 0)
            {
                return conditions;
            }

            conditions.Add(MarketUnlockCondition.OwnsItem(tools[toolIndex - 1].Id));

            switch (toolIndex)
            {
                case 3:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(5000L));
                    break;
                case 4:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(25000L));
                    break;
                case 5:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(100000L));
                    break;
                case 6:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(1000000L));
                    conditions.Add(MarketUnlockCondition.HighestChamberAtLeast(VaultChamber.Strongroom));
                    break;
                case 7:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(2000000L));
                    conditions.Add(MarketUnlockCondition.LifetimeMoneyFencedAtLeast(Money.FromWholeDollars(250000000L)));
                    break;
                case 8:
                    conditions.Add(MarketUnlockCondition.HighestChamberAtLeast(VaultChamber.Hoard));
                    break;
            }

            return conditions;
        }

        private static IList<MarketUnlockCondition> CreateBagUnlockConditions(int bagIndex, BagDefinition[] bags)
        {
            var conditions = new List<MarketUnlockCondition>();
            if (bagIndex == 0)
            {
                return conditions;
            }

            conditions.Add(MarketUnlockCondition.OwnsItem(bags[bagIndex - 1].Id));

            switch (bagIndex)
            {
                case 1:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(30L));
                    break;
                case 8:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(1000L));
                    break;
                case 16:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(10000L));
                    break;
                case 24:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(100000L));
                    break;
                case 32:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(1000000L));
                    conditions.Add(MarketUnlockCondition.HighestChamberAtLeast(VaultChamber.Strongroom));
                    break;
                case 40:
                    conditions.Add(MarketUnlockCondition.LifetimeGemsFencedAtLeast(11000000L));
                    conditions.Add(MarketUnlockCondition.HighestChamberAtLeast(VaultChamber.Hoard));
                    break;
            }

            return conditions;
        }

        private void ValidateReferences()
        {
            int toolCount = 0;
            int bagCount = 0;
            long previousBagCapacity = 0L;
            long previousBagPriceCents = -1L;
            long previousToolPriceCents = -1L;
            int previousToolOrder = -1;
            var seenToolOrders = new bool[9];
            var seenBagTiers = new bool[SpikeEconomyTuning.BagTrackLength];

            foreach (MarketItemDefinition item in _items)
            {
                foreach (MarketUnlockCondition condition in item.UnlockConditions)
                {
                    if (condition.ConditionType == MarketUnlockConditionType.OwnsItem && !_itemsById.ContainsKey(condition.RequiredItemId))
                    {
                        throw new InvalidOperationException("Black-market unlock rule references missing item: " + condition.RequiredItemId);
                    }
                }

                if (item.Category == MarketCategory.Tool)
                {
                    toolCount++;
                    if (item.Tool.HotbarOrder < 0 || item.Tool.HotbarOrder >= seenToolOrders.Length || seenToolOrders[item.Tool.HotbarOrder])
                    {
                        throw new InvalidOperationException("Tool hotbar orders must be unique values from 0 through 8.");
                    }

                    if (item.Tool.HotbarOrder <= previousToolOrder)
                    {
                        throw new InvalidOperationException("Tool hotbar ordering must be monotonic in the black-market catalog.");
                    }

                    if (item.Price.Cents < previousToolPriceCents)
                    {
                        throw new InvalidOperationException("Tool prices must be monotonic in the black-market catalog.");
                    }

                    seenToolOrders[item.Tool.HotbarOrder] = true;
                    previousToolOrder = item.Tool.HotbarOrder;
                    previousToolPriceCents = item.Price.Cents;
                }
                else if (item.Category == MarketCategory.Bag)
                {
                    bagCount++;
                    if (item.Bag.TierIndex < 0 || item.Bag.TierIndex >= seenBagTiers.Length || seenBagTiers[item.Bag.TierIndex])
                    {
                        throw new InvalidOperationException("Bag tier indexes must be unique values from 0 through 43.");
                    }

                    if (item.Bag.Capacity <= previousBagCapacity && item.Bag.TierIndex > 0)
                    {
                        throw new InvalidOperationException("Bag capacities must strictly increase after the starting bag.");
                    }

                    if (item.Price.Cents < previousBagPriceCents)
                    {
                        throw new InvalidOperationException("Bag prices must be monotonic in the black-market catalog.");
                    }

                    seenBagTiers[item.Bag.TierIndex] = true;
                    previousBagCapacity = item.Bag.Capacity;
                    previousBagPriceCents = item.Price.Cents;
                }
            }

            if (toolCount != 9)
            {
                throw new InvalidOperationException("The default black-market catalog must contain exactly nine tools.");
            }

            if (bagCount != SpikeEconomyTuning.BagTrackLength)
            {
                throw new InvalidOperationException("The default black-market catalog must contain exactly 44 bags.");
            }
        }
    }
}
