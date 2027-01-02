#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Machines;
using StealEveryGem.Machines.Automation;
using StealEveryGem.Machines.Tooling;
using StealEveryGem.PlayableCore;
using UnityEngine;
using DataToolId = StealEveryGem.Data.ToolId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableGemCatalog = StealEveryGem.PlayableCore.GemCatalog;
using PlayableGemDefinition = StealEveryGem.PlayableCore.GemDefinition;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.VerticalSlice
{
    public readonly struct MachineExtractionVisual
    {
        public MachineExtractionVisual(Vector3 worldPosition, float radius, ulong count, PlayableChamberId chamber)
        {
            WorldPosition = worldPosition;
            Radius = radius;
            Count = count;
            Chamber = chamber;
        }

        public Vector3 WorldPosition { get; }
        public float Radius { get; }
        public ulong Count { get; }
        public PlayableChamberId Chamber { get; }
    }

    /// <summary>
    /// Composition root that connects the dormant machine services to the playable exact vault, bag, and economy.
    /// The bridge owns deterministic fixed-tick ordering for machines; it does not create per-gem entities or duplicate
    /// high-tier player tool authority.
    /// </summary>
    public sealed class PlayableMachineAutomationBridge : IDisposable
    {
        private const int MachineSaveVersion = 1;
        private readonly GameSimulation _simulation;
        private readonly GameCatalogSet _catalogs;
        private readonly ServiceRegistry _registry;
        private readonly EventBus _events;
        private readonly DeterministicGameClock _clock;
        private readonly GameRuntimeContext _context;
        private readonly UnityJsonSaveSerializer _saveSerializer;
        private readonly PlayableGemLedgerAdapter _ledgerAdapter;
        private readonly PlayableInventoryServiceAdapter _inventoryAdapter;
        private readonly PlayableEconomyServiceAdapter _economyAdapter;
        private long _stepIndex;
        private bool _disposed;

        public PlayableMachineAutomationBridge(
            GameSimulation simulation,
            VerticalSliceMachineWorldAdapter? worldAdapter = null,
            GameCatalogSet? catalogs = null)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _catalogs = catalogs ?? GameCatalogSet.CreateDefault();
            WorldAdapter = worldAdapter ?? new VerticalSliceMachineWorldAdapter();
            _events = new EventBus();
            _clock = new DeterministicGameClock(1.0 / GameSimulation.FixedTicksPerSecond);
            _registry = new ServiceRegistry();
            _saveSerializer = new UnityJsonSaveSerializer();

            _ledgerAdapter = new PlayableGemLedgerAdapter(_simulation);
            _inventoryAdapter = new PlayableInventoryServiceAdapter(_simulation);
            _economyAdapter = new PlayableEconomyServiceAdapter(_simulation);
            Machines = new MachineAutomationService(_catalogs);
            Tools = new MachineToolAutomationService(_catalogs);

            _registry.RegisterSingleton<IGemLedger>(_ledgerAdapter);
            _registry.RegisterSingleton<IInventoryService>(_inventoryAdapter);
            _registry.RegisterSingleton<IEconomyService>(_economyAdapter);
            _registry.RegisterSingleton<IMachineExcavationTargetResolver>(WorldAdapter);
            _registry.RegisterSingleton<IMachineWorldAnchorResolver>(WorldAdapter);
            _registry.RegisterSingleton<MachineAutomationService>(Machines);
            _registry.RegisterSingleton<IMachineAutomationService>(Machines);
            _registry.RegisterSingleton<IMachineUpgradeService>(Machines);
            _registry.RegisterSingleton<ITubePortLogistics>(Machines);
            _registry.RegisterSingleton<ITransportDroneFleet>(Machines);
            _registry.RegisterSingleton<IPhantomCrewControl>(Machines);
            _registry.RegisterSingleton<IIntakeBellSwitchboard>(Machines);
            _registry.RegisterSingleton<IFloorChuteSluiceBoard>(Machines);
            _registry.RegisterSingleton<IRepairLogisticsService>(Machines);
            _registry.RegisterSingleton<ITeleportButtonService>(Machines);
            _registry.RegisterSingleton<MachineToolAutomationService>(Tools);
            _registry.RegisterSingleton<IMachineToolAutomationService>(Tools);

            _context = new GameRuntimeContext(_registry, _events, _clock, new XorShift64Random(0x5EEDUL));
            _ledgerAdapter.Excavated += HandleLedgerExcavated;
            Machines.Initialize(_context);
            Tools.Initialize(_context);
        }

        public event Action<MachineExtractionVisual>? MachineExtractionOccurred;

        public GameSimulation Simulation => _simulation;

        public VerticalSliceMachineWorldAdapter WorldAdapter { get; }

        public MachineAutomationService Machines { get; }

        public MachineToolAutomationService Tools { get; }

        public int MachineSaleAttempts => _economyAdapter.SaleAttempts;

        public void FixedTickOnce()
        {
            ThrowIfDisposed();
            _stepIndex++;
            var step = new FixedSimulationStep(_stepIndex, _clock.FixedDeltaTime, _stepIndex * _clock.FixedDeltaTime);
            Machines.FixedTick(step);
            Tools.FixedTick(step);
        }

        public void SyncActiveTool(PlayableToolId equippedTool)
        {
            ThrowIfDisposed();
            if (!Enum.IsDefined(typeof(PlayableToolId), equippedTool))
            {
                return;
            }

            var dataTool = (DataToolId)((int)equippedTool + 1);
            Machines.SetPlayerActiveTool(VerticalSliceMachineLayout.LocalPlayerIndex, dataTool);
            Tools.SetPlayerActiveTool(VerticalSliceMachineLayout.LocalPlayerIndex, dataTool);

            TubeLanceStateSnapshot lanceState;
            if (Tools.TryGetTubeLanceState(VerticalSliceMachineLayout.LocalPlayerIndex, out lanceState) &&
                lanceState.IsConnected &&
                !IsMachineAvailableInCurrentChamber(lanceState.ConnectedPort))
            {
                Tools.DisconnectTubeLance(VerticalSliceMachineLayout.LocalPlayerIndex);
            }
        }

        public bool IsMachineAvailableInCurrentChamber(MachineInstanceId machine)
        {
            if (machine.Chamber == StealEveryGem.Data.ChamberId.None)
            {
                return true;
            }

            PlayableChamberId machineChamber;
            return VerticalSliceMachineLayout.TryToPlayableChamber(machine.Chamber, out machineChamber) &&
                machineChamber == _simulation.CurrentChamber;
        }

        public MachineOperationResult TryDepositBagAtTubePort(int playerIndex, int portIndex)
        {
            ThrowIfDisposed();
            if (portIndex < 0 || portIndex >= MachineAutomationTuning.TubePortCount)
            {
                return MachineOperationResult.Failed("Unknown tube port.");
            }

            MachineInstanceId portId = MachineAutomationTuning.CreateTubePortId(portIndex);
            if (!IsMachineAvailableInCurrentChamber(portId))
            {
                return MachineOperationResult.Failed("Strongroom tube ports are offline in this chamber.");
            }

            return Machines.TryDepositBag(playerIndex, portId);
        }

        public bool TryGetNextLockedTransportDrone(out MachineInstanceId droneId, out long costCents)
        {
            ThrowIfDisposed();
            for (int i = 0; i < MachineAutomationTuning.TransportDroneUnlockCostCents.Length; i++)
            {
                MachineInstanceId candidate = MachineAutomationTuning.CreateTransportDroneId(i);
                MachineStateSnapshot state;
                if (Machines.TryGetState(candidate, out state) && state.OperationalState == MachineOperationalState.Locked)
                {
                    droneId = candidate;
                    costCents = MachineAutomationTuning.TransportDroneUnlockCostCents[i];
                    return true;
                }
            }

            droneId = default;
            costCents = -1L;
            return false;
        }

        public MachineOperationResult TryPurchaseNextTransportDrone(int playerIndex)
        {
            ThrowIfDisposed();
            MachineInstanceId droneId;
            long costCents;
            if (!TryGetNextLockedTransportDrone(out droneId, out costCents))
            {
                return MachineOperationResult.Failed("All transport drones are already unlocked.");
            }

            MachineOperationResult unlock = Machines.TryPurchaseAndUnlockMachine(droneId, playerIndex);
            if (!unlock.Completed)
            {
                return unlock;
            }

            MachineCommandResult assignment = Machines.Execute(new MachineCommand(droneId, MachineCommandType.AssignPlayer, playerIndex));
            return assignment.Accepted
                ? MachineOperationResult.Success
                : MachineOperationResult.Failed(assignment.FailureReason);
        }

        public MachineOperationResult TryDispatchTransportDrone(int playerIndex)
        {
            ThrowIfDisposed();
            string failure = "No unlocked transport drone is assigned to this player.";
            for (int i = 0; i < MachineAutomationTuning.TransportDroneUnlockCostCents.Length; i++)
            {
                MachineInstanceId droneId = MachineAutomationTuning.CreateTransportDroneId(i);
                MachineStateSnapshot state;
                if (!Machines.TryGetState(droneId, out state) ||
                    state.AssignedPlayerIndex != playerIndex ||
                    state.OperationalState == MachineOperationalState.Locked ||
                    state.OperationalState == MachineOperationalState.Broken ||
                    state.OperationalState == MachineOperationalState.Disabled)
                {
                    continue;
                }

                MachineOperationResult result = Machines.TryDispatchNow(droneId);
                if (result.Completed)
                {
                    return result;
                }

                failure = result.FailureReason;
            }

            return MachineOperationResult.Failed(failure);
        }

        public int GetAssignedTransportDroneCount(int playerIndex)
        {
            int count = 0;
            for (int i = 0; i < MachineAutomationTuning.TransportDroneUnlockCostCents.Length; i++)
            {
                MachineStateSnapshot state;
                if (Machines.TryGetState(MachineAutomationTuning.CreateTransportDroneId(i), out state) &&
                    state.AssignedPlayerIndex == playerIndex &&
                    state.OperationalState != MachineOperationalState.Locked)
                {
                    count++;
                }
            }

            return count;
        }

        public bool IsTubeLanceConnected
        {
            get
            {
                TubeLanceStateSnapshot state;
                return Tools.TryGetTubeLanceState(VerticalSliceMachineLayout.LocalPlayerIndex, out state) && state.IsConnected;
            }
        }

        public MachineOperationResult TryConnectTubeLance(Vector3 playerPosition, Vector3 targetPosition)
        {
            ThrowIfDisposed();
            MachineInstanceId portId;
            Vector3 portPosition;
            float hoseRange;
            if (!Machines.TryFindTubeLanceConnection(
                    VerticalSliceMachineLayout.LocalPlayerIndex,
                    playerPosition,
                    targetPosition,
                    out portId,
                    out portPosition,
                    out hoseRange))
            {
                return MachineOperationResult.Failed("No usable tube port is in hose range.");
            }

            if (!IsMachineAvailableInCurrentChamber(portId))
            {
                return MachineOperationResult.Failed("Strongroom tube ports are offline in this chamber.");
            }

            float distance = Vector3.Distance(playerPosition, portPosition);
            return Tools.TryConnectTubeLance(VerticalSliceMachineLayout.LocalPlayerIndex, portId, distance);
        }

        public MachineOperationResult DisconnectTubeLance()
        {
            ThrowIfDisposed();
            return Tools.DisconnectTubeLance(VerticalSliceMachineLayout.LocalPlayerIndex);
        }

        public void UpdateTubeLanceExtraction(bool tubeLanceEquipped, bool extractionHeld, bool hasTarget, Vector3 targetWorldPosition)
        {
            ThrowIfDisposed();
            if (!tubeLanceEquipped)
            {
                return;
            }

            if (hasTarget)
            {
                GemChunkCoordinate target = VerticalSliceMachineLayout.GetPlayerTargetCoordinate(_simulation.CurrentChamber, targetWorldPosition);
                Tools.SetTubeLanceTarget(VerticalSliceMachineLayout.LocalPlayerIndex, target);
            }

            Tools.SetTubeLanceExtractionHeld(
                VerticalSliceMachineLayout.LocalPlayerIndex,
                extractionHeld && hasTarget && IsTubeLanceConnected);
        }

        public GemCountSet GetMachinePayloadComposition()
        {
            var counts = new GemCountSet();
            PlayableGemConversion.AddGemStacks(counts, Machines.GetTotalQueuedPayloadComposition());
            PlayableGemConversion.AddGemStacks(counts, Tools.GetTotalQueuedPayloadComposition());
            return counts;
        }

        public ulong GetMachinePayloadGemCount()
        {
            return GetMachinePayloadComposition().Total;
        }

        public void CaptureSaveJson(out string machineAutomationJson, out string machineToolAutomationJson)
        {
            ThrowIfDisposed();
            machineAutomationJson = Machines.CaptureSaveSection(_saveSerializer);
            machineToolAutomationJson = Tools.CaptureSaveSection(_saveSerializer);
        }

        public void RestoreFromSave(string? machineAutomationJson, string? machineToolAutomationJson)
        {
            ThrowIfDisposed();
            string machineRollback = Machines.CaptureSaveSection(_saveSerializer);
            string toolRollback = Tools.CaptureSaveSection(_saveSerializer);
            try
            {
                if (!string.IsNullOrEmpty(machineAutomationJson))
                {
                    Machines.RestoreSaveSection(machineAutomationJson, MachineSaveVersion, _saveSerializer);
                }

                if (!string.IsNullOrEmpty(machineToolAutomationJson))
                {
                    Tools.RestoreSaveSection(machineToolAutomationJson, MachineSaveVersion, _saveSerializer);
                }

                ValidateExactConservation();
            }
            catch
            {
                Machines.RestoreSaveSection(machineRollback, MachineSaveVersion, _saveSerializer);
                Tools.RestoreSaveSection(toolRollback, MachineSaveVersion, _saveSerializer);
                throw;
            }
        }

        /// <summary>
        /// Verifies the exact accounting invariant for every gem type: original vault count equals vault remaining +
        /// player bag + machine cargo/in transit + fenced. This is a validation hook, not a correction mechanism.
        /// </summary>
        public void ValidateExactConservation()
        {
            GemCountSet machinePayload = GetMachinePayloadComposition();
            for (int i = 0; i < PlayableGemCatalog.GemTypeCount; i++)
            {
                var type = (GemTypeId)i;
                PlayableGemDefinition definition = PlayableGemCatalog.Get(type);
                ulong accounted =
                    _simulation.Vault.Remaining(definition.Chamber, type) +
                    _simulation.Economy.BagCounts[type] +
                    machinePayload[type] +
                    _simulation.Economy.FencedCounts[type];
                if (accounted != definition.Count)
                {
                    throw new InvalidOperationException(
                        $"Machine conservation violation for {definition.DisplayName}: expected {definition.Count}, accounted {accounted} " +
                        $"(vault {_simulation.Vault.Remaining(definition.Chamber, type)}, bag {_simulation.Economy.BagCounts[type]}, " +
                        $"machine {machinePayload[type]}, fenced {_simulation.Economy.FencedCounts[type]}).");
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _ledgerAdapter.Excavated -= HandleLedgerExcavated;
            Tools.Shutdown();
            Machines.Shutdown();
            _events.Clear();
        }

        private void HandleLedgerExcavated(GemExcavationRequest request, GemExcavationResult result)
        {
            PlayableChamberId chamber;
            if (result.ExtractedTotal <= 0L || !VerticalSliceMachineLayout.TryToPlayableChamber(request.Center.Chamber, out chamber))
            {
                return;
            }

            Vector3 worldPosition = VerticalSliceMachineLayout.GetExtractionTargetWorldPosition(request.Center, request.SourceKind);
            MachineExtractionOccurred?.Invoke(new MachineExtractionVisual(worldPosition, request.Radius, (ulong)result.ExtractedTotal, chamber));
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(PlayableMachineAutomationBridge));
            }
        }
    }
}
