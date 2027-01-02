#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Machines.Automation
{
    public sealed partial class MachineAutomationService
    {
        public MachineCommandResult Execute(MachineCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            MachineRuntimeState state;
            if (!TryGetRuntimeState(command.Target, out state))
            {
                return new MachineCommandResult(command, false, "Unknown machine " + command.Target + ".");
            }

            MachineStateSnapshot before = state.CreateSnapshot(GetNominalGemsPerSecond(state));
            string failure;
            bool changed = ExecuteValidatedCommand(state, command, out failure);
            if (!changed)
            {
                return new MachineCommandResult(command, false, failure);
            }

            PublishIfStateChanged(before, state);
            return new MachineCommandResult(command, true, string.Empty);
        }

        public bool TryGetUpgradeQuote(MachineInstanceId id, out MachineUpgradeQuote quote)
        {
            MachineRuntimeState state;
            if (!TryGetRuntimeState(id, out state))
            {
                quote = null!;
                return false;
            }

            int maximum = MachineAutomationTuning.GetMaximumUpgradeLevel(id.Kind);
            int target = state.UpgradeLevel + 1;
            long cost = target <= maximum ? MachineAutomationTuning.GetUpgradeCostCents(id.Kind, state.UpgradeLevel) : -1L;
            quote = new MachineUpgradeQuote(id, state.UpgradeLevel, target <= maximum ? target : state.UpgradeLevel, cost, MachineOfferIds.UpgradeMachine(id, target));
            return true;
        }

        public MachineOperationResult ApplyPurchasedUpgrade(MachineInstanceId id, int targetLevel)
        {
            MachineRuntimeState state;
            if (!TryGetRuntimeState(id, out state))
            {
                return MachineOperationResult.Failed("Unknown machine " + id + ".");
            }

            int maximum = MachineAutomationTuning.GetMaximumUpgradeLevel(id.Kind);
            if (targetLevel != state.UpgradeLevel + 1 || targetLevel > maximum)
            {
                return MachineOperationResult.Failed("Upgrade levels must be applied sequentially; current level is " + state.UpgradeLevel + ".");
            }

            MachineStateSnapshot before = state.CreateSnapshot(GetNominalGemsPerSecond(state));
            int previousLevel = state.UpgradeLevel;
            state.UpgradeLevel = targetLevel;
            PublishIfStateChanged(before, state);
            _events?.Publish(new MachineUpgradeChangedEvent(id, previousLevel, targetLevel));
            return MachineOperationResult.Success;
        }

        public MachineOperationResult TryPurchaseUpgrade(MachineInstanceId id, int playerIndex)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                return MachineOperationResult.Failed("Player index is outside the supported co-op range.");
            }

            MachineUpgradeQuote quote;
            if (!TryGetUpgradeQuote(id, out quote))
            {
                return MachineOperationResult.Failed("Unknown machine " + id + ".");
            }

            if (quote.IsAtMaximum)
            {
                return MachineOperationResult.Failed("Machine is already at its maximum upgrade level.");
            }

            string failure;
            if (!TryPurchaseOffer(quote.OfferId, playerIndex, out failure))
            {
                return MachineOperationResult.Failed(failure);
            }

            return ApplyPurchasedUpgrade(id, quote.TargetLevel);
        }

        public MachineOperationResult TryPurchaseAndUnlockMachine(MachineInstanceId id, int playerIndex)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                return MachineOperationResult.Failed("Player index is outside the supported co-op range.");
            }

            MachineRuntimeState state;
            if (!TryGetRuntimeState(id, out state))
            {
                return MachineOperationResult.Failed("Unknown machine " + id + ".");
            }

            if (state.OperationalState != MachineOperationalState.Locked)
            {
                return MachineOperationResult.Failed("Machine is not locked.");
            }

            string offerId;
            switch (id.Kind)
            {
                case MachineKind.TubePort:
                    offerId = MachineOfferIds.UnlockTubePort(id.Index);
                    break;
                case MachineKind.TransportDrone:
                    offerId = MachineOfferIds.UnlockTransportDrone(id.Index);
                    break;
                case MachineKind.Phantom:
                    offerId = MachineOfferIds.UnlockPhantom(id.Index);
                    break;
                default:
                    return MachineOperationResult.Failed("Machine kind " + id.Kind + " uses a lane-specific purchase workflow.");
            }

            string failure;
            if (!TryPurchaseOffer(offerId, playerIndex, out failure))
            {
                return MachineOperationResult.Failed(failure);
            }

            MachineCommandResult result = Execute(new MachineCommand(id, MachineCommandType.Unlock));
            return result.Accepted ? MachineOperationResult.Success : MachineOperationResult.Failed(result.FailureReason);
        }

        public MachineOperationResult TryPurchaseAndRepair(MachineInstanceId machineId, int playerIndex)
        {
            MachineRuntimeState state;
            if (!TryGetRuntimeState(machineId, out state))
            {
                return MachineOperationResult.Failed("Unknown machine " + machineId + ".");
            }

            if (machineId.Kind != MachineKind.FloorFence && machineId.Kind != MachineKind.CargoLift)
            {
                return MachineOperationResult.Failed("Machine kind " + machineId.Kind + " does not use the repair workflow.");
            }

            if (state.OperationalState != MachineOperationalState.Broken)
            {
                return MachineOperationResult.Failed("Machine is not broken.");
            }

            string offerId = machineId.Kind == MachineKind.FloorFence
                ? MachineOfferIds.RepairFloorFence(machineId.Index)
                : MachineOfferIds.RepairCargoLift();
            string failure;
            if (!TryPurchaseOffer(offerId, playerIndex, out failure))
            {
                return MachineOperationResult.Failed(failure);
            }

            MachineCommandResult result = Execute(new MachineCommand(machineId, MachineCommandType.Repair));
            return result.Accepted ? MachineOperationResult.Success : MachineOperationResult.Failed(result.FailureReason);
        }

        public MachineOperationResult TryDepositBag(int playerIndex, MachineInstanceId portId)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                return MachineOperationResult.Failed("Player index is outside the supported co-op range.");
            }

            MachineRuntimeState port;
            if (!TryGetRuntimeState(portId, out port) || portId.Kind != MachineKind.TubePort)
            {
                return MachineOperationResult.Failed("Target is not a tube port.");
            }

            if (!IsTubePortUsable(portId))
            {
                return MachineOperationResult.Failed("Tube port is locked, broken, or disabled.");
            }

            if (_inventory == null)
            {
                return MachineOperationResult.Failed("Inventory service is not registered.");
            }

            IInventoryBag bag;
            if (!_inventory.TryGetBag(playerIndex, out bag) || bag.UsedCapacity <= 0L)
            {
                return MachineOperationResult.Failed("The player's bag is empty.");
            }

            GemStack[] removed = bag.Empty(BagChangeReason.MachineTransfer);
            var payload = new GemPayload();
            payload.AddRange(removed);
            if (payload.IsEmpty)
            {
                return MachineOperationResult.Failed("The player's bag is empty.");
            }

            QueuePayloadBatch(port, payload, playerIndex);
            SetOperationalState(port, MachineOperationalState.Active);
            _events?.Publish(new TubePortBagAcceptedEvent(portId, playerIndex, payload.ToArray(), CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        public MachineOperationResult TryRoutePayloadToTubePort(MachineInstanceId portId, int playerIndex, System.Collections.Generic.IReadOnlyList<GemStack> payload)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                return MachineOperationResult.Failed("Player index is outside the supported co-op range.");
            }

            MachineRuntimeState port;
            if (!TryGetRuntimeState(portId, out port) || portId.Kind != MachineKind.TubePort)
            {
                return MachineOperationResult.Failed("Target is not a tube port.");
            }

            if (!IsTubePortUsable(portId))
            {
                return MachineOperationResult.Failed("Tube port is locked, broken, or disabled.");
            }

            GemStack[] cleanPayload = GemCompositionUtility.CloneNonEmpty(payload);
            if (cleanPayload.Length == 0)
            {
                return MachineOperationResult.Failed("Payload is empty.");
            }

            port.Cargo.AddRange(cleanPayload);
            if (port.StreamDeliveryRemaining <= 0.0)
            {
                port.StreamDeliveryRemaining = 1.0;
            }

            SetOperationalState(port, MachineOperationalState.Active);
            return MachineOperationResult.Success;
        }

        public MachineAutomatedExtractionResult ExtractRoutedToTubePort(
            MachineInstanceId portId,
            int playerIndex,
            GemChunkCoordinate center,
            float radius,
            long maxCount,
            ToolId tool)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                return MachineAutomatedExtractionResult.Failed("Player index is outside the supported co-op range.", maxCount);
            }

            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0.0f)
            {
                return MachineAutomatedExtractionResult.Failed("Extraction radius must be finite and non-negative.", maxCount);
            }

            if (maxCount <= 0L)
            {
                return MachineAutomatedExtractionResult.Failed("Automated extraction must request at least one gem.", maxCount);
            }

            MachineRuntimeState port;
            if (!TryGetRuntimeState(portId, out port) || portId.Kind != MachineKind.TubePort)
            {
                return MachineAutomatedExtractionResult.Failed("Target is not a tube port.", maxCount);
            }

            if (!IsTubePortUsable(portId))
            {
                return MachineAutomatedExtractionResult.Failed("Tube port is locked, broken, or disabled.", maxCount);
            }

            if (_ledger == null)
            {
                return MachineAutomatedExtractionResult.Failed("Gem ledger service is not registered.", maxCount);
            }

            var request = new GemExcavationRequest(center, radius, maxCount, ExcavationMode.Volume, ExcavationSourceKind.PlayerTool, playerIndex, tool);
            GemExcavationResult extraction = _ledger.Excavate(request);
            if (extraction.ExtractedTotal > 0L)
            {
                port.Cargo.AddRange(extraction.Extracted);
                port.LifetimeExtractedGemCount += extraction.ExtractedTotal;
                if (port.StreamDeliveryRemaining <= 0.0)
                {
                    port.StreamDeliveryRemaining = 1.0;
                }

                SetOperationalState(port, MachineOperationalState.Active);
                GemStack[] extracted = GemCompositionUtility.CloneNonEmpty(extraction.Extracted);
                _events?.Publish(new MachineProcessedGemsEvent(portId, extracted, CurrentTickIndex));
            }

            return new MachineAutomatedExtractionResult(
                true,
                string.Empty,
                maxCount,
                extraction.ExtractedTotal,
                center.Chamber,
                extraction.ChamberEmpty,
                extraction.ExposedLayerIndex);
        }

        public bool TryFindTubeLanceConnection(
            int playerIndex,
            Vector3 playerPosition,
            Vector3 targetPoint,
            out MachineInstanceId portId,
            out Vector3 portPosition,
            out float hoseRange)
        {
            portId = default;
            portPosition = Vector3.zero;
            hoseRange = 0.0f;
            if (!IsValidPlayerIndex(playerIndex) || _worldAnchors == null)
            {
                return false;
            }

            float bestDistance = float.MaxValue;
            bool found = false;
            for (int i = 0; i < MachineAutomationTuning.TubePortCount; i++)
            {
                MachineInstanceId candidate = MachineAutomationTuning.CreateTubePortId(i);
                if (!IsTubePortUsable(candidate))
                {
                    continue;
                }

                Vector3 anchor;
                if (!_worldAnchors.TryGetMachineAnchor(candidate, out anchor))
                {
                    continue;
                }

                MachineRuntimeState state;
                int upgradeLevel = TryGetRuntimeState(candidate, out state) ? state.UpgradeLevel : 0;
                float range = MachineAutomationTuning.GetTubeLanceConnectRange(upgradeLevel);
                float playerDistance = Vector3.Distance(playerPosition, anchor);
                float targetDistance = Vector3.Distance(targetPoint, anchor);
                float requiredDistance = Math.Max(playerDistance, targetDistance);
                if (requiredDistance > range || playerDistance >= bestDistance)
                {
                    continue;
                }

                bestDistance = playerDistance;
                portId = candidate;
                portPosition = anchor;
                hoseRange = range;
                found = true;
            }

            return found;
        }

        public bool IsTubePortUsable(MachineInstanceId portId)
        {
            MachineRuntimeState state;
            return TryGetRuntimeState(portId, out state) &&
                   portId.Kind == MachineKind.TubePort &&
                   IsMachineReady(state) &&
                   state.OperationalState != MachineOperationalState.Disabled;
        }

        public MachineOperationResult TryDispatchNow(MachineInstanceId droneId)
        {
            MachineRuntimeState drone;
            if (!TryGetRuntimeState(droneId, out drone) || droneId.Kind != MachineKind.TransportDrone)
            {
                return MachineOperationResult.Failed("Target is not a transport drone.");
            }

            if (!IsMachineReady(drone))
            {
                return MachineOperationResult.Failed("Transport drone is locked or disabled.");
            }

            if (!IsValidPlayerIndex(drone.AssignedPlayerIndex))
            {
                return MachineOperationResult.Failed("Transport drone has no assigned player.");
            }

            if (_inventory == null)
            {
                return MachineOperationResult.Failed("Inventory service is not registered.");
            }

            IInventoryBag bag;
            if (!_inventory.TryGetBag(drone.AssignedPlayerIndex, out bag) || bag.UsedCapacity <= 0L)
            {
                return MachineOperationResult.Failed("Assigned player's bag is empty.");
            }

            if (drone.TransferPhase != MachineTransferPhase.None)
            {
                return MachineOperationResult.Failed("Transport drone is already in flight.");
            }

            drone.DispatchRequested = true;
            return MachineOperationResult.Success;
        }

        public int GetAvailableDroneCount(int playerIndex)
        {
            int count = 0;
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState state = _orderedStates[i];
                if (state.Id.Kind == MachineKind.TransportDrone &&
                    state.AssignedPlayerIndex == playerIndex &&
                    IsMachineReady(state) &&
                    state.TransferPhase == MachineTransferPhase.None)
                {
                    count++;
                }
            }

            return count;
        }

        public void SetPlayerActiveTool(int playerIndex, ToolId tool)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            _activeTools[playerIndex] = tool;
        }

        public void SetCrewFocus(int playerIndex, GemChunkCoordinate coordinate, float radius)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radius));
            }

            _crewFocuses[playerIndex].HasFocus = true;
            _crewFocuses[playerIndex].Coordinate = coordinate;
            _crewFocuses[playerIndex].Radius = radius;
        }

        public void ClearCrewFocus(int playerIndex)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            _crewFocuses[playerIndex].HasFocus = false;
        }

        public MachineOperationResult TryPurchaseAndHangBell(int cellIndex, int playerIndex)
        {
            MachineInstanceId id = MachineAutomationTuning.CreateIntakeBellId(cellIndex);
            MachineRuntimeState bell;
            if (!TryGetRuntimeState(id, out bell))
            {
                return MachineOperationResult.Failed("Unknown intake bell cell " + cellIndex + ".");
            }

            if (bell.OperationalState != MachineOperationalState.Locked)
            {
                return MachineOperationResult.Failed("Intake bell cell is already occupied.");
            }

            string failure;
            if (!TryPurchaseOffer(MachineOfferIds.UnlockIntakeBell(cellIndex), playerIndex, out failure))
            {
                return MachineOperationResult.Failed(failure);
            }

            MachineCommandResult unlock = Execute(new MachineCommand(id, MachineCommandType.Unlock));
            if (!unlock.Accepted)
            {
                return MachineOperationResult.Failed(unlock.FailureReason);
            }

            MachineStateSnapshot before = bell.CreateSnapshot(GetNominalGemsPerSecond(bell));
            bell.IsOpen = true;
            bell.OperationalState = MachineOperationalState.Active;
            PublishIfStateChanged(before, bell);
            return MachineOperationResult.Success;
        }

        public MachineOperationResult TryHangNextBell(int playerIndex)
        {
            for (int i = 0; i < _vaultComplex.IntakeBellCount; i++)
            {
                MachineRuntimeState state;
                if (TryGetRuntimeState(MachineAutomationTuning.CreateIntakeBellId(i), out state) &&
                    state.OperationalState == MachineOperationalState.Locked)
                {
                    return TryPurchaseAndHangBell(i, playerIndex);
                }
            }

            return MachineOperationResult.Failed("Every intake bell is already hung.");
        }

        public int GetHungBellCount()
        {
            int count = 0;
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                if (_orderedStates[i].Id.Kind == MachineKind.IntakeBell && _orderedStates[i].OperationalState != MachineOperationalState.Locked)
                {
                    count++;
                }
            }

            return count;
        }

        public MachineOperationResult TryPurchaseAndOpenRow(int row, int playerIndex)
        {
            if (row < 0 || row >= _vaultComplex.FloorChuteCount / MachineAutomationTuning.FloorChuteRowWidth)
            {
                return MachineOperationResult.Failed("Chute row is outside the sluice board.");
            }

            int first = row * MachineAutomationTuning.FloorChuteRowWidth;
            MachineRuntimeState firstState;
            if (!TryGetRuntimeState(MachineAutomationTuning.CreateFloorChuteId(first), out firstState))
            {
                return MachineOperationResult.Failed("Unknown chute row.");
            }

            bool anyLocked = false;
            for (int i = 0; i < MachineAutomationTuning.FloorChuteRowWidth; i++)
            {
                MachineRuntimeState state;
                if (TryGetRuntimeState(MachineAutomationTuning.CreateFloorChuteId(first + i), out state) &&
                    state.OperationalState == MachineOperationalState.Locked)
                {
                    anyLocked = true;
                    break;
                }
            }

            if (anyLocked)
            {
                string failure;
                if (!TryPurchaseOffer(MachineOfferIds.UnlockFloorChuteRow(row), playerIndex, out failure))
                {
                    return MachineOperationResult.Failed(failure);
                }
            }

            for (int i = 0; i < MachineAutomationTuning.FloorChuteRowWidth; i++)
            {
                MachineInstanceId id = MachineAutomationTuning.CreateFloorChuteId(first + i);
                MachineRuntimeState chute;
                if (!TryGetRuntimeState(id, out chute))
                {
                    continue;
                }

                if (chute.OperationalState == MachineOperationalState.Locked)
                {
                    Execute(new MachineCommand(id, MachineCommandType.Unlock));
                }

                if (!chute.IsOpen)
                {
                    Execute(new MachineCommand(id, MachineCommandType.Open));
                }
            }

            return MachineOperationResult.Success;
        }

        public MachineOperationResult TryOpenNextRow(int playerIndex)
        {
            int rows = _vaultComplex.FloorChuteCount / MachineAutomationTuning.FloorChuteRowWidth;
            for (int row = 0; row < rows; row++)
            {
                int first = row * MachineAutomationTuning.FloorChuteRowWidth;
                MachineRuntimeState firstState;
                if (TryGetRuntimeState(MachineAutomationTuning.CreateFloorChuteId(first), out firstState) && !firstState.IsOpen)
                {
                    return TryPurchaseAndOpenRow(row, playerIndex);
                }
            }

            return MachineOperationResult.Failed("Every chute row is already open.");
        }

        public int GetOpenChuteCount()
        {
            int count = 0;
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                if (_orderedStates[i].Id.Kind == MachineKind.FloorChute && _orderedStates[i].IsOpen)
                {
                    count++;
                }
            }

            return count;
        }

        public MachineOperationResult TryFenceBagAtFloorFence(int playerIndex, MachineInstanceId fenceId)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                return MachineOperationResult.Failed("Player index is outside the supported co-op range.");
            }

            MachineRuntimeState fence;
            if (!TryGetRuntimeState(fenceId, out fence) || fenceId.Kind != MachineKind.FloorFence)
            {
                return MachineOperationResult.Failed("Target is not a floor fence.");
            }

            if (!IsMachineReady(fence))
            {
                return MachineOperationResult.Failed("Floor fence is broken or disabled.");
            }

            if (_inventory == null || _economy == null)
            {
                return MachineOperationResult.Failed("Inventory or economy service is not registered.");
            }

            IInventoryBag bag;
            if (!_inventory.TryGetBag(playerIndex, out bag) || bag.UsedCapacity <= 0L)
            {
                return MachineOperationResult.Failed("The player's bag is empty.");
            }

            GemStack[] contents = GemCompositionUtility.CloneNonEmpty(bag.Contents);
            SaleQuote quote = _economy.QuoteGemSale(contents);
            if (quote.TotalGemCount <= 0L)
            {
                return MachineOperationResult.Failed("Fence rejected the empty sale quote.");
            }

            GemStack[] removed = bag.Empty(BagChangeReason.FenceWithdrawal);
            SaleResult sale = _economy.FenceGems(playerIndex, removed);
            if (!sale.Completed)
            {
                for (int i = 0; i < removed.Length; i++)
                {
                    bag.Add(removed[i], BagChangeReason.Restore);
                }

                return MachineOperationResult.Failed(string.IsNullOrEmpty(sale.FailureReason) ? "Fence sale failed." : sale.FailureReason);
            }

            SetOperationalState(fence, MachineOperationalState.Idle);
            _events?.Publish(new MachinePayloadDeliveredEvent(fenceId, fenceId, removed, sale.Quote != null ? sale.Quote.TotalCents : quote.TotalCents, CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        public MachineOperationResult TryLoadBagOnCargoLift(int playerIndex)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                return MachineOperationResult.Failed("Player index is outside the supported co-op range.");
            }

            MachineInstanceId liftId = MachineAutomationTuning.CreateCargoLiftId();
            MachineRuntimeState lift;
            if (!TryGetRuntimeState(liftId, out lift))
            {
                return MachineOperationResult.Failed("Cargo lift is missing.");
            }

            if (!IsMachineReady(lift))
            {
                return MachineOperationResult.Failed("Cargo lift is broken or disabled.");
            }

            if (lift.PayloadBatches.Count >= 2)
            {
                return MachineOperationResult.Failed("Cargo lift already has freight waiting.");
            }

            if (_inventory == null)
            {
                return MachineOperationResult.Failed("Inventory service is not registered.");
            }

            IInventoryBag bag;
            if (!_inventory.TryGetBag(playerIndex, out bag) || bag.UsedCapacity <= 0L)
            {
                return MachineOperationResult.Failed("The player's bag is empty.");
            }

            GemStack[] removed = bag.Empty(BagChangeReason.MachineTransfer);
            var payload = new GemPayload();
            payload.AddRange(removed);
            QueuePayloadBatch(lift, payload, playerIndex);
            SetOperationalState(lift, MachineOperationalState.Active);
            _events?.Publish(new CargoLiftBatchAcceptedEvent(liftId, playerIndex, payload.ToArray(), CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        public MachineOperationResult TryUseTeleportButton(int playerIndex, MachineInstanceId buttonId)
        {
            if (!IsValidPlayerIndex(playerIndex))
            {
                return MachineOperationResult.Failed("Player index is outside the supported co-op range.");
            }

            MachineRuntimeState button;
            if (!TryGetRuntimeState(buttonId, out button) || buttonId.Kind != MachineKind.TeleportButton)
            {
                return MachineOperationResult.Failed("Target is not a teleport button.");
            }

            if (!IsMachineReady(button))
            {
                return MachineOperationResult.Failed("Teleport button is disabled.");
            }

            _events?.Publish(new TeleportRequestedEvent(buttonId, playerIndex, buttonId.Chamber, ChamberId.Vault, CurrentTickIndex));
            return MachineOperationResult.Success;
        }

        private bool ExecuteValidatedCommand(MachineRuntimeState state, MachineCommand command, out string failure)
        {
            failure = string.Empty;
            switch (command.CommandType)
            {
                case MachineCommandType.Repair:
                    if ((state.Id.Kind != MachineKind.FloorFence && state.Id.Kind != MachineKind.CargoLift) ||
                        state.OperationalState != MachineOperationalState.Broken)
                    {
                        failure = "Only a broken floor fence or cargo lift can be repaired.";
                        return false;
                    }

                    state.OperationalState = MachineOperationalState.Repaired;
                    return true;

                case MachineCommandType.Unlock:
                    if (state.OperationalState != MachineOperationalState.Locked)
                    {
                        failure = "Machine is not locked.";
                        return false;
                    }

                    state.OperationalState = MachineOperationalState.Idle;
                    if (state.Id.Kind == MachineKind.Phantom)
                    {
                        state.CooldownRemaining = MachineAutomationTuning.GetPhantomStrikeIntervalSeconds(state.UpgradeLevel) * state.Id.Index / 6.0;
                    }
                    else if (state.Id.Kind == MachineKind.IntakeBell || state.Id.Kind == MachineKind.FloorChute)
                    {
                        state.CooldownRemaining = MachineAutomationTuning.ProcessingBatchSeconds * (state.Id.Index % 8) / 8.0;
                    }

                    return true;

                case MachineCommandType.Enable:
                    if (state.OperationalState != MachineOperationalState.Disabled)
                    {
                        failure = state.OperationalState == MachineOperationalState.Locked || state.OperationalState == MachineOperationalState.Broken
                            ? "Machine must be unlocked or repaired before it can be enabled."
                            : "Machine is already enabled.";
                        return false;
                    }

                    state.OperationalState = MachineOperationalState.Idle;
                    return true;

                case MachineCommandType.Disable:
                    if (!IsMachineReady(state))
                    {
                        failure = "Machine cannot be disabled in its current state.";
                        return false;
                    }

                    state.OperationalState = MachineOperationalState.Disabled;
                    return true;

                case MachineCommandType.Open:
                    if (state.Id.Kind != MachineKind.FloorChute)
                    {
                        failure = "Only floor chutes use explicit open commands.";
                        return false;
                    }

                    if (!IsMachineReady(state) || state.OperationalState == MachineOperationalState.Disabled)
                    {
                        failure = "Floor chute must be unlocked before opening.";
                        return false;
                    }

                    state.IsOpen = true;
                    state.OperationalState = MachineOperationalState.Active;
                    return true;

                case MachineCommandType.Close:
                    if (state.Id.Kind != MachineKind.FloorChute || !state.IsOpen)
                    {
                        failure = "Only an open floor chute can be closed.";
                        return false;
                    }

                    state.IsOpen = false;
                    state.OperationalState = MachineOperationalState.Idle;
                    state.ExtractionAccumulator = 0.0;
                    state.BatchAccumulator = 0.0;
                    return true;

                case MachineCommandType.AssignPlayer:
                    if (state.Id.Kind != MachineKind.TransportDrone && state.Id.Kind != MachineKind.Phantom)
                    {
                        failure = "Only transport drones and phantoms use player assignment.";
                        return false;
                    }

                    if (!IsValidPlayerIndex(command.IntPayload))
                    {
                        failure = "Player index is outside the supported co-op range.";
                        return false;
                    }

                    state.AssignedPlayerIndex = command.IntPayload;
                    return true;

                case MachineCommandType.ClearAssignment:
                    state.AssignedPlayerIndex = -1;
                    return true;

                default:
                    failure = "Unsupported machine command.";
                    return false;
            }
        }

        private bool TryPurchaseOffer(string offerId, int playerIndex, out string failure)
        {
            failure = string.Empty;
            if (_economy == null)
            {
                failure = "Economy service is not registered; machine purchases must be applied by the economy lane.";
                return false;
            }

            ShopOffer offer;
            if (!_economy.TryGetOffer(offerId, out offer))
            {
                failure = "Missing economy offer '" + offerId + "'.";
                return false;
            }

            PurchaseResult purchase = _economy.TryPurchase(offerId, playerIndex);
            if (!purchase.Completed)
            {
                failure = string.IsNullOrEmpty(purchase.FailureReason) ? "Purchase failed." : purchase.FailureReason;
                return false;
            }

            return true;
        }

        private void PublishIfStateChanged(MachineStateSnapshot before, MachineRuntimeState state)
        {
            MachineStateSnapshot after = state.CreateSnapshot(GetNominalGemsPerSecond(state));
            if (before.OperationalState != after.OperationalState ||
                before.UpgradeLevel != after.UpgradeLevel ||
                before.AssignedPlayerIndex != after.AssignedPlayerIndex ||
                before.QueuedGemCount != after.QueuedGemCount ||
                before.HasPayload != after.HasPayload ||
                Math.Abs(before.NominalGemsPerSecond - after.NominalGemsPerSecond) > 0.0001f)
            {
                _events?.Publish(new MachineStateChangedEvent(before, after));
            }
        }
    }
}
