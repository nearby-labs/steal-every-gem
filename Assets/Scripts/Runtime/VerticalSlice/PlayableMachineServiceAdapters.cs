#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Machines;
using StealEveryGem.PlayableCore;
using DataChamberId = StealEveryGem.Data.ChamberId;
using DataGemId = StealEveryGem.Data.GemId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableGemTypeId = StealEveryGem.PlayableCore.GemTypeId;
using PlayableSaleLine = StealEveryGem.PlayableCore.SaleLine;

namespace StealEveryGem.VerticalSlice
{
    internal static class PlayableGemConversion
    {
        public static GemStack[] ToGemStacks(GemCountSet counts)
        {
            if (counts == null)
            {
                return Array.Empty<GemStack>();
            }

            var result = new List<GemStack>(GemCatalog.GemTypeCount);
            for (int i = 0; i < GemCatalog.GemTypeCount; i++)
            {
                var type = (PlayableGemTypeId)i;
                ulong count = counts[type];
                if (count > 0UL)
                {
                    result.Add(new GemStack(VerticalSliceMachineLayout.ToDataGem(type), checked((long)count)));
                }
            }

            return result.Count == 0 ? Array.Empty<GemStack>() : result.ToArray();
        }

        public static bool TryCreateGemCountSet(IReadOnlyList<GemStack> stacks, out GemCountSet counts, out string failure)
        {
            counts = new GemCountSet();
            failure = string.Empty;
            if (stacks == null || stacks.Count == 0)
            {
                failure = "Payload is empty.";
                return false;
            }

            bool any = false;
            for (int i = 0; i < stacks.Count; i++)
            {
                GemStack stack = stacks[i];
                if (stack.Count == 0L)
                {
                    continue;
                }

                PlayableGemTypeId type;
                if (!stack.IsValid || stack.Count < 0L || !VerticalSliceMachineLayout.TryToPlayableGem(stack.Gem, out type))
                {
                    failure = "Payload contains invalid gem stack " + stack + ".";
                    return false;
                }

                counts[type] = checked(counts[type] + (ulong)stack.Count);
                any = true;
            }

            if (!any)
            {
                failure = "Payload is empty.";
                return false;
            }

            return true;
        }

        public static void AddGemStacks(GemCountSet target, IEnumerable<GemStack> stacks)
        {
            foreach (GemStack stack in stacks)
            {
                if (stack.Count <= 0L)
                {
                    continue;
                }

                PlayableGemTypeId type;
                if (VerticalSliceMachineLayout.TryToPlayableGem(stack.Gem, out type))
                {
                    target[type] = checked(target[type] + (ulong)stack.Count);
                }
            }
        }
    }

    /// <summary>
    /// Foundation ledger facade over the playable exact vault ledger. Spatial coordinates remain deterministic
    /// metadata; the playable ledger is layer-accurate and therefore excavates exact top-down layer batches.
    /// </summary>
    internal sealed class PlayableGemLedgerAdapter : IGemLedger
    {
        private readonly GameSimulation _simulation;

        public PlayableGemLedgerAdapter(GameSimulation simulation)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        }

        public long GetOriginalCount(PlayableChamberId chamber)
        {
            return checked((long)GemCatalog.GetChamber(chamber).TotalGems);
        }

        public long GetOriginalCount(DataChamberId chamber)
        {
            PlayableChamberId playable;
            return VerticalSliceMachineLayout.TryToPlayableChamber(chamber, out playable) ? GetOriginalCount(playable) : 0L;
        }

        public long GetRemainingCount(DataChamberId chamber)
        {
            PlayableChamberId playable;
            return VerticalSliceMachineLayout.TryToPlayableChamber(chamber, out playable)
                ? checked((long)_simulation.Vault.Remaining(playable))
                : 0L;
        }

        public long GetRemainingCount(DataChamberId chamber, DataGemId gem)
        {
            PlayableChamberId playableChamber;
            PlayableGemTypeId playableGem;
            return VerticalSliceMachineLayout.TryToPlayableChamber(chamber, out playableChamber) &&
                   VerticalSliceMachineLayout.TryToPlayableGem(gem, out playableGem)
                ? checked((long)_simulation.Vault.Remaining(playableChamber, playableGem))
                : 0L;
        }

        public IReadOnlyList<GemStack> GetRemainingByGem(DataChamberId chamber)
        {
            PlayableChamberId playable;
            if (!VerticalSliceMachineLayout.TryToPlayableChamber(chamber, out playable))
            {
                return Array.Empty<GemStack>();
            }

            return PlayableGemConversion.ToGemStacks(_simulation.Vault.Snapshot(playable));
        }

        public bool IsChamberEmpty(DataChamberId chamber)
        {
            return GetRemainingCount(chamber) <= 0L;
        }

        public GemExcavationResult Excavate(GemExcavationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            PlayableChamberId chamber;
            if (!VerticalSliceMachineLayout.TryToPlayableChamber(request.Center.Chamber, out chamber))
            {
                return new GemExcavationResult(request, Array.Empty<GemStack>(), 0L, true, false, -1);
            }

            int exposedBefore = _simulation.Vault.GetExposedLayerIndex(chamber);
            var extractedCounts = new GemCountSet();
            ulong extracted = _simulation.Vault.ExtractInto(chamber, (ulong)request.MaxCount, extractedCounts);
            if (extracted > 0UL)
            {
                _simulation.RecordExternalExtraction(extracted);
            }

            GemStack[] stacks = PlayableGemConversion.ToGemStacks(extractedCounts);
            long remaining = checked((long)_simulation.Vault.Remaining(chamber));
            bool empty = remaining <= 0L;
            int exposedAfter = _simulation.Vault.GetExposedLayerIndex(chamber);
            bool layerTransition = exposedAfter != exposedBefore;
            var result = new GemExcavationResult(
                request,
                stacks,
                remaining,
                empty,
                layerTransition,
                layerTransition ? exposedAfter : -1);
            if (result.ExtractedTotal > 0L)
            {
                Excavated?.Invoke(request, result);
            }

            return result;
        }

        internal event Action<GemExcavationRequest, GemExcavationResult>? Excavated;

        public GemLedgerSnapshot CaptureState()
        {
            var chambers = new ChamberLedgerSnapshot[3];
            for (int i = 0; i < 3; i++)
            {
                var playable = (PlayableChamberId)i;
                GemCountSet remaining = _simulation.Vault.Snapshot(playable);
                chambers[i] = new ChamberLedgerSnapshot
                {
                    Chamber = VerticalSliceMachineLayout.ToDataChamber(playable),
                    OriginalCount = GetOriginalCount(playable),
                    RemainingCount = checked((long)remaining.Total),
                    RemainingByGem = PlayableGemConversion.ToGemStacks(remaining)
                };
            }

            return new GemLedgerSnapshot { Chambers = chambers };
        }

        public void RestoreState(GemLedgerSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ChamberLedgerSnapshot[] chambers = snapshot.Chambers ?? Array.Empty<ChamberLedgerSnapshot>();
            for (int i = 0; i < chambers.Length; i++)
            {
                ChamberLedgerSnapshot chamber = chambers[i];
                PlayableChamberId playable;
                if (chamber == null || !VerticalSliceMachineLayout.TryToPlayableChamber(chamber.Chamber, out playable))
                {
                    continue;
                }

                var counts = new GemCountSet();
                GemStack[] stacks = chamber.RemainingByGem ?? Array.Empty<GemStack>();
                for (int stackIndex = 0; stackIndex < stacks.Length; stackIndex++)
                {
                    PlayableGemTypeId type;
                    if (!VerticalSliceMachineLayout.TryToPlayableGem(stacks[stackIndex].Gem, out type) || stacks[stackIndex].Count < 0L)
                    {
                        throw new ArgumentException("Ledger snapshot contains an invalid gem stack.", nameof(snapshot));
                    }

                    counts[type] = checked(counts[type] + (ulong)stacks[stackIndex].Count);
                }

                _simulation.Vault.Restore(playable, counts);
            }
        }
    }

    internal sealed class PlayableInventoryServiceAdapter : IInventoryService
    {
        private static readonly int[] SinglePlayer = { VerticalSliceMachineLayout.LocalPlayerIndex };
        private readonly PlayableInventoryBagAdapter _bag;

        public PlayableInventoryServiceAdapter(GameSimulation simulation)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }

            _bag = new PlayableInventoryBagAdapter(simulation.Economy);
        }

        public IReadOnlyList<int> PlayerIndices => SinglePlayer;

        public bool TryGetBag(int playerIndex, out IInventoryBag bag)
        {
            if (playerIndex == VerticalSliceMachineLayout.LocalPlayerIndex)
            {
                bag = _bag;
                return true;
            }

            bag = null!;
            return false;
        }

        public IInventoryBag GetOrCreateBag(int playerIndex, long initialCapacity)
        {
            if (playerIndex != VerticalSliceMachineLayout.LocalPlayerIndex)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "The vertical slice has one local player bag.");
            }

            return _bag;
        }

        public InventoryServiceSnapshot CaptureState()
        {
            return new InventoryServiceSnapshot
            {
                Bags = new[] { _bag.CaptureState() }
            };
        }

        public void RestoreState(InventoryServiceSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            InventoryBagSnapshot[] bags = snapshot.Bags ?? Array.Empty<InventoryBagSnapshot>();
            for (int i = 0; i < bags.Length; i++)
            {
                if (bags[i] != null && bags[i].PlayerIndex == VerticalSliceMachineLayout.LocalPlayerIndex)
                {
                    _bag.RestoreState(bags[i]);
                    return;
                }
            }
        }
    }

    internal sealed class PlayableInventoryBagAdapter : IInventoryBag
    {
        private readonly PlayerEconomy _economy;

        public PlayableInventoryBagAdapter(PlayerEconomy economy)
        {
            _economy = economy ?? throw new ArgumentNullException(nameof(economy));
        }

        public int PlayerIndex => VerticalSliceMachineLayout.LocalPlayerIndex;

        public long Capacity => checked((long)_economy.BagCapacity);

        public long UsedCapacity => checked((long)_economy.BagTotal);

        public long FreeCapacity => checked((long)_economy.RemainingBagCapacity);

        public bool IsFull => _economy.IsBagFull;

        public IReadOnlyList<GemStack> Contents => PlayableGemConversion.ToGemStacks(_economy.BagCounts);

        public void SetCapacity(long capacity)
        {
            if (capacity != Capacity)
            {
                throw new NotSupportedException("Vertical-slice bag capacity is owned by bag purchases and FACETS bonuses.");
            }
        }

        public GemTransferResult Add(GemStack requested, BagChangeReason reason)
        {
            PlayableGemTypeId type;
            if (!requested.IsValid || requested.Count < 0L || !VerticalSliceMachineLayout.TryToPlayableGem(requested.Gem, out type))
            {
                return new GemTransferResult(requested, 0L);
            }

            var offered = new GemCountSet();
            offered[type] = (ulong)requested.Count;
            ulong accepted = _economy.AddToBag(offered);
            return new GemTransferResult(requested, checked((long)accepted));
        }

        public GemTransferResult Remove(GemStack requested, BagChangeReason reason)
        {
            PlayableGemTypeId type;
            if (!requested.IsValid || requested.Count < 0L || !VerticalSliceMachineLayout.TryToPlayableGem(requested.Gem, out type))
            {
                return new GemTransferResult(requested, 0L);
            }

            ulong available = _economy.BagCounts[type];
            ulong removed = Math.Min(available, (ulong)requested.Count);
            _economy.BagCounts[type] = available - removed;
            return new GemTransferResult(requested, checked((long)removed));
        }

        public GemStack[] Empty(BagChangeReason reason)
        {
            GemStack[] contents = PlayableGemConversion.ToGemStacks(_economy.BagCounts);
            _economy.BagCounts.Clear();
            return contents;
        }

        public InventoryBagSnapshot CaptureState()
        {
            return new InventoryBagSnapshot
            {
                PlayerIndex = PlayerIndex,
                Capacity = Capacity,
                Contents = PlayableGemConversion.ToGemStacks(_economy.BagCounts)
            };
        }

        public void RestoreState(InventoryBagSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var counts = new GemCountSet();
            PlayableGemConversion.AddGemStacks(counts, snapshot.Contents ?? Array.Empty<GemStack>());
            _economy.BagCounts.CopyFrom(counts);
        }
    }

    /// <summary>
    /// Foundation economy facade over the playable wallet/fencing ledger. Machine offers come from the machine lane's
    /// stable catalog; gem sales use the playable economy's exact price and FACETS modifiers.
    /// </summary>
    internal sealed class PlayableEconomyServiceAdapter : IEconomyService
    {
        private readonly GameSimulation _simulation;
        private readonly PlayerEconomy _economy;
        private readonly PlayableWalletAdapter _wallet;
        private readonly Dictionary<string, ShopOffer> _offers = new Dictionary<string, ShopOffer>(StringComparer.Ordinal);
        private readonly HashSet<string> _purchasedOfferIds = new HashSet<string>(StringComparer.Ordinal);

        public PlayableEconomyServiceAdapter(GameSimulation simulation)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _economy = simulation.Economy;
            _wallet = new PlayableWalletAdapter(_economy);
            ShopOffer[] machineOffers = MachineOfferCatalog.CreateOffers();
            for (int i = 0; i < machineOffers.Length; i++)
            {
                _offers[machineOffers[i].OfferId] = machineOffers[i];
            }
        }

        internal int SaleAttempts { get; private set; }

        public IWallet SharedWallet => _wallet;

        public SaleQuote QuoteGemSale(IReadOnlyList<GemStack> gems)
        {
            GemCountSet counts;
            string failure;
            if (!PlayableGemConversion.TryCreateGemCountSet(gems, out counts, out failure))
            {
                return new SaleQuote(Array.Empty<Core.Contracts.SaleLine>(), 0L);
            }

            return CreateQuote(counts);
        }

        public SaleResult FenceGems(int playerIndex, IReadOnlyList<GemStack> gems)
        {
            SaleAttempts++;
            GemCountSet counts;
            string failure;
            SaleQuote emptyQuote = new SaleQuote(Array.Empty<Core.Contracts.SaleLine>(), 0L);
            if (!PlayableGemConversion.TryCreateGemCountSet(gems, out counts, out failure))
            {
                return new SaleResult(playerIndex, emptyQuote, false, failure);
            }

            SaleQuote quote = CreateQuote(counts);
            try
            {
                _economy.FenceExact(counts);
            }
            catch (OverflowException ex)
            {
                return new SaleResult(playerIndex, quote, false, ex.Message);
            }

            return new SaleResult(playerIndex, quote, true, string.Empty);
        }

        public bool TryGetOffer(string offerId, out ShopOffer offer)
        {
            return _offers.TryGetValue(offerId ?? string.Empty, out offer!);
        }

        public PurchaseResult TryPurchase(string offerId, int playerIndex)
        {
            ShopOffer offer;
            if (!_offers.TryGetValue(offerId ?? string.Empty, out offer!))
            {
                return new PurchaseResult(offerId ?? string.Empty, false, 0L, "Unknown machine offer.");
            }

            if (_purchasedOfferIds.Contains(offer.OfferId))
            {
                return new PurchaseResult(offer.OfferId, false, 0L, "Machine offer was already purchased.");
            }

            if (!_economy.TrySpendCents(offer.CostCents))
            {
                return new PurchaseResult(offer.OfferId, false, 0L, "Insufficient funds.");
            }

            _purchasedOfferIds.Add(offer.OfferId);
            return new PurchaseResult(offer.OfferId, true, offer.CostCents, string.Empty);
        }

        public EconomySnapshot CaptureState()
        {
            var purchased = new string[_purchasedOfferIds.Count];
            _purchasedOfferIds.CopyTo(purchased);
            Array.Sort(purchased, StringComparer.Ordinal);
            return new EconomySnapshot
            {
                Wallet = _wallet.CaptureState(),
                PurchasedOfferIds = purchased
            };
        }

        public void RestoreState(EconomySnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.Wallet != null)
            {
                _economy.RestoreWallet(snapshot.Wallet.DollarCents, _economy.LifetimeFencedCents);
            }

            _purchasedOfferIds.Clear();
            string[] purchased = snapshot.PurchasedOfferIds ?? Array.Empty<string>();
            for (int i = 0; i < purchased.Length; i++)
            {
                _purchasedOfferIds.Add(purchased[i]);
            }
        }

        private SaleQuote CreateQuote(GemCountSet counts)
        {
            var lines = new List<Core.Contracts.SaleLine>(GemCatalog.GemTypeCount);
            long total = 0L;
            for (int i = 0; i < GemCatalog.GemTypeCount; i++)
            {
                var type = (PlayableGemTypeId)i;
                ulong count = counts[type];
                if (count == 0UL)
                {
                    continue;
                }

                long unitPrice = _economy.GetUnitPriceCents(type);
                long subtotal = checked((long)count * unitPrice);
                lines.Add(new Core.Contracts.SaleLine(new GemStack(VerticalSliceMachineLayout.ToDataGem(type), checked((long)count)), unitPrice, subtotal));
                total = checked(total + subtotal);
            }

            return new SaleQuote(lines.ToArray(), total);
        }
    }

    internal sealed class PlayableWalletAdapter : IWallet
    {
        private readonly PlayerEconomy _economy;

        public PlayableWalletAdapter(PlayerEconomy economy)
        {
            _economy = economy ?? throw new ArgumentNullException(nameof(economy));
        }

        public long GetBalance(CurrencyKind kind)
        {
            return kind == CurrencyKind.Dollars ? _economy.WalletCents : 0L;
        }

        public bool CanAfford(CurrencyAmount amount)
        {
            return amount.Kind == CurrencyKind.Dollars && amount.MinorUnits >= 0L && _economy.WalletCents >= amount.MinorUnits;
        }

        public void Deposit(CurrencyAmount amount, CurrencyTransactionReason reason)
        {
            if (amount.Kind != CurrencyKind.Dollars || amount.MinorUnits < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            _economy.DepositCents(amount.MinorUnits);
        }

        public bool TrySpend(CurrencyAmount amount, CurrencyTransactionReason reason)
        {
            return amount.Kind == CurrencyKind.Dollars && _economy.TrySpendCents(amount.MinorUnits);
        }

        public WalletSnapshot CaptureState()
        {
            return new WalletSnapshot { DollarCents = _economy.WalletCents, CaratMilliUnits = 0L };
        }

        public void RestoreState(WalletSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            _economy.RestoreWallet(snapshot.DollarCents, _economy.LifetimeFencedCents);
        }
    }
}
