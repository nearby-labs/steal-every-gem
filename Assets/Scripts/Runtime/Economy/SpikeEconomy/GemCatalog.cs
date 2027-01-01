using System;
using System.Collections.Generic;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public static class GemCatalog
    {
        public const int GemTypeCount = 15;

        private static readonly GemDefinition[] Definitions =
        {
            new GemDefinition(GemType.Sapphire, "sapphire", "Sapphire", VaultChamber.Vault, 0, Money.FromWholeDollars(10)),
            new GemDefinition(GemType.Emerald, "emerald", "Emerald", VaultChamber.Vault, 1, Money.FromWholeDollars(20)),
            new GemDefinition(GemType.Amethyst, "amethyst", "Amethyst", VaultChamber.Vault, 2, Money.FromWholeDollars(45)),
            new GemDefinition(GemType.Ruby, "ruby", "Ruby", VaultChamber.Vault, 3, Money.FromWholeDollars(100)),
            new GemDefinition(GemType.Diamond, "diamond", "Diamond", VaultChamber.Vault, 4, Money.FromWholeDollars(160)),
            new GemDefinition(GemType.Topaz, "topaz", "Topaz", VaultChamber.Strongroom, 0, Money.FromWholeDollars(250)),
            new GemDefinition(GemType.Aquamarine, "aquamarine", "Aquamarine", VaultChamber.Strongroom, 1, Money.FromWholeDollars(400)),
            new GemDefinition(GemType.Tanzanite, "tanzanite", "Tanzanite", VaultChamber.Strongroom, 2, Money.FromWholeDollars(650)),
            new GemDefinition(GemType.Opal, "opal", "Opal", VaultChamber.Strongroom, 3, Money.FromWholeDollars(1000)),
            new GemDefinition(GemType.Alexandrite, "alexandrite", "Alexandrite", VaultChamber.Strongroom, 4, Money.FromWholeDollars(1600)),
            new GemDefinition(GemType.Peridot, "peridot", "Peridot", VaultChamber.Hoard, 0, Money.FromWholeDollars(2500)),
            new GemDefinition(GemType.Garnet, "garnet", "Garnet", VaultChamber.Hoard, 1, Money.FromWholeDollars(4000)),
            new GemDefinition(GemType.Spinel, "spinel", "Spinel", VaultChamber.Hoard, 2, Money.FromWholeDollars(6500)),
            new GemDefinition(GemType.Morganite, "morganite", "Morganite", VaultChamber.Hoard, 3, Money.FromWholeDollars(10000)),
            new GemDefinition(GemType.RedDiamond, "red_diamond", "Red Diamond", VaultChamber.Hoard, 4, Money.FromWholeDollars(16000))
        };

        static GemCatalog()
        {
            for (int i = 0; i < Definitions.Length; i++)
            {
                if ((int)Definitions[i].GemType != i)
                {
                    throw new InvalidOperationException("Gem catalog definitions must be declared in contiguous GemType order.");
                }
            }
        }

        public static IReadOnlyList<GemDefinition> All => Definitions;

        public static GemDefinition Get(GemType gemType)
        {
            return Definitions[GetIndex(gemType)];
        }

        public static int GetIndex(GemType gemType)
        {
            int index = (int)gemType;
            if (index < 0 || index >= Definitions.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(gemType), gemType, "Unknown gem type.");
            }

            return index;
        }

        public static bool IsDefined(GemType gemType)
        {
            int index = (int)gemType;
            return index >= 0 && index < Definitions.Length;
        }
    }
}
