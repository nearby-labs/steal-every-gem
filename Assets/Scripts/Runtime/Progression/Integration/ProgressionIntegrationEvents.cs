#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Progression.Integration
{
    public enum CaratAwardSource
    {
        PassiveGemRecovery = 0,
        Geode = 1,
        RareGemBonus = 2,
        RefillContract = 3,
        Restore = 4
    }

    public enum GeodeInstanceState
    {
        Hidden = 0,
        Exposed = 1,
        SeamStruck = 2,
        Cracked = 3
    }

    public enum FacetCutStatus
    {
        Cuttable = 0,
        AlreadyCut = 1,
        UnknownFacet = 2,
        BoardLocked = 3,
        SystemLocked = 4,
        PrerequisiteMissing = 5,
        InsufficientCarats = 6
    }

    /// <summary>Published when fenced-ledger completion clears a chamber; excavation alone never raises this.</summary>
    public readonly struct ChamberProgressionCompletedEvent
    {
        public ChamberProgressionCompletedEvent(
            ChamberId chamber,
            long completionTick,
            double chamberElapsedSeconds,
            double runElapsedSeconds,
            int activePlayerCount,
            int contributionPlayerMask)
        {
            Chamber = chamber;
            CompletionTick = completionTick;
            ChamberElapsedSeconds = chamberElapsedSeconds;
            RunElapsedSeconds = runElapsedSeconds;
            ActivePlayerCount = activePlayerCount;
            ContributionPlayerMask = contributionPlayerMask;
        }

        public ChamberId Chamber { get; }
        public long CompletionTick { get; }
        public double ChamberElapsedSeconds { get; }
        public double RunElapsedSeconds { get; }
        public int ActivePlayerCount { get; }
        public int ContributionPlayerMask { get; }
    }

    public readonly struct HatchDescentPerformedEvent
    {
        public HatchDescentPerformedEvent(ChamberId sourceChamber, ChamberId destinationChamber, int playerIndex, long tickIndex)
        {
            SourceChamber = sourceChamber;
            DestinationChamber = destinationChamber;
            PlayerIndex = playerIndex;
            TickIndex = tickIndex;
        }

        public ChamberId SourceChamber { get; }
        public ChamberId DestinationChamber { get; }
        public int PlayerIndex { get; }
        public long TickIndex { get; }
    }

    public readonly struct ObjectiveProgressedEvent
    {
        public ObjectiveProgressedEvent(ObjectiveSnapshot snapshot, long delta)
        {
            Snapshot = snapshot;
            Delta = delta;
        }

        public ObjectiveSnapshot Snapshot { get; }
        public long Delta { get; }
    }

    /// <summary>UI/player lane publishes this when a FACETS board is opened; progression treats it as an objective signal.</summary>
    public readonly struct FacetBoardOpenedEvent
    {
        public FacetBoardOpenedEvent(int playerIndex, ChamberId boardChamber)
        {
            PlayerIndex = playerIndex;
            BoardChamber = boardChamber;
        }

        public int PlayerIndex { get; }
        public ChamberId BoardChamber { get; }
    }

    public readonly struct FacetCutDetailedEvent
    {
        public FacetCutDetailedEvent(string facetId, string stoneId, ChamberId boardChamber, int playerIndex, long costCaratMilliUnits)
        {
            FacetId = facetId;
            StoneId = stoneId;
            BoardChamber = boardChamber;
            PlayerIndex = playerIndex;
            CostCaratMilliUnits = costCaratMilliUnits;
        }

        public string FacetId { get; }
        public string StoneId { get; }
        public ChamberId BoardChamber { get; }
        public int PlayerIndex { get; }
        public long CostCaratMilliUnits { get; }
    }

    public readonly struct FacetModifiersChangedEvent
    {
        public FacetModifiersChangedEvent(string[] effectKeys, double[] effectValues)
        {
            EffectKeys = effectKeys != null ? (string[])effectKeys.Clone() : new string[0];
            EffectValues = effectValues != null ? (double[])effectValues.Clone() : new double[0];
        }

        public string[] EffectKeys { get; }
        public double[] EffectValues { get; }
    }

    public readonly struct VaultFacetBoardCompletedEvent
    {
        public VaultFacetBoardCompletedEvent(long completionTick, int playerIndex)
        {
            CompletionTick = completionTick;
            PlayerIndex = playerIndex;
        }

        public long CompletionTick { get; }
        public int PlayerIndex { get; }
    }

    public readonly struct CaratAwardedEvent
    {
        public CaratAwardedEvent(long caratMilliUnits, CaratAwardSource source, long totalPassiveGemsCounted)
        {
            CaratMilliUnits = caratMilliUnits;
            Source = source;
            TotalPassiveGemsCounted = totalPassiveGemsCounted;
        }

        public long CaratMilliUnits { get; }
        public CaratAwardSource Source { get; }
        public long TotalPassiveGemsCounted { get; }
    }

    public readonly struct CaratSpentEvent
    {
        public CaratSpentEvent(long caratMilliUnits, string subjectId, int playerIndex)
        {
            CaratMilliUnits = caratMilliUnits;
            SubjectId = subjectId;
            PlayerIndex = playerIndex;
        }

        public long CaratMilliUnits { get; }
        public string SubjectId { get; }
        public int PlayerIndex { get; }
    }

    public readonly struct RareGemCaseChangedEvent
    {
        public RareGemCaseChangedEvent(string rareGemId, int displayCaseIndex, int collectedCount, bool caseComplete)
        {
            RareGemId = rareGemId;
            DisplayCaseIndex = displayCaseIndex;
            CollectedCount = collectedCount;
            CaseComplete = caseComplete;
        }

        public string RareGemId { get; }
        public int DisplayCaseIndex { get; }
        public int CollectedCount { get; }
        public bool CaseComplete { get; }
    }

    public readonly struct GeodeStateChangedEvent
    {
        public GeodeStateChangedEvent(string geodeId, Content.GeodeType geodeType, GeodeInstanceState state, GemChunkCoordinate coordinate)
        {
            GeodeId = geodeId;
            GeodeType = geodeType;
            State = state;
            Coordinate = coordinate;
        }

        public string GeodeId { get; }
        public Content.GeodeType GeodeType { get; }
        public GeodeInstanceState State { get; }
        public GemChunkCoordinate Coordinate { get; }
    }

    public readonly struct GeodeRewardGrantedEvent
    {
        public GeodeRewardGrantedEvent(
            string geodeId,
            int playerIndex,
            long caratMilliUnits,
            long cashCents,
            string temporaryEffectKey,
            double temporaryEffectSeconds)
        {
            GeodeId = geodeId;
            PlayerIndex = playerIndex;
            CaratMilliUnits = caratMilliUnits;
            CashCents = cashCents;
            TemporaryEffectKey = temporaryEffectKey;
            TemporaryEffectSeconds = temporaryEffectSeconds;
        }

        public string GeodeId { get; }
        public int PlayerIndex { get; }
        public long CaratMilliUnits { get; }
        public long CashCents { get; }
        public string TemporaryEffectKey { get; }
        public double TemporaryEffectSeconds { get; }
    }

    /// <summary>Player/tool lane publishes this when a golden/critical direct grab actually occurs.</summary>
    public readonly struct CriticalGrabPerformedEvent
    {
        public CriticalGrabPerformedEvent(int playerIndex, ToolId tool, long gemCount)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
            GemCount = gemCount;
        }

        public int PlayerIndex { get; }
        public ToolId Tool { get; }
        public long GemCount { get; }
    }

    /// <summary>Player/tool lane publishes this when ranged rich-piece snatching actually collects a piece.</summary>
    public readonly struct RemoteSnatchPerformedEvent
    {
        public RemoteSnatchPerformedEvent(int playerIndex, ToolId tool, GemId gem, float distanceMeters)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
            Gem = gem;
            DistanceMeters = distanceMeters;
        }

        public int PlayerIndex { get; }
        public ToolId Tool { get; }
        public GemId Gem { get; }
        public float DistanceMeters { get; }
    }

    /// <summary>Netcode/session lane publishes crew presence changes. Solo runtimes should treat player zero as active by default.</summary>
    public readonly struct PlayerCrewPresenceChangedEvent
    {
        public PlayerCrewPresenceChangedEvent(int playerIndex, bool isActive, int activePlayerCount)
        {
            PlayerIndex = playerIndex;
            IsActive = isActive;
            ActivePlayerCount = activePlayerCount;
        }

        public int PlayerIndex { get; }
        public bool IsActive { get; }
        public int ActivePlayerCount { get; }
    }

    /// <summary>Machines lane may publish this high-level row signal; progression also supports inferring rows from machine states.</summary>
    public readonly struct FloorChuteRowOpenedEvent
    {
        public FloorChuteRowOpenedEvent(int rowIndex, int openChuteCount, int totalChutesInRow)
        {
            RowIndex = rowIndex;
            OpenChuteCount = openChuteCount;
            TotalChutesInRow = totalChutesInRow;
        }

        public int RowIndex { get; }
        public int OpenChuteCount { get; }
        public int TotalChutesInRow { get; }
    }

    public readonly struct ProgressionSystemUnlockedEvent
    {
        public ProgressionSystemUnlockedEvent(string systemKey, string sourceId)
        {
            SystemKey = systemKey;
            SourceId = sourceId;
        }

        public string SystemKey { get; }
        public string SourceId { get; }
    }

    /// <summary>Normalized spatial directive consumed by world generation; it intentionally avoids assuming a chunk size.</summary>
    public readonly struct RareGemSpawnDirective
    {
        public RareGemSpawnDirective(string rareGemId, ChamberId chamber, int hostLayerIndex, float depth01, float angleTurns, float radius01, int deterministicSeed)
        {
            RareGemId = rareGemId;
            Chamber = chamber;
            HostLayerIndex = hostLayerIndex;
            Depth01 = depth01;
            AngleTurns = angleTurns;
            Radius01 = radius01;
            DeterministicSeed = deterministicSeed;
        }

        public string RareGemId { get; }
        public ChamberId Chamber { get; }
        public int HostLayerIndex { get; }
        public float Depth01 { get; }
        public float AngleTurns { get; }
        public float Radius01 { get; }
        public int DeterministicSeed { get; }
    }

    public readonly struct GeodeSpawnDirective
    {
        public GeodeSpawnDirective(string geodeId, Content.GeodeType geodeType, ChamberId chamber, float depth01, float angleTurns, float radius01, int deterministicSeed)
        {
            GeodeId = geodeId;
            GeodeType = geodeType;
            Chamber = chamber;
            Depth01 = depth01;
            AngleTurns = angleTurns;
            Radius01 = radius01;
            DeterministicSeed = deterministicSeed;
        }

        public string GeodeId { get; }
        public Content.GeodeType GeodeType { get; }
        public ChamberId Chamber { get; }
        public float Depth01 { get; }
        public float AngleTurns { get; }
        public float Radius01 { get; }
        public int DeterministicSeed { get; }
    }
}
