using System;
using System.Text;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public static class SpikeEconomyTuning
    {
        public const int BagTrackLength = 44;
        public const string HandsToolId = "tool.hands";
        public const string StartingBagItemId = "bag.00_dust_pouch";

        private static readonly string[] BagNames =
        {
            "Dust Pouch",
            "Belt Pouch",
            "Canvas Satchel",
            "Rogue Satchel",
            "Brass-Clasp Bag",
            "Reinforced Satchel",
            "Gem Runner Bag",
            "Deep-Pocket Duffel",
            "Velvet-Lined Case",
            "Night-Market Holdall",
            "Burglar Rucksack",
            "Hidden-Seam Rucksack",
            "Tally Sack",
            "Counting-House Bag",
            "Grifter Case",
            "Sorter Case",
            "Liftline Duffel",
            "Vault Sack",
            "Copperlock Trunk",
            "Double-Decker Trunk",
            "Smuggler Strongbag",
            "Lattice-Weave Sack",
            "Ironmouth Carryall",
            "Blackout Carryall",
            "Crystal Mule",
            "Lode Bearer",
            "Quarry Tote",
            "Silklined Vault Bag",
            "Chainmail Gamebag",
            "Hollowheel Pack",
            "Rivetjack Trunk",
            "Brineproof Hauler",
            "Cablewinch Pack",
            "Blast-Proof Valise",
            "Quickstep Portmanteau",
            "Silkline Crane Bag",
            "Arc-Locked Coffer",
            "Deepvault Reliquary",
            "Millioncount Mule",
            "Redcarpet Hauler",
            "Phantom-Seam Strongbox",
            "Bullionleaf Trunk",
            "Ceilingbreaker Case",
            "Last-Light Vault Sack"
        };

        // Starting capacity is the confirmed 30. The curve is intentionally geometric, with
        // reference-observed capacities pinned at 6,358 / 29,137 / 52,675 / 314,887.
        private static readonly long[] BagCapacities =
        {
            30L, 38L, 49L, 62L, 79L, 101L, 128L, 150L, 208L, 265L, 338L,
            431L, 549L, 699L, 891L, 1135L, 1446L, 1842L, 2346L, 2990L, 3809L, 4853L,
            6358L, 7877L, 10035L, 12785L, 16289L, 20752L, 29137L, 33685L, 42916L, 52675L,
            69660L, 88750L, 113071L, 144057L, 183534L, 233830L, 314887L, 379548L, 483560L,
            616075L, 784904L, 1000000L
        };

        // Prices are whole-dollar starting tuning. They rise faster than capacity so carrying
        // logistics remain a decision after deeper gem values begin compounding.
        private static readonly long[] BagPricesDollars =
        {
            0L, 250L, 400L, 640L, 1000L, 1600L, 2600L, 4200L, 6800L, 11000L,
            17000L, 28000L, 45000L, 72000L, 110000L, 180000L, 300000L, 470000L, 760000L,
            1200000L, 1900000L, 3100000L, 5000000L, 8000000L, 13000000L, 21000000L,
            33000000L, 53000000L, 85000000L, 140000000L, 220000000L, 350000000L, 560000000L,
            900000000L, 1400000000L, 2300000000L, 3700000000L, 5900000000L, 9500000000L,
            15000000000L, 24000000000L, 39000000000L, 62000000000L, 100000000000L
        };

        private static readonly long[] ToolPricesDollars =
        {
            0L, 4000L, 12000L, 150000L, 1500000L, 10000000L, 160000000L, 680000000L, 2800000000L
        };

        static SpikeEconomyTuning()
        {
            if (BagNames.Length != BagTrackLength || BagCapacities.Length != BagTrackLength || BagPricesDollars.Length != BagTrackLength)
            {
                throw new InvalidOperationException("Bag tuning tables must all contain exactly 44 entries.");
            }
        }

        public static ToolDefinition[] CreateToolDefinitions()
        {
            return new[]
            {
                new ToolDefinition(HandsToolId, "Bare Hands", "CLICK GRAB", ToolCollectionMode.ManualGrab, 0, 3L, 6L, 12L),
                new ToolDefinition("tool.bucket", "Bucket", "CLICK SCOOP", ToolCollectionMode.Scoop, 1, 18L, 30L, 60L),
                new ToolDefinition("tool.suitcase", "Suitcase", "CLICK SWEEP", ToolCollectionMode.ContainerSweep, 2, 45L, 75L, 150L),
                new ToolDefinition("tool.gem_vac", "Gem Vac", "HOLD VACUUM", ToolCollectionMode.VacuumPulse, 3, 85L, 170L, 340L),
                new ToolDefinition("tool.backpack_vac", "Backpack Vac", "HOLD VACUUM", ToolCollectionMode.VacuumStream, 4, 210L, 420L, 840L),
                new ToolDefinition("tool.cargo_net", "Cargo Net", "CLICK THROW", ToolCollectionMode.ThrownNet, 5, 850L, 850L, 1700L),
                new ToolDefinition("tool.net_launcher", "Net Launcher", "CLICK FIRE", ToolCollectionMode.LaunchedNet, 6, 1168L, 1168L, 1811L),
                new ToolDefinition("tool.tube_lance", "Tube Lance", "HOLD EXTRACT", ToolCollectionMode.ContinuousLance, 7, 2800L, 2800L, 5200L),
                new ToolDefinition("tool.laser_pointer", "Laser Pointer", "HOLD POINT", ToolCollectionMode.DroneDesignation, 8, 5200L, 5200L, 10400L)
            };
        }

        public static BagDefinition[] CreateBagDefinitions()
        {
            var bags = new BagDefinition[BagTrackLength];
            for (int i = 0; i < bags.Length; i++)
            {
                bags[i] = new BagDefinition(CreateBagItemId(i), BagNames[i], i, BagCapacities[i]);
            }

            return bags;
        }

        public static Money GetToolPrice(int toolIndex)
        {
            if (toolIndex < 0 || toolIndex >= ToolPricesDollars.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(toolIndex), toolIndex, "Unknown tool index.");
            }

            return Money.FromWholeDollars(ToolPricesDollars[toolIndex]);
        }

        public static Money GetBagPrice(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= BagPricesDollars.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(bagIndex), bagIndex, "Unknown bag index.");
            }

            return Money.FromWholeDollars(BagPricesDollars[bagIndex]);
        }

        public static string CreateBagItemId(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= BagNames.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(bagIndex), bagIndex, "Unknown bag index.");
            }

            return string.Format("bag.{0:00}_{1}", bagIndex, Slugify(BagNames[bagIndex]));
        }

        public static long GetBagCapacity(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= BagCapacities.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(bagIndex), bagIndex, "Unknown bag index.");
            }

            return BagCapacities[bagIndex];
        }

        private static string Slugify(string value)
        {
            var builder = new StringBuilder(value.Length);
            bool previousWasSeparator = false;
            foreach (char original in value)
            {
                char c = char.ToLowerInvariant(original);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    builder.Append(c);
                    previousWasSeparator = false;
                }
                else if (!previousWasSeparator && builder.Length > 0)
                {
                    builder.Append('_');
                    previousWasSeparator = true;
                }
            }

            return builder.ToString().TrimEnd('_');
        }
    }
}
