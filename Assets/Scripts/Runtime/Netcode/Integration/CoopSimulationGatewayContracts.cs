#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    public enum CoopGatewayCapability
    {
        GemExcavation = 0,
        Inventory = 1,
        Economy = 2,
        MachineAutomation = 3
    }

    public readonly struct CoopGatewayExcavationResult
    {
        public CoopGatewayExcavationResult(bool success, string failureReason, GemExcavationResult? excavation, InventoryBagSnapshot? bag)
        {
            Success = success;
            FailureReason = failureReason ?? string.Empty;
            Excavation = excavation;
            Bag = bag;
        }

        public bool Success { get; }

        public string FailureReason { get; }

        public GemExcavationResult? Excavation { get; }

        public InventoryBagSnapshot? Bag { get; }

        public static CoopGatewayExcavationResult Failure(string reason)
        {
            return new CoopGatewayExcavationResult(false, reason, null, null);
        }
    }

    public readonly struct CoopGatewayFenceResult
    {
        public CoopGatewayFenceResult(bool success, string failureReason, SaleResult? sale, InventoryBagSnapshot? bag, long dollarCents, long caratMilliUnits)
        {
            Success = success;
            FailureReason = failureReason ?? string.Empty;
            Sale = sale;
            Bag = bag;
            DollarCents = dollarCents;
            CaratMilliUnits = caratMilliUnits;
        }

        public bool Success { get; }

        public string FailureReason { get; }

        public SaleResult? Sale { get; }

        public InventoryBagSnapshot? Bag { get; }

        public long DollarCents { get; }

        public long CaratMilliUnits { get; }

        public static CoopGatewayFenceResult Failure(string reason)
        {
            return new CoopGatewayFenceResult(false, reason, null, null, 0L, 0L);
        }
    }

    /// <summary>
    /// Snapshot references captured from foundation services. Ownership remains with those services; snapshot code
    /// serializes them immediately and never mutates them.
    /// </summary>
    public sealed class CoopSimulationCapture
    {
        public GemLedgerSnapshot? GemLedger;
        public InventoryServiceSnapshot? Inventory;
        public EconomySnapshot? Economy;
        public MachineAutomationSnapshot? Machines;

        public bool HasGemLedger => GemLedger != null;

        public bool HasInventory => Inventory != null;

        public bool HasEconomy => Economy != null;

        public bool HasMachines => Machines != null;
    }

    /// <summary>Progression/player-lane hook used by the authority to prevent clients from selecting unpurchased tools.</summary>
    public interface ICoopToolOwnershipProvider
    {
        bool CanUseTool(int playerIndex, ToolId tool);
    }

    /// <summary>
    /// Narrow integration surface the netcode authority needs from gameplay lanes. It prevents networking from
    /// duplicating single-player rules while making every missing runtime dependency explicit and testable.
    /// </summary>
    public interface ICoopSimulationGateway
    {
        bool Supports(CoopGatewayCapability capability);

        string GetUnavailableReason(CoopGatewayCapability capability);

        bool TryGetBagFreeCapacity(int playerIndex, out long freeCapacity);

        bool CanUseTool(int playerIndex, ToolId tool);

        CoopGatewayExcavationResult ExcavateAndDeposit(in CoopExcavationAction action, int playerIndex);

        CoopGatewayFenceResult FenceBag(int playerIndex);

        PurchaseResult Purchase(string offerId, int playerIndex);

        MachineCommandResult ExecuteMachineCommand(MachineCommand command);

        CoopSimulationCapture CaptureState();

        void RestoreState(CoopSimulationCapture capture);
    }
}
