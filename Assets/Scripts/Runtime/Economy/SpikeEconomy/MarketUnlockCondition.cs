using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class MarketUnlockCondition
    {
        private MarketUnlockCondition(
            MarketUnlockConditionType conditionType,
            string requiredItemId,
            long requiredCount,
            long requiredMoneyCents,
            VaultChamber requiredChamber)
        {
            ConditionType = conditionType;
            RequiredItemId = requiredItemId;
            RequiredCount = requiredCount;
            RequiredMoneyCents = requiredMoneyCents;
            RequiredChamber = requiredChamber;
        }

        public MarketUnlockConditionType ConditionType { get; }
        public string RequiredItemId { get; }
        public long RequiredCount { get; }
        public long RequiredMoneyCents { get; }
        public VaultChamber RequiredChamber { get; }

        public static MarketUnlockCondition OwnsItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                throw new ArgumentException("Required item id is required.", nameof(itemId));
            }

            return new MarketUnlockCondition(MarketUnlockConditionType.OwnsItem, itemId, 0L, 0L, VaultChamber.Vault);
        }

        public static MarketUnlockCondition LifetimeGemsFencedAtLeast(long gemCount)
        {
            if (gemCount <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(gemCount), gemCount, "Gem unlock threshold must be positive.");
            }

            return new MarketUnlockCondition(MarketUnlockConditionType.LifetimeGemsFencedAtLeast, null, gemCount, 0L, VaultChamber.Vault);
        }

        public static MarketUnlockCondition LifetimeMoneyFencedAtLeast(Money amount)
        {
            if (amount <= Money.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Money unlock threshold must be positive.");
            }

            return new MarketUnlockCondition(MarketUnlockConditionType.LifetimeMoneyFencedAtLeast, null, 0L, amount.Cents, VaultChamber.Vault);
        }

        public static MarketUnlockCondition HighestChamberAtLeast(VaultChamber chamber)
        {
            return new MarketUnlockCondition(MarketUnlockConditionType.HighestChamberAtLeast, null, 0L, 0L, chamber);
        }

        public bool IsSatisfiedBy(EconomyProgressionContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            switch (ConditionType)
            {
                case MarketUnlockConditionType.OwnsItem:
                    return context.OwnsItem(RequiredItemId);
                case MarketUnlockConditionType.LifetimeGemsFencedAtLeast:
                    return context.LifetimeGemsFenced >= RequiredCount;
                case MarketUnlockConditionType.LifetimeMoneyFencedAtLeast:
                    return context.LifetimeMoneyFenced.Cents >= RequiredMoneyCents;
                case MarketUnlockConditionType.HighestChamberAtLeast:
                    return (int)context.HighestChamber >= (int)RequiredChamber;
                default:
                    throw new InvalidOperationException("Unknown market unlock condition type.");
            }
        }

        public override string ToString()
        {
            switch (ConditionType)
            {
                case MarketUnlockConditionType.OwnsItem:
                    return "Own " + RequiredItemId;
                case MarketUnlockConditionType.LifetimeGemsFencedAtLeast:
                    return "Fence " + RequiredCount + " lifetime gems";
                case MarketUnlockConditionType.LifetimeMoneyFencedAtLeast:
                    return "Fence " + WalletFormatter.FormatCents(RequiredMoneyCents) + " lifetime value";
                case MarketUnlockConditionType.HighestChamberAtLeast:
                    return "Reach " + RequiredChamber;
                default:
                    return "Unknown unlock requirement";
            }
        }
    }
}
