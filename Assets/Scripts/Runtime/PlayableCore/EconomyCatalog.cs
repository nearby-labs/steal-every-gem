using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.PlayableCore
{
    public enum ToolId
    {
        BareHands = 0,
        Bucket = 1,
        Suitcase = 2,
        GemVac = 3,
        BackpackVac = 4,
        CargoNet = 5,
        NetLauncher = 6,
        TubeLance = 7,
        LaserPointer = 8,
    }

    public enum ToolUseMode
    {
        Click,
        Hold,
    }

    public sealed class ToolDefinition
    {
        public ToolDefinition(
            ToolId id,
            string displayName,
            long priceCents,
            long baseRateMicroGemsPerSecond,
            int power,
            ToolUseMode useMode,
            ChamberId unlockChamber)
        {
            Id = id;
            DisplayName = displayName;
            PriceCents = priceCents;
            BaseRateMicroGemsPerSecond = baseRateMicroGemsPerSecond;
            Power = power;
            UseMode = useMode;
            UnlockChamber = unlockChamber;
        }

        public ToolId Id { get; }
        public string DisplayName { get; }
        public long PriceCents { get; }
        public long BaseRateMicroGemsPerSecond { get; }
        public int Power { get; }
        public ToolUseMode UseMode { get; }
        public ChamberId UnlockChamber { get; }
    }

    public sealed class BagDefinition
    {
        public BagDefinition(int index, string displayName, ulong capacity, long priceCents)
        {
            Index = index;
            DisplayName = displayName;
            Capacity = capacity;
            PriceCents = priceCents;
        }

        public int Index { get; }
        public string DisplayName { get; }
        public ulong Capacity { get; }
        public long PriceCents { get; }
    }

    public static class EconomyCatalog
    {
        public const int ToolCount = 9;
        public const int BagCount = 44;

        private static long Usd(long dollars)
        {
            return dollars * 100L;
        }

        private static readonly ToolDefinition[] ToolDefinitions =
        {
            new ToolDefinition(ToolId.BareHands, "Bare Hands", 0, 7_000_000, 1, ToolUseMode.Click, ChamberId.Vault),
            new ToolDefinition(ToolId.Bucket, "Bucket", Usd(4_200), 22_500_000, 2, ToolUseMode.Click, ChamberId.Vault),
            new ToolDefinition(ToolId.Suitcase, "Suitcase", Usd(19_000), 69_000_000, 3, ToolUseMode.Click, ChamberId.Vault),
            new ToolDefinition(ToolId.GemVac, "Gem Vac", Usd(190_000), 161_000_000, 4, ToolUseMode.Hold, ChamberId.Vault),
            new ToolDefinition(ToolId.BackpackVac, "Backpack Vac", Usd(1_000_000), 343_000_000, 5, ToolUseMode.Hold, ChamberId.Vault),
            new ToolDefinition(ToolId.CargoNet, "Cargo Net", Usd(7_000_000), 800_000_000, 6, ToolUseMode.Click, ChamberId.Vault),
            new ToolDefinition(ToolId.NetLauncher, "Net Launcher", Usd(160_000_000), 1_811_000_000, 7, ToolUseMode.Click, ChamberId.Strongroom),
            new ToolDefinition(ToolId.TubeLance, "Tube Lance", Usd(680_000_000), 700_000_000, 8, ToolUseMode.Hold, ChamberId.Strongroom),
            new ToolDefinition(ToolId.LaserPointer, "Laser Pointer", Usd(1_900_000_000), 3_000_000_000, 10, ToolUseMode.Hold, ChamberId.Hoard),
        };

        private static readonly BagDefinition[] BagDefinitions =
        {
            new BagDefinition(0, "Lining Pockets", 30, 0),
            new BagDefinition(1, "Pouch", 89, Usd(1_500)),
            new BagDefinition(2, "Belt Pouch", 168, Usd(6_100)),
            new BagDefinition(3, "Satchel", 313, Usd(8_100)),
            new BagDefinition(4, "Harvester Sack", 560, Usd(18_000)),
            new BagDefinition(5, "Knapsack", 1_088, Usd(60_000)),
            new BagDefinition(6, "Daypack", 1_792, Usd(120_000)),
            new BagDefinition(7, "Rucksack", 2_816, Usd(240_000)),
            new BagDefinition(8, "Trail Pack", 4_352, Usd(550_000)),
            new BagDefinition(9, "Weekender", 6_996, Usd(1_065_389)),
            new BagDefinition(10, "Swag Sack", 11_247, Usd(2_063_736)),
            new BagDefinition(11, "Cargo Sack", 18_080, Usd(3_997_605)),
            new BagDefinition(12, "Haul Sack", 29_065, Usd(7_743_647)),
            new BagDefinition(13, "Vault Sack", 46_724, Usd(15_000_000)),
            new BagDefinition(14, "Duffel Bag", 69_750, Usd(69_000_000)),
            new BagDefinition(15, "Holdall", 84_042, Usd(89_688_455)),
            new BagDefinition(16, "Carpet Bag", 101_264, Usd(116_579_985)),
            new BagDefinition(17, "Kit Bag", 122_014, Usd(151_534_474)),
            new BagDefinition(18, "Gladstone Bag", 147_015, Usd(196_969_461)),
            new BagDefinition(19, "Mail Sack", 177_140, Usd(256_027_342)),
            new BagDefinition(20, "Saddle Bag", 213_438, Usd(332_792_706)),
            new BagDefinition(21, "Sea Bag", 257_174, Usd(432_574_835)),
            new BagDefinition(22, "Portmanteau", 309_871, Usd(562_274_907)),
            new BagDefinition(23, "Bullion Bag", 373_367, Usd(730_863_299)),
            new BagDefinition(24, "Diplomatic Bag", 449_874, Usd(950_000_000)),
            new BagDefinition(25, "Bulk Bag", 508_893, Usd(1_271_116_481)),
            new BagDefinition(26, "Coal Sack", 575_654, Usd(1_700_775_903)),
            new BagDefinition(27, "Shipping Sack", 651_173, Usd(2_275_667_664)),
            new BagDefinition(28, "Tote", 736_600, Usd(3_044_882_814)),
            new BagDefinition(29, "Flour Sack", 833_234, Usd(4_074_106_029)),
            new BagDefinition(30, "Hoard Sack", 942_545, Usd(5_451_224_545)),
            new BagDefinition(31, "Sugar Sack", 1_066_197, Usd(7_293_833_012)),
            new BagDefinition(32, "Grain Sack", 1_206_070, Usd(9_759_275_105)),
            new BagDefinition(33, "Coffee Sack", 1_364_293, Usd(13_058_079_398)),
            new BagDefinition(34, "Wool Sack", 1_543_274, Usd(17_471_936_771)),
            new BagDefinition(35, "Rice Sack", 1_745_734, Usd(23_377_754_509)),
            new BagDefinition(36, "Salt Sack", 1_974_756, Usd(31_279_841_099)),
            new BagDefinition(37, "Seed Sack", 2_233_822, Usd(41_852_970_045)),
            new BagDefinition(38, "Corn Sack", 2_526_875, Usd(56_000_000_000)),
            new BagDefinition(39, "Malt Sack", 2_833_496, Usd(60_730_419_187)),
            new BagDefinition(40, "Cotton Sack", 3_177_324, Usd(65_860_425_261)),
            new BagDefinition(41, "Jute Sack", 3_562_873, Usd(71_423_772_035)),
            new BagDefinition(42, "Feed Sack", 3_995_206, Usd(77_457_064_564)),
            new BagDefinition(43, "Mill Sack", 4_480_000, Usd(84_000_000_000)),
        };

        public static IReadOnlyList<ToolDefinition> Tools { get; } =
            new ReadOnlyCollection<ToolDefinition>(ToolDefinitions);

        public static IReadOnlyList<BagDefinition> Bags { get; } =
            new ReadOnlyCollection<BagDefinition>(BagDefinitions);

        public static ToolDefinition GetTool(ToolId id)
        {
            return ToolDefinitions[(int)id];
        }

        public static BagDefinition GetBag(int index)
        {
            return BagDefinitions[index];
        }
    }
}
