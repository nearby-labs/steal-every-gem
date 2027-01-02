#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Machines
{
    public enum NetAutomationStage
    {
        Idle = 0,
        Outbound = 1,
        Hauling = 2,
        Cooldown = 3
    }

    [Serializable]
    public sealed class NetToolStateSnapshot
    {
        public NetAutomationStage Stage;
        public bool HasTarget;
        public GemChunkCoordinate Target;
        public double StageRemainingSeconds;
        public double CooldownRemainingSeconds;
        public long CarriedGemCount;
    }

    [Serializable]
    public sealed class TubeLanceStateSnapshot
    {
        public bool IsConnected;
        public MachineInstanceId ConnectedPort;
        public bool IsExtractionHeld;
        public double NominalGemsPerSecond;
        public float ConnectRange;
    }

    [Serializable]
    public sealed class LaserSwarmStateSnapshot
    {
        public bool HasTarget;
        public bool IsActivelyPainted;
        public GemChunkCoordinate Target;
        public double LingerRemainingSeconds;
        public int SwarmTier;
        public int DroneCount;
        public double NominalGemsPerSecond;
    }

    public sealed class SwarmExpansionQuote
    {
        public SwarmExpansionQuote(int currentTier, int targetTier, int targetDroneCount, long costCents, string offerId)
        {
            CurrentTier = currentTier;
            TargetTier = targetTier;
            TargetDroneCount = targetDroneCount;
            CostCents = costCents;
            OfferId = offerId ?? string.Empty;
        }

        public int CurrentTier { get; }

        public int TargetTier { get; }

        public int TargetDroneCount { get; }

        public long CostCents { get; }

        public string OfferId { get; }

        public bool IsAtMaximum => TargetTier <= CurrentTier || CostCents < 0L;
    }

    /// <summary>
    /// Player-facing simulation hooks for the high-tier tools owned by the machines lane. Player input/presentation
    /// calls these methods; this service performs deterministic aggregate excavation and routing.
    /// </summary>
    public interface IMachineToolAutomationService
    {
        void SetPlayerActiveTool(int playerIndex, ToolId tool);

        MachineOperationResult BeginCargoNetThrow(int playerIndex, GemChunkCoordinate target);

        MachineOperationResult FireNetLauncher(int playerIndex, GemChunkCoordinate target);

        MachineOperationResult TryConnectTubeLance(int playerIndex, MachineInstanceId portId, float distanceToPort);

        MachineOperationResult DisconnectTubeLance(int playerIndex);

        MachineOperationResult SetTubeLanceExtractionHeld(int playerIndex, bool isHeld);

        MachineOperationResult SetTubeLanceTarget(int playerIndex, GemChunkCoordinate target);

        MachineOperationResult PaintLaserTarget(int playerIndex, GemChunkCoordinate target, float radius);

        MachineOperationResult ClearLaserTarget(int playerIndex);

        SwarmExpansionQuote GetSwarmExpansionQuote();

        MachineOperationResult ApplyPurchasedSwarmExpansion(int targetTier);

        MachineOperationResult TryPurchaseSwarmExpansion(int playerIndex);

        void SetToolRateMultiplier(ToolId tool, double multiplier);

        bool TryGetNetToolState(int playerIndex, ToolId tool, out NetToolStateSnapshot snapshot);

        bool TryGetTubeLanceState(int playerIndex, out TubeLanceStateSnapshot snapshot);

        bool TryGetLaserSwarmState(int playerIndex, out LaserSwarmStateSnapshot snapshot);
    }

    public readonly struct NetThrowStartedEvent
    {
        public NetThrowStartedEvent(int playerIndex, ToolId tool, GemChunkCoordinate target, long tickIndex)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
            Target = target;
            TickIndex = tickIndex;
        }

        public int PlayerIndex { get; }

        public ToolId Tool { get; }

        public GemChunkCoordinate Target { get; }

        public long TickIndex { get; }
    }

    public readonly struct NetHaulCompletedEvent
    {
        public NetHaulCompletedEvent(int playerIndex, ToolId tool, GemStack[] payload, long tickIndex)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
            Payload = payload;
            TickIndex = tickIndex;
        }

        public int PlayerIndex { get; }

        public ToolId Tool { get; }

        public GemStack[] Payload { get; }

        public long TickIndex { get; }
    }

    public readonly struct TubeLanceConnectionChangedEvent
    {
        public TubeLanceConnectionChangedEvent(int playerIndex, MachineInstanceId port, bool connected, long tickIndex)
        {
            PlayerIndex = playerIndex;
            Port = port;
            Connected = connected;
            TickIndex = tickIndex;
        }

        public int PlayerIndex { get; }

        public MachineInstanceId Port { get; }

        public bool Connected { get; }

        public long TickIndex { get; }
    }

    public readonly struct ToolAutomationProcessedGemsEvent
    {
        public ToolAutomationProcessedGemsEvent(int playerIndex, ToolId tool, GemStack[] processed, bool bypassesBag, long tickIndex)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
            Processed = processed;
            BypassesBag = bypassesBag;
            TickIndex = tickIndex;
        }

        public int PlayerIndex { get; }

        public ToolId Tool { get; }

        public GemStack[] Processed { get; }

        public bool BypassesBag { get; }

        public long TickIndex { get; }
    }

    public readonly struct LaserTargetChangedEvent
    {
        public LaserTargetChangedEvent(int playerIndex, GemChunkCoordinate target, float radius, bool active, long tickIndex)
        {
            PlayerIndex = playerIndex;
            Target = target;
            Radius = radius;
            Active = active;
            TickIndex = tickIndex;
        }

        public int PlayerIndex { get; }

        public GemChunkCoordinate Target { get; }

        public float Radius { get; }

        public bool Active { get; }

        public long TickIndex { get; }
    }

    public readonly struct SwarmExpansionChangedEvent
    {
        public SwarmExpansionChangedEvent(int previousTier, int tier, int droneCount, long tickIndex)
        {
            PreviousTier = previousTier;
            Tier = tier;
            DroneCount = droneCount;
            TickIndex = tickIndex;
        }

        public int PreviousTier { get; }

        public int Tier { get; }

        public int DroneCount { get; }

        public long TickIndex { get; }
    }
}
