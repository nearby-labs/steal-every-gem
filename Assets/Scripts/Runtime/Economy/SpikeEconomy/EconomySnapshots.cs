using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    [Serializable]
    public sealed class WalletSnapshot
    {
        public long BalanceCents;
        public long LifetimeEarnedCents;
        public long LifetimeSpentCents;
    }

    [Serializable]
    public sealed class FenceSaleLineSnapshot
    {
        public int GemType;
        public long Count;
        public long UnitPriceCents;
    }

    [Serializable]
    public sealed class FenceSaleBatchSnapshot
    {
        public int SequenceNumber;
        public FenceSaleLineSnapshot[] Lines = new FenceSaleLineSnapshot[0];
    }

    [Serializable]
    public sealed class FenceMachineSnapshot
    {
        public long BatchCapacity;
        public int NextBatchSequenceNumber;
        public long LifetimeGemsFenced;
        public long LifetimeMoneyFencedCents;
        public FenceSaleBatchSnapshot[] PendingBatches = new FenceSaleBatchSnapshot[0];
    }

    [Serializable]
    public sealed class EconomySessionSnapshot
    {
        public WalletSnapshot Wallet = new WalletSnapshot();
        public string[] OwnedItemIds = new string[0];
        public string ActiveToolId = string.Empty;
        public string CurrentBagItemId = string.Empty;
        public int HighestChamber;
        public long BagCapacity;
        public long[] BagCounts = new long[0];
        public FenceMachineSnapshot Fence = new FenceMachineSnapshot();
    }
}
