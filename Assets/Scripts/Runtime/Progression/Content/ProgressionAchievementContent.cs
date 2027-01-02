#nullable enable

namespace StealEveryGem.Progression.Content
{
    /// <summary>
    /// The 38 original achievement adaptations. Ids are stable integration keys; display text is original.
    /// </summary>
    public static class ProgressionAchievementContent
    {
        public const string FirstSale = "ACH_FIRST_SALE";
        public const string StratumGreen = "ACH_STRATUM_GREEN";
        public const string StratumViolet = "ACH_STRATUM_VIOLET";
        public const string StratumRed = "ACH_STRATUM_RED";
        public const string StratumWhite = "ACH_STRATUM_WHITE";
        public const string ToolScoop = "ACH_TOOL_SCOOP";
        public const string ToolCase = "ACH_TOOL_CASE";
        public const string ToolVac = "ACH_TOOL_VAC";
        public const string ToolBackVac = "ACH_TOOL_BACKVAC";
        public const string ToolNet = "ACH_TOOL_NET";
        public const string FirstFacet = "ACH_FIRST_FACET";
        public const string OneStone = "ACH_ONE_STONE";
        public const string VaultBoard = "ACH_VAULT_BOARD";
        public const string FirstCritical = "ACH_FIRST_CRITICAL";
        public const string FirstSnatch = "ACH_FIRST_SNATCH";
        public const string FirstRare = "ACH_FIRST_RARE";
        public const string AllRares = "ACH_ALL_RARES";
        public const string FullShift = "ACH_FULL_SHIFT";
        public const string RepairsComplete = "ACH_REPAIRS_COMPLETE";
        public const string MillionGross = "ACH_MILLION_GROSS";
        public const string VaultClear = "ACH_VAULT_CLEAR";
        public const string VaultSpeed = "ACH_VAULT_SPEED";
        public const string StrongroomEnter = "ACH_STRONGROOM_ENTER";
        public const string ToolLauncher = "ACH_TOOL_LAUNCHER";
        public const string ToolLance = "ACH_TOOL_LANCE";
        public const string AllBells = "ACH_ALL_BELLS";
        public const string FirstGeode = "ACH_FIRST_GEODE";
        public const string Geodes100 = "ACH_GEODES_100";
        public const string StrongroomClear = "ACH_STRONGROOM_CLEAR";
        public const string HoardEnter = "ACH_HOARD_ENTER";
        public const string ToolPointer = "ACH_TOOL_POINTER";
        public const string SwarmMax = "ACH_SWARM_MAX";
        public const string AllChuteRows = "ACH_ALL_CHUTE_ROWS";
        public const string HoardClear = "ACH_HOARD_CLEAR";
        public const string FullClear = "ACH_FULL_CLEAR";
        public const string CoopChamber = "ACH_COOP_CHAMBER";
        public const string CoopFourSale = "ACH_COOP_FOUR_SALE";
        public const string CoopFullClear = "ACH_COOP_FULL_CLEAR";

        public static AchievementDefinition[] CreateDefault()
        {
            return new[]
            {
                A(FirstSale, 1, "Clean Money", "Fence your first load of stolen gems.", 1, AchievementCategory.Onboarding, "sales"),
                A(StratumGreen, 2, "Into the Green", "Expose the emerald stratum in the Vault.", 1, AchievementCategory.Depth, "strata"),
                A(StratumViolet, 3, "Violet Floor", "Expose the amethyst stratum in the Vault.", 1, AchievementCategory.Depth, "strata"),
                A(StratumRed, 4, "Red Seam", "Expose the ruby stratum in the Vault.", 1, AchievementCategory.Depth, "strata"),
                A(StratumWhite, 5, "White Bottom", "Expose the diamond stratum in the Vault.", 1, AchievementCategory.Depth, "strata"),
                A(ToolScoop, 6, "Scooped", "Buy the bucket from the black market.", 1, AchievementCategory.Tools, "tools"),
                A(ToolCase, 7, "Packed for Work", "Buy the suitcase from the black market.", 1, AchievementCategory.Tools, "tools"),
                A(ToolVac, 8, "Dust Appetite", "Buy the gem vac from the black market.", 1, AchievementCategory.Tools, "tools"),
                A(ToolBackVac, 9, "Portable Gale", "Buy the backpack vac from the black market.", 1, AchievementCategory.Tools, "tools"),
                A(ToolNet, 10, "Wide Cast", "Buy the cargo net from the black market.", 1, AchievementCategory.Tools, "tools"),
                A(FirstFacet, 11, "First Polish", "Cut any facet on the FACETS board.", 1, AchievementCategory.Cutting, "facets"),
                A(OneStone, 12, "One Clean Stone", "Complete every cut on one FACETS stone.", 1, AchievementCategory.Cutting, "stones"),
                A(VaultBoard, 13, "Ten Bright Stones", "Complete all ten stones on the Vault FACETS page. Later carats remain spendable there.", 1, AchievementCategory.Cutting, "boards"),
                A(FirstCritical, 14, "Lucky Palm", "Land one empowered golden grab.", 1, AchievementCategory.Onboarding, "critical grabs"),
                A(FirstSnatch, 15, "Brighteye Snatch", "Snatch a highlighted rich gem from range.", 1, AchievementCategory.Onboarding, "snatches"),
                A(FirstRare, 16, "Odd One Out", "Recover your first rare gem.", 1, AchievementCategory.Collection, "rare gems"),
                A(AllRares, 17, "Curio Cabinet", "Fill all nine slots in the rare-gem case.", 9, AchievementCategory.Collection, "rare gems"),
                A(FullShift, 18, "Full Shadow Shift", "Have six phantoms and six courier drones active at the same time.", 12, AchievementCategory.Automation, "machines"),
                A(RepairsComplete, 19, "Power Restored", "Repair all four floor fences and the cargo lift.", 5, AchievementCategory.Automation, "repairs"),
                A(MillionGross, 20, "Seven-Figure Take", "Gross $1,000,000 from fenced gems in one campaign.", 100000000L, AchievementCategory.Economy, "cents"),
                A(VaultClear, 21, "Millionth Speck", "Fence every gem in the Vault.", 1, AchievementCategory.Completion, "chambers"),
                A(VaultSpeed, 22, "Out Before Sunrise", "Fence every Vault gem within 75 minutes of starting the run.", 1, AchievementCategory.Completion, "chambers"),
                A(StrongroomEnter, 23, "Down the Chute", "Descend through the Vault hatch into the Strongroom.", 1, AchievementCategory.Depth, "descents"),
                A(ToolLauncher, 24, "Net Cannon", "Buy the net launcher from the black market.", 1, AchievementCategory.Tools, "tools"),
                A(ToolLance, 25, "Plugged In", "Buy the tube lance from the black market.", 1, AchievementCategory.Tools, "tools"),
                A(AllBells, 26, "Sixteen Rings", "Commission all sixteen Strongroom intake bells.", 16, AchievementCategory.Automation, "bells"),
                A(FirstGeode, 27, "Hollow Surprise", "Crack open one geode.", 1, AchievementCategory.Collection, "geodes"),
                A(Geodes100, 28, "Century of Shells", "Crack one hundred geodes across the campaign.", 100, AchievementCategory.Collection, "geodes"),
                A(StrongroomClear, 29, "Tenfold Empty", "Fence every gem in the Strongroom.", 1, AchievementCategory.Completion, "chambers"),
                A(HoardEnter, 30, "The Last Descent", "Descend through the Strongroom hatch into the Hoard.", 1, AchievementCategory.Depth, "descents"),
                A(ToolPointer, 31, "Red Dot Crew", "Buy the laser pointer from the black market.", 1, AchievementCategory.Tools, "tools"),
                A(SwarmMax, 32, "Colony Maximum", "Buy the final swarm expansion.", 1, AchievementCategory.Automation, "upgrades"),
                A(AllChuteRows, 33, "Every Drain Singing", "Open all eight rows of Hoard floor chutes.", 8, AchievementCategory.Automation, "rows"),
                A(HoardClear, 34, "Hundredfold Empty", "Fence every gem in the Hoard.", 1, AchievementCategory.Completion, "chambers"),
                A(FullClear, 35, "Nothing Left Below", "Fence all 111,000,000 gems in one continuous campaign.", 1, AchievementCategory.Completion, "campaigns"),
                A(CoopChamber, 36, "Crew Sweep", "With at least two thieves active, completely fence one chamber.", 1, AchievementCategory.Crew, "chambers"),
                A(CoopFourSale, 37, "Four at the Broker", "Complete a sale while four thieves are active in the crew.", 1, AchievementCategory.Crew, "sales"),
                A(CoopFullClear, 38, "One Crew, Empty Earth", "With at least two thieves active, clear all three chambers in one continuous campaign.", 1, AchievementCategory.Crew, "campaigns")
            };
        }

        private static AchievementDefinition A(
            string id,
            int sortOrder,
            string displayName,
            string description,
            long target,
            AchievementCategory category,
            string progressUnit)
        {
            return new AchievementDefinition(id, sortOrder, displayName, description, target, category, progressUnit);
        }
    }
}
