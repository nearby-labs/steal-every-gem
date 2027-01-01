#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Adapter from the netcode gateway to the foundation lane contracts. The adapter enforces the shared-wallet /
    /// individual-bag invariant and preflights capacity so ordinary extraction cannot remove ledger gems that do not
    /// fit in a bag. It deliberately fails fast if a downstream implementation violates atomicity expectations.
    /// </summary>
    public sealed class FoundationCoopSimulationGateway : ICoopSimulationGateway
    {
        private readonly IGemLedger? _gemLedger;
        private readonly IInventoryService? _inventory;
        private readonly IEconomyService? _economy;
        private readonly IMachineAutomationService? _machines;
        private readonly ICoopToolOwnershipProvider? _toolOwnership;
        private readonly long _initialBagCapacity;

        public FoundationCoopSimulationGateway(
            IGemLedger? gemLedger,
            IInventoryService? inventory,
            IEconomyService? economy,
            IMachineAutomationService? machines,
            long initialBagCapacity = 30L,
            ICoopToolOwnershipProvider? toolOwnership = null)
        {
            if (initialBagCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialBagCapacity));
            }

            _gemLedger = gemLedger;
            _inventory = inventory;
            _economy = economy;
            _machines = machines;
            _initialBagCapacity = initialBagCapacity;
            _toolOwnership = toolOwnership;
        }

        public bool Supports(CoopGatewayCapability capability)
        {
            switch (capability)
            {
                case CoopGatewayCapability.GemExcavation: return _gemLedger != null && _inventory != null;
                case CoopGatewayCapability.Inventory: return _inventory != null;
                case CoopGatewayCapability.Economy: return _economy != null && _inventory != null;
                case CoopGatewayCapability.MachineAutomation: return _machines != null;
                default: return false;
            }
        }

        public string GetUnavailableReason(CoopGatewayCapability capability)
        {
            switch (capability)
            {
                case CoopGatewayCapability.GemExcavation:
                    if (_gemLedger == null)
                    {
                        return "IGemLedger is not registered; integrate the world-ledger lane service before enabling networked extraction.";
                    }

                    if (_inventory == null)
                    {
                        return "IInventoryService is not registered; integrate the inventory/bag lane service before enabling networked extraction.";
                    }

                    return string.Empty;
                case CoopGatewayCapability.Inventory:
                    return _inventory == null ? "IInventoryService is not registered." : string.Empty;
                case CoopGatewayCapability.Economy:
                    if (_economy == null)
                    {
                        return "IEconomyService is not registered; integrate the economy/shop lane before enabling fencing or purchases.";
                    }

                    return _inventory == null ? "IInventoryService is not registered." : string.Empty;
                case CoopGatewayCapability.MachineAutomation:
                    return _machines == null ? "IMachineAutomationService is not registered; integrate the machines-automation lane before enabling machine commands." : string.Empty;
                default:
                    return "Unknown gateway capability.";
            }
        }

        public bool TryGetBagFreeCapacity(int playerIndex, out long freeCapacity)
        {
            freeCapacity = 0L;
            if (_inventory == null)
            {
                return false;
            }

            IInventoryBag bag = _inventory.GetOrCreateBag(playerIndex, _initialBagCapacity);
            freeCapacity = bag.FreeCapacity;
            return true;
        }

        public bool CanUseTool(int playerIndex, ToolId tool)
        {
            if (tool == ToolId.BareHands)
            {
                return true;
            }

            return _toolOwnership != null && _toolOwnership.CanUseTool(playerIndex, tool);
        }

        public CoopGatewayExcavationResult ExcavateAndDeposit(in CoopExcavationAction action, int playerIndex)
        {
            if (!Supports(CoopGatewayCapability.GemExcavation))
            {
                return CoopGatewayExcavationResult.Failure(GetUnavailableReason(CoopGatewayCapability.GemExcavation));
            }

            IInventoryBag bag = _inventory!.GetOrCreateBag(playerIndex, _initialBagCapacity);
            if (bag.FreeCapacity <= 0)
            {
                return CoopGatewayExcavationResult.Failure("Player bag is full.");
            }

            long effectiveCount = Math.Min(action.MaxCount, bag.FreeCapacity);
            if (effectiveCount <= 0)
            {
                return CoopGatewayExcavationResult.Failure("Player bag has no free capacity.");
            }

            var effectiveAction = new CoopExcavationAction(
                action.RunEpoch,
                action.AuthorityEpoch,
                action.Actor,
                action.ActionId,
                action.Center,
                action.RadiusMillimeters,
                effectiveCount,
                action.Mode,
                action.SourceKind,
                action.Tool,
                action.PreferredGem);

            GemExcavationResult excavation = _gemLedger!.Excavate(effectiveAction.ToFoundationRequest(playerIndex));
            if (excavation.ExtractedTotal > bag.FreeCapacity)
            {
                throw new InvalidOperationException(
                    "Foundation ledger returned more gems than the preflighted bag capacity. The ledger/inventory lanes need an atomic extraction transaction before this can be safely networked.");
            }

            for (int i = 0; i < excavation.Extracted.Count; i++)
            {
                GemTransferResult transfer = bag.Add(excavation.Extracted[i], BagChangeReason.ExcavationDeposit);
                if (transfer.Rejected != 0)
                {
                    throw new InvalidOperationException(
                        "Inventory rejected gems after exact-capacity preflight. The ledger/inventory lanes need an atomic extraction transaction or rollback hook before this can be safely networked.");
                }
            }

            return new CoopGatewayExcavationResult(true, string.Empty, excavation, bag.CaptureState());
        }

        public CoopGatewayFenceResult FenceBag(int playerIndex)
        {
            if (!Supports(CoopGatewayCapability.Economy))
            {
                return CoopGatewayFenceResult.Failure(GetUnavailableReason(CoopGatewayCapability.Economy));
            }

            IInventoryBag bag = _inventory!.GetOrCreateBag(playerIndex, _initialBagCapacity);
            if (bag.UsedCapacity == 0)
            {
                return CoopGatewayFenceResult.Failure("Player bag is empty.");
            }

            GemStack[] removed = bag.Empty(BagChangeReason.FenceWithdrawal);
            SaleResult sale = _economy!.FenceGems(playerIndex, removed);
            if (!sale.Completed)
            {
                for (int i = 0; i < removed.Length; i++)
                {
                    GemTransferResult restore = bag.Add(removed[i], BagChangeReason.Restore);
                    if (!restore.FullyTransferred)
                    {
                        throw new InvalidOperationException(
                            "Fence sale failed and the compensating bag restore could not fully restore contents. Economy/inventory need an atomic transaction boundary.");
                    }
                }

                return new CoopGatewayFenceResult(false, sale.FailureReason, sale, bag.CaptureState(), WalletBalance(CurrencyKind.Dollars), WalletBalance(CurrencyKind.Carats));
            }

            return new CoopGatewayFenceResult(true, string.Empty, sale, bag.CaptureState(), WalletBalance(CurrencyKind.Dollars), WalletBalance(CurrencyKind.Carats));
        }

        public PurchaseResult Purchase(string offerId, int playerIndex)
        {
            if (_economy == null)
            {
                return new PurchaseResult(offerId, false, 0L, GetUnavailableReason(CoopGatewayCapability.Economy));
            }

            return _economy.TryPurchase(offerId, playerIndex);
        }

        public MachineCommandResult ExecuteMachineCommand(MachineCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            if (_machines == null)
            {
                return new MachineCommandResult(command, false, GetUnavailableReason(CoopGatewayCapability.MachineAutomation));
            }

            return _machines.Execute(command);
        }

        public CoopSimulationCapture CaptureState()
        {
            return new CoopSimulationCapture
            {
                GemLedger = _gemLedger?.CaptureState(),
                Inventory = _inventory?.CaptureState(),
                Economy = _economy?.CaptureState(),
                Machines = _machines?.CaptureState()
            };
        }

        public void RestoreState(CoopSimulationCapture capture)
        {
            if (capture == null)
            {
                throw new ArgumentNullException(nameof(capture));
            }

            if (capture.GemLedger != null)
            {
                if (_gemLedger == null)
                {
                    throw new InvalidOperationException("Cannot restore gem ledger because IGemLedger is not registered.");
                }

                _gemLedger.RestoreState(capture.GemLedger);
            }

            if (capture.Inventory != null)
            {
                if (_inventory == null)
                {
                    throw new InvalidOperationException("Cannot restore inventory because IInventoryService is not registered.");
                }

                _inventory.RestoreState(capture.Inventory);
            }

            if (capture.Economy != null)
            {
                if (_economy == null)
                {
                    throw new InvalidOperationException("Cannot restore economy because IEconomyService is not registered.");
                }

                _economy.RestoreState(capture.Economy);
            }

            if (capture.Machines != null)
            {
                if (_machines == null)
                {
                    throw new InvalidOperationException("Cannot restore machines because IMachineAutomationService is not registered.");
                }

                _machines.RestoreState(capture.Machines);
            }
        }

        private long WalletBalance(CurrencyKind kind)
        {
            return _economy == null ? 0L : _economy.SharedWallet.GetBalance(kind);
        }
    }
}
