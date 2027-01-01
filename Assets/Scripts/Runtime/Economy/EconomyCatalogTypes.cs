#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Economy
{
    public enum EconomyPurchaseScope
    {
        Shared = 0,
        PerPlayer = 1
    }

    /// <summary>
    /// Serializable black-market row. One row can describe a carried tool, personal bag tier,
    /// squad machine entitlement, repair, or explicit sequential machine upgrade level.
    /// </summary>
    [Serializable]
    public sealed class EconomyOfferDefinition
    {
        [SerializeField] private string offerId = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private string category = string.Empty;
        [SerializeField] private string description = string.Empty;
        [SerializeField] private ShopOfferKind kind;
        [SerializeField] private string targetId = string.Empty;
        [SerializeField] private long costCents;
        [SerializeField] private int sortOrder;
        [SerializeField] private string prerequisiteOfferId = string.Empty;
        [SerializeField] private EconomyPurchaseScope purchaseScope;
        [SerializeField] private ToolId tool = ToolId.None;
        [SerializeField] private int bagTier;
        [SerializeField] private bool affectsMachineInstance;
        [SerializeField] private MachineKind machineKind;
        [SerializeField] private ChamberId chamber = ChamberId.None;
        [SerializeField] private int machineIndex = -1;
        [SerializeField] private int upgradeLevel;

        public EconomyOfferDefinition()
        {
        }

        public EconomyOfferDefinition(
            string offerId,
            string displayName,
            string category,
            string description,
            ShopOfferKind kind,
            string targetId,
            long costCents,
            int sortOrder,
            string prerequisiteOfferId,
            EconomyPurchaseScope purchaseScope,
            ToolId tool = ToolId.None,
            int bagTier = 0,
            bool affectsMachineInstance = false,
            MachineKind machineKind = MachineKind.TubePort,
            ChamberId chamber = ChamberId.None,
            int machineIndex = -1,
            int upgradeLevel = 0)
        {
            this.offerId = offerId;
            this.displayName = displayName;
            this.category = category;
            this.description = description;
            this.kind = kind;
            this.targetId = targetId;
            this.costCents = costCents;
            this.sortOrder = sortOrder;
            this.prerequisiteOfferId = prerequisiteOfferId;
            this.purchaseScope = purchaseScope;
            this.tool = tool;
            this.bagTier = bagTier;
            this.affectsMachineInstance = affectsMachineInstance;
            this.machineKind = machineKind;
            this.chamber = chamber;
            this.machineIndex = machineIndex;
            this.upgradeLevel = upgradeLevel;
        }

        public string OfferId => offerId;
        public string DisplayName => displayName;
        public string Category => category;
        public string Description => description;
        public ShopOfferKind Kind => kind;
        public string TargetId => targetId;
        public long CostCents => costCents;
        public int SortOrder => sortOrder;
        public string PrerequisiteOfferId => prerequisiteOfferId;
        public EconomyPurchaseScope PurchaseScope => purchaseScope;
        public ToolId Tool => tool;
        public int BagTier => bagTier;
        public bool AffectsMachineInstance => affectsMachineInstance;
        public MachineKind MachineKind => machineKind;
        public ChamberId Chamber => chamber;
        public int MachineIndex => machineIndex;
        public int UpgradeLevel => upgradeLevel;
        public bool HasPrerequisite => !string.IsNullOrEmpty(prerequisiteOfferId);

        public ShopOffer ToContractOffer()
        {
            return new ShopOffer(offerId, displayName, kind, targetId, costCents);
        }
    }

    /// <summary>
    /// One purchasable capacity tier. Tier zero is the starting bag and is represented by the vault definition,
    /// not by a shop row.
    /// </summary>
    [Serializable]
    public sealed class BagUpgradeDefinition
    {
        [SerializeField] private int tier;
        [SerializeField] private string offerId = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private long capacity;
        [SerializeField] private long costCents;

        public BagUpgradeDefinition()
        {
        }

        public BagUpgradeDefinition(int tier, string offerId, string displayName, long capacity, long costCents)
        {
            this.tier = tier;
            this.offerId = offerId;
            this.displayName = displayName;
            this.capacity = capacity;
            this.costCents = costCents;
        }

        public int Tier => tier;
        public string OfferId => offerId;
        public string DisplayName => displayName;
        public long Capacity => capacity;
        public long CostCents => costCents;
    }

    /// <summary>Stable economy target identifiers shared with machine, progression, UI, and QA lanes.</summary>
    public static class EconomyTargetIds
    {
        public const string BagTubeFeature = "machine.bag-tube";

        public static string Phantom(int index)
        {
            return "machine.phantom." + index;
        }

        public static string TransportDrone(int index)
        {
            return "machine.drone." + index;
        }

        public static string TubePort(ChamberId chamber, int index)
        {
            return "machine.tube-port." + ChamberToken(chamber) + "." + index;
        }

        public static string IntakeBell(ChamberId chamber, int index)
        {
            return "machine.intake-bell." + ChamberToken(chamber) + "." + index;
        }

        public static string FloorChuteRow(ChamberId chamber, int row)
        {
            return "machine.floor-chute-row." + ChamberToken(chamber) + "." + row;
        }

        public static string FloorFence(ChamberId chamber, int index)
        {
            return "machine.floor-fence." + ChamberToken(chamber) + "." + index;
        }

        public static string CargoLift(ChamberId chamber, int index)
        {
            return "machine.cargo-lift." + ChamberToken(chamber) + "." + index;
        }

        public static string MachineFeature(MachineInstanceId id)
        {
            switch (id.Kind)
            {
                case MachineKind.TubePort:
                    return TubePort(id.Chamber, id.Index);
                case MachineKind.IntakeBell:
                    return IntakeBell(id.Chamber, id.Index);
                case MachineKind.FloorFence:
                    return FloorFence(id.Chamber, id.Index);
                case MachineKind.CargoLift:
                    return CargoLift(id.Chamber, id.Index);
                default:
                    return string.Empty;
            }
        }

        private static string ChamberToken(ChamberId chamber)
        {
            return chamber.ToString().ToLowerInvariant();
        }
    }
}
