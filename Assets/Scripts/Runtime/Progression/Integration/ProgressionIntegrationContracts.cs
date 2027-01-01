#nullable enable

using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;

namespace StealEveryGem.Progression.Integration
{
    public sealed class ObjectiveFeedEntry
    {
        public ObjectiveFeedEntry(ObjectiveDefinition definition, ObjectiveSnapshot snapshot, bool pinned)
        {
            ObjectiveId = definition.ObjectiveId;
            Title = definition.Title;
            Description = definition.Description;
            WaypointKey = definition.WaypointKey;
            Status = snapshot.Status;
            Progress = snapshot.Progress;
            TargetProgress = snapshot.TargetProgress;
            IsPinned = pinned;
        }

        public string ObjectiveId { get; }
        public string Title { get; }
        public string Description { get; }
        public string WaypointKey { get; }
        public ObjectiveStatus Status { get; }
        public long Progress { get; }
        public long TargetProgress { get; }
        public bool IsPinned { get; }
    }

    public interface IObjectiveFeedService
    {
        int ActiveObjectiveLimit { get; }

        IReadOnlyList<ObjectiveFeedEntry> GetFeedEntries();

        IReadOnlyList<ObjectiveFeedEntry> GetActiveFeedEntries();

        bool TryGetFeedEntry(string objectiveId, out ObjectiveFeedEntry entry);

        bool SetObjectivePinned(string objectiveId, bool pinned);
    }

    public readonly struct ProgressionModifierValue
    {
        public ProgressionModifierValue(string key, double value, int contributionCount)
        {
            Key = key;
            Value = value;
            ContributionCount = contributionCount;
        }

        public string Key { get; }
        public double Value { get; }
        public int ContributionCount { get; }
    }

    public readonly struct FacetCutEvaluation
    {
        public FacetCutEvaluation(
            FacetCutStatus status,
            string facetId,
            long costCaratMilliUnits,
            long spendableCaratMilliUnits,
            string missingPrerequisiteFacetId,
            string requiredUnlockKey)
        {
            Status = status;
            FacetId = facetId;
            CostCaratMilliUnits = costCaratMilliUnits;
            SpendableCaratMilliUnits = spendableCaratMilliUnits;
            MissingPrerequisiteFacetId = missingPrerequisiteFacetId ?? string.Empty;
            RequiredUnlockKey = requiredUnlockKey ?? string.Empty;
        }

        public FacetCutStatus Status { get; }
        public string FacetId { get; }
        public long CostCaratMilliUnits { get; }
        public long SpendableCaratMilliUnits { get; }
        public string MissingPrerequisiteFacetId { get; }
        public string RequiredUnlockKey { get; }
        public bool CanCut => Status == FacetCutStatus.Cuttable;
    }

    public readonly struct FacetCutResult
    {
        public FacetCutResult(bool completed, FacetCutEvaluation evaluation, string failureReason)
        {
            Completed = completed;
            Evaluation = evaluation;
            FailureReason = failureReason ?? string.Empty;
        }

        public bool Completed { get; }
        public FacetCutEvaluation Evaluation { get; }
        public string FailureReason { get; }
    }

    public interface IFacetBoardService
    {
        IReadOnlyList<FacetStoneDefinition> Stones { get; }

        long SpendableCaratMilliUnits { get; }

        long NextCaratIndex { get; }

        long CaratProgressMilliUnits { get; }

        long CaratTargetMilliUnits { get; }

        bool IsBoardUnlocked(ChamberId boardChamber);

        FacetCutEvaluation EvaluateCut(string facetId);

        FacetCutResult TryCutFacet(string facetId, int playerIndex);

        bool IsFacetCut(string facetId);

        void NotifySystemUnlocked(string systemKey, string sourceId);

        bool IsSystemUnlocked(string systemKey);

        double GetModifier(string effectKey);

        bool TryGetModifier(string effectKey, out ProgressionModifierValue value);

        IReadOnlyList<ProgressionModifierValue> GetAllModifiers();
    }

    public sealed class RareGemCaseEntry
    {
        public RareGemCaseEntry(RareGemDefinition definition, bool collected)
        {
            RareGemId = definition.RareGemId;
            DisplayCaseIndex = definition.DisplayCaseIndex;
            DisplayName = definition.DisplayName;
            FlavorText = definition.FlavorText;
            BonusText = definition.BonusText;
            Collected = collected;
        }

        public string RareGemId { get; }
        public int DisplayCaseIndex { get; }
        public string DisplayName { get; }
        public string FlavorText { get; }
        public string BonusText { get; }
        public bool Collected { get; }
    }

    public interface IRareGemCollectionService
    {
        IReadOnlyList<RareGemSpawnDirective> GetSpawnPlan();

        IReadOnlyList<RareGemCaseEntry> GetCaseEntries();

        bool TryCollectRareGem(string rareGemId, int playerIndex, GemChunkCoordinate sourceCoordinate);

        bool TryGetCaseEntry(string rareGemId, out RareGemCaseEntry entry);

        int CollectedRareGemCount { get; }

        bool IsCaseComplete { get; }
    }

    public sealed class GeodeInstanceInfo
    {
        public GeodeInstanceInfo(GeodeSpawnDirective directive, GeodeInstanceState state)
        {
            GeodeId = directive.GeodeId;
            GeodeType = directive.GeodeType;
            Chamber = directive.Chamber;
            Depth01 = directive.Depth01;
            AngleTurns = directive.AngleTurns;
            Radius01 = directive.Radius01;
            DeterministicSeed = directive.DeterministicSeed;
            State = state;
        }

        public string GeodeId { get; }
        public GeodeType GeodeType { get; }
        public ChamberId Chamber { get; }
        public float Depth01 { get; }
        public float AngleTurns { get; }
        public float Radius01 { get; }
        public int DeterministicSeed { get; }
        public GeodeInstanceState State { get; }
    }

    public readonly struct GeodeStrikeResult
    {
        public GeodeStrikeResult(bool accepted, GeodeInstanceState state, string failureReason, long caratMilliUnitsAwarded, long cashCentsAwarded)
        {
            Accepted = accepted;
            State = state;
            FailureReason = failureReason ?? string.Empty;
            CaratMilliUnitsAwarded = caratMilliUnitsAwarded;
            CashCentsAwarded = cashCentsAwarded;
        }

        public bool Accepted { get; }
        public GeodeInstanceState State { get; }
        public string FailureReason { get; }
        public long CaratMilliUnitsAwarded { get; }
        public long CashCentsAwarded { get; }
    }

    public interface IGeodeService
    {
        IReadOnlyList<GeodeSpawnDirective> GetSpawnDirectives();

        IReadOnlyList<GeodeSpawnDirective> GenerateRefillGeodes(ChamberId chamber, int count, ulong seed);

        bool TryGetGeode(string geodeId, out GeodeInstanceInfo info);

        bool TryExposeGeode(string geodeId, int playerIndex, GemChunkCoordinate coordinate);

        GeodeStrikeResult TryStrikeGeode(string geodeId, int playerIndex, GemChunkCoordinate coordinate);

        IInteractionTarget CreateInteractionTarget(string geodeId);

        int GetUncrackedCount(ChamberId chamber);

        long TotalGeodesCracked { get; }
    }

    public interface IHatchProgressionService
    {
        bool IsHatchOpen(ChamberId chamber);

        bool CanDescend(ChamberId sourceChamber);

        bool TryDescend(ChamberId sourceChamber, int playerIndex);

        IInteractionTarget GetHatchInteractionTarget(ChamberId chamber);
    }

    public enum LeaderboardCategory
    {
        VaultClear = 0,
        StrongroomClear = 1,
        HoardClear = 2,
        FullRun = 3
    }

    public readonly struct LeaderboardRunSnapshot
    {
        public LeaderboardRunSnapshot(
            LeaderboardCategory category,
            bool eligible,
            int crewSize,
            double timeSeconds,
            long completionTick,
            ulong seed,
            string gameVersion,
            long gemsExcavated,
            long gemsFenced,
            long dollarCentsGross,
            int contributionPlayerMask,
            string deterministicReceiptHash)
        {
            Category = category;
            Eligible = eligible;
            CrewSize = crewSize;
            TimeSeconds = timeSeconds;
            CompletionTick = completionTick;
            Seed = seed;
            GameVersion = gameVersion ?? string.Empty;
            GemsExcavated = gemsExcavated;
            GemsFenced = gemsFenced;
            DollarCentsGross = dollarCentsGross;
            ContributionPlayerMask = contributionPlayerMask;
            DeterministicReceiptHash = deterministicReceiptHash ?? string.Empty;
        }

        public LeaderboardCategory Category { get; }
        public bool Eligible { get; }
        public int CrewSize { get; }
        public double TimeSeconds { get; }
        public long CompletionTick { get; }
        public ulong Seed { get; }
        public string GameVersion { get; }
        public long GemsExcavated { get; }
        public long GemsFenced { get; }
        public long DollarCentsGross { get; }
        public int ContributionPlayerMask { get; }
        public string DeterministicReceiptHash { get; }
    }

    public interface IHeistStatisticsService
    {
        double ActiveRunSeconds { get; }

        int ActivePlayerCount { get; }

        int MaxActivePlayerCount { get; }

        long TotalGemsExcavated { get; }

        long TotalGemsFenced { get; }

        long TotalDollarCentsGross { get; }

        void ConfigureRunMetadata(ulong seed, string gameVersion);

        double GetChamberTimerSeconds(ChamberId chamber);

        LeaderboardRunSnapshot BuildLeaderboardSnapshot(LeaderboardCategory category);
    }

    public interface IProgressionAchievementService : IAchievementService
    {
        bool TryGetDefinition(string achievementId, out AchievementDefinition definition);

        IReadOnlyList<AchievementDefinition> Definitions { get; }
    }
}
