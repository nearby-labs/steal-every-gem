#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    /// <summary>Runtime query state for one black-market row in the context of one purchasing player.</summary>
    public sealed class EconomyOfferState
    {
        public EconomyOfferState(
            EconomyOfferDefinition definition,
            long currentCostCents,
            bool purchasedByPlayer,
            bool purchasedBySquad,
            bool canPurchase,
            string unavailableReason)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            CurrentCostCents = currentCostCents;
            PurchasedByPlayer = purchasedByPlayer;
            PurchasedBySquad = purchasedBySquad;
            CanPurchase = canPurchase;
            UnavailableReason = unavailableReason ?? string.Empty;
        }

        public EconomyOfferDefinition Definition { get; }
        public string OfferId => Definition.OfferId;
        public string DisplayName => Definition.DisplayName;
        public string Category => Definition.Category;
        public string Description => Definition.Description;
        public ShopOfferKind Kind => Definition.Kind;
        public string TargetId => Definition.TargetId;
        public long ListCostCents => Definition.CostCents;
        public long CurrentCostCents { get; }
        public bool PurchasedByPlayer { get; }
        public bool PurchasedBySquad { get; }
        public bool CanPurchase { get; }
        public string UnavailableReason { get; }
    }

    /// <summary>
    /// Economy-owned runtime surface beyond the deliberately small foundation contract.
    /// UI, progression, machine, player, and QA lanes should consume these exact hooks instead of duplicating rules.
    /// </summary>
    public interface IEconomyRuntimeService : IEconomyService
    {
        int MaxPlayers { get; }

        void EnsurePlayer(int playerIndex);

        SaleResult FenceBag(int playerIndex);

        /// <summary>Fences a batch that a logistics system has already withdrawn from inventory.</summary>
        SaleResult FenceRemovedGems(int playerIndex, IReadOnlyList<GemStack> gems);

        IReadOnlyList<string> GetOfferIds();

        bool TryGetOfferState(string offerId, int playerIndex, out EconomyOfferState state);

        IReadOnlyList<EconomyOfferState> GetOfferStates(int playerIndex);

        int GetGemValueFacetLevel(GemId gem);

        int GetGemValueBonusBasisPoints(GemId gem);

        int GlobalSaleBonusBasisPoints { get; }

        /// <summary>Adds one deterministic gem-value facet level. Returns false when already at the configured cap.</summary>
        bool TryAddGemValueFacet(GemId gem);

        void AddGlobalSaleBonusBasisPoints(int basisPoints);

        long GetCurrentUnitPriceCents(GemId gem);

        int GetHighestOwnedBagTier(int playerIndex);

        long GetBaseBagCapacity(int playerIndex);

        long GetEffectiveBagCapacity(int playerIndex);

        void AddBagCapacityFlatBonus(int playerIndex, long capacityDelta);

        void AddBagCapacityBonusBasisPoints(int playerIndex, int basisPointsDelta);

        bool IsToolUnlocked(int playerIndex, ToolId tool);

        bool IsFeatureUnlocked(string targetId);

        bool IsMachineEntitled(MachineInstanceId machine);

        int GetMachineUpgradeLevel(string targetId);
    }
}
