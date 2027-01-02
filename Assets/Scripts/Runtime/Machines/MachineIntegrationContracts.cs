#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Machines
{
    public static class MachineOfferIds
    {
        public static string UnlockTubePort(int index)
        {
            return "machines.tube-port.unlock." + index;
        }

        public static string UnlockTransportDrone(int index)
        {
            return "machines.transport-drone.unlock." + index;
        }

        public static string UnlockPhantom(int index)
        {
            return "machines.phantom.unlock." + index;
        }

        public static string UnlockIntakeBell(int index)
        {
            return "machines.intake-bell.unlock." + index;
        }

        public static string UnlockFloorChuteRow(int row)
        {
            return "machines.floor-chute-row.unlock." + row;
        }

        public static string RepairFloorFence(int index)
        {
            return "machines.floor-fence.repair." + index;
        }

        public static string RepairCargoLift()
        {
            return "machines.cargo-lift.repair.0";
        }

        public static string UpgradeMachine(MachineInstanceId id, int targetLevel)
        {
            return "machines." + id.Kind.ToString().ToLowerInvariant() + ".upgrade." + id.Chamber.ToString().ToLowerInvariant() + "." + id.Index + "." + targetLevel;
        }

        public static string SwarmExpansion(int targetTier)
        {
            return "machines.laser-swarm.expansion." + targetTier;
        }
    }

    public sealed class MachineOperationResult
    {
        public MachineOperationResult(bool completed, string failureReason)
        {
            Completed = completed;
            FailureReason = failureReason ?? string.Empty;
        }

        public bool Completed { get; }

        public string FailureReason { get; }

        public static MachineOperationResult Success { get; } = new MachineOperationResult(true, string.Empty);

        public static MachineOperationResult Failed(string reason)
        {
            return new MachineOperationResult(false, reason);
        }
    }

    public sealed class MachineUpgradeQuote
    {
        public MachineUpgradeQuote(MachineInstanceId machine, int currentLevel, int targetLevel, long costCents, string offerId)
        {
            Machine = machine;
            CurrentLevel = currentLevel;
            TargetLevel = targetLevel;
            CostCents = costCents;
            OfferId = offerId ?? string.Empty;
        }

        public MachineInstanceId Machine { get; }

        public int CurrentLevel { get; }

        public int TargetLevel { get; }

        public long CostCents { get; }

        public string OfferId { get; }

        public bool IsAtMaximum => TargetLevel <= CurrentLevel || CostCents < 0L;
    }

    public interface IMachineUpgradeService
    {
        bool TryGetUpgradeQuote(MachineInstanceId id, out MachineUpgradeQuote quote);

        MachineOperationResult ApplyPurchasedUpgrade(MachineInstanceId id, int targetLevel);

        MachineOperationResult TryPurchaseUpgrade(MachineInstanceId id, int playerIndex);

        MachineOperationResult TryPurchaseAndUnlockMachine(MachineInstanceId id, int playerIndex);
    }

    public interface ITubePortLogistics
    {
        MachineOperationResult TryDepositBag(int playerIndex, MachineInstanceId portId);

        MachineOperationResult TryRoutePayloadToTubePort(MachineInstanceId portId, int playerIndex, System.Collections.Generic.IReadOnlyList<GemStack> payload);

        MachineAutomatedExtractionResult ExtractRoutedToTubePort(
            MachineInstanceId portId,
            int playerIndex,
            GemChunkCoordinate center,
            float radius,
            long maxCount,
            ToolId tool);

        bool TryFindTubeLanceConnection(
            int playerIndex,
            Vector3 playerPosition,
            Vector3 targetPoint,
            out MachineInstanceId portId,
            out Vector3 portPosition,
            out float hoseRange);

        bool IsTubePortUsable(MachineInstanceId portId);
    }

    public readonly struct MachineAutomatedExtractionResult
    {
        public MachineAutomatedExtractionResult(
            bool completed,
            string failureReason,
            long requestedCount,
            long extractedCount,
            ChamberId chamber,
            bool chamberEmpty,
            int exposedLayerIndex)
        {
            Completed = completed;
            FailureReason = failureReason ?? string.Empty;
            RequestedCount = requestedCount;
            ExtractedCount = extractedCount;
            Chamber = chamber;
            ChamberEmpty = chamberEmpty;
            ExposedLayerIndex = exposedLayerIndex;
        }

        public bool Completed { get; }

        public string FailureReason { get; }

        public long RequestedCount { get; }

        public long ExtractedCount { get; }

        public ChamberId Chamber { get; }

        public bool ChamberEmpty { get; }

        public int ExposedLayerIndex { get; }

        public static MachineAutomatedExtractionResult Failed(string reason, long requestedCount = 0L)
        {
            return new MachineAutomatedExtractionResult(false, reason, requestedCount, 0L, ChamberId.None, false, -1);
        }
    }

    /// <summary>
    /// Optional world-lane spatial binding for physical machine anchors. Simulation logic remains chunk/exact-count
    /// deterministic; this resolver only supplies positions for hose connection checks and presentation adapters.
    /// </summary>
    public interface IMachineWorldAnchorResolver
    {
        bool TryGetMachineAnchor(MachineInstanceId machine, out Vector3 worldPosition);
    }

    public interface ITransportDroneFleet
    {
        MachineOperationResult TryDispatchNow(MachineInstanceId droneId);

        int GetAvailableDroneCount(int playerIndex);
    }

    public interface IPhantomCrewControl
    {
        void SetPlayerActiveTool(int playerIndex, ToolId tool);

        void SetCrewFocus(int playerIndex, GemChunkCoordinate coordinate, float radius);

        void ClearCrewFocus(int playerIndex);
    }

    public interface IIntakeBellSwitchboard
    {
        MachineOperationResult TryPurchaseAndHangBell(int cellIndex, int playerIndex);

        MachineOperationResult TryHangNextBell(int playerIndex);

        int GetHungBellCount();
    }

    public interface IFloorChuteSluiceBoard
    {
        MachineOperationResult TryPurchaseAndOpenRow(int row, int playerIndex);

        MachineOperationResult TryOpenNextRow(int playerIndex);

        int GetOpenChuteCount();
    }

    public interface IRepairLogisticsService
    {
        MachineOperationResult TryPurchaseAndRepair(MachineInstanceId machineId, int playerIndex);

        MachineOperationResult TryFenceBagAtFloorFence(int playerIndex, MachineInstanceId fenceId);

        MachineOperationResult TryLoadBagOnCargoLift(int playerIndex);
    }

    public interface ITeleportButtonService
    {
        MachineOperationResult TryUseTeleportButton(int playerIndex, MachineInstanceId buttonId);
    }

    /// <summary>
    /// Optional world-lane hook. Register an implementation to map abstract machines onto real ledger chunks;
    /// otherwise the machine service uses deterministic grid coordinates documented in docs/machines/INTEGRATION.md.
    /// </summary>
    public interface IMachineExcavationTargetResolver
    {
        bool TryResolveMachineTarget(MachineInstanceId machine, out GemChunkCoordinate center, out float radius);
    }

    public readonly struct MachineUpgradeChangedEvent
    {
        public MachineUpgradeChangedEvent(MachineInstanceId machine, int previousLevel, int upgradeLevel)
        {
            Machine = machine;
            PreviousLevel = previousLevel;
            UpgradeLevel = upgradeLevel;
        }

        public MachineInstanceId Machine { get; }

        public int PreviousLevel { get; }

        public int UpgradeLevel { get; }
    }

    public readonly struct MachinePayloadQueuedEvent
    {
        public MachinePayloadQueuedEvent(MachineInstanceId machine, GemStack[] payload, long tickIndex)
        {
            Machine = machine;
            Payload = payload;
            TickIndex = tickIndex;
        }

        public MachineInstanceId Machine { get; }

        public GemStack[] Payload { get; }

        public long TickIndex { get; }
    }

    public readonly struct MachinePayloadDeliveredEvent
    {
        public MachinePayloadDeliveredEvent(MachineInstanceId machine, MachineInstanceId endpoint, GemStack[] payload, long saleCents, long tickIndex)
        {
            Machine = machine;
            Endpoint = endpoint;
            Payload = payload;
            SaleCents = saleCents;
            TickIndex = tickIndex;
        }

        public MachineInstanceId Machine { get; }

        public MachineInstanceId Endpoint { get; }

        public GemStack[] Payload { get; }

        public long SaleCents { get; }

        public long TickIndex { get; }
    }

    public readonly struct TubePortBagAcceptedEvent
    {
        public TubePortBagAcceptedEvent(MachineInstanceId port, int playerIndex, GemStack[] payload, long tickIndex)
        {
            Port = port;
            PlayerIndex = playerIndex;
            Payload = payload;
            TickIndex = tickIndex;
        }

        public MachineInstanceId Port { get; }

        public int PlayerIndex { get; }

        public GemStack[] Payload { get; }

        public long TickIndex { get; }
    }

    public readonly struct TransportDroneDispatchedEvent
    {
        public TransportDroneDispatchedEvent(MachineInstanceId drone, int playerIndex, GemStack[] payload, long tickIndex)
        {
            Drone = drone;
            PlayerIndex = playerIndex;
            Payload = payload;
            TickIndex = tickIndex;
        }

        public MachineInstanceId Drone { get; }

        public int PlayerIndex { get; }

        public GemStack[] Payload { get; }

        public long TickIndex { get; }
    }

    public readonly struct CargoLiftBatchAcceptedEvent
    {
        public CargoLiftBatchAcceptedEvent(MachineInstanceId lift, int playerIndex, GemStack[] payload, long tickIndex)
        {
            Lift = lift;
            PlayerIndex = playerIndex;
            Payload = payload;
            TickIndex = tickIndex;
        }

        public MachineInstanceId Lift { get; }

        public int PlayerIndex { get; }

        public GemStack[] Payload { get; }

        public long TickIndex { get; }
    }

    public readonly struct TeleportRequestedEvent
    {
        public TeleportRequestedEvent(MachineInstanceId button, int playerIndex, ChamberId originChamber, ChamberId destinationChamber, long tickIndex)
        {
            Button = button;
            PlayerIndex = playerIndex;
            OriginChamber = originChamber;
            DestinationChamber = destinationChamber;
            TickIndex = tickIndex;
        }

        public MachineInstanceId Button { get; }

        public int PlayerIndex { get; }

        public ChamberId OriginChamber { get; }

        public ChamberId DestinationChamber { get; }

        public long TickIndex { get; }
    }
}
