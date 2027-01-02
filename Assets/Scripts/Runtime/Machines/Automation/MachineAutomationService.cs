#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;

namespace StealEveryGem.Machines.Automation
{
    /// <summary>
    /// Deterministic machine and logistics coordinator. It owns operational state and exact aggregate payloads;
    /// rendering, audio, player movement, and shop price rules integrate through events and lane interfaces.
    /// </summary>
    public sealed partial class MachineAutomationService :
        IMachineAutomationService,
        IMachineUpgradeService,
        ITubePortLogistics,
        ITransportDroneFleet,
        IPhantomCrewControl,
        IIntakeBellSwitchboard,
        IFloorChuteSluiceBoard,
        IRepairLogisticsService,
        ITeleportButtonService,
        ISaveSectionSource,
        IInitializableService,
        IFixedTickableService,
        IShutdownService
    {
        private readonly VaultComplexDefinition _vaultComplex;
        private readonly ToolCatalog _toolCatalog;
        private readonly Dictionary<MachineInstanceId, MachineRuntimeState> _statesById;
        private readonly List<MachineRuntimeState> _orderedStates;
        private readonly ToolId[] _activeTools;
        private readonly PlayerFocus[] _crewFocuses;
        private readonly double[] _phantomUncappedRates = new double[GameplayConstraints.MaxPlayers];
        private readonly double[] _phantomRateCaps = new double[GameplayConstraints.MaxPlayers];
        private readonly EventSubscription[] _subscriptions = new EventSubscription[1];

        private IEventBus? _events;
        private IGameClock? _clock;
        private IGemLedger? _ledger;
        private IInventoryService? _inventory;
        private IEconomyService? _economy;
        private IMachineExcavationTargetResolver? _targetResolver;
        private IMachineWorldAnchorResolver? _worldAnchors;
        private bool _dependenciesInitialized;

        public MachineAutomationService(GameCatalogSet catalogs)
        {
            if (catalogs == null)
            {
                throw new ArgumentNullException(nameof(catalogs));
            }

            _vaultComplex = catalogs.VaultComplex;
            _toolCatalog = catalogs.Tools;
            _statesById = new Dictionary<MachineInstanceId, MachineRuntimeState>();
            _orderedStates = new List<MachineRuntimeState>();
            _activeTools = new ToolId[GameplayConstraints.MaxPlayers];
            _crewFocuses = new PlayerFocus[GameplayConstraints.MaxPlayers];
            for (int i = 0; i < GameplayConstraints.MaxPlayers; i++)
            {
                _activeTools[i] = ToolId.BareHands;
                _crewFocuses[i] = new PlayerFocus();
            }

            BuildMachineTopology();
        }

        public int MachineCount => _orderedStates.Count;

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            _clock = context.Clock;
            if (context.Services.TryResolve(out IGemLedger ledger))
            {
                _ledger = ledger;
            }
            if (context.Services.TryResolve(out IInventoryService inventory))
            {
                _inventory = inventory;
            }
            if (context.Services.TryResolve(out IEconomyService economy))
            {
                _economy = economy;
            }
            if (context.Services.TryResolve(out IMachineExcavationTargetResolver targetResolver))
            {
                _targetResolver = targetResolver;
            }
            if (context.Services.TryResolve(out IMachineWorldAnchorResolver worldAnchors))
            {
                _worldAnchors = worldAnchors;
            }
            _subscriptions[0] = context.Events.Subscribe<ActiveToolChangedEvent>(OnActiveToolChanged);
            _dependenciesInitialized = true;
        }

        public void FixedTick(FixedSimulationStep step)
        {
            if (!_dependenciesInitialized)
            {
                return;
            }

            ProcessPhantomCrew(step);
            ProcessAutonomousExtractors(step);
            ProcessTubePorts(step);
            ProcessTransportDrones(step);
            ProcessCargoLift(step);
        }

        public void Shutdown()
        {
            for (int i = 0; i < _subscriptions.Length; i++)
            {
                _subscriptions[i].Dispose();
            }
        }

        public bool TryGetState(MachineInstanceId id, out MachineStateSnapshot snapshot)
        {
            MachineRuntimeState? state;
            if (_statesById.TryGetValue(id, out state))
            {
                snapshot = state.CreateSnapshot(GetNominalGemsPerSecond(state));
                return true;
            }

            snapshot = null!;
            return false;
        }

        public IReadOnlyList<MachineStateSnapshot> GetStates(MachineKind kind)
        {
            var result = new List<MachineStateSnapshot>();
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState state = _orderedStates[i];
                if (state.Id.Kind == kind)
                {
                    result.Add(state.CreateSnapshot(GetNominalGemsPerSecond(state)));
                }
            }

            return result;
        }

        /// <summary>
        /// Exact aggregate composition currently owned by machine cargo, hoppers, and in-flight batches.
        /// Integration lanes use this for conservation validation; it is never a per-gem object model.
        /// </summary>
        public GemStack[] GetTotalQueuedPayloadComposition()
        {
            var total = new GemPayload();
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                MachineRuntimeState state = _orderedStates[i];
                total.AddRange(state.Hopper.Stacks);
                total.AddRange(state.Cargo.Stacks);
                for (int batchIndex = 0; batchIndex < state.PayloadBatches.Count; batchIndex++)
                {
                    total.AddRange(state.PayloadBatches[batchIndex].Stacks);
                }
            }

            return total.ToArray();
        }

        public MachineAutomationSnapshot CaptureState()
        {
            var snapshots = new MachineStateSnapshot[_orderedStates.Count];
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                snapshots[i] = _orderedStates[i].CreateSnapshot(GetNominalGemsPerSecond(_orderedStates[i]));
            }

            return new MachineAutomationSnapshot { Machines = snapshots };
        }

        public void RestoreState(MachineAutomationSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ResetAllMachines();
            MachineStateSnapshot[] machines = snapshot.Machines ?? Array.Empty<MachineStateSnapshot>();
            var seen = new HashSet<MachineInstanceId>();
            for (int i = 0; i < machines.Length; i++)
            {
                MachineStateSnapshot source = machines[i];
                if (source == null)
                {
                    throw new ArgumentException("Machine snapshot contains a null entry.", nameof(snapshot));
                }

                MachineRuntimeState? state;
                if (!_statesById.TryGetValue(source.Id, out state))
                {
                    throw new ArgumentException("Machine snapshot contains unknown machine " + source.Id + ".", nameof(snapshot));
                }

                if (!seen.Add(source.Id))
                {
                    throw new ArgumentException("Machine snapshot contains duplicate machine " + source.Id + ".", nameof(snapshot));
                }

                state.OperationalState = source.OperationalState;
                state.UpgradeLevel = Math.Max(0, Math.Min(MachineAutomationTuning.GetMaximumUpgradeLevel(source.Id.Kind), source.UpgradeLevel));
                state.AssignedPlayerIndex = IsValidPlayerIndex(source.AssignedPlayerIndex) ? source.AssignedPlayerIndex : -1;
            }
        }

        internal bool TryGetRuntimeState(MachineInstanceId id, out MachineRuntimeState state)
        {
            MachineRuntimeState? found;
            if (_statesById.TryGetValue(id, out found))
            {
                state = found;
                return true;
            }

            state = null!;
            return false;
        }

        internal static bool IsValidPlayerIndex(int playerIndex)
        {
            return playerIndex >= 0 && playerIndex < GameplayConstraints.MaxPlayers;
        }

        internal long CurrentTickIndex => _clock != null ? _clock.TickIndex : 0L;

        internal bool IsMachineReady(MachineRuntimeState state)
        {
            return state.OperationalState == MachineOperationalState.Idle ||
                   state.OperationalState == MachineOperationalState.Active ||
                   state.OperationalState == MachineOperationalState.Repaired;
        }

        internal void SetOperationalState(MachineRuntimeState state, MachineOperationalState next)
        {
            if (state.OperationalState == next)
            {
                return;
            }

            MachineStateSnapshot before = state.CreateSnapshot(GetNominalGemsPerSecond(state));
            state.OperationalState = next;
            MachineStateSnapshot after = state.CreateSnapshot(GetNominalGemsPerSecond(state));
            _events?.Publish(new MachineStateChangedEvent(before, after));
        }

        internal void PublishPayloadQueued(MachineRuntimeState state, GemPayload payload)
        {
            if (_events == null || payload.IsEmpty)
            {
                return;
            }

            _events.Publish(new MachinePayloadQueuedEvent(state.Id, payload.ToArray(), CurrentTickIndex));
        }

        private void BuildMachineTopology()
        {
            for (int i = 0; i < MachineAutomationTuning.TubePortCount; i++)
            {
                AddState(MachineAutomationTuning.CreateTubePortId(i), i == 0 ? MachineOperationalState.Idle : MachineOperationalState.Locked);
            }

            for (int i = 0; i < _vaultComplex.IntakeBellCount; i++)
            {
                AddState(MachineAutomationTuning.CreateIntakeBellId(i), MachineOperationalState.Locked);
            }

            for (int i = 0; i < _vaultComplex.FloorChuteCount; i++)
            {
                AddState(MachineAutomationTuning.CreateFloorChuteId(i), MachineOperationalState.Locked);
            }

            for (int i = 0; i < _vaultComplex.TransportDroneCount; i++)
            {
                AddState(MachineAutomationTuning.CreateTransportDroneId(i), MachineOperationalState.Locked);
            }

            for (int i = 0; i < _vaultComplex.PhantomCount; i++)
            {
                AddState(MachineAutomationTuning.CreatePhantomId(i), MachineOperationalState.Locked);
            }

            for (int i = 0; i < _vaultComplex.FloorFenceCount; i++)
            {
                AddState(MachineAutomationTuning.CreateFloorFenceId(i), MachineOperationalState.Broken);
            }

            AddState(MachineAutomationTuning.CreateCargoLiftId(), MachineOperationalState.Broken);

            AddTeleportButtons(ChamberId.Vault);
            AddTeleportButtons(ChamberId.Strongroom);
            AddTeleportButtons(ChamberId.Hoard);
        }

        private void AddTeleportButtons(ChamberId chamber)
        {
            for (int i = 0; i < MachineAutomationTuning.TeleportButtonsPerChamber; i++)
            {
                AddState(MachineAutomationTuning.CreateTeleportButtonId(chamber, i), MachineOperationalState.Idle);
            }
        }

        private void AddState(MachineInstanceId id, MachineOperationalState initialState)
        {
            var state = new MachineRuntimeState(id, initialState);
            _statesById.Add(id, state);
            _orderedStates.Add(state);
        }

        private void ResetAllMachines()
        {
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                ResetMachine(_orderedStates[i]);
            }
        }

        private static void ResetMachine(MachineRuntimeState state)
        {
            state.OperationalState = state.InitialState;
            state.UpgradeLevel = 0;
            state.AssignedPlayerIndex = -1;
            state.IsOpen = false;
            state.DispatchRequested = false;
            state.ClearTransientWork();
            state.Hopper.Clear();
            state.Cargo.Clear();
            state.PayloadBatches.Clear();
            state.PayloadBatchOwners.Clear();
            state.LifetimeExtractedGemCount = 0L;
            state.LifetimeDeliveredGemCount = 0L;
        }

        private float GetNominalGemsPerSecond(MachineRuntimeState state)
        {
            switch (state.Id.Kind)
            {
                case MachineKind.IntakeBell:
                    return (float)MachineAutomationTuning.GetIntakeBellRate(state.Id.Index, state.UpgradeLevel);
                case MachineKind.FloorChute:
                    return (float)MachineAutomationTuning.GetFloorChuteRate(state.UpgradeLevel);
                case MachineKind.Phantom:
                    return (float)(MachineAutomationTuning.GetPhantomEfficiency(state.UpgradeLevel) * 100.0);
                case MachineKind.TransportDrone:
                    return 0.0f;
                default:
                    return 0.0f;
            }
        }

        private void OnActiveToolChanged(ActiveToolChangedEvent eventData)
        {
            SetPlayerActiveTool(eventData.PlayerIndex, eventData.ActiveTool);
        }

        private bool TryResolveMachineTarget(MachineInstanceId machine, out GemChunkCoordinate center, out float radius)
        {
            if (_targetResolver != null && _targetResolver.TryResolveMachineTarget(machine, out center, out radius))
            {
                return radius >= 0.0f && !float.IsNaN(radius) && !float.IsInfinity(radius);
            }

            switch (machine.Kind)
            {
                case MachineKind.IntakeBell:
                    center = new GemChunkCoordinate(
                        ChamberId.Strongroom,
                        machine.Index % MachineAutomationTuning.IntakeBellGridWidth,
                        0,
                        machine.Index / MachineAutomationTuning.IntakeBellGridWidth);
                    radius = 2.0f;
                    return true;
                case MachineKind.FloorChute:
                    center = new GemChunkCoordinate(
                        ChamberId.Hoard,
                        machine.Index % MachineAutomationTuning.FloorChuteRowWidth,
                        0,
                        machine.Index / MachineAutomationTuning.FloorChuteRowWidth);
                    radius = 2.5f;
                    return true;
                default:
                    center = new GemChunkCoordinate(machine.Chamber == ChamberId.None ? ChamberId.Vault : machine.Chamber, 0, 0, 0);
                    radius = 1.0f;
                    return machine.Chamber != ChamberId.None;
            }
        }

        private sealed class PlayerFocus
        {
            public bool HasFocus;
            public GemChunkCoordinate Coordinate;
            public float Radius;
        }
    }
}
