#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Economy
{
    /// <summary>
    /// Economy-owned balancing table for shop rows, bag tiers, squad copy pricing, and upgrade caps.
    /// Values are original recreation tuning anchored to public mechanics evidence; unverified rows are explicit data,
    /// not hidden constants scattered through systems.
    /// </summary>
    public sealed class EconomyCatalog : ScriptableObject
    {
        public const int PurchasableBagUpgradeCount = 44;
        public const int TubePortCount = 4;
        public const int IntakeBellCount = 16;
        public const int FloorChuteRowCount = 8;
        public const int PhantomCount = 6;
        public const int TransportDroneCount = 6;

        [SerializeField] private List<EconomyOfferDefinition> offers = new List<EconomyOfferDefinition>();
        [SerializeField] private List<BagUpgradeDefinition> bagUpgrades = new List<BagUpgradeDefinition>();
        [SerializeField] private int additionalSquadToolCopyCostBasisPoints = 3500;
        [SerializeField] private int gemValueFacetStepBasisPoints = 1500;
        [SerializeField] private int maxGemValueFacetLevel = 3;
        [SerializeField] private int maxGlobalSaleBonusBasisPoints = 2000;
        [SerializeField] private int maxBagCapacityBonusBasisPoints = 3500;

        public IReadOnlyList<EconomyOfferDefinition> Offers => offers;
        public IReadOnlyList<BagUpgradeDefinition> BagUpgrades => bagUpgrades;
        public int AdditionalSquadToolCopyCostBasisPoints => additionalSquadToolCopyCostBasisPoints;
        public int GemValueFacetStepBasisPoints => gemValueFacetStepBasisPoints;
        public int MaxGemValueFacetLevel => maxGemValueFacetLevel;
        public int MaxGlobalSaleBonusBasisPoints => maxGlobalSaleBonusBasisPoints;
        public int MaxBagCapacityBonusBasisPoints => maxBagCapacityBonusBasisPoints;

        public static EconomyCatalog CreateDefault()
        {
            EconomyCatalog catalog = CreateInstance<EconomyCatalog>();
            catalog.bagUpgrades = CreateBagUpgrades();
            catalog.offers = CreateOffers(catalog.bagUpgrades);
            return catalog;
        }

        public bool TryGetOffer(string offerId, out EconomyOfferDefinition definition)
        {
            for (int i = 0; i < offers.Count; i++)
            {
                if (offers[i] != null && string.Equals(offers[i].OfferId, offerId, StringComparison.Ordinal))
                {
                    definition = offers[i];
                    return true;
                }
            }

            definition = null!;
            return false;
        }

        public bool TryGetBagUpgrade(int tier, out BagUpgradeDefinition definition)
        {
            for (int i = 0; i < bagUpgrades.Count; i++)
            {
                if (bagUpgrades[i] != null && bagUpgrades[i].Tier == tier)
                {
                    definition = bagUpgrades[i];
                    return true;
                }
            }

            definition = null!;
            return false;
        }

        public bool Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            ValidateOffers(errors);
            ValidateBagUpgrades(errors);
            ValidateEconomyRules(errors);
            return errors.Count == 0;
        }

        private void ValidateOffers(List<string> errors)
        {
            if (offers == null)
            {
                errors.Add("Economy offer list is null.");
                return;
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var machineTargets = new HashSet<string>(StringComparer.Ordinal);
            int toolCount = 0;
            int bagCount = 0;
            int tubePortCount = 0;
            int bellCount = 0;
            int chuteRowCount = 0;
            int phantomCount = 0;
            int droneCount = 0;

            for (int i = 0; i < offers.Count; i++)
            {
                EconomyOfferDefinition offer = offers[i];
                if (offer == null)
                {
                    errors.Add($"Economy offer {i} is null.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(offer.OfferId) || !ids.Add(offer.OfferId))
                {
                    errors.Add($"Economy offer id '{offer.OfferId}' is missing or duplicated.");
                }

                if (string.IsNullOrWhiteSpace(offer.DisplayName))
                {
                    errors.Add($"Economy offer '{offer.OfferId}' requires a display name.");
                }

                if (string.IsNullOrWhiteSpace(offer.Category))
                {
                    errors.Add($"Economy offer '{offer.OfferId}' requires a category.");
                }

                if (string.IsNullOrWhiteSpace(offer.TargetId))
                {
                    errors.Add($"Economy offer '{offer.OfferId}' requires a target id.");
                }

                if (offer.CostCents < 0)
                {
                    errors.Add($"Economy offer '{offer.OfferId}' has a negative cost.");
                }

                if (offer.HasPrerequisite && string.Equals(offer.PrerequisiteOfferId, offer.OfferId, StringComparison.Ordinal))
                {
                    errors.Add($"Economy offer '{offer.OfferId}' cannot require itself.");
                }

                switch (offer.Kind)
                {
                    case ShopOfferKind.Tool:
                        toolCount++;
                        if (!Enum.IsDefined(typeof(ToolId), offer.Tool) || offer.Tool == ToolId.None || offer.Tool == ToolId.BareHands)
                        {
                            errors.Add($"Tool offer '{offer.OfferId}' must target a purchasable carried tool.");
                        }

                        if (offer.PurchaseScope != EconomyPurchaseScope.PerPlayer)
                        {
                            errors.Add($"Tool offer '{offer.OfferId}' must be per-player.");
                        }
                        break;
                    case ShopOfferKind.BagCapacity:
                        bagCount++;
                        if (offer.BagTier < 1 || offer.BagTier > PurchasableBagUpgradeCount)
                        {
                            errors.Add($"Bag offer '{offer.OfferId}' has invalid tier {offer.BagTier}.");
                        }

                        if (offer.PurchaseScope != EconomyPurchaseScope.PerPlayer)
                        {
                            errors.Add($"Bag offer '{offer.OfferId}' must be per-player.");
                        }
                        break;
                    case ShopOfferKind.MachineUnlock:
                    case ShopOfferKind.Repair:
                        if (offer.PurchaseScope != EconomyPurchaseScope.Shared)
                        {
                            errors.Add($"Machine offer '{offer.OfferId}' must be squad-shared.");
                        }

                        if (!machineTargets.Add(offer.TargetId))
                        {
                            errors.Add($"Machine target '{offer.TargetId}' is duplicated.");
                        }

                        if (offer.TargetId.StartsWith("machine.tube-port.", StringComparison.Ordinal)) tubePortCount++;
                        if (offer.TargetId.StartsWith("machine.intake-bell.", StringComparison.Ordinal)) bellCount++;
                        if (offer.TargetId.StartsWith("machine.floor-chute-row.", StringComparison.Ordinal)) chuteRowCount++;
                        if (offer.TargetId.StartsWith("machine.phantom.", StringComparison.Ordinal)) phantomCount++;
                        if (offer.TargetId.StartsWith("machine.drone.", StringComparison.Ordinal)) droneCount++;
                        break;
                    case ShopOfferKind.MachineUpgrade:
                        if (offer.PurchaseScope != EconomyPurchaseScope.Shared)
                        {
                            errors.Add($"Machine upgrade '{offer.OfferId}' must be squad-shared.");
                        }

                        if (offer.UpgradeLevel <= 0)
                        {
                            errors.Add($"Machine upgrade '{offer.OfferId}' must have a positive level.");
                        }
                        break;
                }
            }

            for (int i = 0; i < offers.Count; i++)
            {
                EconomyOfferDefinition offer = offers[i];
                if (offer == null || !offer.HasPrerequisite)
                {
                    continue;
                }

                bool found = false;
                for (int j = 0; j < offers.Count; j++)
                {
                    if (offers[j] != null && string.Equals(offers[j].OfferId, offer.PrerequisiteOfferId, StringComparison.Ordinal))
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    errors.Add($"Economy offer '{offer.OfferId}' prerequisite '{offer.PrerequisiteOfferId}' does not exist.");
                }
            }

            if (toolCount != ToolCatalog.CanonicalToolCount - 1)
            {
                errors.Add($"Expected {ToolCatalog.CanonicalToolCount - 1} purchasable tool offers; found {toolCount}.");
            }

            if (bagCount != PurchasableBagUpgradeCount)
            {
                errors.Add($"Expected {PurchasableBagUpgradeCount} purchasable bag offers; found {bagCount}.");
            }

            if (tubePortCount != TubePortCount || bellCount != IntakeBellCount || chuteRowCount != FloorChuteRowCount || phantomCount != PhantomCount || droneCount != TransportDroneCount)
            {
                errors.Add($"Machine counts must be {TubePortCount} tube ports, {IntakeBellCount} bells, {FloorChuteRowCount} chute rows, {PhantomCount} phantoms, and {TransportDroneCount} drones; found {tubePortCount}/{bellCount}/{chuteRowCount}/{phantomCount}/{droneCount}.");
            }
        }

        private void ValidateBagUpgrades(List<string> errors)
        {
            if (bagUpgrades == null)
            {
                errors.Add("Bag upgrade list is null.");
                return;
            }

            if (bagUpgrades.Count != PurchasableBagUpgradeCount)
            {
                errors.Add($"Bag ladder must contain exactly {PurchasableBagUpgradeCount} purchasable upgrades; found {bagUpgrades.Count}.");
            }

            var tiers = new HashSet<int>();
            long previousCapacity = 30L;
            long previousCost = 0L;
            for (int i = 0; i < bagUpgrades.Count; i++)
            {
                BagUpgradeDefinition bag = bagUpgrades[i];
                if (bag == null)
                {
                    errors.Add($"Bag upgrade row {i} is null.");
                    continue;
                }

                if (!tiers.Add(bag.Tier))
                {
                    errors.Add($"Bag tier {bag.Tier} is duplicated.");
                }

                if (bag.Capacity <= previousCapacity)
                {
                    errors.Add($"Bag '{bag.DisplayName}' capacity {bag.Capacity} must exceed the previous capacity {previousCapacity}.");
                }

                if (bag.CostCents < previousCost)
                {
                    errors.Add($"Bag '{bag.DisplayName}' cost regresses from the previous tier.");
                }

                bool offerFound = false;
                for (int offerIndex = 0; offerIndex < offers.Count; offerIndex++)
                {
                    EconomyOfferDefinition offer = offers[offerIndex];
                    if (offer != null && string.Equals(offer.OfferId, bag.OfferId, StringComparison.Ordinal))
                    {
                        offerFound = true;
                        if (offer.BagTier != bag.Tier || offer.CostCents != bag.CostCents)
                        {
                            errors.Add($"Bag row '{bag.OfferId}' does not match its shop offer tier/cost.");
                        }
                        break;
                    }
                }

                if (!offerFound)
                {
                    errors.Add($"Bag row '{bag.DisplayName}' references missing offer '{bag.OfferId}'.");
                }

                previousCapacity = bag.Capacity;
                previousCost = bag.CostCents;
            }

            for (int tier = 1; tier <= PurchasableBagUpgradeCount; tier++)
            {
                if (!tiers.Contains(tier))
                {
                    errors.Add($"Bag ladder is missing tier {tier}.");
                }
            }
        }

        private void ValidateEconomyRules(List<string> errors)
        {
            if (additionalSquadToolCopyCostBasisPoints < 0 || additionalSquadToolCopyCostBasisPoints > 10000)
            {
                errors.Add("Additional squad tool copy cost must be within 0..10000 basis points.");
            }

            if (gemValueFacetStepBasisPoints <= 0 || gemValueFacetStepBasisPoints > 10000)
            {
                errors.Add("Gem value facet step must be within 1..10000 basis points.");
            }

            if (maxGemValueFacetLevel <= 0 || maxGemValueFacetLevel > 8)
            {
                errors.Add("Max gem value facet level must be within 1..8.");
            }

            if (maxGlobalSaleBonusBasisPoints < 0 || maxGlobalSaleBonusBasisPoints > 5000)
            {
                errors.Add("Global sale bonus cap must be within 0..5000 basis points.");
            }

            if (maxBagCapacityBonusBasisPoints < 0 || maxBagCapacityBonusBasisPoints > 10000)
            {
                errors.Add("Bag capacity bonus cap must be within 0..10000 basis points.");
            }
        }

        private static List<BagUpgradeDefinition> CreateBagUpgrades()
        {
            return new List<BagUpgradeDefinition>
            {
                Bag(1, "pouch", "Pouch", 80L, 1500L),
                Bag(2, "belt-pouch", "Belt Pouch", 150L, 6000L),
                Bag(3, "satchel", "Satchel", 300L, 8100L),
                Bag(4, "harvester-sack", "Harvester Sack", 600L, 18000L),
                Bag(5, "knapsack", "Knapsack", 1000L, 60000L),
                Bag(6, "daypack", "Daypack", 1700L, 120000L),
                Bag(7, "rucksack", "Rucksack", 2800L, 220000L),
                Bag(8, "trail-pack", "Trail Pack", 4500L, 550000L),
                Bag(9, "weekender", "Weekender", 5800L, 750000L),
                Bag(10, "swag-sack", "Swag Sack", 7000L, 3000000L),
                Bag(11, "cargo-sack", "Cargo Sack", 13000L, 5500000L),
                Bag(12, "haul-sack", "Haul Sack", 22000L, 12000000L),
                Bag(13, "vault-sack", "Vault Sack", 33000L, 20000000L),
                Bag(14, "duffel-bag", "Duffel Bag", 54000L, 69000000L),
                Bag(15, "holdall", "Holdall", 74000L, 105000000L),
                Bag(16, "carpet-bag", "Carpet Bag", 94000L, 135000000L),
                Bag(17, "kit-bag", "Kit Bag", 118000L, 160000000L),
                Bag(18, "gladstone-bag", "Gladstone Bag", 148000L, 210000000L),
                Bag(19, "mail-sack", "Mail Sack", 170000L, 270000000L),
                Bag(20, "saddle-bag", "Saddle Bag", 195000L, 340000000L),
                Bag(21, "sea-bag", "Sea Bag", 220000L, 420000000L),
                Bag(22, "portmanteau", "Portmanteau", 245000L, 570000000L),
                Bag(23, "bullion-bag", "Bullion Bag", 275000L, 720000000L),
                Bag(24, "diplomatic-bag", "Diplomatic Bag", 320000L, 950000000L),
                Bag(25, "bulk-bag", "Bulk Bag", 360000L, 1500000000L),
                Bag(26, "coal-sack", "Coal Sack", 410000L, 2300000000L),
                Bag(27, "shipping-sack", "Shipping Sack", 470000L, 3400000000L),
                Bag(28, "tote-bag", "Tote Bag", 535000L, 5000000000L),
                Bag(29, "flour-sack", "Flour Sack", 620000L, 7500000000L),
                Bag(30, "hoard-sack", "Hoard Sack", 719000L, 11000000000L),
                Bag(31, "sugar-sack", "Sugar Sack", 835811L, 19000000000L),
                Bag(32, "grain-sack", "Grain Sack", 960000L, 25000000000L),
                Bag(33, "coffee-sack", "Coffee Sack", 1100000L, 32000000000L),
                Bag(34, "wool-sack", "Wool Sack", 1260000L, 40000000000L),
                Bag(35, "rice-sack", "Rice Sack", 1440000L, 45000000000L),
                Bag(36, "salt-sack", "Salt Sack", 1640000L, 48000000000L),
                Bag(37, "seed-sack", "Seed Sack", 2138000L, 50000000000L),
                Bag(38, "corn-sack", "Corn Sack", 2526875L, 56000000000L),
                Bag(39, "malt-sack", "Malt Sack", 2880000L, 64000000000L),
                Bag(40, "cotton-sack", "Cotton Sack", 3300000L, 72000000000L),
                Bag(41, "jute-sack", "Jute Sack", 3450000L, 76000000000L),
                Bag(42, "feed-sack", "Feed Sack", 3887500L, 80000000000L),
                Bag(43, "mill-sack", "Mill Sack", 4665000L, 84000000000L),
                Bag(44, "every-bag", "Every Bag", 6220000L, 112000000000L)
            };
        }

        private static BagUpgradeDefinition Bag(int tier, string token, string displayName, long capacity, long costDollars)
        {
            string offerId = "shop.bag." + tier.ToString("00") + "." + token;
            return new BagUpgradeDefinition(tier, offerId, displayName, capacity, Usd(costDollars));
        }

        private static List<EconomyOfferDefinition> CreateOffers(List<BagUpgradeDefinition> bags)
        {
            var result = new List<EconomyOfferDefinition>(160);
            int sort = 0;

            AddTool(result, ref sort, ToolId.Bucket, "Bucket", 4200L, "A rigid scoop that turns careful digging into real volume.");
            AddTool(result, ref sort, ToolId.Suitcase, "Suitcase", 19000L, "A hard-shell container built for dense double-handed scoops.");
            AddTool(result, ref sort, ToolId.GemVac, "Gem Vac", 190000L, "A portable suction head for continuous close-range extraction.");
            AddTool(result, ref sort, ToolId.BackpackVac, "Backpack Vac", 1000000L, "A high-flow vacuum rig with the tank carried on your back.");
            AddTool(result, ref sort, ToolId.CargoNet, "Cargo Net", 7000000L, "A weighted net that bites into broad exposed fields when dragged home.");
            AddTool(result, ref sort, ToolId.NetLauncher, "Net Launcher", 160000000L, "A powered launcher that throws a retrieval net far across the pit.");
            AddTool(result, ref sort, ToolId.TubeLance, "Tube Lance", 680000000L, "An industrial suction lance that reaches counting-house pressure when connected.");
            AddTool(result, ref sort, ToolId.LaserPointer, "Laser Pointer", 1900000000L, "A precision designator for directing the swarm at exposed treasure.");

            for (int i = 0; i < bags.Count; i++)
            {
                BagUpgradeDefinition bag = bags[i];
                string prerequisite = bag.Tier == 1 ? string.Empty : bags[i - 1].OfferId;
                result.Add(new EconomyOfferDefinition(
                    bag.OfferId,
                    bag.DisplayName,
                    "bags",
                    "Personal carrying capacity tier " + bag.Tier + ".",
                    ShopOfferKind.BagCapacity,
                    "bag.tier." + bag.Tier,
                    bag.CostCents,
                    sort++,
                    prerequisite,
                    EconomyPurchaseScope.PerPlayer,
                    ToolId.None,
                    bag.Tier));
            }

            AddMachine(result, ref sort, "shop.machine.phantom.1", "Phantom I", "machine.phantom.0", 260000L, "The first silent copycat joins your digging pattern.", MachineKind.Phantom, ChamberId.None, 0);
            AddMachine(result, ref sort, "shop.machine.phantom.2", "Phantom II", "machine.phantom.1", 650000L, "A second copycat for parallel extraction.", MachineKind.Phantom, ChamberId.None, 1, "shop.machine.phantom.1");
            AddMachine(result, ref sort, "shop.machine.phantom.3", "Phantom III", "machine.phantom.2", 1600000L, "A third copycat for late-vault pressure.", MachineKind.Phantom, ChamberId.None, 2, "shop.machine.phantom.2");
            AddMachine(result, ref sort, "shop.machine.phantom.4", "Phantom IV", "machine.phantom.3", 120000000L, "A fourth copycat tuned for strongroom work.", MachineKind.Phantom, ChamberId.None, 3, "shop.machine.phantom.3");
            AddMachine(result, ref sort, "shop.machine.phantom.5", "Phantom V", "machine.phantom.4", 500000000L, "A fifth copycat with industrial endurance.", MachineKind.Phantom, ChamberId.None, 4, "shop.machine.phantom.4");
            AddMachine(result, ref sort, "shop.machine.phantom.6", "Phantom VI", "machine.phantom.5", 540000000L, "The final copycat completes the squad.", MachineKind.Phantom, ChamberId.None, 5, "shop.machine.phantom.5");

            AddMachine(result, ref sort, "shop.machine.drone.1", "Hauling Drone I", "machine.drone.0", 1300000L, "A courier drone that can relieve a heavy bag run.", MachineKind.TransportDrone, ChamberId.None, 0);
            AddMachine(result, ref sort, "shop.machine.drone.2", "Hauling Drone II", "machine.drone.1", 4000000L, "A second courier drone for overlapping trips.", MachineKind.TransportDrone, ChamberId.None, 1, "shop.machine.drone.1");
            AddMachine(result, ref sort, "shop.machine.drone.3", "Hauling Drone III", "machine.drone.2", 8000000L, "A third courier drone for continuous digging.", MachineKind.TransportDrone, ChamberId.None, 2, "shop.machine.drone.2");
            AddMachine(result, ref sort, "shop.machine.drone.4", "Hauling Drone IV", "machine.drone.3", 14000000L, "A fourth courier drone with a stronger lift frame.", MachineKind.TransportDrone, ChamberId.None, 3, "shop.machine.drone.3");
            AddMachine(result, ref sort, "shop.machine.drone.5", "Hauling Drone V", "machine.drone.4", 88000000L, "A fifth courier drone for high-volume logistics.", MachineKind.TransportDrone, ChamberId.None, 4, "shop.machine.drone.4");
            AddMachine(result, ref sort, "shop.machine.drone.6", "Hauling Drone VI", "machine.drone.5", 200000000L, "The final courier drone completes the hauling wing.", MachineKind.TransportDrone, ChamberId.None, 5, "shop.machine.drone.5");

            AddRepair(result, ref sort, "shop.repair.floor-fence.1", "Repair Floor Fence I", EconomyTargetIds.FloorFence(ChamberId.Vault, 0), 22000L, ChamberId.Vault, 0, "Restores the first remote counting cage on the descent.");
            AddRepair(result, ref sort, "shop.repair.floor-fence.2", "Repair Floor Fence II", EconomyTargetIds.FloorFence(ChamberId.Vault, 1), 320000L, ChamberId.Vault, 1, "Restores the second remote counting cage.");
            AddRepair(result, ref sort, "shop.repair.floor-fence.3", "Repair Floor Fence III", EconomyTargetIds.FloorFence(ChamberId.Vault, 2), 900000L, ChamberId.Vault, 2, "Restores the third remote counting cage.");
            AddRepair(result, ref sort, "shop.repair.floor-fence.4", "Repair Floor Fence IV", EconomyTargetIds.FloorFence(ChamberId.Vault, 3), 2500000L, ChamberId.Vault, 3, "Restores the deepest remote counting cage.");
            AddRepair(result, ref sort, "shop.repair.cargo-lift", "Repair Cargo Lift", EconomyTargetIds.CargoLift(ChamberId.Vault, 0), 120000L, ChamberId.Vault, 0, "Returns the heavy lift between vault floor and lobby to service.");

            AddTubePort(result, ref sort, 0, 0L);
            AddTubePort(result, ref sort, 1, 25000000L);
            AddTubePort(result, ref sort, 2, 75000000L);
            AddTubePort(result, ref sort, 3, 180000000L);

            long[] bellCosts =
            {
                9600000L, 12000000L, 15000000L, 19000000L,
                24000000L, 30000000L, 38000000L, 48000000L,
                60000000L, 74000000L, 92000000L, 115000000L,
                145000000L, 180000000L, 225000000L, 280000000L
            };
            for (int i = 0; i < bellCosts.Length; i++)
            {
                string suffix = (i + 1).ToString("00");
                AddMachineInstance(
                    result,
                    ref sort,
                    "shop.machine.intake-bell." + suffix,
                    "Intake Bell " + suffix,
                    "machines",
                    "Mounts one brass intake bell over its strongroom cell.",
                    ShopOfferKind.MachineUnlock,
                    EconomyTargetIds.IntakeBell(ChamberId.Strongroom, i),
                    bellCosts[i],
                    MachineKind.IntakeBell,
                    ChamberId.Strongroom,
                    i,
                    i == 0 ? string.Empty : "shop.machine.intake-bell." + i.ToString("00"));
            }

            long[] chuteRowCosts = { 6800000000L, 8000000000L, 11000000000L, 18000000000L, 19000000000L, 25000000000L, 26000000000L, 68000000000L };
            for (int row = 0; row < chuteRowCosts.Length; row++)
            {
                result.Add(new EconomyOfferDefinition(
                    "shop.machine.chute-row." + (row + 1),
                    "Chute Row " + (row + 1),
                    "machines",
                    "Opens eight hoard floor chutes in one controlled row.",
                    ShopOfferKind.MachineUnlock,
                    EconomyTargetIds.FloorChuteRow(ChamberId.Hoard, row),
                    Usd(chuteRowCosts[row]),
                    sort++,
                    row == 0 ? string.Empty : "shop.machine.chute-row." + row,
                    EconomyPurchaseScope.Shared));
            }

            result.Add(new EconomyOfferDefinition(
                "shop.machine.bag-tube",
                "Bag Tube",
                "machines",
                "Lets a full bag launch itself through the pneumatic counting line.",
                ShopOfferKind.MachineUnlock,
                EconomyTargetIds.BagTubeFeature,
                Usd(8300000000L),
                sort++,
                "shop.machine.tube-port.1",
                EconomyPurchaseScope.Shared));

            AddSwarm(result, ref sort, "shop.machine.swarm.2", "Swarm II", "upgrade.swarm.count", 1, 15000000000L, "shop.tool.laser-pointer", "Expands the laser-directed swarm to sixty-four drones.");
            AddSwarm(result, ref sort, "shop.machine.swarm.3", "Swarm III", "upgrade.swarm.count", 2, 30000000000L, "shop.machine.swarm.2", "Expands the laser-directed swarm to one hundred twenty-eight drones.");
            AddSwarm(result, ref sort, "shop.machine.swarm.4", "Swarm IV", "upgrade.swarm.count", 3, 50000000000L, "shop.machine.swarm.3", "Expands the laser-directed swarm to two hundred fifty-six drones.");

            AddUpgradeChain(result, ref sort, "counting-speed", "Counting Speed", "upgrade.counting-house.speed", new[] { 150000L, 600000L, 2400000L }, string.Empty, "Improves the counting house throughput controller.");
            AddUpgradeChain(result, ref sort, "drone-payload", "Drone Payload", "upgrade.drone.payload", new[] { 6000000L, 18000000L, 45000000L }, "shop.machine.drone.1", "Increases the payload fraction each hauling drone can lift.");
            AddUpgradeChain(result, ref sort, "drone-turnaround", "Drone Turnaround", "upgrade.drone.turnaround", new[] { 9000000L, 24000000L, 60000000L }, "shop.machine.drone.1", "Reduces hauling drone launch, docking, and cooldown overhead.");
            AddUpgradeChain(result, ref sort, "tube-pressure", "Tube Pressure", "upgrade.tube-pressure", new[] { 900000000L, 2200000000L, 5000000000L }, "shop.machine.tube-port.1", "Raises pneumatic pressure available to connected tube equipment.");
            AddUpgradeChain(result, ref sort, "intake-flow", "Intake Flow", "upgrade.intake-flow", new[] { 150000000L, 400000000L, 900000000L }, "shop.machine.intake-bell.01", "Improves intake bell throat flow without changing cell coverage.");
            AddUpgradeChain(result, ref sort, "chute-flow", "Chute Flow", "upgrade.chute-flow", new[] { 10000000000L, 22000000000L, 48000000000L }, "shop.machine.chute-row.1", "Raises the controlled drain rate of open hoard floor chutes.");

            result.Sort(CompareOffers);
            return result;
        }

        private static int CompareOffers(EconomyOfferDefinition left, EconomyOfferDefinition right)
        {
            int order = left.SortOrder.CompareTo(right.SortOrder);
            return order != 0 ? order : string.CompareOrdinal(left.OfferId, right.OfferId);
        }

        private static void AddTool(List<EconomyOfferDefinition> result, ref int sort, ToolId tool, string name, long costDollars, string description)
        {
            string token = ToolToken(tool);
            result.Add(new EconomyOfferDefinition(
                "shop.tool." + token,
                name,
                "tools",
                description,
                ShopOfferKind.Tool,
                "tool." + token,
                Usd(costDollars),
                sort++,
                string.Empty,
                EconomyPurchaseScope.PerPlayer,
                tool));
        }

        private static void AddMachine(
            List<EconomyOfferDefinition> result,
            ref int sort,
            string offerId,
            string name,
            string targetId,
            long costDollars,
            string description,
            MachineKind machineKind,
            ChamberId chamber,
            int machineIndex,
            string prerequisiteOfferId = "")
        {
            AddMachineInstance(
                result,
                ref sort,
                offerId,
                name,
                "machines",
                description,
                ShopOfferKind.MachineUnlock,
                targetId,
                costDollars,
                machineKind,
                chamber,
                machineIndex,
                prerequisiteOfferId);
        }

        private static void AddTubePort(List<EconomyOfferDefinition> result, ref int sort, int index, long costDollars)
        {
            AddMachineInstance(
                result,
                ref sort,
                "shop.machine.tube-port." + (index + 1),
                index == 0 ? "Tube Port Access" : "Tube Port " + (index + 1),
                "machines",
                index == 0 ? "Activates the tutorial pneumatic port on the strongroom rim." : "Activates another pneumatic port on the strongroom rim.",
                ShopOfferKind.MachineUnlock,
                EconomyTargetIds.TubePort(ChamberId.Strongroom, index),
                costDollars,
                MachineKind.TubePort,
                ChamberId.Strongroom,
                index,
                index == 0 ? string.Empty : "shop.machine.tube-port." + index);
        }

        private static void AddRepair(List<EconomyOfferDefinition> result, ref int sort, string offerId, string name, string targetId, long costDollars, ChamberId chamber, int index, string description)
        {
            MachineKind kind = targetId.StartsWith("machine.cargo-lift.", StringComparison.Ordinal) ? MachineKind.CargoLift : MachineKind.FloorFence;
            AddMachineInstance(result, ref sort, offerId, name, "repairs", description, ShopOfferKind.Repair, targetId, costDollars, kind, chamber, index);
        }

        private static void AddMachineInstance(
            List<EconomyOfferDefinition> result,
            ref int sort,
            string offerId,
            string name,
            string category,
            string description,
            ShopOfferKind kind,
            string targetId,
            long costDollars,
            MachineKind machineKind,
            ChamberId chamber,
            int machineIndex,
            string prerequisiteOfferId = "")
        {
            result.Add(new EconomyOfferDefinition(
                offerId,
                name,
                category,
                description,
                kind,
                targetId,
                Usd(costDollars),
                sort++,
                prerequisiteOfferId,
                EconomyPurchaseScope.Shared,
                ToolId.None,
                0,
                true,
                machineKind,
                chamber,
                machineIndex));
        }

        private static void AddSwarm(List<EconomyOfferDefinition> result, ref int sort, string offerId, string name, string targetId, int level, long costDollars, string prerequisite, string description)
        {
            result.Add(new EconomyOfferDefinition(
                offerId,
                name,
                "machines",
                description,
                ShopOfferKind.MachineUpgrade,
                targetId,
                Usd(costDollars),
                sort++,
                prerequisite,
                EconomyPurchaseScope.Shared,
                ToolId.None,
                0,
                false,
                MachineKind.TransportDrone,
                ChamberId.None,
                -1,
                level));
        }

        private static void AddUpgradeChain(List<EconomyOfferDefinition> result, ref int sort, string token, string displayPrefix, string targetId, long[] costDollars, string firstPrerequisite, string description)
        {
            string prerequisite = firstPrerequisite;
            for (int i = 0; i < costDollars.Length; i++)
            {
                int level = i + 1;
                string offerId = "shop.upgrade." + token + "." + level;
                result.Add(new EconomyOfferDefinition(
                    offerId,
                    displayPrefix + " " + level,
                    "upgrades",
                    description,
                    ShopOfferKind.MachineUpgrade,
                    targetId,
                    Usd(costDollars[i]),
                    sort++,
                    prerequisite,
                    EconomyPurchaseScope.Shared,
                    ToolId.None,
                    0,
                    false,
                    MachineKind.TubePort,
                    ChamberId.None,
                    -1,
                    level));
                prerequisite = offerId;
            }
        }

        private static string ToolToken(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.BareHands:
                    return "bare-hands";
                case ToolId.Bucket:
                    return "bucket";
                case ToolId.Suitcase:
                    return "suitcase";
                case ToolId.GemVac:
                    return "gem-vac";
                case ToolId.BackpackVac:
                    return "backpack-vac";
                case ToolId.CargoNet:
                    return "cargo-net";
                case ToolId.NetLauncher:
                    return "net-launcher";
                case ToolId.TubeLance:
                    return "tube-lance";
                case ToolId.LaserPointer:
                    return "laser-pointer";
                default:
                    return tool.ToString().ToLowerInvariant();
            }
        }

        private static long Usd(long dollars)
        {
            return checked(dollars * 100L);
        }
    }
}
