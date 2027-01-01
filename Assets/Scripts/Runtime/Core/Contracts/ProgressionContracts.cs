#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;

namespace StealEveryGem.Core.Contracts
{
    public enum ChamberProgressState
    {
        Locked = 0,
        Unlocked = 1,
        Emptied = 2,
        Exited = 3
    }

    public enum ObjectiveStatus
    {
        Hidden = 0,
        Available = 1,
        Active = 2,
        Completed = 3
    }

    [Serializable]
    public sealed class ChamberProgressSnapshot
    {
        public ChamberId Chamber;
        public ChamberProgressState State;
        public int HighestExposedLayer = -1;
        public long GemsFencedFromChamber;
    }

    [Serializable]
    public sealed class ObjectiveSnapshot
    {
        public string ObjectiveId = string.Empty;
        public ObjectiveStatus Status;
        public long Progress;
        public long TargetProgress;
    }

    [Serializable]
    public sealed class FacetStoneSnapshot
    {
        public string StoneId = string.Empty;
        public int BoardIndex;
        public int CompletedCuts;
        public int RequiredCuts;
        public long InvestedCaratMilliUnits;
        public bool IsComplete;
    }

    [Serializable]
    public sealed class RareGemSnapshot
    {
        public string RareGemId = string.Empty;
        public bool Collected;
        public int DisplayCaseIndex = -1;
    }

    [Serializable]
    public sealed class ProgressionSnapshot
    {
        public ChamberId CurrentChamber;
        public long GeodesCracked;
        public ChamberProgressSnapshot[] Chambers = Array.Empty<ChamberProgressSnapshot>();
        public ObjectiveSnapshot[] Objectives = Array.Empty<ObjectiveSnapshot>();
        public FacetStoneSnapshot[] FacetStones = Array.Empty<FacetStoneSnapshot>();
        public RareGemSnapshot[] RareGems = Array.Empty<RareGemSnapshot>();
    }

    [Serializable]
    public sealed class AchievementSnapshot
    {
        public string AchievementId = string.Empty;
        public bool IsUnlocked;
        public long Progress;
        public long TargetProgress;
        public long UnlockedAtTick = -1;
    }

    [Serializable]
    public sealed class AchievementBookSnapshot
    {
        public AchievementSnapshot[] Achievements = Array.Empty<AchievementSnapshot>();
    }

    /// <summary>
    /// Read/query surface for progression. The progression lane owns mutations by consuming authoritative simulation events.
    /// </summary>
    public interface IProgressionService : IStatefulSimulation<ProgressionSnapshot>
    {
        ChamberProgressState GetChamberState(ChamberId chamber);

        int GetHighestExposedLayer(ChamberId chamber);

        bool TryGetObjective(string objectiveId, out ObjectiveSnapshot snapshot);

        bool IsRareGemCollected(string rareGemId);

        bool TryGetFacetStone(string stoneId, out FacetStoneSnapshot snapshot);

        long GeodesCracked { get; }
    }

    public interface IAchievementService : IStatefulSimulation<AchievementBookSnapshot>
    {
        bool IsUnlocked(string achievementId);

        bool TryGetAchievement(string achievementId, out AchievementSnapshot snapshot);

        IReadOnlyList<AchievementSnapshot> GetAll();
    }

    public readonly struct ChamberUnlockedEvent
    {
        public ChamberUnlockedEvent(ChamberId chamber, long tickIndex)
        {
            Chamber = chamber;
            TickIndex = tickIndex;
        }

        public ChamberId Chamber { get; }

        public long TickIndex { get; }
    }

    public readonly struct HatchOpenedEvent
    {
        public HatchOpenedEvent(ChamberId chamber, ChamberId destinationChamber, long tickIndex)
        {
            Chamber = chamber;
            DestinationChamber = destinationChamber;
            TickIndex = tickIndex;
        }

        public ChamberId Chamber { get; }

        public ChamberId DestinationChamber { get; }

        public long TickIndex { get; }
    }

    public readonly struct ObjectiveStatusChangedEvent
    {
        public ObjectiveStatusChangedEvent(ObjectiveSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        public ObjectiveSnapshot Snapshot { get; }
    }

    public readonly struct AchievementUnlockedEvent
    {
        public AchievementUnlockedEvent(AchievementSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        public AchievementSnapshot Snapshot { get; }
    }

    public readonly struct FacetCutCompletedEvent
    {
        public FacetCutCompletedEvent(string stoneId, int completedCuts, bool stoneComplete)
        {
            StoneId = stoneId;
            CompletedCuts = completedCuts;
            StoneComplete = stoneComplete;
        }

        public string StoneId { get; }

        public int CompletedCuts { get; }

        public bool StoneComplete { get; }
    }

    public readonly struct RareGemCollectedEvent
    {
        public RareGemCollectedEvent(string rareGemId, int playerIndex, GemChunkCoordinate sourceCoordinate)
        {
            RareGemId = rareGemId;
            PlayerIndex = playerIndex;
            SourceCoordinate = sourceCoordinate;
        }

        public string RareGemId { get; }

        public int PlayerIndex { get; }

        public GemChunkCoordinate SourceCoordinate { get; }
    }

    public readonly struct GeodeCrackedEvent
    {
        public GeodeCrackedEvent(int playerIndex, GemChunkCoordinate sourceCoordinate, long caratMilliUnitsAwarded, long totalGeodesCracked)
        {
            PlayerIndex = playerIndex;
            SourceCoordinate = sourceCoordinate;
            CaratMilliUnitsAwarded = caratMilliUnitsAwarded;
            TotalGeodesCracked = totalGeodesCracked;
        }

        public int PlayerIndex { get; }

        public GemChunkCoordinate SourceCoordinate { get; }

        public long CaratMilliUnitsAwarded { get; }

        public long TotalGeodesCracked { get; }
    }
}
