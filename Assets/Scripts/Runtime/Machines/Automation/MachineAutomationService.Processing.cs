#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;

namespace StealEveryGem.Machines.Automation
{
    public sealed partial class MachineAutomationService
    {
        private void ProcessPhantomCrew(FixedSimulationStep step)
        {
            if (_ledger == null || _inventory == null)
            {
                return;
            }

            for (int i = 0; i < GameplayConstraints.MaxPlayers; i++)
            {
                _phantomUncappedRates[i] = 0.0;
                _phantomRateCaps[i] = 0.0;
            }

            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState phantom = _orderedStates[i];
                if (phantom.Id.Kind != MachineKind.Phantom || !IsMachineReady(phantom) || !IsValidPlayerIndex(phantom.AssignedPlayerIndex))
                {
                    continue;
                }

                ToolDefinition tool;
                int playerIndex = phantom.AssignedPlayerIndex;
                if (!_toolCatalog.TryGet(_activeTools[playerIndex], out tool) || !_crewFocuses[playerIndex].HasFocus)
                {
                    continue;
                }

                double baseRate = Math.Max(0.0f, tool.NominalBaseGemsPerSecond);
                _phantomUncappedRates[playerIndex] += baseRate * MachineAutomationTuning.GetPhantomEfficiency(phantom.UpgradeLevel);
                _phantomRateCaps[playerIndex] = Math.Max(_phantomRateCaps[playerIndex], baseRate * MachineAutomationTuning.PhantomSquadContributionCap);
            }

            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState phantom = _orderedStates[i];
                if (phantom.Id.Kind != MachineKind.Phantom || !IsMachineReady(phantom) || !IsValidPlayerIndex(phantom.AssignedPlayerIndex))
                {
                    continue;
                }

                int playerIndex = phantom.AssignedPlayerIndex;
                PlayerFocus focus = _crewFocuses[playerIndex];
                ToolDefinition tool;
                if (!focus.HasFocus || !_toolCatalog.TryGet(_activeTools[playerIndex], out tool))
                {
                    continue;
                }

                IInventoryBag bag;
                if (!_inventory.TryGetBag(playerIndex, out bag))
                {
                    continue;
                }

                FlushPayloadToBag(phantom.Hopper, bag);

                double baseRate = Math.Max(0.0f, tool.NominalBaseGemsPerSecond);
                double uncappedSquadRate = _phantomUncappedRates[playerIndex];
                double squadCap = _phantomRateCaps[playerIndex];
                double scale = uncappedSquadRate > squadCap && uncappedSquadRate > 0.0 ? squadCap / uncappedSquadRate : 1.0;
                double rate = baseRate * MachineAutomationTuning.GetPhantomEfficiency(phantom.UpgradeLevel) * scale;
                AccumulateProduction(ref phantom.ExtractionAccumulator, rate, step.DeltaTime, MachineAutomationTuning.GetPhantomStrikeIntervalSeconds(phantom.UpgradeLevel));

                if (phantom.CooldownRemaining > 0.0)
                {
                    phantom.CooldownRemaining -= step.DeltaTime;
                    continue;
                }

                long available = bag.FreeCapacity - phantom.Hopper.TotalCount;
                long requested = (long)Math.Floor(phantom.ExtractionAccumulator);
                if (requested <= 0L || available <= 0L)
                {
                    phantom.CooldownRemaining += MachineAutomationTuning.GetPhantomStrikeIntervalSeconds(phantom.UpgradeLevel);
                    continue;
                }

                long maximum = Math.Min(requested, available);
                long extracted = ExtractIntoPayload(
                    phantom,
                    phantom.Hopper,
                    focus.Coordinate,
                    focus.Radius,
                    maximum,
                    ExcavationSourceKind.Phantom,
                    _activeTools[playerIndex],
                    playerIndex);

                phantom.ExtractionAccumulator -= maximum;
                if (phantom.ExtractionAccumulator < 0.0)
                {
                    phantom.ExtractionAccumulator = 0.0;
                }

                if (extracted > 0L)
                {
                    SetOperationalState(phantom, MachineOperationalState.Active);
                }

                phantom.CooldownRemaining += MachineAutomationTuning.GetPhantomStrikeIntervalSeconds(phantom.UpgradeLevel);
                FlushPayloadToBag(phantom.Hopper, bag);
                if (phantom.OperationalState == MachineOperationalState.Active && phantom.Hopper.IsEmpty && extracted == 0L)
                {
                    SetOperationalState(phantom, MachineOperationalState.Idle);
                }
            }
        }

        private void ProcessAutonomousExtractors(FixedSimulationStep step)
        {
            if (_ledger == null)
            {
                return;
            }

            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState machine = _orderedStates[i];
                bool isBell = machine.Id.Kind == MachineKind.IntakeBell;
                bool isChute = machine.Id.Kind == MachineKind.FloorChute;
                if (!isBell && !isChute)
                {
                    continue;
                }

                if (!IsMachineReady(machine) || machine.OperationalState == MachineOperationalState.Disabled || !machine.IsOpen)
                {
                    continue;
                }

                ProcessAutonomousDelivery(machine, step);

                if (machine.CooldownRemaining > 0.0)
                {
                    machine.CooldownRemaining -= step.DeltaTime;
                    continue;
                }

                double rate = isBell
                    ? MachineAutomationTuning.GetIntakeBellRate(machine.Id.Index, machine.UpgradeLevel)
                    : MachineAutomationTuning.GetFloorChuteRate(machine.UpgradeLevel);
                AccumulateProduction(ref machine.ExtractionAccumulator, rate, step.DeltaTime, MachineAutomationTuning.ProcessingBatchSeconds);
                machine.BatchAccumulator += step.DeltaTime;
                if (machine.BatchAccumulator < MachineAutomationTuning.ProcessingBatchSeconds)
                {
                    continue;
                }

                machine.BatchAccumulator -= MachineAutomationTuning.ProcessingBatchSeconds;
                long requested = (long)Math.Floor(machine.ExtractionAccumulator);
                if (requested <= 0L)
                {
                    continue;
                }

                long bufferCapacity = Math.Max(100L, (long)Math.Ceiling(rate * 10.0));
                long bufferFree = bufferCapacity - machine.Cargo.TotalCount;
                if (bufferFree <= 0L)
                {
                    continue;
                }

                GemChunkCoordinate center;
                float radius;
                if (!TryResolveMachineTarget(machine.Id, out center, out radius))
                {
                    continue;
                }

                long maximum = Math.Min(requested, bufferFree);
                long extracted = ExtractIntoPayload(
                    machine,
                    machine.Cargo,
                    center,
                    radius,
                    maximum,
                    ExcavationSourceKind.Machine,
                    ToolId.None,
                    0);
                machine.ExtractionAccumulator -= maximum;
                if (machine.ExtractionAccumulator < 0.0)
                {
                    machine.ExtractionAccumulator = 0.0;
                }

                if (extracted > 0L)
                {
                    SetOperationalState(machine, MachineOperationalState.Active);
                    if (machine.TransferRemaining <= 0.0)
                    {
                        machine.TransferRemaining = GetAutonomousDeliverySeconds(machine);
                    }
                }

            }
        }

        private void ProcessAutonomousDelivery(MachineRuntimeState machine, FixedSimulationStep step)
        {
            if (machine.Cargo.IsEmpty)
            {
                return;
            }

            if (machine.TransferRemaining <= 0.0)
            {
                machine.TransferRemaining = GetAutonomousDeliverySeconds(machine);
            }

            machine.TransferRemaining -= step.DeltaTime;
            if (machine.TransferRemaining > 0.0)
            {
                return;
            }

            machine.TransferRemaining = GetAutonomousDeliverySeconds(machine);
            MachineInstanceId endpoint = SelectSaleEndpoint(machine);
            int owner = IsValidPlayerIndex(machine.AssignedPlayerIndex) ? machine.AssignedPlayerIndex : 0;
            if (TryDeliverPayload(machine, machine.Cargo, endpoint, owner))
            {
                machine.LifetimeDeliveredGemCount += machine.Cargo.TotalCount;
                machine.Cargo.Clear();
            }
        }

        private void ProcessTubePorts(FixedSimulationStep step)
        {
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState port = _orderedStates[i];
                if (port.Id.Kind != MachineKind.TubePort)
                {
                    continue;
                }

                ProcessQueuedBatchMachine(port, step, MachineAutomationTuning.GetTubePortTransferSeconds(port.UpgradeLevel));
                ProcessTubePortStream(port, step);
            }
        }

        private void ProcessTubePortStream(MachineRuntimeState port, FixedSimulationStep step)
        {
            if (port.Cargo.IsEmpty)
            {
                return;
            }

            if (port.StreamDeliveryRemaining <= 0.0)
            {
                port.StreamDeliveryRemaining = 1.0;
            }

            port.StreamDeliveryRemaining -= step.DeltaTime;
            if (port.StreamDeliveryRemaining > 0.0)
            {
                return;
            }

            port.StreamDeliveryRemaining = 1.0;
            MachineInstanceId endpoint = SelectSaleEndpoint(port);
            if (TryDeliverPayload(port, port.Cargo, endpoint, 0))
            {
                port.LifetimeDeliveredGemCount += port.Cargo.TotalCount;
                port.Cargo.Clear();
                if (port.PayloadBatches.Count == 0)
                {
                    SetOperationalState(port, MachineOperationalState.Idle);
                }
            }
        }

        private void ProcessCargoLift(FixedSimulationStep step)
        {
            MachineRuntimeState lift;
            if (TryGetRuntimeState(MachineAutomationTuning.CreateCargoLiftId(), out lift))
            {
                ProcessQueuedBatchMachine(lift, step, MachineAutomationTuning.GetCargoLiftTravelSeconds(lift.UpgradeLevel));
            }
        }

        private void ProcessQueuedBatchMachine(MachineRuntimeState machine, FixedSimulationStep step, double transportSeconds)
        {
            if (machine.PayloadBatches.Count == 0)
            {
                if (machine.TransferPhase == MachineTransferPhase.None && machine.OperationalState == MachineOperationalState.Active)
                {
                    SetOperationalState(machine, MachineOperationalState.Idle);
                }

                return;
            }

            if (machine.TransferPhase == MachineTransferPhase.None)
            {
                machine.TransferPhase = MachineTransferPhase.Transporting;
                machine.TransferRemaining = transportSeconds;
                machine.TransferOwnerPlayerIndex = machine.PayloadBatchOwners.Count > 0 ? machine.PayloadBatchOwners[0] : 0;
            }

            if (machine.TransferPhase == MachineTransferPhase.Transporting)
            {
                machine.TransferRemaining -= step.DeltaTime;
                if (machine.TransferRemaining > 0.0)
                {
                    return;
                }

                machine.TransferPhase = MachineTransferPhase.WaitingToDeliver;
                machine.DeliveryRetryRemaining = 0.0;
            }

            if (machine.TransferPhase != MachineTransferPhase.WaitingToDeliver)
            {
                return;
            }

            if (machine.DeliveryRetryRemaining > 0.0)
            {
                machine.DeliveryRetryRemaining -= step.DeltaTime;
                return;
            }

            GemPayload payload = machine.PayloadBatches[0];
            int owner = machine.PayloadBatchOwners.Count > 0 ? machine.PayloadBatchOwners[0] : machine.TransferOwnerPlayerIndex;
            MachineInstanceId endpoint = machine.Id.Kind == MachineKind.CargoLift
                ? machine.Id
                : SelectSaleEndpoint(machine);
            if (!TryDeliverPayload(machine, payload, endpoint, owner))
            {
                machine.DeliveryRetryRemaining = MachineAutomationTuning.MachineDeliveryRetrySeconds;
                return;
            }

            long deliveredCount = payload.TotalCount;
            machine.LifetimeDeliveredGemCount += deliveredCount;
            machine.PayloadBatches.RemoveAt(0);
            if (machine.PayloadBatchOwners.Count > 0)
            {
                machine.PayloadBatchOwners.RemoveAt(0);
            }

            if (machine.PayloadBatches.Count == 0)
            {
                machine.TransferPhase = MachineTransferPhase.None;
                machine.TransferRemaining = 0.0;
                machine.TransferOwnerPlayerIndex = -1;
                SetOperationalState(machine, MachineOperationalState.Idle);
            }
            else
            {
                machine.TransferPhase = MachineTransferPhase.Transporting;
                machine.TransferRemaining = transportSeconds;
                machine.TransferOwnerPlayerIndex = machine.PayloadBatchOwners[0];
            }
        }

        private void ProcessTransportDrones(FixedSimulationStep step)
        {
            if (_inventory == null)
            {
                return;
            }

            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState drone = _orderedStates[i];
                if (drone.Id.Kind != MachineKind.TransportDrone)
                {
                    continue;
                }

                if (drone.CooldownRemaining > 0.0)
                {
                    drone.CooldownRemaining -= step.DeltaTime;
                }

                if (!IsMachineReady(drone) || !IsValidPlayerIndex(drone.AssignedPlayerIndex))
                {
                    continue;
                }

                switch (drone.TransferPhase)
                {
                    case MachineTransferPhase.None:
                        TryDispatchDroneIfNeeded(drone);
                        break;
                    case MachineTransferPhase.Transporting:
                        drone.TransferRemaining -= step.DeltaTime;
                        if (drone.TransferRemaining <= 0.0)
                        {
                            drone.TransferPhase = MachineTransferPhase.WaitingToDeliver;
                            drone.DeliveryRetryRemaining = 0.0;
                        }

                        break;
                    case MachineTransferPhase.WaitingToDeliver:
                        ProcessDroneDelivery(drone, step);
                        break;
                    case MachineTransferPhase.Returning:
                        drone.ReturnRemaining -= step.DeltaTime;
                        if (drone.ReturnRemaining <= 0.0)
                        {
                            drone.TransferPhase = MachineTransferPhase.None;
                            drone.CooldownRemaining = MachineAutomationTuning.GetTransportDroneCooldownSeconds(drone.UpgradeLevel);
                            drone.TransferOwnerPlayerIndex = -1;
                            SetOperationalState(drone, MachineOperationalState.Idle);
                        }

                        break;
                }
            }
        }

        private void TryDispatchDroneIfNeeded(MachineRuntimeState drone)
        {
            if (drone.CooldownRemaining > 0.0)
            {
                return;
            }

            IInventoryBag bag;
            if (_inventory == null || !_inventory.TryGetBag(drone.AssignedPlayerIndex, out bag))
            {
                return;
            }

            bool automatic = bag.IsFull;
            if (!automatic && !drone.DispatchRequested)
            {
                return;
            }

            drone.DispatchRequested = false;
            if (bag.UsedCapacity <= 0L)
            {
                return;
            }

            long carryCount = (long)Math.Floor(bag.Capacity * MachineAutomationTuning.GetTransportDroneCarryFraction(drone.UpgradeLevel));
            carryCount = Math.Min(carryCount, bag.UsedCapacity);
            if (carryCount <= 0L)
            {
                return;
            }

            GemStack[] removalPlan = PlanProportionalRemoval(bag.Contents, carryCount);
            var payload = new GemPayload();
            bool failed = false;
            for (int i = 0; i < removalPlan.Length; i++)
            {
                GemTransferResult transfer = bag.Remove(removalPlan[i], BagChangeReason.DroneTransfer);
                if (transfer.Transferred > 0L)
                {
                    payload.Add(new GemStack(removalPlan[i].Gem, transfer.Transferred));
                }

                if (!transfer.FullyTransferred)
                {
                    failed = true;
                    break;
                }
            }

            if (failed)
            {
                for (int i = 0; i < payload.Stacks.Count; i++)
                {
                    bag.Add(payload.Stacks[i], BagChangeReason.Restore);
                }

                payload.Clear();
                return;
            }

            if (payload.IsEmpty)
            {
                return;
            }

            payload.MoveAllTo(drone.Cargo);
            drone.TransferOwnerPlayerIndex = drone.AssignedPlayerIndex;
            drone.TransferPhase = MachineTransferPhase.Transporting;
            drone.TransferRemaining = MachineAutomationTuning.GetTransportDroneOneWaySeconds(drone.UpgradeLevel);
            SetOperationalState(drone, MachineOperationalState.Active);
            _events?.Publish(new TransportDroneDispatchedEvent(drone.Id, drone.AssignedPlayerIndex, drone.Cargo.ToArray(), CurrentTickIndex));
        }

        private void ProcessDroneDelivery(MachineRuntimeState drone, FixedSimulationStep step)
        {
            if (drone.DeliveryRetryRemaining > 0.0)
            {
                drone.DeliveryRetryRemaining -= step.DeltaTime;
                return;
            }

            if (drone.Cargo.IsEmpty)
            {
                drone.TransferPhase = MachineTransferPhase.Returning;
                drone.ReturnRemaining = MachineAutomationTuning.GetTransportDroneOneWaySeconds(drone.UpgradeLevel);
                return;
            }

            MachineInstanceId endpoint = SelectDroneEndpoint(drone);
            int owner = IsValidPlayerIndex(drone.TransferOwnerPlayerIndex) ? drone.TransferOwnerPlayerIndex : drone.AssignedPlayerIndex;
            if (!TryDeliverPayload(drone, drone.Cargo, endpoint, owner))
            {
                drone.DeliveryRetryRemaining = MachineAutomationTuning.MachineDeliveryRetrySeconds;
                return;
            }

            drone.LifetimeDeliveredGemCount += drone.Cargo.TotalCount;
            drone.Cargo.Clear();
            drone.TransferPhase = MachineTransferPhase.Returning;
            drone.ReturnRemaining = MachineAutomationTuning.GetTransportDroneOneWaySeconds(drone.UpgradeLevel);
        }

        private void QueuePayloadBatch(MachineRuntimeState machine, GemPayload payload, int ownerPlayerIndex)
        {
            var copy = new GemPayload();
            copy.AddRange(payload.Stacks);
            machine.PayloadBatches.Add(copy);
            machine.PayloadBatchOwners.Add(ownerPlayerIndex);
            PublishPayloadQueued(machine, copy);
        }

        private long ExtractIntoPayload(
            MachineRuntimeState machine,
            GemPayload destination,
            GemChunkCoordinate center,
            float radius,
            long maximumCount,
            ExcavationSourceKind sourceKind,
            ToolId tool,
            int playerIndex)
        {
            if (_ledger == null || maximumCount <= 0L)
            {
                return 0L;
            }

            var request = new GemExcavationRequest(center, radius, maximumCount, ExcavationMode.Bulk, sourceKind, playerIndex, tool);
            GemExcavationResult result = _ledger.Excavate(request);
            if (result.ExtractedTotal <= 0L)
            {
                return 0L;
            }

            destination.AddRange(result.Extracted);
            machine.LifetimeExtractedGemCount += result.ExtractedTotal;
            GemStack[] extracted = GemCompositionUtility.CloneNonEmpty(result.Extracted);
            _events?.Publish(new MachineProcessedGemsEvent(machine.Id, extracted, CurrentTickIndex));
            return result.ExtractedTotal;
        }

        private bool TryDeliverPayload(MachineRuntimeState machine, GemPayload payload, MachineInstanceId endpoint, int ownerPlayerIndex)
        {
            if (_economy == null || payload.IsEmpty)
            {
                return false;
            }

            GemStack[] salePayload = payload.ToArray();
            SaleResult result = _economy.FenceGems(IsValidPlayerIndex(ownerPlayerIndex) ? ownerPlayerIndex : 0, salePayload);
            if (!result.Completed)
            {
                return false;
            }

            long saleCents = result.Quote != null ? result.Quote.TotalCents : 0L;
            _events?.Publish(new MachinePayloadDeliveredEvent(machine.Id, endpoint, salePayload, saleCents, CurrentTickIndex));
            return true;
        }

        private void FlushPayloadToBag(GemPayload payload, IInventoryBag bag)
        {
            if (payload.IsEmpty)
            {
                return;
            }

            var remaining = new GemPayload();
            GemStack[] stacks = payload.ToArray();
            for (int i = 0; i < stacks.Length; i++)
            {
                GemTransferResult transfer = bag.Add(stacks[i], BagChangeReason.ExcavationDeposit);
                if (transfer.Rejected > 0L)
                {
                    remaining.Add(new GemStack(stacks[i].Gem, transfer.Rejected));
                }
            }

            payload.Clear();
            remaining.MoveAllTo(payload);
        }

        private MachineInstanceId SelectSaleEndpoint(MachineRuntimeState machine)
        {
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState fence = _orderedStates[i];
                if (fence.Id.Kind == MachineKind.FloorFence && fence.Id.Chamber == machine.Id.Chamber && IsMachineReady(fence))
                {
                    return fence.Id;
                }
            }

            return machine.Id;
        }

        private MachineInstanceId SelectDroneEndpoint(MachineRuntimeState drone)
        {
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState port = _orderedStates[i];
                if (port.Id.Kind == MachineKind.TubePort && IsMachineReady(port))
                {
                    return port.Id;
                }
            }

            return SelectSaleEndpoint(drone);
        }

        private double GetAutonomousDeliverySeconds(MachineRuntimeState machine)
        {
            MachineInstanceId endpoint = SelectSaleEndpoint(machine);
            if (endpoint.Kind == MachineKind.FloorFence)
            {
                MachineRuntimeState fence;
                int upgrade = TryGetRuntimeState(endpoint, out fence) ? fence.UpgradeLevel : 0;
                return MachineAutomationTuning.GetFloorFenceRoutingSeconds(endpoint, upgrade);
            }

            return machine.Id.Kind == MachineKind.IntakeBell ? 2.0 : 3.0;
        }

        private static void AccumulateProduction(ref double accumulator, double rate, double deltaTime, double batchWindowSeconds)
        {
            if (rate <= 0.0 || deltaTime <= 0.0)
            {
                return;
            }

            double cap = Math.Max(1.0, rate * Math.Max(0.05, batchWindowSeconds) * 2.0);
            if (accumulator >= cap)
            {
                accumulator = cap;
                return;
            }

            accumulator = Math.Min(cap, accumulator + (rate * deltaTime));
        }

        private static GemStack[] PlanProportionalRemoval(System.Collections.Generic.IReadOnlyList<GemStack> contents, long desiredCount)
        {
            if (contents == null || contents.Count == 0 || desiredCount <= 0L)
            {
                return Array.Empty<GemStack>();
            }

            long total = GemCompositionUtility.Sum(contents);
            if (total <= 0L)
            {
                return Array.Empty<GemStack>();
            }

            desiredCount = Math.Min(desiredCount, total);
            var planned = new GemStack[contents.Count];
            var remainders = new double[contents.Count];
            long assigned = 0L;
            for (int i = 0; i < contents.Count; i++)
            {
                GemStack stack = contents[i];
                if (!stack.IsValid || stack.Count <= 0L)
                {
                    remainders[i] = -1.0;
                    continue;
                }

                double exact = stack.Count * (desiredCount / (double)total);
                long whole = Math.Min(stack.Count, (long)Math.Floor(exact));
                planned[i] = new GemStack(stack.Gem, whole);
                assigned += whole;
                remainders[i] = exact - whole;
            }

            long missing = desiredCount - assigned;
            while (missing > 0L)
            {
                int bestIndex = -1;
                double bestRemainder = -1.0;
                for (int i = 0; i < contents.Count; i++)
                {
                    if (remainders[i] > bestRemainder && planned[i].Count < contents[i].Count)
                    {
                        bestRemainder = remainders[i];
                        bestIndex = i;
                    }
                }

                if (bestIndex < 0)
                {
                    break;
                }

                planned[bestIndex] = new GemStack(planned[bestIndex].Gem, planned[bestIndex].Count + 1L);
                remainders[bestIndex] = -1.0;
                missing--;
            }

            int outputCount = 0;
            for (int i = 0; i < planned.Length; i++)
            {
                if (planned[i].Count > 0L)
                {
                    outputCount++;
                }
            }

            var output = new GemStack[outputCount];
            int outputIndex = 0;
            for (int i = 0; i < planned.Length; i++)
            {
                if (planned[i].Count > 0L)
                {
                    output[outputIndex++] = planned[i];
                }
            }

            return output;
        }
    }
}
