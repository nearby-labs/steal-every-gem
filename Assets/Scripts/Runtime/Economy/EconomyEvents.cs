#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    public readonly struct BagCapacityChangedEvent
    {
        public BagCapacityChangedEvent(int playerIndex, long previousCapacity, long capacity, long usedCapacity)
        {
            PlayerIndex = playerIndex;
            PreviousCapacity = previousCapacity;
            Capacity = capacity;
            UsedCapacity = usedCapacity;
        }

        public int PlayerIndex { get; }
        public long PreviousCapacity { get; }
        public long Capacity { get; }
        public long UsedCapacity { get; }
    }

    public readonly struct ToolUnlockedEvent
    {
        public ToolUnlockedEvent(int playerIndex, ToolId tool)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
        }

        public int PlayerIndex { get; }
        public ToolId Tool { get; }
    }

    public readonly struct GemPriceModifierChangedEvent
    {
        public GemPriceModifierChangedEvent(GemId gem, int gemFacetLevel, int gemBonusBasisPoints, int globalBonusBasisPoints)
        {
            Gem = gem;
            GemFacetLevel = gemFacetLevel;
            GemBonusBasisPoints = gemBonusBasisPoints;
            GlobalBonusBasisPoints = globalBonusBasisPoints;
        }

        public GemId Gem { get; }
        public int GemFacetLevel { get; }
        public int GemBonusBasisPoints { get; }
        public int GlobalBonusBasisPoints { get; }
    }

    public readonly struct GlobalSaleBonusChangedEvent
    {
        public GlobalSaleBonusChangedEvent(int previousBasisPoints, int basisPoints)
        {
            PreviousBasisPoints = previousBasisPoints;
            BasisPoints = basisPoints;
        }

        public int PreviousBasisPoints { get; }
        public int BasisPoints { get; }
    }

    public readonly struct MachineEntitlementUnlockedEvent
    {
        public MachineEntitlementUnlockedEvent(string targetId, bool affectsMachineInstance, MachineInstanceId machineInstance, string offerId)
        {
            TargetId = targetId;
            AffectsMachineInstance = affectsMachineInstance;
            MachineInstance = machineInstance;
            OfferId = offerId;
        }

        public string TargetId { get; }
        public bool AffectsMachineInstance { get; }
        public MachineInstanceId MachineInstance { get; }
        public string OfferId { get; }
    }

    public readonly struct MachineUpgradeLevelChangedEvent
    {
        public MachineUpgradeLevelChangedEvent(string targetId, int previousLevel, int level, string offerId)
        {
            TargetId = targetId;
            PreviousLevel = previousLevel;
            Level = level;
            OfferId = offerId;
        }

        public string TargetId { get; }
        public int PreviousLevel { get; }
        public int Level { get; }
        public string OfferId { get; }
    }

    public readonly struct EconomyStateRestoredEvent
    {
        public EconomyStateRestoredEvent(string saveSectionKey)
        {
            SaveSectionKey = saveSectionKey;
        }

        public string SaveSectionKey { get; }
    }

    public readonly struct TubePortBagShippedEvent
    {
        public TubePortBagShippedEvent(int playerIndex, MachineInstanceId port, SaleResult saleResult, long gemCount)
        {
            PlayerIndex = playerIndex;
            Port = port;
            SaleResult = saleResult;
            GemCount = gemCount;
        }

        public int PlayerIndex { get; }
        public MachineInstanceId Port { get; }
        public SaleResult SaleResult { get; }
        public long GemCount { get; }
    }
}
