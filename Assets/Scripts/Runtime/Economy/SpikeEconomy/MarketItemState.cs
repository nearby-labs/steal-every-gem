using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class MarketItemState
    {
        private readonly ReadOnlyCollection<MarketUnlockCondition> _missingConditions;

        public MarketItemState(
            MarketItemDefinition item,
            MarketPurchaseStatus status,
            IEnumerable<MarketUnlockCondition> missingConditions,
            Money walletBalance)
        {
            Item = item;
            Status = status;
            WalletBalance = walletBalance;
            _missingConditions = new ReadOnlyCollection<MarketUnlockCondition>(
                missingConditions == null
                    ? new List<MarketUnlockCondition>()
                    : new List<MarketUnlockCondition>(missingConditions));
        }

        public MarketItemDefinition Item { get; }
        public MarketPurchaseStatus Status { get; }
        public Money WalletBalance { get; }
        public IReadOnlyList<MarketUnlockCondition> MissingConditions => _missingConditions;
        public bool CanPurchase => Status == MarketPurchaseStatus.Available;
    }
}
