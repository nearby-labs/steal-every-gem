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
            ChamberId unlockChamber,
            long burstGemCount = 0,
            float interactionSeconds = 0f)
        {
            Id = id;
            DisplayName = displayName;
            PriceCents = priceCents;
            BaseRateMicroGemsPerSecond = baseRateMicroGemsPerSecond;
            Power = power;
            UseMode = useMode;
            UnlockChamber = unlockChamber;
            BurstGemCount = burstGemCount;
            InteractionSeconds = interactionSeconds;
        }

        public ToolId Id { get; }
        public string DisplayName { get; }
        public long PriceCents { get; }
        public long BaseRateMicroGemsPerSecond { get; }
        public int Power { get; }
        public ToolUseMode UseMode { get; }
        public ChamberId UnlockChamber { get; }
        public long BurstGemCount { get; }
        public float InteractionSeconds { get; }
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
        public const int BagCount = 45;

        private static long Usd(long dollars)
        {
            return dollars * 100L;
        }

        private static readonly ToolDefinition[] ToolDefinitions =
        {
            new ToolDefinition(ToolId.BareHands, "Bare Hands", 0, 7_000_000, 1, ToolUseMode.Click, ChamberId.Vault, 3, 0.43f),
            new ToolDefinition(ToolId.Bucket, "Bucket", Usd(4_200), 22_500_000, 2, ToolUseMode.Click, ChamberId.Vault, 9, 0.40f),
            new ToolDefinition(ToolId.Suitcase, "Suitcase", Usd(19_000), 69_000_000, 3, ToolUseMode.Click, ChamberId.Vault, 48, 0.80f),
            new ToolDefinition(ToolId.GemVac, "Gem Vac", Usd(190_000), 161_000_000, 4, ToolUseMode.Hold, ChamberId.Vault),
            new ToolDefinition(ToolId.BackpackVac, "Backpack Vac", Usd(1_000_000), 343_000_000, 5, ToolUseMode.Hold, ChamberId.Vault),
            new ToolDefinition(ToolId.CargoNet, "Cargo Net", Usd(7_000_000), 800_000_000, 6, ToolUseMode.Click, ChamberId.Vault, 3_500, 5.00f),
            new ToolDefinition(ToolId.NetLauncher, "Net Launcher", Usd(160_000_000), 1_811_000_000, 7, ToolUseMode.Click, ChamberId.Strongroom, 9_055, 5.00f),
            new ToolDefinition(ToolId.TubeLance, "Tube Lance", Usd(680_000_000), 700_000_000, 8, ToolUseMode.Hold, ChamberId.Strongroom),
            new ToolDefinition(ToolId.LaserPointer, "Laser Pointer", Usd(1_900_000_000), 3_000_000_000, 10, ToolUseMode.Hold, ChamberId.Hoard),
        };

        private static readonly BagDefinition[] BagDefinitions =
        {
            new BagDefinition(0, "Lining Pockets", 30, 0),
            new BagDefinition(1, "Pouch", 80, Usd(1_500)),
            new BagDefinition(2, "Belt Pouch", 150, Usd(6_000)),
            new BagDefinition(3, "Satchel", 300, Usd(8_100)),
            new BagDefinition(4, "Harvester Sack", 600, Usd(18_000)),
            new BagDefinition(5, "Knapsack", 1_000, Usd(60_000)),
            new BagDefinition(6, "Daypack", 1_700, Usd(120_000)),
            new BagDefinition(7, "Rucksack", 2_800, Usd(220_000)),
            new BagDefinition(8, "Trail Pack", 4_500, Usd(550_000)),
            new BagDefinition(9, "Weekender", 5_800, Usd(750_000)),
            new BagDefinition(10, "Swag Sack", 7_000, Usd(3_000_000)),
            new BagDefinition(11, "Cargo Sack", 13_000, Usd(5_500_000)),
            new BagDefinition(12, "Haul Sack", 22_000, Usd(12_000_000)),
            new BagDefinition(13, "Vault Sack", 33_000, Usd(20_000_000)),
            new BagDefinition(14, "Duffel Bag", 54_000, Usd(69_000_000)),
            new BagDefinition(15, "Holdall", 74_000, Usd(105_000_000)),
            new BagDefinition(16, "Carpet Bag", 94_000, Usd(135_000_000)),
            new BagDefinition(17, "Kit Bag", 118_000, Usd(160_000_000)),
            new BagDefinition(18, "Gladstone Bag", 148_000, Usd(210_000_000)),
            new BagDefinition(19, "Mail Sack", 170_000, Usd(270_000_000)),
            new BagDefinition(20, "Saddle Bag", 195_000, Usd(340_000_000)),
            new BagDefinition(21, "Sea Bag", 220_000, Usd(420_000_000)),
            new BagDefinition(22, "Portmanteau", 245_000, Usd(570_000_000)),
            new BagDefinition(23, "Bullion Bag", 275_000, Usd(720_000_000)),
            new BagDefinition(24, "Diplomatic Bag", 320_000, Usd(950_000_000)),
            new BagDefinition(25, "Bulk Bag", 360_000, Usd(1_500_000_000)),
            new BagDefinition(26, "Coal Sack", 410_000, Usd(2_300_000_000)),
            new BagDefinition(27, "Shipping Sack", 470_000, Usd(3_400_000_000)),
            new BagDefinition(28, "Tote Bag", 535_000, Usd(5_000_000_000)),
            new BagDefinition(29, "Flour Sack", 620_000, Usd(7_500_000_000)),
            new BagDefinition(30, "Hoard Sack", 719_000, Usd(11_000_000_000)),
            new BagDefinition(31, "Sugar Sack", 835_811, Usd(19_000_000_000)),
            new BagDefinition(32, "Grain Sack", 960_000, Usd(25_000_000_000)),
            new BagDefinition(33, "Coffee Sack", 1_100_000, Usd(32_000_000_000)),
            new BagDefinition(34, "Wool Sack", 1_260_000, Usd(40_000_000_000)),
            new BagDefinition(35, "Rice Sack", 1_440_000, Usd(45_000_000_000)),
            new BagDefinition(36, "Salt Sack", 1_640_000, Usd(48_000_000_000)),
            new BagDefinition(37, "Seed Sack", 2_138_000, Usd(50_000_000_000)),
            new BagDefinition(38, "Corn Sack", 2_526_875, Usd(56_000_000_000)),
            new BagDefinition(39, "Malt Sack", 2_880_000, Usd(64_000_000_000)),
            new BagDefinition(40, "Cotton Sack", 3_300_000, Usd(72_000_000_000)),
            new BagDefinition(41, "Jute Sack", 3_450_000, Usd(76_000_000_000)),
            new BagDefinition(42, "Feed Sack", 3_887_500, Usd(80_000_000_000)),
            new BagDefinition(43, "Mill Sack", 4_665_000, Usd(84_000_000_000)),
            new BagDefinition(44, "Every Bag", 6_220_000, Usd(112_000_000_000)),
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
