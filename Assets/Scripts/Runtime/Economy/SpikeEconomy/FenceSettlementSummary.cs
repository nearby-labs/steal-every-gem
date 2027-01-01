namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class FenceSettlementSummary
    {
        public FenceSettlementSummary(int batchesProcessed, long gemsFenced, Money valueFenced, Money walletBalance)
        {
            BatchesProcessed = batchesProcessed;
            GemsFenced = gemsFenced;
            ValueFenced = valueFenced;
            WalletBalance = walletBalance;
        }

        public int BatchesProcessed { get; }
        public long GemsFenced { get; }
        public Money ValueFenced { get; }
        public Money WalletBalance { get; }
    }
}
