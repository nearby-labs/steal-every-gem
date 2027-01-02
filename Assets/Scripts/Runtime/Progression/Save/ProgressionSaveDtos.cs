#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;

namespace StealEveryGem.Progression.Save
{
    [Serializable]
    public sealed class ChamberProgressionSaveState
    {
        public ChamberId Chamber;
        public ChamberProgressState State;
        public int HighestExposedLayer = -1;
        public long GemsFencedFromChamber;
        public bool HatchOpen;
        public bool HatchUsed;
        public double EnteredAtSeconds = -1.0;
        public double CompletedAtSeconds = -1.0;
        public double ExitedAtSeconds = -1.0;
    }

    [Serializable]
    public sealed class ObjectiveProgressionSaveState
    {
        public string ObjectiveId = string.Empty;
        public ObjectiveStatus Status;
        public long Progress;
        public bool Pinned;
    }

    [Serializable]
    public sealed class FacetProgressionSaveState
    {
        public string[] CutFacetIds = Array.Empty<string>();
        public string[] UnlockedSystemKeys = Array.Empty<string>();
        public long NextCaratIndex = 1;
        public long CaratProgressMilliUnits;
        public long FallbackCaratMilliUnits;
        public long TotalCaratMilliUnitsEarned;
        public long TotalCaratMilliUnitsSpent;
        public long TotalPassiveGemsCounted;
    }

    [Serializable]
    public sealed class RareGemProgressionSaveState
    {
        public string[] CollectedRareGemIds = Array.Empty<string>();
    }

    [Serializable]
    public sealed class GeodeInstanceSaveState
    {
        public string GeodeId = string.Empty;
        public GeodeType GeodeType;
        public GeodeInstanceState State;
        public ChamberId Chamber;
        public float Depth01;
        public float AngleTurns;
        public float Radius01;
        public int DeterministicSeed;
        public int SeamProgressMilli;
        public GemChunkCoordinate LastCoordinate;
    }

    [Serializable]
    public sealed class TemporaryProgressionModifierSaveState
    {
        public string EffectKey = string.Empty;
        public double EffectValue;
        public double ExpiresAtScaledSeconds;
        public string SourceId = string.Empty;
    }

    [Serializable]
    public sealed class GeodeProgressionSaveState
    {
        public long TotalCracked;
        public int NextRefillIndex;
        public GeodeInstanceSaveState[] Instances = Array.Empty<GeodeInstanceSaveState>();
        public TemporaryProgressionModifierSaveState[] TemporaryModifiers = Array.Empty<TemporaryProgressionModifierSaveState>();
    }

    [Serializable]
    public sealed class ProgressionCoreSaveDto
    {
        public ChamberId CurrentChamber = ChamberId.Vault;
        public long FallbackCashCents;
        public int ActivePlayerCount = 1;
        public int ContributionPlayerMask = 1;
        public long SaleCount;
        public long BagFillCount;
        public long MachineProcessedCount;
        public int OpenChuteRowMask;
        public ChamberProgressionSaveState[] Chambers = Array.Empty<ChamberProgressionSaveState>();
        public ObjectiveProgressionSaveState[] Objectives = Array.Empty<ObjectiveProgressionSaveState>();
        public FacetProgressionSaveState Facets = new FacetProgressionSaveState();
        public RareGemProgressionSaveState RareGems = new RareGemProgressionSaveState();
        public GeodeProgressionSaveState Geodes = new GeodeProgressionSaveState();
        public AchievementMachineSaveState[] MachineStates = Array.Empty<AchievementMachineSaveState>();
    }

    [Serializable]
    public sealed class AchievementProgressSaveState
    {
        public string AchievementId = string.Empty;
        public bool IsUnlocked;
        public long Progress;
        public long UnlockedAtTick = -1L;
    }

    [Serializable]
    public sealed class AchievementMachineSaveState
    {
        public MachineInstanceId Id;
        public MachineOperationalState OperationalState;
        public int UpgradeLevel;
    }

    [Serializable]
    public sealed class AchievementBookSaveDto
    {
        public AchievementProgressSaveState[] Achievements = Array.Empty<AchievementProgressSaveState>();
        public long GrossSaleCents;
        public long GeodesCracked;
        public int RareGemMask;
        public int OpenChuteRowMask;
        public int ActivePlayerCount = 1;
        public AchievementMachineSaveState[] MachineStates = Array.Empty<AchievementMachineSaveState>();
    }

    [Serializable]
    public sealed class ChamberStatisticsSaveState
    {
        public ChamberId Chamber;
        public double EnteredAtSeconds = -1.0;
        public double CompletedAtSeconds = -1.0;
        public long CompletionTick = -1L;
        public long GemsExcavated;
        public long GemsFenced;
    }

    [Serializable]
    public sealed class PlayerContributionSaveState
    {
        public int PlayerIndex;
        public bool IsActive;
        public long GemsExcavated;
        public long GemsFenced;
        public double LastActiveAtSeconds = -1.0;
    }

    [Serializable]
    public sealed class HeistStatisticsSaveDto
    {
        public double ActiveRunSeconds;
        public long RunStartedTick = -1L;
        public int ActivePlayerCount = 1;
        public int MaxActivePlayerCount = 1;
        public long TotalGemsExcavated;
        public long TotalGemsFenced;
        public long TotalDollarCentsGross;
        public long TotalCaratMilliUnitsEarned;
        public long TotalCaratMilliUnitsSpent;
        public long TotalGeodesCracked;
        public int RareGemsCollected;
        public int CriticalGrabs;
        public int RemoteSnatches;
        public string RunSeed = "0";
        public string GameVersion = string.Empty;
        public ChamberStatisticsSaveState[] Chambers = Array.Empty<ChamberStatisticsSaveState>();
        public PlayerContributionSaveState[] Players = Array.Empty<PlayerContributionSaveState>();
    }
}
