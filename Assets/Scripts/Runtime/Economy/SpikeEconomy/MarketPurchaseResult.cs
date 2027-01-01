namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class MarketPurchaseResult
    {
        public MarketPurchaseResult(MarketItemState state)
        {
            State = state;
        }

        public MarketItemState State { get; }
        public MarketItemDefinition Item => State.Item;
        public MarketPurchaseStatus Status => State.Status;
        public bool Succeeded => Status == MarketPurchaseStatus.Purchased;
    }
}
