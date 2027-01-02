#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    /// <summary>
    /// Authoritative deterministic shop, pricing, fence-sale, bag-upgrade, tool-unlock, and machine-entitlement service.
    /// It intentionally contains no UI or presentation logic; presentation lanes consume domain events and snapshots.
    /// </summary>
    public sealed class EconomyService : IEconomyRuntimeService, ISaveSectionSource
    {
        private const int BasisPointDenominator = 10000;
        private const int GemSlots = (int)GemId.RedDiamond + 1;

        private readonly EconomyCatalog _economyCatalog;
        private readonly GemCatalog _gemCatalog;
        private readonly ToolCatalog _toolCatalog;
        private readonly VaultComplexDefinition _vaultComplex;
        private readonly EconomyInventoryService _inventory;
        private readonly EconomyToolbeltService _toolbelts;
        private readonly EconomyWallet _wallet;
        private readonly IEventBus? _events;
        private readonly EconomyOfferDefinition[] _offers;
        private readonly string[] _offerIds;
        private readonly Dictionary<string, EconomyOfferDefinition> _offersById;
        private readonly Dictionary<string, int> _upgradeLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<string> _sharedPurchasedOfferIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _featureUnlocks = new HashSet<string>(StringComparer.Ordinal);
        private readonly int[] _gemValueFacetLevels = new int[GemSlots];
        private readonly PlayerEconomyState[] _players;
        private int _globalSaleBonusBasisPoints;

        public EconomyService(
            EconomyCatalog economyCatalog,
            GemCatalog gemCatalog,
            ToolCatalog toolCatalog,
            VaultComplexDefinition vaultComplex,
            EconomyInventoryService inventory,
            EconomyToolbeltService toolbelts,
            EconomyWallet wallet,
            IEventBus? events = null)
        {
            _economyCatalog = economyCatalog ?? throw new ArgumentNullException(nameof(economyCatalog));
            _gemCatalog = gemCatalog ?? throw new ArgumentNullException(nameof(gemCatalog));
            _toolCatalog = toolCatalog ?? throw new ArgumentNullException(nameof(toolCatalog));
            _vaultComplex = vaultComplex ?? throw new ArgumentNullException(nameof(vaultComplex));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            _toolbelts = toolbelts ?? throw new ArgumentNullException(nameof(toolbelts));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _events = events;

            var errors = new List<string>();
            ValidateCatalogSet(errors);
            if (errors.Count != 0)
            {
                throw new InvalidOperationException("Economy catalog is invalid: " + string.Join(" ", errors));
            }

            if (_vaultComplex.MaxPlayers <= 0 || _vaultComplex.MaxPlayers > GameplayConstraints.MaxPlayers)
            {
                throw new InvalidOperationException("Vault complex player count is outside the supported co-op constraint.");
            }

            var sorted = new List<EconomyOfferDefinition>();
            for (int i = 0; i < _economyCatalog.Offers.Count; i++)
            {
                if (_economyCatalog.Offers[i] != null)
                {
                    sorted.Add(_economyCatalog.Offers[i]);
                }
            }

            sorted.Sort(CompareOffers);
            _offers = sorted.ToArray();
            _offerIds = new string[_offers.Length];
            _offersById = new Dictionary<string, EconomyOfferDefinition>(StringComparer.Ordinal);
            for (int i = 0; i < _offers.Length; i++)
            {
                _offerIds[i] = _offers[i].OfferId;
                _offersById.Add(_offers[i].OfferId, _offers[i]);
            }

            _players = new PlayerEconomyState[_vaultComplex.MaxPlayers];
            for (int i = 0; i < _players.Length; i++)
            {
                _players[i] = new PlayerEconomyState();
            }
        }

        public string SaveSectionKey => "economy.shop";

        public int SaveSectionVersion => 1;

        public int MaxPlayers => _players.Length;

        public IWallet SharedWallet => _wallet;

        public int GlobalSaleBonusBasisPoints => _globalSaleBonusBasisPoints;

        public void EnsurePlayer(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerEconomyState state = _players[playerIndex];
            state.Touched = true;
            _inventory.GetOrCreateBag(playerIndex, _vaultComplex.StartingBagCapacity);
            _toolbelts.GetOrCreateToolbelt(playerIndex);
            ApplyBagCapacity(playerIndex);
        }

        public SaleQuote QuoteGemSale(IReadOnlyList<GemStack> gems)
        {
            GemStack[] normalized = NormalizeGemComposition(gems);
            var lines = new List<SaleLine>(normalized.Length);
            long totalCents = 0L;
            for (int i = 0; i < normalized.Length; i++)
            {
                long unitPrice = GetCurrentUnitPriceCents(normalized[i].Gem);
                long subtotal = checked(unitPrice * normalized[i].Count);
                totalCents = checked(totalCents + subtotal);
                lines.Add(new SaleLine(normalized[i], unitPrice, subtotal));
            }

            return new SaleQuote(lines.ToArray(), totalCents);
        }

        public SaleResult FenceGems(int playerIndex, IReadOnlyList<GemStack> gems)
        {
            ValidatePlayerIndex(playerIndex);
            EnsurePlayer(playerIndex);
            GemStack[] normalized = NormalizeGemComposition(gems);
            SaleQuote quote = QuoteGemSale(normalized);
            if (quote.TotalGemCount <= 0L)
            {
                return Failure(playerIndex, quote, "No gems were offered for sale.");
            }

            IInventoryBag bag;
            if (!_inventory.TryGetBag(playerIndex, out bag))
            {
                return Failure(playerIndex, quote, "The player has no inventory bag.");
            }

            if (!HasComposition(bag, normalized))
            {
                return Failure(playerIndex, quote, "The player's bag does not contain the requested gem composition.");
            }

            if (!CanDeposit(quote))
            {
                return Failure(playerIndex, quote, "The shared wallet cannot represent this sale without overflowing fixed-point currency.");
            }

            if (!TryWithdrawComposition(bag, normalized, BagChangeReason.FenceWithdrawal))
            {
                return Failure(playerIndex, quote, "The bag composition changed before the fence withdrawal completed.");
            }

            return CompleteRemovedSale(playerIndex, quote);
        }

        public SaleResult FenceBag(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            EnsurePlayer(playerIndex);
            IInventoryBag bag;
            if (!_inventory.TryGetBag(playerIndex, out bag))
            {
                return new SaleResult(playerIndex, new SaleQuote(Array.Empty<SaleLine>(), 0L), false, "The player has no inventory bag.");
            }

            SaleQuote quote = QuoteGemSale(bag.Contents);
            if (quote.TotalGemCount <= 0L)
            {
                return Failure(playerIndex, quote, "The bag is empty.");
            }

            if (!CanDeposit(quote))
            {
                return Failure(playerIndex, quote, "The shared wallet cannot represent this sale without overflowing fixed-point currency.");
            }

            bag.Empty(BagChangeReason.FenceWithdrawal);
            return CompleteRemovedSale(playerIndex, quote);
        }

        public SaleResult FenceRemovedGems(int playerIndex, IReadOnlyList<GemStack> gems)
        {
            ValidatePlayerIndex(playerIndex);
            GemStack[] normalized = NormalizeGemComposition(gems);
            SaleQuote quote = QuoteGemSale(normalized);
            if (quote.TotalGemCount <= 0L)
            {
                return Failure(playerIndex, quote, "No gems were offered for sale.");
            }

            if (!CanDeposit(quote))
            {
                return Failure(playerIndex, quote, "The shared wallet cannot represent this sale without overflowing fixed-point currency.");
            }

            return CompleteRemovedSale(playerIndex, quote);
        }

        public bool TryGetOffer(string offerId, out ShopOffer offer)
        {
            EconomyOfferDefinition? definition;
            if (_offersById.TryGetValue(offerId ?? string.Empty, out definition))
            {
                offer = definition.ToContractOffer();
                return true;
            }

            offer = null!;
            return false;
        }

        public PurchaseResult TryPurchase(string offerId, int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            EnsurePlayer(playerIndex);
            EconomyOfferDefinition? definition;
            if (!_offersById.TryGetValue(offerId ?? string.Empty, out definition))
            {
                return new PurchaseResult(offerId ?? string.Empty, false, 0L, "Unknown black-market offer.");
            }

            EconomyOfferState state = EvaluateOffer(definition, playerIndex);
            if (!state.CanPurchase)
            {
                return new PurchaseResult(definition.OfferId, false, 0L, state.UnavailableReason);
            }

            long cost = state.CurrentCostCents;
            if (!_wallet.TrySpend(new CurrencyAmount(CurrencyKind.Dollars, cost), CurrencyTransactionReason.Purchase))
            {
                return new PurchaseResult(definition.OfferId, false, 0L, "Insufficient funds.");
            }

            ApplyPurchase(definition, playerIndex, true);
            var result = new PurchaseResult(definition.OfferId, true, cost, string.Empty);
            if (_events != null)
            {
                _events.Publish(new PurchaseCompletedEvent(result, playerIndex));
            }

            return result;
        }

        public IReadOnlyList<string> GetOfferIds()
        {
            return (string[])_offerIds.Clone();
        }

        public bool TryGetOfferState(string offerId, int playerIndex, out EconomyOfferState state)
        {
            ValidatePlayerIndex(playerIndex);
            EconomyOfferDefinition? definition;
            if (_offersById.TryGetValue(offerId ?? string.Empty, out definition))
            {
                state = EvaluateOffer(definition, playerIndex);
                return true;
            }

            state = null!;
            return false;
        }

        public IReadOnlyList<EconomyOfferState> GetOfferStates(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            var result = new EconomyOfferState[_offers.Length];
            for (int i = 0; i < _offers.Length; i++)
            {
                result[i] = EvaluateOffer(_offers[i], playerIndex);
            }

            return result;
        }

        public int GetGemValueFacetLevel(GemId gem)
        {
            return _gemValueFacetLevels[GemIndex(gem)];
        }

        public int GetGemValueBonusBasisPoints(GemId gem)
        {
            return checked(GetGemValueFacetLevel(gem) * _economyCatalog.GemValueFacetStepBasisPoints);
        }

        public bool TryAddGemValueFacet(GemId gem)
        {
            int index = GemIndex(gem);
            if (_gemValueFacetLevels[index] >= _economyCatalog.MaxGemValueFacetLevel)
            {
                return false;
            }

            _gemValueFacetLevels[index]++;
            if (_events != null)
            {
                _events.Publish(new GemPriceModifierChangedEvent(gem, _gemValueFacetLevels[index], GetGemValueBonusBasisPoints(gem), _globalSaleBonusBasisPoints));
            }

            return true;
        }

        public void AddGlobalSaleBonusBasisPoints(int basisPoints)
        {
            if (basisPoints < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(basisPoints), "Global sale bonus deltas cannot be negative.");
            }

            int previous = _globalSaleBonusBasisPoints;
            long next = checked((long)previous + basisPoints);
            _globalSaleBonusBasisPoints = next >= _economyCatalog.MaxGlobalSaleBonusBasisPoints ? _economyCatalog.MaxGlobalSaleBonusBasisPoints : (int)next;
            if (_events != null && _globalSaleBonusBasisPoints != previous)
            {
                _events.Publish(new GlobalSaleBonusChangedEvent(previous, _globalSaleBonusBasisPoints));
            }
        }

        public long GetCurrentUnitPriceCents(GemId gem)
        {
            GemDefinition definition;
            if (!_gemCatalog.TryGet(gem, out definition))
            {
                throw new ArgumentException($"Gem {gem} is missing from the gem catalog.", nameof(gem));
            }

            int bonus = checked(GetGemValueBonusBasisPoints(gem) + _globalSaleBonusBasisPoints);
            return MultiplyBasisPointsRoundHalfUp(definition.BaseFenceValueCents, BasisPointDenominator + bonus);
        }

        public int GetHighestOwnedBagTier(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            return _players[playerIndex].HighestOwnedBagTier;
        }

        public long GetBaseBagCapacity(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            int tier = _players[playerIndex].HighestOwnedBagTier;
            if (tier <= 0)
            {
                return _vaultComplex.StartingBagCapacity;
            }

            BagUpgradeDefinition bag;
            if (!_economyCatalog.TryGetBagUpgrade(tier, out bag))
            {
                throw new InvalidOperationException($"Player {playerIndex} owns missing bag tier {tier}.");
            }

            return bag.Capacity;
        }

        public long GetEffectiveBagCapacity(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerEconomyState state = _players[playerIndex];
            long basePlusFlat = checked(GetBaseBagCapacity(playerIndex) + state.BagCapacityFlatBonus);
            return checked(basePlusFlat * (BasisPointDenominator + state.BagCapacityBonusBasisPoints) / BasisPointDenominator);
        }

        public void AddBagCapacityFlatBonus(int playerIndex, long capacityDelta)
        {
            ValidatePlayerIndex(playerIndex);
            if (capacityDelta < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(capacityDelta), "Bag capacity bonus cannot be negative.");
            }

            if (capacityDelta == 0L)
            {
                return;
            }

            PlayerEconomyState state = _players[playerIndex];
            state.Touched = true;
            state.BagCapacityFlatBonus = checked(state.BagCapacityFlatBonus + capacityDelta);
            ApplyBagCapacity(playerIndex);
        }

        public void AddBagCapacityBonusBasisPoints(int playerIndex, int basisPointsDelta)
        {
            ValidatePlayerIndex(playerIndex);
            if (basisPointsDelta < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(basisPointsDelta), "Bag capacity percentage bonus cannot be negative.");
            }

            if (basisPointsDelta == 0)
            {
                return;
            }

            PlayerEconomyState state = _players[playerIndex];
            state.Touched = true;
            long nextBonus = checked((long)state.BagCapacityBonusBasisPoints + basisPointsDelta);
            state.BagCapacityBonusBasisPoints = nextBonus >= _economyCatalog.MaxBagCapacityBonusBasisPoints
                ? _economyCatalog.MaxBagCapacityBonusBasisPoints
                : (int)nextBonus;
            ApplyBagCapacity(playerIndex);
        }

        public bool IsToolUnlocked(int playerIndex, ToolId tool)
        {
            ValidatePlayerIndex(playerIndex);
            IPlayerToolbelt toolbelt;
            return _toolbelts.TryGetToolbelt(playerIndex, out toolbelt) && toolbelt.IsToolUnlocked(tool);
        }

        public bool IsFeatureUnlocked(string targetId)
        {
            if (string.IsNullOrWhiteSpace(targetId))
            {
                return false;
            }

            return _featureUnlocks.Contains(targetId);
        }

        public bool IsMachineEntitled(MachineInstanceId machine)
        {
            string direct = EconomyTargetIds.MachineFeature(machine);
            if (!string.IsNullOrEmpty(direct))
            {
                return IsFeatureUnlocked(direct);
            }

            switch (machine.Kind)
            {
                case MachineKind.FloorChute:
                    if (machine.Chamber != ChamberId.Hoard || machine.Index < 0 || machine.Index >= 64)
                    {
                        return false;
                    }

                    return IsFeatureUnlocked(EconomyTargetIds.FloorChuteRow(machine.Chamber, machine.Index / 8));
                case MachineKind.TransportDrone:
                    return machine.Index >= 0 && machine.Index < EconomyCatalog.TransportDroneCount && IsFeatureUnlocked(EconomyTargetIds.TransportDrone(machine.Index));
                case MachineKind.Phantom:
                    return machine.Index >= 0 && machine.Index < EconomyCatalog.PhantomCount && IsFeatureUnlocked(EconomyTargetIds.Phantom(machine.Index));
                default:
                    return false;
            }
        }

        public int GetMachineUpgradeLevel(string targetId)
        {
            int level;
            return !string.IsNullOrWhiteSpace(targetId) && _upgradeLevels.TryGetValue(targetId, out level) ? level : 0;
        }

        public EconomySnapshot CaptureState()
        {
            var union = new HashSet<string>(_sharedPurchasedOfferIds, StringComparer.Ordinal);
            for (int player = 0; player < _players.Length; player++)
            {
                foreach (string offerId in _players[player].PurchasedOfferIds)
                {
                    union.Add(offerId);
                }
            }

            var purchased = new List<string>(union);
            purchased.Sort(StringComparer.Ordinal);
            return new EconomySnapshot
            {
                Wallet = _wallet.CaptureState(),
                PurchasedOfferIds = purchased.ToArray()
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
                _wallet.RestoreState(snapshot.Wallet);
            }

            var shared = new List<string>();
            var playerZero = new List<string>();
            string[] purchased = snapshot.PurchasedOfferIds ?? Array.Empty<string>();
            for (int i = 0; i < purchased.Length; i++)
            {
                EconomyOfferDefinition? definition;
                if (!_offersById.TryGetValue(purchased[i], out definition))
                {
                    throw new InvalidOperationException($"Economy snapshot contains unknown offer '{purchased[i]}'.");
                }

                if (definition.PurchaseScope == EconomyPurchaseScope.Shared)
                {
                    shared.Add(purchased[i]);
                }
                else
                {
                    playerZero.Add(purchased[i]);
                }
            }

            RestoreShopState(new EconomyShopSaveState
            {
                SharedPurchasedOfferIds = shared.ToArray(),
                Players = new[]
                {
                    new EconomyPlayerSaveState
                    {
                        PlayerIndex = 0,
                        HighestOwnedBagTier = HighestBagTierFromOffers(playerZero),
                        PurchasedOfferIds = playerZero.ToArray()
                    }
                },
                GemPriceModifiers = Array.Empty<GemPriceModifierSaveState>(),
                GlobalSaleBonusBasisPoints = 0
            });
        }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            var shared = new List<string>(_sharedPurchasedOfferIds);
            shared.Sort(StringComparer.Ordinal);

            var playerStates = new List<EconomyPlayerSaveState>();
            for (int i = 0; i < _players.Length; i++)
            {
                PlayerEconomyState player = _players[i];
                if (!player.Touched)
                {
                    continue;
                }

                var purchased = new List<string>(player.PurchasedOfferIds);
                purchased.Sort(StringComparer.Ordinal);
                playerStates.Add(new EconomyPlayerSaveState
                {
                    PlayerIndex = i,
                    HighestOwnedBagTier = player.HighestOwnedBagTier,
                    BagCapacityFlatBonus = player.BagCapacityFlatBonus,
                    BagCapacityBonusBasisPoints = player.BagCapacityBonusBasisPoints,
                    PurchasedOfferIds = purchased.ToArray()
                });
            }

            var priceModifiers = new List<GemPriceModifierSaveState>();
            for (int i = 1; i < _gemValueFacetLevels.Length; i++)
            {
                if (_gemValueFacetLevels[i] != 0)
                {
                    priceModifiers.Add(new GemPriceModifierSaveState
                    {
                        Gem = (GemId)i,
                        FacetLevel = _gemValueFacetLevels[i]
                    });
                }
            }

            return serializer.Serialize(new EconomyShopSaveState
            {
                SharedPurchasedOfferIds = shared.ToArray(),
                Players = playerStates.ToArray(),
                GemPriceModifiers = priceModifiers.ToArray(),
                GlobalSaleBonusBasisPoints = _globalSaleBonusBasisPoints
            });
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != SaveSectionVersion)
            {
                throw new InvalidOperationException($"Unsupported economy save version {version}; a migration must be registered first.");
            }

            EconomyShopSaveState state = serializer.Deserialize<EconomyShopSaveState>(json);
            RestoreShopState(state);
            if (_events != null)
            {
                _events.Publish(new EconomyStateRestoredEvent(SaveSectionKey));
            }
        }

        private void RestoreShopState(EconomyShopSaveState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            ValidateNoDuplicates(state.SharedPurchasedOfferIds, "shared purchase");
            string[] shared = state.SharedPurchasedOfferIds ?? Array.Empty<string>();
            EconomyPlayerSaveState[] players = state.Players ?? Array.Empty<EconomyPlayerSaveState>();
            GemPriceModifierSaveState[] modifiers = state.GemPriceModifiers ?? Array.Empty<GemPriceModifierSaveState>();

            for (int i = 0; i < shared.Length; i++)
            {
                EconomyOfferDefinition definition = RequireKnownOffer(shared[i]);
                if (definition.PurchaseScope != EconomyPurchaseScope.Shared)
                {
                    throw new InvalidOperationException($"Per-player offer '{definition.OfferId}' cannot appear in shared purchase state.");
                }
            }

            var seenPlayers = new HashSet<int>();
            for (int i = 0; i < players.Length; i++)
            {
                EconomyPlayerSaveState player = players[i];
                ValidatePlayerIndex(player.PlayerIndex);
                if (!seenPlayers.Add(player.PlayerIndex))
                {
                    throw new InvalidOperationException($"Duplicate economy player state for player {player.PlayerIndex}.");
                }

                ValidateNoDuplicates(player.PurchasedOfferIds, "player purchase");
                string[] purchased = player.PurchasedOfferIds ?? Array.Empty<string>();
                for (int offerIndex = 0; offerIndex < purchased.Length; offerIndex++)
                {
                    EconomyOfferDefinition definition = RequireKnownOffer(purchased[offerIndex]);
                    if (definition.PurchaseScope != EconomyPurchaseScope.PerPlayer)
                    {
                        throw new InvalidOperationException($"Shared offer '{definition.OfferId}' cannot appear in player purchase state.");
                    }
                }

                if (player.HighestOwnedBagTier < 0 || player.HighestOwnedBagTier > EconomyCatalog.PurchasableBagUpgradeCount)
                {
                    throw new InvalidOperationException($"Player {player.PlayerIndex} has invalid bag tier {player.HighestOwnedBagTier}.");
                }

                if (player.HighestOwnedBagTier != HighestBagTierFromOffers(player.PurchasedOfferIds ?? Array.Empty<string>()))
                {
                    throw new InvalidOperationException($"Player {player.PlayerIndex} bag tier does not match purchased bag offers.");
                }

                if (player.BagCapacityFlatBonus < 0L || player.BagCapacityBonusBasisPoints < 0 || player.BagCapacityBonusBasisPoints > _economyCatalog.MaxBagCapacityBonusBasisPoints)
                {
                    throw new InvalidOperationException($"Player {player.PlayerIndex} has invalid bag capacity modifiers.");
                }
            }

            var sharedSet = new HashSet<string>(shared, StringComparer.Ordinal);
            var playerPurchaseSets = new Dictionary<int, HashSet<string>>();
            for (int i = 0; i < players.Length; i++)
            {
                playerPurchaseSets[players[i].PlayerIndex] = new HashSet<string>(players[i].PurchasedOfferIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            }

            for (int i = 0; i < shared.Length; i++)
            {
                ValidateRestoredPrerequisite(shared[i], sharedSet, playerPurchaseSets, -1);
            }

            for (int i = 0; i < players.Length; i++)
            {
                string[] purchased = players[i].PurchasedOfferIds ?? Array.Empty<string>();
                for (int offerIndex = 0; offerIndex < purchased.Length; offerIndex++)
                {
                    ValidateRestoredPrerequisite(purchased[offerIndex], sharedSet, playerPurchaseSets, players[i].PlayerIndex);
                }
            }

            if (state.GlobalSaleBonusBasisPoints < 0 || state.GlobalSaleBonusBasisPoints > _economyCatalog.MaxGlobalSaleBonusBasisPoints)
            {
                throw new InvalidOperationException("Economy save has invalid global sale bonus.");
            }

            for (int i = 0; i < modifiers.Length; i++)
            {
                GemPriceModifierSaveState modifier = modifiers[i];
                GemIndex(modifier.Gem);
                if (modifier.FacetLevel < 0 || modifier.FacetLevel > _economyCatalog.MaxGemValueFacetLevel)
                {
                    throw new InvalidOperationException($"Gem {modifier.Gem} has invalid value facet level {modifier.FacetLevel}.");
                }

                for (int j = i + 1; j < modifiers.Length; j++)
                {
                    if (modifiers[j].Gem == modifier.Gem)
                    {
                        throw new InvalidOperationException($"Gem {modifier.Gem} price modifier is duplicated.");
                    }
                }
            }

            _sharedPurchasedOfferIds.Clear();
            _featureUnlocks.Clear();
            _upgradeLevels.Clear();
            Array.Clear(_gemValueFacetLevels, 0, _gemValueFacetLevels.Length);
            _globalSaleBonusBasisPoints = state.GlobalSaleBonusBasisPoints;
            for (int i = 0; i < _players.Length; i++)
            {
                _players[i].Clear();
            }

            for (int i = 0; i < modifiers.Length; i++)
            {
                _gemValueFacetLevels[GemIndex(modifiers[i].Gem)] = modifiers[i].FacetLevel;
            }

            List<EconomyOfferDefinition> orderedShared = OrderedDefinitions(shared);
            for (int i = 0; i < orderedShared.Count; i++)
            {
                EconomyOfferDefinition definition = orderedShared[i];
                _sharedPurchasedOfferIds.Add(definition.OfferId);
                ApplySharedConsequences(definition, false);
            }

            for (int playerIndex = 0; playerIndex < players.Length; playerIndex++)
            {
                EconomyPlayerSaveState playerSave = players[playerIndex];
                PlayerEconomyState playerState = _players[playerSave.PlayerIndex];
                playerState.Touched = true;
                playerState.HighestOwnedBagTier = playerSave.HighestOwnedBagTier;
                playerState.BagCapacityFlatBonus = playerSave.BagCapacityFlatBonus;
                playerState.BagCapacityBonusBasisPoints = playerSave.BagCapacityBonusBasisPoints;

                List<EconomyOfferDefinition> orderedPlayerOffers = OrderedDefinitions(playerSave.PurchasedOfferIds ?? Array.Empty<string>());
                for (int i = 0; i < orderedPlayerOffers.Count; i++)
                {
                    EconomyOfferDefinition definition = orderedPlayerOffers[i];
                    playerState.PurchasedOfferIds.Add(definition.OfferId);
                    if (definition.Kind == ShopOfferKind.Tool)
                    {
                        _toolbelts.GetOrCreateToolbelt(playerSave.PlayerIndex).UnlockTool(definition.Tool);
                    }
                }

                if (playerSave.HighestOwnedBagTier > 0 || playerSave.BagCapacityFlatBonus > 0L || playerSave.BagCapacityBonusBasisPoints > 0)
                {
                    _inventory.GetOrCreateBag(playerSave.PlayerIndex, _vaultComplex.StartingBagCapacity);
                    ApplyBagCapacity(playerSave.PlayerIndex);
                }
            }
        }

        private EconomyOfferState EvaluateOffer(EconomyOfferDefinition definition, int playerIndex)
        {
            PlayerEconomyState player = _players[playerIndex];
            bool purchasedByPlayer = player.PurchasedOfferIds.Contains(definition.OfferId);
            bool purchasedBySquad = definition.PurchaseScope == EconomyPurchaseScope.Shared && _sharedPurchasedOfferIds.Contains(definition.OfferId);
            string unavailable = string.Empty;

            if (definition.PurchaseScope == EconomyPurchaseScope.PerPlayer && purchasedByPlayer)
            {
                unavailable = "Already purchased by this player.";
            }
            else if (definition.PurchaseScope == EconomyPurchaseScope.Shared && purchasedBySquad)
            {
                unavailable = "Already purchased for the squad.";
            }
            else if (definition.HasPrerequisite && !OwnsPrerequisiteForPurchase(definition, playerIndex))
            {
                unavailable = "Requires " + definition.PrerequisiteOfferId + ".";
            }

            long cost = ResolveCost(definition, playerIndex);
            if (unavailable.Length == 0 && !_wallet.CanAfford(new CurrencyAmount(CurrencyKind.Dollars, cost)))
            {
                unavailable = "Insufficient funds.";
            }

            return new EconomyOfferState(definition, cost, purchasedByPlayer, purchasedBySquad, unavailable.Length == 0, unavailable);
        }

        private bool OwnsPrerequisiteForPurchase(EconomyOfferDefinition definition, int playerIndex)
        {
            EconomyOfferDefinition? prerequisite;
            if (!_offersById.TryGetValue(definition.PrerequisiteOfferId, out prerequisite))
            {
                return false;
            }

            if (prerequisite.PurchaseScope == EconomyPurchaseScope.Shared)
            {
                return _sharedPurchasedOfferIds.Contains(prerequisite.OfferId);
            }

            if (definition.PurchaseScope == EconomyPurchaseScope.PerPlayer)
            {
                return _players[playerIndex].PurchasedOfferIds.Contains(prerequisite.OfferId);
            }

            for (int i = 0; i < _players.Length; i++)
            {
                if (_players[i].PurchasedOfferIds.Contains(prerequisite.OfferId))
                {
                    return true;
                }
            }

            return false;
        }

        private long ResolveCost(EconomyOfferDefinition definition, int playerIndex)
        {
            if (definition.Kind != ShopOfferKind.Tool || _players[playerIndex].PurchasedOfferIds.Contains(definition.OfferId))
            {
                return definition.CostCents;
            }

            bool squadOwnsCopy = false;
            for (int i = 0; i < _players.Length; i++)
            {
                if (i != playerIndex && _players[i].PurchasedOfferIds.Contains(definition.OfferId))
                {
                    squadOwnsCopy = true;
                    break;
                }
            }

            if (!squadOwnsCopy)
            {
                return definition.CostCents;
            }

            return MultiplyBasisPointsRoundHalfUp(definition.CostCents, _economyCatalog.AdditionalSquadToolCopyCostBasisPoints);
        }

        private void ApplyPurchase(EconomyOfferDefinition definition, int playerIndex, bool publishEvents)
        {
            if (definition.PurchaseScope == EconomyPurchaseScope.PerPlayer)
            {
                PlayerEconomyState player = _players[playerIndex];
                player.Touched = true;
                player.PurchasedOfferIds.Add(definition.OfferId);
                if (definition.Kind == ShopOfferKind.Tool)
                {
                    _toolbelts.GetOrCreateToolbelt(playerIndex).UnlockTool(definition.Tool);
                }
                else if (definition.Kind == ShopOfferKind.BagCapacity)
                {
                    player.HighestOwnedBagTier = Math.Max(player.HighestOwnedBagTier, definition.BagTier);
                    ApplyBagCapacity(playerIndex);
                }
            }
            else
            {
                _sharedPurchasedOfferIds.Add(definition.OfferId);
                ApplySharedConsequences(definition, publishEvents);
            }
        }

        private void ApplySharedConsequences(EconomyOfferDefinition definition, bool publishEvents)
        {
            if (definition.Kind == ShopOfferKind.MachineUnlock || definition.Kind == ShopOfferKind.Repair || definition.Kind == ShopOfferKind.Other)
            {
                _featureUnlocks.Add(definition.TargetId);
                if (publishEvents && _events != null)
                {
                    MachineInstanceId machine = definition.AffectsMachineInstance
                        ? new MachineInstanceId(definition.MachineKind, definition.Chamber, definition.MachineIndex)
                        : new MachineInstanceId(MachineKind.TubePort, ChamberId.None, -1);
                    _events.Publish(new MachineEntitlementUnlockedEvent(definition.TargetId, definition.AffectsMachineInstance, machine, definition.OfferId));
                }
            }
            else if (definition.Kind == ShopOfferKind.MachineUpgrade)
            {
                int previous = GetMachineUpgradeLevel(definition.TargetId);
                if (definition.UpgradeLevel > previous)
                {
                    _upgradeLevels[definition.TargetId] = definition.UpgradeLevel;
                    if (publishEvents && _events != null)
                    {
                        _events.Publish(new MachineUpgradeLevelChangedEvent(definition.TargetId, previous, definition.UpgradeLevel, definition.OfferId));
                    }
                }
            }
        }

        private void ApplyBagCapacity(int playerIndex)
        {
            IInventoryBag bag;
            if (_inventory.TryGetBag(playerIndex, out bag))
            {
                bag.SetCapacity(GetEffectiveBagCapacity(playerIndex));
            }
        }

        private SaleResult CompleteRemovedSale(int playerIndex, SaleQuote quote)
        {
            _wallet.Deposit(new CurrencyAmount(CurrencyKind.Dollars, quote.TotalCents), CurrencyTransactionReason.GemSale);
            var result = new SaleResult(playerIndex, quote, true, string.Empty);
            if (_events != null)
            {
                _events.Publish(new GemsFencedEvent(result));
            }

            return result;
        }

        private bool CanDeposit(SaleQuote quote)
        {
            long balance = _wallet.GetBalance(CurrencyKind.Dollars);
            return quote.TotalCents <= long.MaxValue - balance
                && quote.TotalCents <= long.MaxValue - _wallet.LifetimeDollarCentsEarned;
        }

        private static SaleResult Failure(int playerIndex, SaleQuote quote, string reason)
        {
            return new SaleResult(playerIndex, quote, false, reason);
        }

        private static bool HasComposition(IInventoryBag bag, GemStack[] required)
        {
            var remaining = new long[GemSlots];
            IReadOnlyList<GemStack> contents = bag.Contents;
            for (int i = 0; i < contents.Count; i++)
            {
                remaining[(int)contents[i].Gem] = contents[i].Count;
            }

            for (int i = 0; i < required.Length; i++)
            {
                if (remaining[(int)required[i].Gem] < required[i].Count)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryWithdrawComposition(IInventoryBag bag, GemStack[] required, BagChangeReason reason)
        {
            var withdrawn = new List<GemStack>(required.Length);
            for (int i = 0; i < required.Length; i++)
            {
                GemTransferResult transfer = bag.Remove(required[i], reason);
                if (transfer.Transferred != required[i].Count)
                {
                    for (int rollbackIndex = 0; rollbackIndex < withdrawn.Count; rollbackIndex++)
                    {
                        bag.Add(withdrawn[rollbackIndex], BagChangeReason.Restore);
                    }

                    if (transfer.Transferred > 0L)
                    {
                        bag.Add(new GemStack(required[i].Gem, transfer.Transferred), BagChangeReason.Restore);
                    }

                    return false;
                }

                withdrawn.Add(required[i]);
            }

            return true;
        }

        private static void TryReturnComposition(IInventoryBag bag, GemStack[] contents)
        {
            for (int i = 0; i < contents.Length; i++)
            {
                bag.Add(contents[i], BagChangeReason.Restore);
            }
        }

        internal static GemStack[] NormalizeGemComposition(IReadOnlyList<GemStack> gems)
        {
            if (gems == null)
            {
                throw new ArgumentNullException(nameof(gems));
            }

            var counts = new long[GemSlots];
            for (int i = 0; i < gems.Count; i++)
            {
                GemStack stack = gems[i];
                if (!stack.IsValid)
                {
                    throw new ArgumentException($"Invalid gem stack {stack} at index {i}.", nameof(gems));
                }

                if (stack.Count == 0L)
                {
                    continue;
                }

                int index = (int)stack.Gem;
                counts[index] = checked(counts[index] + stack.Count);
            }

            int nonZero = 0;
            for (int i = 1; i < counts.Length; i++)
            {
                if (counts[i] > 0L)
                {
                    nonZero++;
                }
            }

            var normalized = new GemStack[nonZero];
            int write = 0;
            for (int i = 1; i < counts.Length; i++)
            {
                if (counts[i] > 0L)
                {
                    normalized[write++] = new GemStack((GemId)i, counts[i]);
                }
            }

            return normalized;
        }

        private static long MultiplyBasisPointsRoundHalfUp(long value, int basisPoints)
        {
            return checked((value * basisPoints + BasisPointDenominator / 2) / BasisPointDenominator);
        }

        private static int GemIndex(GemId gem)
        {
            int index = (int)gem;
            if (!Enum.IsDefined(typeof(GemId), gem) || index <= 0 || index >= GemSlots)
            {
                throw new ArgumentOutOfRangeException(nameof(gem), "Gem must be one of the fifteen canonical gem ids.");
            }

            return index;
        }

        private EconomyOfferDefinition RequireKnownOffer(string offerId)
        {
            EconomyOfferDefinition? definition;
            if (string.IsNullOrWhiteSpace(offerId) || !_offersById.TryGetValue(offerId, out definition))
            {
                throw new InvalidOperationException($"Economy save references unknown offer '{offerId}'.");
            }

            return definition;
        }

        private void ValidateRestoredPrerequisite(
            string offerId,
            HashSet<string> sharedSet,
            Dictionary<int, HashSet<string>> playerPurchaseSets,
            int playerIndex)
        {
            EconomyOfferDefinition definition = RequireKnownOffer(offerId);
            if (!definition.HasPrerequisite)
            {
                return;
            }

            EconomyOfferDefinition prerequisite = RequireKnownOffer(definition.PrerequisiteOfferId);
            bool owned;
            if (prerequisite.PurchaseScope == EconomyPurchaseScope.Shared)
            {
                owned = sharedSet.Contains(prerequisite.OfferId);
            }
            else if (playerIndex >= 0)
            {
                HashSet<string>? playerSet;
                owned = playerPurchaseSets.TryGetValue(playerIndex, out playerSet) && playerSet.Contains(prerequisite.OfferId);
            }
            else
            {
                owned = false;
                foreach (HashSet<string> playerSet in playerPurchaseSets.Values)
                {
                    if (playerSet.Contains(prerequisite.OfferId))
                    {
                        owned = true;
                        break;
                    }
                }
            }

            if (!owned)
            {
                throw new InvalidOperationException($"Economy save has offer '{offerId}' without prerequisite '{prerequisite.OfferId}'.");
            }
        }

        private int HighestBagTierFromOffers(IReadOnlyList<string> offerIds)
        {
            int highest = 0;
            for (int i = 0; i < offerIds.Count; i++)
            {
                EconomyOfferDefinition? definition;
                if (_offersById.TryGetValue(offerIds[i], out definition) && definition.Kind == ShopOfferKind.BagCapacity)
                {
                    highest = Math.Max(highest, definition.BagTier);
                }
            }

            return highest;
        }

        private List<EconomyOfferDefinition> OrderedDefinitions(IReadOnlyList<string> offerIds)
        {
            var result = new List<EconomyOfferDefinition>(offerIds.Count);
            for (int i = 0; i < offerIds.Count; i++)
            {
                result.Add(RequireKnownOffer(offerIds[i]));
            }

            result.Sort(CompareOffers);
            return result;
        }

        private static void ValidateNoDuplicates(string[]? values, string label)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string[] safeValues = values ?? Array.Empty<string>();
            for (int i = 0; i < safeValues.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(safeValues[i]) || !seen.Add(safeValues[i]))
                {
                    throw new InvalidOperationException($"Economy save contains a missing or duplicate {label} id '{safeValues[i]}'.");
                }
            }
        }

        private void ValidateCatalogSet(List<string> errors)
        {
            _economyCatalog.Validate(errors);
            for (int i = 0; i < _economyCatalog.Offers.Count; i++)
            {
                EconomyOfferDefinition offer = _economyCatalog.Offers[i];
                if (offer == null || offer.Kind != ShopOfferKind.Tool)
                {
                    continue;
                }

                ToolDefinition tool;
                if (!_toolCatalog.TryGet(offer.Tool, out tool))
                {
                    errors.Add($"Tool offer '{offer.OfferId}' references missing tool {offer.Tool}.");
                }
                else if (tool.UnlockCostCents != offer.CostCents)
                {
                    errors.Add($"Tool offer '{offer.OfferId}' cost {offer.CostCents} does not match tool catalog cost {tool.UnlockCostCents}.");
                }
            }
        }

        private void ValidatePlayerIndex(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= _players.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), $"Player index must be within 0..{_players.Length - 1}.");
            }
        }

        private static int CompareOffers(EconomyOfferDefinition left, EconomyOfferDefinition right)
        {
            int order = left.SortOrder.CompareTo(right.SortOrder);
            return order != 0 ? order : string.CompareOrdinal(left.OfferId, right.OfferId);
        }

        private sealed class PlayerEconomyState
        {
            public readonly HashSet<string> PurchasedOfferIds = new HashSet<string>(StringComparer.Ordinal);
            public bool Touched;
            public int HighestOwnedBagTier;
            public long BagCapacityFlatBonus;
            public int BagCapacityBonusBasisPoints;

            public void Clear()
            {
                PurchasedOfferIds.Clear();
                Touched = false;
                HighestOwnedBagTier = 0;
                BagCapacityFlatBonus = 0L;
                BagCapacityBonusBasisPoints = 0;
            }
        }
    }
}
