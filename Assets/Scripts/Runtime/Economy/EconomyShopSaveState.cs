#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    [Serializable]
    public sealed class EconomyPlayerSaveState
    {
        public int PlayerIndex;
        public int HighestOwnedBagTier;
        public long BagCapacityFlatBonus;
        public int BagCapacityBonusBasisPoints;
        public string[] PurchasedOfferIds = Array.Empty<string>();
    }

    [Serializable]
    public sealed class GemPriceModifierSaveState
    {
        public GemId Gem;
        public int FacetLevel;
    }

    [Serializable]
    public sealed class EconomyShopSaveState
    {
        public string[] SharedPurchasedOfferIds = Array.Empty<string>();
        public EconomyPlayerSaveState[] Players = Array.Empty<EconomyPlayerSaveState>();
        public GemPriceModifierSaveState[] GemPriceModifiers = Array.Empty<GemPriceModifierSaveState>();
        public int GlobalSaleBonusBasisPoints;
    }
}
