#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Data;

namespace StealEveryGem.TestSupport
{
    /// <summary>Deterministic contract-conforming wallet used by QA reference runtimes.</summary>
    public sealed class ReferenceWallet : IWallet
    {
        private readonly IEventBus _events;
        private long _dollarCents;
        private long _caratMilliUnits;

        public ReferenceWallet(IEventBus events)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public long GetBalance(CurrencyKind kind)
        {
            ValidateCurrency(kind);
            return kind == CurrencyKind.Dollars ? _dollarCents : _caratMilliUnits;
        }

        public bool CanAfford(CurrencyAmount amount)
        {
            ValidateAmount(amount);
            return GetBalance(amount.Kind) >= amount.MinorUnits;
        }

        public void Deposit(CurrencyAmount amount, CurrencyTransactionReason reason)
        {
            ValidateAmount(amount);
            ValidateReason(reason);
            checked
            {
                if (amount.Kind == CurrencyKind.Dollars)
                {
                    _dollarCents += amount.MinorUnits;
                }
                else
                {
                    _caratMilliUnits += amount.MinorUnits;
                }
            }

            _events.Publish(new WalletBalanceChangedEvent(amount.Kind, amount.MinorUnits, GetBalance(amount.Kind), reason));
        }

        public bool TrySpend(CurrencyAmount amount, CurrencyTransactionReason reason)
        {
            ValidateAmount(amount);
            ValidateReason(reason);
            if (!CanAfford(amount))
            {
                return false;
            }

            checked
            {
                if (amount.Kind == CurrencyKind.Dollars)
                {
                    _dollarCents -= amount.MinorUnits;
                }
                else
                {
                    _caratMilliUnits -= amount.MinorUnits;
                }
            }

            _events.Publish(new WalletBalanceChangedEvent(amount.Kind, -amount.MinorUnits, GetBalance(amount.Kind), reason));
            return true;
        }

        public WalletSnapshot CaptureState()
        {
            return new WalletSnapshot
            {
                DollarCents = _dollarCents,
                CaratMilliUnits = _caratMilliUnits
            };
        }

        public void RestoreState(WalletSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.DollarCents < 0 || snapshot.CaratMilliUnits < 0)
            {
                throw new ArgumentException("Wallet balances cannot be negative.", nameof(snapshot));
            }

            _dollarCents = snapshot.DollarCents;
            _caratMilliUnits = snapshot.CaratMilliUnits;
        }

        private static void ValidateCurrency(CurrencyKind kind)
        {
            if (!Enum.IsDefined(typeof(CurrencyKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private static void ValidateAmount(CurrencyAmount amount)
        {
            ValidateCurrency(amount.Kind);
            if (amount.MinorUnits < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Currency amounts cannot be negative.");
            }
        }

        private static void ValidateReason(CurrencyTransactionReason reason)
        {
            if (!Enum.IsDefined(typeof(CurrencyTransactionReason), reason))
            {
                throw new ArgumentOutOfRangeException(nameof(reason));
            }
        }
    }

    /// <summary>
    /// Exact-price reference economy used to validate QA infrastructure and downstream contract behavior. It owns the
    /// shared wallet and purchase ledger only; bag withdrawal/inventory application remains the integration caller's
    /// responsibility, matching the current foundation contract boundary.
    /// </summary>
    public sealed class ReferenceEconomyService : IEconomyService
    {
        private readonly GemCatalog _gems;
        private readonly IEventBus _events;
        private readonly Dictionary<string, ShopOffer> _offers = new Dictionary<string, ShopOffer>(StringComparer.Ordinal);
        private readonly HashSet<string> _purchased = new HashSet<string>(StringComparer.Ordinal);

        public ReferenceEconomyService(GameCatalogSet catalogs, IEventBus events)
        {
            if (catalogs == null)
            {
                throw new ArgumentNullException(nameof(catalogs));
            }

            _gems = catalogs.Gems;
            _events = events ?? throw new ArgumentNullException(nameof(events));
            SharedWallet = new ReferenceWallet(events);
            BuildDefaultOffers(catalogs);
        }

        public IWallet SharedWallet { get; }

        public SaleQuote QuoteGemSale(IReadOnlyList<GemStack> gems)
        {
            if (gems == null)
            {
                throw new ArgumentNullException(nameof(gems));
            }

            var lines = new List<SaleLine>(gems.Count);
            long totalCents = 0L;
            for (int i = 0; i < gems.Count; i++)
            {
                GemStack stack = gems[i];
                ValidateStack(stack);
                GemDefinition definition;
                if (!_gems.TryGet(stack.Gem, out definition))
                {
                    throw new ArgumentException("Unknown gem in sale quote: " + stack.Gem, nameof(gems));
                }

                long subtotal;
                checked
                {
                    subtotal = definition.BaseFenceValueCents * stack.Count;
                    totalCents += subtotal;
                }

                lines.Add(new SaleLine(stack, definition.BaseFenceValueCents, subtotal));
            }

            return new SaleQuote(lines.ToArray(), totalCents);
        }

        public SaleResult FenceGems(int playerIndex, IReadOnlyList<GemStack> gems)
        {
            if (playerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            SaleQuote quote;
            try
            {
                quote = QuoteGemSale(gems);
            }
            catch (Exception ex)
            {
                var rejected = new SaleResult(playerIndex, new SaleQuote(Array.Empty<SaleLine>(), 0L), false, ex.Message);
                _events.Publish(new GemsFencedEvent(rejected));
                return rejected;
            }

            if (quote.TotalGemCount <= 0)
            {
                var rejected = new SaleResult(playerIndex, quote, false, "Cannot fence an empty gem collection.");
                _events.Publish(new GemsFencedEvent(rejected));
                return rejected;
            }

            SharedWallet.Deposit(new CurrencyAmount(CurrencyKind.Dollars, quote.TotalCents), CurrencyTransactionReason.GemSale);
            var result = new SaleResult(playerIndex, quote, true, string.Empty);
            _events.Publish(new GemsFencedEvent(result));
            return result;
        }

        public bool TryGetOffer(string offerId, out ShopOffer offer)
        {
            if (string.IsNullOrWhiteSpace(offerId))
            {
                offer = null!;
                return false;
            }

            ShopOffer? found;
            if (_offers.TryGetValue(offerId, out found) && found != null)
            {
                offer = found;
                return true;
            }

            offer = null!;
            return false;
        }

        public PurchaseResult TryPurchase(string offerId, int playerIndex)
        {
            if (playerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            ShopOffer offer;
            PurchaseResult result;
            if (!TryGetOffer(offerId, out offer))
            {
                result = new PurchaseResult(offerId, false, 0L, "Offer does not exist.");
            }
            else if (_purchased.Contains(offer.OfferId))
            {
                result = new PurchaseResult(offerId, false, 0L, "Offer has already been purchased.");
            }
            else if (!SharedWallet.TrySpend(new CurrencyAmount(CurrencyKind.Dollars, offer.CostCents), CurrencyTransactionReason.Purchase))
            {
                result = new PurchaseResult(offerId, false, 0L, "Shared wallet cannot afford this offer.");
            }
            else
            {
                _purchased.Add(offer.OfferId);
                result = new PurchaseResult(offerId, true, offer.CostCents, string.Empty);
            }

            _events.Publish(new PurchaseCompletedEvent(result, playerIndex));
            return result;
        }

        public EconomySnapshot CaptureState()
        {
            var purchased = new string[_purchased.Count];
            _purchased.CopyTo(purchased);
            Array.Sort(purchased, StringComparer.Ordinal);
            return new EconomySnapshot
            {
                Wallet = SharedWallet.CaptureState(),
                PurchasedOfferIds = purchased
            };
        }

        public void RestoreState(EconomySnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.Wallet == null)
            {
                throw new ArgumentException("Economy snapshot requires a wallet.", nameof(snapshot));
            }

            SharedWallet.RestoreState(snapshot.Wallet);
            _purchased.Clear();
            string[] ids = snapshot.PurchasedOfferIds ?? Array.Empty<string>();
            for (int i = 0; i < ids.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(ids[i]) || !_offers.ContainsKey(ids[i]) || !_purchased.Add(ids[i]))
                {
                    throw new ArgumentException("Economy snapshot contains invalid or duplicate purchased offer id '" + ids[i] + "'.", nameof(snapshot));
                }
            }
        }

        private void BuildDefaultOffers(GameCatalogSet catalogs)
        {
            IReadOnlyList<ToolDefinition> tools = catalogs.Tools.Tools;
            for (int i = 0; i < tools.Count; i++)
            {
                ToolDefinition tool = tools[i];
                if (tool == null || tool.Id == ToolId.BareHands || tool.UnlockCostCents <= 0)
                {
                    continue;
                }

                string offerId = "tool." + tool.Id.ToString();
                _offers.Add(offerId, new ShopOffer(offerId, tool.DisplayName, ShopOfferKind.Tool, tool.Id.ToString(), tool.UnlockCostCents));
            }

            long cost = 25000L;
            long capacity = 40L;
            for (int i = 0; i < catalogs.VaultComplex.LootBagUpgradeCount; i++)
            {
                string offerId = "bag.capacity." + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                _offers.Add(offerId, new ShopOffer(offerId, "Bag Capacity " + capacity, ShopOfferKind.BagCapacity, capacity.ToString(System.Globalization.CultureInfo.InvariantCulture), cost));
                capacity += 10L + i * 2L;
                cost = checked(cost + cost / 2L + 1000L);
            }
        }

        private static void ValidateStack(GemStack stack)
        {
            if (!Enum.IsDefined(typeof(GemId), stack.Gem) || stack.Gem == GemId.None)
            {
                throw new ArgumentOutOfRangeException(nameof(stack), "Sale stack has an invalid gem id.");
            }

            if (stack.Count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stack), "Sale stack count cannot be negative.");
            }
        }
    }
}
