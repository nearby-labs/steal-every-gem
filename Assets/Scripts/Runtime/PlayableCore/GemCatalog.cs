using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace StealEveryGem.PlayableCore
{
    public enum ChamberId
    {
        Vault = 0,
        Strongroom = 1,
        Hoard = 2,
    }

    public enum GemTypeId
    {
        Sapphire = 0,
        Emerald = 1,
        Amethyst = 2,
        Ruby = 3,
        Diamond = 4,
        Topaz = 5,
        Aquamarine = 6,
        Garnet = 7,
        Tanzanite = 8,
        Alexandrite = 9,
        Peridot = 10,
        Spinel = 11,
        FireOpal = 12,
        BlackDiamond = 13,
        RedDiamond = 14,
    }

    public sealed class GemDefinition
    {
        public GemDefinition(
            GemTypeId id,
            string displayName,
            ChamberId chamber,
            int layerIndex,
            long baseValueCents,
            int hardness,
            ulong count)
        {
            Id = id;
            DisplayName = displayName;
            Chamber = chamber;
            LayerIndex = layerIndex;
            BaseValueCents = baseValueCents;
            Hardness = hardness;
            Count = count;
        }

        public GemTypeId Id { get; }
        public string DisplayName { get; }
        public ChamberId Chamber { get; }
        public int LayerIndex { get; }
        public long BaseValueCents { get; }
        public int Hardness { get; }
        public ulong Count { get; }
    }

    public sealed class ChamberDefinition
    {
        public ChamberDefinition(ChamberId id, string displayName, ulong totalGems, GemDefinition[] layers)
        {
            Id = id;
            DisplayName = displayName;
            TotalGems = totalGems;
            Layers = new ReadOnlyCollection<GemDefinition>(layers);
        }

        public ChamberId Id { get; }
        public string DisplayName { get; }
        public ulong TotalGems { get; }
        public ReadOnlyCollection<GemDefinition> Layers { get; }
    }

    public static class GemCatalog
    {
        public const int GemTypeCount = 15;
        public const int LayersPerChamber = 5;

        private static readonly GemDefinition[] Definitions =
        {
            new GemDefinition(GemTypeId.Sapphire, "Sapphire", ChamberId.Vault, 0, 1_000, 1, 300_000),
            new GemDefinition(GemTypeId.Emerald, "Emerald", ChamberId.Vault, 1, 1_900, 2, 250_000),
            new GemDefinition(GemTypeId.Amethyst, "Amethyst", ChamberId.Vault, 2, 3_300, 3, 200_000),
            new GemDefinition(GemTypeId.Ruby, "Ruby", ChamberId.Vault, 3, 5_600, 4, 150_000),
            new GemDefinition(GemTypeId.Diamond, "Diamond", ChamberId.Vault, 4, 9_000, 5, 100_000),

            new GemDefinition(GemTypeId.Topaz, "Topaz", ChamberId.Strongroom, 0, 15_000, 4, 3_000_000),
            new GemDefinition(GemTypeId.Aquamarine, "Aquamarine", ChamberId.Strongroom, 1, 25_500, 5, 2_500_000),
            new GemDefinition(GemTypeId.Garnet, "Garnet", ChamberId.Strongroom, 2, 43_500, 6, 2_000_000),
            new GemDefinition(GemTypeId.Tanzanite, "Tanzanite", ChamberId.Strongroom, 3, 74_000, 7, 1_500_000),
            new GemDefinition(GemTypeId.Alexandrite, "Alexandrite", ChamberId.Strongroom, 4, 126_000, 8, 1_000_000),

            new GemDefinition(GemTypeId.Peridot, "Peridot", ChamberId.Hoard, 0, 214_000, 7, 30_000_000),
            new GemDefinition(GemTypeId.Spinel, "Spinel", ChamberId.Hoard, 1, 406_000, 8, 25_000_000),
            new GemDefinition(GemTypeId.FireOpal, "Fire Opal", ChamberId.Hoard, 2, 770_000, 9, 20_000_000),
            new GemDefinition(GemTypeId.BlackDiamond, "Black Diamond", ChamberId.Hoard, 3, 1_460_000, 10, 15_000_000),
            new GemDefinition(GemTypeId.RedDiamond, "Red Diamond", ChamberId.Hoard, 4, 2_772_000, 11, 10_000_000),
        };

        private static readonly ReadOnlyCollection<GemDefinition> ReadOnlyDefinitions =
            new ReadOnlyCollection<GemDefinition>(Definitions);

        private static readonly ReadOnlyCollection<ChamberDefinition> Chambers =
            new ReadOnlyCollection<ChamberDefinition>(new[]
            {
                BuildChamber(ChamberId.Vault, "The Vault", 1_000_000UL),
                BuildChamber(ChamberId.Strongroom, "The Strongroom", 10_000_000UL),
                BuildChamber(ChamberId.Hoard, "The Hoard", 100_000_000UL),
            });

        public static IReadOnlyList<GemDefinition> All => ReadOnlyDefinitions;
        public static IReadOnlyList<ChamberDefinition> AllChambers => Chambers;

        public static GemDefinition Get(GemTypeId id)
        {
            return Definitions[(int)id];
        }

        public static ChamberDefinition GetChamber(ChamberId id)
        {
            return Chambers[(int)id];
        }

        public static IEnumerable<GemDefinition> LayersFor(ChamberId chamber)
        {
            return Definitions.Where(definition => definition.Chamber == chamber);
        }

        private static ChamberDefinition BuildChamber(ChamberId id, string displayName, ulong expectedTotal)
        {
            var layers = Definitions.Where(definition => definition.Chamber == id).ToArray();
            if (layers.Length != LayersPerChamber)
            {
                throw new InvalidOperationException($"Chamber {id} has {layers.Length} layers instead of {LayersPerChamber}.");
            }

            ulong total = layers.Aggregate<GemDefinition, ulong>(0, (sum, definition) => sum + definition.Count);
            if (total != expectedTotal)
            {
                throw new InvalidOperationException($"Chamber {id} total {total} does not match expected {expectedTotal}.");
            }

            return new ChamberDefinition(id, displayName, expectedTotal, layers);
        }
    }
}
