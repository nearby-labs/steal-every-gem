using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class MarketItemDefinition
    {
        private readonly ReadOnlyCollection<MarketUnlockCondition> _unlockConditions;

        public MarketItemDefinition(
            string id,
            string displayName,
            MarketCategory category,
            Money price,
            int sortOrder,
            ToolDefinition tool,
            BagDefinition bag,
            IList<MarketUnlockCondition> unlockConditions)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("Market item id is required.", nameof(id));
            }

            if (price.IsNegative)
            {
                throw new ArgumentOutOfRangeException(nameof(price), price, "Market price cannot be negative.");
            }

            if ((tool == null) == (bag == null))
            {
                throw new ArgumentException("A market item must contain exactly one tool or bag payload.", nameof(tool));
            }

            Id = id;
            DisplayName = displayName;
            Category = category;
            Price = price;
            SortOrder = sortOrder;
            Tool = tool;
            Bag = bag;
            _unlockConditions = new ReadOnlyCollection<MarketUnlockCondition>(
                unlockConditions == null ? new List<MarketUnlockCondition>() : new List<MarketUnlockCondition>(unlockConditions));
        }

        public string Id { get; }
        public string DisplayName { get; }
        public MarketCategory Category { get; }
        public Money Price { get; }
        public int SortOrder { get; }
        public ToolDefinition Tool { get; }
        public BagDefinition Bag { get; }
        public IReadOnlyList<MarketUnlockCondition> UnlockConditions => _unlockConditions;

        public string CreateCapabilitySummary()
        {
            if (Tool != null)
            {
                return string.Format(
                    "Extracts {0}-{1} gems/sec",
                    Tool.BaseGemsPerSecond.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture),
                    Tool.FullyFacetedGemsPerSecond.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture));
            }

            return string.Format(
                "Carry {0} gems",
                Bag.Capacity.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
