namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class FenceBatchSettlement
    {
        public FenceBatchSettlement(FenceSaleBatch batch, Money walletBalance)
        {
            Batch = batch;
            WalletBalance = walletBalance;
        }

        public FenceSaleBatch Batch { get; }
        public Money WalletBalance { get; }
    }
}
