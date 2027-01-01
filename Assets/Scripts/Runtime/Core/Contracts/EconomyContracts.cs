#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Core.Contracts
{
    public enum CurrencyKind
    {
        Dollars = 0,
        Carats = 1
    }

    public enum CurrencyTransactionReason
    {
        GemSale = 0,
        Purchase = 1,
        FacetInvestment = 2,
        GeodeReward = 3,
        RareGemBonus = 4,
        Restore = 5
    }

    /// <summary>
    /// Fixed-point currency amount. Dollars use cents (100 per dollar); carats use milli-carats (1000 per carat).
    /// </summary>
    [Serializable]
    public struct CurrencyAmount : IEquatable<CurrencyAmount>
    {
        public CurrencyKind Kind;
        public long MinorUnits;

        public CurrencyAmount(CurrencyKind kind, long minorUnits)
        {
            Kind = kind;
            MinorUnits = minorUnits;
        }

        public bool Equals(CurrencyAmount other)
        {
            return Kind == other.Kind && MinorUnits == other.MinorUnits;
        }

        public override bool Equals(object? obj)
        {
            return obj is CurrencyAmount other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)Kind * 397) ^ MinorUnits.GetHashCode();
            }
        }
    }

    [Serializable]
    public sealed class WalletSnapshot
    {
        public long DollarCents;
        public long CaratMilliUnits;
    }

    public interface IWallet : IStatefulSimulation<WalletSnapshot>
    {
        long GetBalance(CurrencyKind kind);

        bool CanAfford(CurrencyAmount amount);

        void Deposit(CurrencyAmount amount, CurrencyTransactionReason reason);

        bool TrySpend(CurrencyAmount amount, CurrencyTransactionReason reason);
    }

    public sealed class SaleLine
    {
        public SaleLine(GemStack gems, long unitPriceCents, long subtotalCents)
        {
            if (unitPriceCents < 0 || subtotalCents < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(unitPriceCents), "Sale prices cannot be negative.");
            }

            Gems = gems;
            UnitPriceCents = unitPriceCents;
            SubtotalCents = subtotalCents;
        }

        public GemStack Gems { get; }

        public long UnitPriceCents { get; }

        public long SubtotalCents { get; }
    }

    public sealed class SaleQuote
    {
        private readonly SaleLine[] _lines;

        public SaleQuote(SaleLine[] lines, long totalCents)
        {
            _lines = lines != null ? (SaleLine[])lines.Clone() : Array.Empty<SaleLine>();
            TotalCents = totalCents;
        }

        public IReadOnlyList<SaleLine> Lines => _lines;

        public long TotalCents { get; }

        public long TotalGemCount
        {
            get
            {
                long total = 0L;
                for (int i = 0; i < _lines.Length; i++)
                {
                    total += _lines[i].Gems.Count;
                }

                return total;
            }
        }
    }

    public sealed class SaleResult
    {
        public SaleResult(int playerIndex, SaleQuote quote, bool completed, string failureReason)
        {
            PlayerIndex = playerIndex;
            Quote = quote;
            Completed = completed;
            FailureReason = failureReason ?? string.Empty;
        }

        public int PlayerIndex { get; }

        public SaleQuote Quote { get; }

        public bool Completed { get; }

        public string FailureReason { get; }
    }

    public enum ShopOfferKind
    {
        Tool = 0,
        BagCapacity = 1,
        MachineUnlock = 2,
        MachineUpgrade = 3,
        Repair = 4,
        Other = 5
    }

    public sealed class ShopOffer
    {
        public ShopOffer(string offerId, string displayName, ShopOfferKind kind, string targetId, long costCents)
        {
            if (string.IsNullOrWhiteSpace(offerId))
            {
                throw new ArgumentException("Offer id is required.", nameof(offerId));
            }

            if (costCents < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(costCents), "Cost cannot be negative.");
            }

            OfferId = offerId;
            DisplayName = displayName ?? string.Empty;
            Kind = kind;
            TargetId = targetId ?? string.Empty;
            CostCents = costCents;
        }

        public string OfferId { get; }

        public string DisplayName { get; }

        public ShopOfferKind Kind { get; }

        /// <summary>Stable target identifier interpreted by the owning economy/data catalog.</summary>
        public string TargetId { get; }

        public long CostCents { get; }
    }

    public sealed class PurchaseResult
    {
        public PurchaseResult(string offerId, bool completed, long paidCents, string failureReason)
        {
            OfferId = offerId ?? string.Empty;
            Completed = completed;
            PaidCents = paidCents;
            FailureReason = failureReason ?? string.Empty;
        }

        public string OfferId { get; }

        public bool Completed { get; }

        public long PaidCents { get; }

        public string FailureReason { get; }
    }

    [Serializable]
    public sealed class EconomySnapshot
    {
        public WalletSnapshot? Wallet;
        public string[] PurchasedOfferIds = Array.Empty<string>();
    }

    public interface IEconomyService : IStatefulSimulation<EconomySnapshot>
    {
        IWallet SharedWallet { get; }

        SaleQuote QuoteGemSale(IReadOnlyList<GemStack> gems);

        SaleResult FenceGems(int playerIndex, IReadOnlyList<GemStack> gems);

        bool TryGetOffer(string offerId, out ShopOffer offer);

        PurchaseResult TryPurchase(string offerId, int playerIndex);
    }

    public readonly struct WalletBalanceChangedEvent
    {
        public WalletBalanceChangedEvent(CurrencyKind kind, long deltaMinorUnits, long balanceMinorUnits, CurrencyTransactionReason reason)
        {
            Kind = kind;
            DeltaMinorUnits = deltaMinorUnits;
            BalanceMinorUnits = balanceMinorUnits;
            Reason = reason;
        }

        public CurrencyKind Kind { get; }

        public long DeltaMinorUnits { get; }

        public long BalanceMinorUnits { get; }

        public CurrencyTransactionReason Reason { get; }
    }

    public readonly struct GemsFencedEvent
    {
        public GemsFencedEvent(SaleResult result)
        {
            Result = result;
        }

        public SaleResult Result { get; }
    }

    public readonly struct PurchaseCompletedEvent
    {
        public PurchaseCompletedEvent(PurchaseResult result, int playerIndex)
        {
            Result = result;
            PlayerIndex = playerIndex;
        }

        public PurchaseResult Result { get; }

        public int PlayerIndex { get; }
    }
}
