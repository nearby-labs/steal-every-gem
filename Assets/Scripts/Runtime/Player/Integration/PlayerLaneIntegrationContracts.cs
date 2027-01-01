#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Player.Integration
{
    /// <summary>
    /// Implemented by the world lane. It maps first-person surface hits to implementation-independent ledger chunks.
    /// Player code never assumes a voxel size or chamber mesh layout.
    /// </summary>
    public interface IPlayerGemWorldTargeting
    {
        bool TryGetChunkAt(Vector3 worldPosition, out GemChunkCoordinate coordinate);
    }

    /// <summary>Progression/FACETS/rare-gem modifiers consumed by player tools without player code owning those rules.</summary>
    public interface IPlayerToolModifierProvider
    {
        float GetRateMultiplier(int playerIndex, ToolId tool);

        float GetBurstMultiplier(int playerIndex, ToolId tool);

        float GetRadiusMultiplier(int playerIndex, ToolId tool);

        float GetRangeMultiplier(int playerIndex, ToolId tool);

        /// <summary>Additional continuous-tool multiplier available at full momentum; 0 means no momentum bonus.</summary>
        float GetMomentumBonusCap(int playerIndex, ToolId tool);
    }

    public sealed class NullPlayerToolModifierProvider : IPlayerToolModifierProvider
    {
        public static readonly NullPlayerToolModifierProvider Instance = new NullPlayerToolModifierProvider();

        private NullPlayerToolModifierProvider()
        {
        }

        public float GetRateMultiplier(int playerIndex, ToolId tool) => 1.0f;

        public float GetBurstMultiplier(int playerIndex, ToolId tool) => 1.0f;

        public float GetRadiusMultiplier(int playerIndex, ToolId tool) => 1.0f;

        public float GetRangeMultiplier(int playerIndex, ToolId tool) => 1.0f;

        public float GetMomentumBonusCap(int playerIndex, ToolId tool) => 0.0f;
    }

    public readonly struct TubeLanceConnection
    {
        public TubeLanceConnection(MachineInstanceId coupling, Vector3 position, float hoseRange)
        {
            Coupling = coupling;
            Position = position;
            HoseRange = hoseRange;
        }

        public MachineInstanceId Coupling { get; }

        public Vector3 Position { get; }

        public float HoseRange { get; }
    }

    /// <summary>Implemented by the machines lane once distributed tube couplings exist.</summary>
    public interface ITubeLanceConnectionProvider
    {
        bool TryGetConnection(int playerIndex, Vector3 playerPosition, Vector3 targetPoint, out TubeLanceConnection connection);
    }

    public enum DroneSwarmDesignationKind
    {
        Preview = 0,
        CommitBeacon = 1,
        Clear = 2
    }

    public readonly struct DroneSwarmDesignationCommand
    {
        public DroneSwarmDesignationCommand(
            DroneSwarmDesignationKind kind,
            int playerIndex,
            Vector3 point,
            Vector3 normal,
            GemChunkCoordinate chunk,
            bool hasChunk,
            long fixedStepIndex)
        {
            Kind = kind;
            PlayerIndex = playerIndex;
            Point = point;
            Normal = normal;
            Chunk = chunk;
            HasChunk = hasChunk;
            FixedStepIndex = fixedStepIndex;
        }

        public DroneSwarmDesignationKind Kind { get; }

        public int PlayerIndex { get; }

        public Vector3 Point { get; }

        public Vector3 Normal { get; }

        public GemChunkCoordinate Chunk { get; }

        public bool HasChunk { get; }

        public long FixedStepIndex { get; }
    }

    public readonly struct DroneSwarmDesignationResult
    {
        public DroneSwarmDesignationResult(bool accepted, string failureReason)
        {
            Accepted = accepted;
            FailureReason = failureReason ?? string.Empty;
        }

        public bool Accepted { get; }

        public string FailureReason { get; }

        public static DroneSwarmDesignationResult AcceptedResult => new DroneSwarmDesignationResult(true, string.Empty);
    }

    /// <summary>Implemented by machine automation when the laser-pointer nanobot swarm is available.</summary>
    public interface IDroneSwarmDesignationSink
    {
        DroneSwarmDesignationResult Submit(in DroneSwarmDesignationCommand command);
    }

    public readonly struct AutomatedExtractionRequest
    {
        public AutomatedExtractionRequest(
            int playerIndex,
            ToolId tool,
            GemChunkCoordinate center,
            float radius,
            long maxCount,
            Vector3 worldPosition,
            long fixedStepIndex)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
            Center = center;
            Radius = radius;
            MaxCount = maxCount;
            WorldPosition = worldPosition;
            FixedStepIndex = fixedStepIndex;
        }

        public int PlayerIndex { get; }

        public ToolId Tool { get; }

        public GemChunkCoordinate Center { get; }

        public float Radius { get; }

        public long MaxCount { get; }

        public Vector3 WorldPosition { get; }

        public long FixedStepIndex { get; }
    }

    public enum PlayerExtractionStatus
    {
        None = 0,
        Extracted = 1,
        NoTarget = 2,
        BagFull = 3,
        IntegrationUnavailable = 4,
        Rejected = 5
    }

    public readonly struct PlayerToolExtractionResult
    {
        public PlayerToolExtractionResult(
            PlayerExtractionStatus status,
            long requestedCount,
            long extractedCount,
            long depositedCount,
            ChamberId chamber,
            bool chamberEmpty,
            int exposedLayerIndex)
        {
            Status = status;
            RequestedCount = requestedCount;
            ExtractedCount = extractedCount;
            DepositedCount = depositedCount;
            Chamber = chamber;
            ChamberEmpty = chamberEmpty;
            ExposedLayerIndex = exposedLayerIndex;
        }

        public PlayerExtractionStatus Status { get; }

        public long RequestedCount { get; }

        public long ExtractedCount { get; }

        public long DepositedCount { get; }

        public ChamberId Chamber { get; }

        public bool ChamberEmpty { get; }

        public int ExposedLayerIndex { get; }

        public bool HasExtraction => ExtractedCount > 0;

        public static PlayerToolExtractionResult None(PlayerExtractionStatus status, long requestedCount = 0L)
        {
            return new PlayerToolExtractionResult(status, requestedCount, 0L, 0L, ChamberId.None, false, -1);
        }
    }

    /// <summary>
    /// Implemented by machine/economy integration for bag-bypassing extraction such as a plugged tube lance.
    /// The sink owns sale routing; player code only supplies exact spatial extraction requests.
    /// </summary>
    public interface IAutomatedExtractionSink
    {
        PlayerToolExtractionResult Extract(in AutomatedExtractionRequest request);
    }
}
