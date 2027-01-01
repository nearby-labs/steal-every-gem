#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Save;

namespace StealEveryGem.Progression.Services
{
    /// <summary>
    /// Event-driven implementation of the complete 38-achievement book. Achievement rules consume authoritative
    /// simulation/integration events only; presentation layers query immutable snapshots.
    /// </summary>
    public sealed class AchievementBookService : IProgressionAchievementService, IInitializableService, IDisposable
    {
        private sealed class State
        {
            public AchievementDefinition Definition = null!;
            public bool IsUnlocked;
            public long Progress;
            public long UnlockedAtTick = -1L;
        }

        private readonly IEventBus _eventBus;
        private readonly IGameClock _clock;
        private readonly List<EventSubscription> _subscriptions = new List<EventSubscription>();
        private readonly List<AchievementDefinition> _definitions = new List<AchievementDefinition>();
        private readonly IReadOnlyList<RareGemDefinition> _rareDefinitions;
        private readonly Dictionary<string, State> _states = new Dictionary<string, State>(StringComparer.Ordinal);
        private readonly Dictionary<MachineInstanceId, MachineStateSnapshot> _machineStates = new Dictionary<MachineInstanceId, MachineStateSnapshot>();
        private readonly List<AchievementSnapshot> _allSnapshots = new List<AchievementSnapshot>();
        private long _grossSaleCents;
        private long _geodesCracked;
        private int _rareGemMask;
        private int _openChuteRowMask;
        private int _activePlayerCount = 1;
        private bool _hoardCleared;

        public AchievementBookService(IReadOnlyList<AchievementDefinition> definitions, IReadOnlyList<RareGemDefinition> rareDefinitions, IEventBus eventBus, IGameClock clock)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            _rareDefinitions = rareDefinitions ?? throw new ArgumentNullException(nameof(rareDefinitions));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _definitions.AddRange(definitions);
            _definitions.Sort((a, b) =>
            {
                int sort = a.SortOrder.CompareTo(b.SortOrder);
                return sort != 0 ? sort : string.CompareOrdinal(a.AchievementId, b.AchievementId);
            });

            for (int i = 0; i < _definitions.Count; i++)
            {
                AchievementDefinition definition = _definitions[i];
                if (_states.ContainsKey(definition.AchievementId))
                {
                    throw new InvalidOperationException("Duplicate achievement id '" + definition.AchievementId + "'.");
                }

                _states.Add(definition.AchievementId, new State { Definition = definition });
            }
        }

        public IReadOnlyList<AchievementDefinition> Definitions => _definitions;

        public void Initialize(GameRuntimeContext context)
        {
            _subscriptions.Add(_eventBus.Subscribe<GemsFencedEvent>(OnGemsFenced));
            _subscriptions.Add(_eventBus.Subscribe<GemLayerExposedEvent>(OnLayerExposed));
            _subscriptions.Add(_eventBus.Subscribe<PurchaseCompletedEvent>(OnPurchaseCompleted));
            _subscriptions.Add(_eventBus.Subscribe<ProgressionSystemUnlockedEvent>(OnSystemUnlocked));
            _subscriptions.Add(_eventBus.Subscribe<FacetCutDetailedEvent>(OnFacetCut));
            _subscriptions.Add(_eventBus.Subscribe<FacetCutCompletedEvent>(OnFoundationFacetCut));
            _subscriptions.Add(_eventBus.Subscribe<VaultFacetBoardCompletedEvent>(OnVaultBoardCompleted));
            _subscriptions.Add(_eventBus.Subscribe<CriticalGrabPerformedEvent>(OnCriticalGrab));
            _subscriptions.Add(_eventBus.Subscribe<RemoteSnatchPerformedEvent>(OnRemoteSnatch));
            _subscriptions.Add(_eventBus.Subscribe<RareGemCollectedEvent>(OnRareGemCollected));
            _subscriptions.Add(_eventBus.Subscribe<MachineStateChangedEvent>(OnMachineStateChanged));
            _subscriptions.Add(_eventBus.Subscribe<FloorChuteRowOpenedEvent>(OnFloorChuteRowOpened));
            _subscriptions.Add(_eventBus.Subscribe<HatchDescentPerformedEvent>(OnHatchDescended));
            _subscriptions.Add(_eventBus.Subscribe<ChamberProgressionCompletedEvent>(OnChamberCompleted));
            _subscriptions.Add(_eventBus.Subscribe<GeodeCrackedEvent>(OnGeodeCracked));
            _subscriptions.Add(_eventBus.Subscribe<PlayerCrewPresenceChangedEvent>(OnPlayerPresence));
        }

        public bool IsUnlocked(string achievementId)
        {
            return achievementId != null && _states.TryGetValue(achievementId, out State? state) && state.IsUnlocked;
        }

        public bool TryGetAchievement(string achievementId, out AchievementSnapshot snapshot)
        {
            if (achievementId != null && _states.TryGetValue(achievementId, out State? state))
            {
                snapshot = CopySnapshot(state);
                return true;
            }

            snapshot = null!;
            return false;
        }

        public IReadOnlyList<AchievementSnapshot> GetAll()
        {
            _allSnapshots.Clear();
            for (int i = 0; i < _definitions.Count; i++)
            {
                _allSnapshots.Add(CopySnapshot(_states[_definitions[i].AchievementId]));
            }

            return _allSnapshots;
        }

        public bool TryGetDefinition(string achievementId, out AchievementDefinition definition)
        {
            if (achievementId != null && _states.TryGetValue(achievementId, out State? state))
            {
                definition = state.Definition;
                return true;
            }

            definition = null!;
            return false;
        }

        public AchievementBookSnapshot CaptureState()
        {
            var entries = new AchievementSnapshot[_definitions.Count];
            for (int i = 0; i < _definitions.Count; i++)
            {
                entries[i] = CopySnapshot(_states[_definitions[i].AchievementId]);
            }

            return new AchievementBookSnapshot { Achievements = entries };
        }

        public void RestoreState(AchievementBookSnapshot snapshot)
        {
            ResetRuntime();
            if (snapshot?.Achievements == null)
            {
                return;
            }

            for (int i = 0; i < snapshot.Achievements.Length; i++)
            {
                AchievementSnapshot restored = snapshot.Achievements[i];
                if (restored == null || !_states.TryGetValue(restored.AchievementId, out State? state))
                {
                    continue;
                }

                state.IsUnlocked = restored.IsUnlocked;
                state.Progress = Math.Max(0L, Math.Min(restored.Progress, state.Definition.TargetProgress));
                state.UnlockedAtTick = restored.UnlockedAtTick;
                if (state.IsUnlocked)
                {
                    state.Progress = state.Definition.TargetProgress;
                }
            }
        }

        public AchievementBookSaveDto CaptureDetailedState()
        {
            var entries = new AchievementProgressSaveState[_definitions.Count];
            for (int i = 0; i < _definitions.Count; i++)
            {
                State state = _states[_definitions[i].AchievementId];
                entries[i] = new AchievementProgressSaveState
                {
                    AchievementId = state.Definition.AchievementId,
                    IsUnlocked = state.IsUnlocked,
                    Progress = state.Progress,
                    UnlockedAtTick = state.UnlockedAtTick
                };
            }

            var machineKeys = new List<MachineInstanceId>(_machineStates.Keys);
            machineKeys.Sort((a, b) =>
            {
                int kind = a.Kind.CompareTo(b.Kind);
                if (kind != 0) return kind;
                int chamber = a.Chamber.CompareTo(b.Chamber);
                return chamber != 0 ? chamber : a.Index.CompareTo(b.Index);
            });
            var machines = new AchievementMachineSaveState[machineKeys.Count];
            for (int i = 0; i < machineKeys.Count; i++)
            {
                MachineStateSnapshot machine = _machineStates[machineKeys[i]];
                machines[i] = new AchievementMachineSaveState
                {
                    Id = machine.Id,
                    OperationalState = machine.OperationalState,
                    UpgradeLevel = machine.UpgradeLevel
                };
            }

            return new AchievementBookSaveDto
            {
                Achievements = entries,
                GrossSaleCents = _grossSaleCents,
                GeodesCracked = _geodesCracked,
                RareGemMask = _rareGemMask,
                OpenChuteRowMask = _openChuteRowMask,
                ActivePlayerCount = _activePlayerCount,
                MachineStates = machines
            };
        }

        public void RestoreDetailedState(AchievementBookSaveDto snapshot)
        {
            ResetRuntime();
            if (snapshot == null)
            {
                return;
            }

            if (snapshot.Achievements != null)
            {
                for (int i = 0; i < snapshot.Achievements.Length; i++)
                {
                    AchievementProgressSaveState restored = snapshot.Achievements[i];
                    if (restored == null || !_states.TryGetValue(restored.AchievementId, out State? state))
                    {
                        continue;
                    }

                    state.IsUnlocked = restored.IsUnlocked;
                    state.Progress = Math.Max(0L, Math.Min(restored.Progress, state.Definition.TargetProgress));
                    state.UnlockedAtTick = restored.UnlockedAtTick;
                    if (state.IsUnlocked)
                    {
                        state.Progress = state.Definition.TargetProgress;
                    }
                }
            }

            _grossSaleCents = Math.Max(0L, snapshot.GrossSaleCents);
            _geodesCracked = Math.Max(0L, snapshot.GeodesCracked);
            _rareGemMask = snapshot.RareGemMask;
            _openChuteRowMask = snapshot.OpenChuteRowMask;
            _activePlayerCount = Math.Max(1, snapshot.ActivePlayerCount);
            _hoardCleared = IsUnlocked(ProgressionAchievementContent.HoardClear) || IsUnlocked(ProgressionAchievementContent.FullClear);
            if (snapshot.MachineStates != null)
            {
                for (int i = 0; i < snapshot.MachineStates.Length; i++)
                {
                    AchievementMachineSaveState machine = snapshot.MachineStates[i];
                    if (machine == null)
                    {
                        continue;
                    }

                    _machineStates[machine.Id] = new MachineStateSnapshot
                    {
                        Id = machine.Id,
                        OperationalState = machine.OperationalState,
                        UpgradeLevel = machine.UpgradeLevel
                    };
                }
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions.Clear();
        }

        private void ResetRuntime()
        {
            foreach (KeyValuePair<string, State> pair in _states)
            {
                pair.Value.IsUnlocked = false;
                pair.Value.Progress = 0L;
                pair.Value.UnlockedAtTick = -1L;
            }

            _machineStates.Clear();
            _grossSaleCents = 0L;
            _geodesCracked = 0L;
            _rareGemMask = 0;
            _openChuteRowMask = 0;
            _activePlayerCount = 1;
            _hoardCleared = false;
        }

        private void OnGemsFenced(GemsFencedEvent e)
        {
            if (e.Result == null || !e.Result.Completed || e.Result.Quote == null)
            {
                return;
            }

            Unlock(ProgressionAchievementContent.FirstSale);
            _grossSaleCents = checked(_grossSaleCents + Math.Max(0L, e.Result.Quote.TotalCents));
            SetProgress(ProgressionAchievementContent.MillionGross, _grossSaleCents);
            if (_activePlayerCount >= 4)
            {
                Unlock(ProgressionAchievementContent.CoopFourSale);
            }
        }

        private void OnLayerExposed(GemLayerExposedEvent e)
        {
            if (e.Chamber != ChamberId.Vault)
            {
                return;
            }

            switch (e.LayerIndex)
            {
                case 1: Unlock(ProgressionAchievementContent.StratumGreen); break;
                case 2: Unlock(ProgressionAchievementContent.StratumViolet); break;
                case 3: Unlock(ProgressionAchievementContent.StratumRed); break;
                case 4: Unlock(ProgressionAchievementContent.StratumWhite); break;
            }
        }

        private void OnPurchaseCompleted(PurchaseCompletedEvent e)
        {
            if (!e.Result.Completed || !ProgressionPurchaseClassifier.TryClassify(e.Result.OfferId, out ProgressionPurchaseKey key))
            {
                return;
            }

            ApplyPurchaseKey(key.CanonicalKey);
        }

        private void OnSystemUnlocked(ProgressionSystemUnlockedEvent e)
        {
            ApplyPurchaseKey(e.SystemKey);
        }

        private void ApplyPurchaseKey(string canonicalKey)
        {
            switch (ObjectiveProgressionTracker.NormalizeMeasureKey(canonicalKey))
            {
                case "tool.bucket": Unlock(ProgressionAchievementContent.ToolScoop); break;
                case "tool.suitcase": Unlock(ProgressionAchievementContent.ToolCase); break;
                case "tool.gemvac": Unlock(ProgressionAchievementContent.ToolVac); break;
                case "tool.backpackvac": Unlock(ProgressionAchievementContent.ToolBackVac); break;
                case "tool.cargonet": Unlock(ProgressionAchievementContent.ToolNet); break;
                case "tool.netlauncher": Unlock(ProgressionAchievementContent.ToolLauncher); break;
                case "tool.tubelance": Unlock(ProgressionAchievementContent.ToolLance); break;
                case "tool.laserpointer": Unlock(ProgressionAchievementContent.ToolPointer); break;
                case "upgrade.swarm.4": Unlock(ProgressionAchievementContent.SwarmMax); break;
            }
        }

        private void OnFacetCut(FacetCutDetailedEvent e)
        {
            Unlock(ProgressionAchievementContent.FirstFacet);
        }

        private void OnFoundationFacetCut(FacetCutCompletedEvent e)
        {
            if (e.StoneComplete)
            {
                Unlock(ProgressionAchievementContent.OneStone);
            }
        }

        private void OnVaultBoardCompleted(VaultFacetBoardCompletedEvent e)
        {
            Unlock(ProgressionAchievementContent.VaultBoard, e.CompletionTick);
        }

        private void OnCriticalGrab(CriticalGrabPerformedEvent e)
        {
            Unlock(ProgressionAchievementContent.FirstCritical);
        }

        private void OnRemoteSnatch(RemoteSnatchPerformedEvent e)
        {
            Unlock(ProgressionAchievementContent.FirstSnatch);
        }

        private void OnRareGemCollected(RareGemCollectedEvent e)
        {
            int caseIndex = ResolveRareCaseIndex(e.RareGemId);
            if (caseIndex >= 0 && caseIndex < 31)
            {
                _rareGemMask |= 1 << caseIndex;
            }

            int count = CountBits(_rareGemMask);
            SetProgress(ProgressionAchievementContent.AllRares, count);
            if (count > 0)
            {
                Unlock(ProgressionAchievementContent.FirstRare);
            }
        }

        private void OnMachineStateChanged(MachineStateChangedEvent e)
        {
            if (e.After == null)
            {
                return;
            }

            _machineStates[e.After.Id] = e.After;
            EvaluateMachineAchievements();
        }

        private void OnFloorChuteRowOpened(FloorChuteRowOpenedEvent e)
        {
            if (e.RowIndex >= 0 && e.RowIndex < 31 && e.OpenChuteCount >= e.TotalChutesInRow && e.TotalChutesInRow > 0)
            {
                _openChuteRowMask |= 1 << e.RowIndex;
            }

            EvaluateChuteRows();
        }

        private void OnHatchDescended(HatchDescentPerformedEvent e)
        {
            if (e.DestinationChamber == ChamberId.Strongroom)
            {
                Unlock(ProgressionAchievementContent.StrongroomEnter, e.TickIndex);
            }
            else if (e.DestinationChamber == ChamberId.Hoard)
            {
                Unlock(ProgressionAchievementContent.HoardEnter, e.TickIndex);
            }
        }

        private void OnChamberCompleted(ChamberProgressionCompletedEvent e)
        {
            switch (e.Chamber)
            {
                case ChamberId.Vault:
                    Unlock(ProgressionAchievementContent.VaultClear, e.CompletionTick);
                    if (e.RunElapsedSeconds <= 75.0 * 60.0)
                    {
                        Unlock(ProgressionAchievementContent.VaultSpeed, e.CompletionTick);
                    }
                    break;
                case ChamberId.Strongroom:
                    Unlock(ProgressionAchievementContent.StrongroomClear, e.CompletionTick);
                    break;
                case ChamberId.Hoard:
                    Unlock(ProgressionAchievementContent.HoardClear, e.CompletionTick);
                    Unlock(ProgressionAchievementContent.FullClear, e.CompletionTick);
                    _hoardCleared = true;
                    break;
            }

            if (e.ActivePlayerCount >= 2 || CountBits(e.ContributionPlayerMask) >= 2)
            {
                Unlock(ProgressionAchievementContent.CoopChamber, e.CompletionTick);
                if (_hoardCleared)
                {
                    Unlock(ProgressionAchievementContent.CoopFullClear, e.CompletionTick);
                }
            }
        }

        private void OnGeodeCracked(GeodeCrackedEvent e)
        {
            _geodesCracked = Math.Max(_geodesCracked + 1L, e.TotalGeodesCracked);
            if (_geodesCracked > 0L)
            {
                Unlock(ProgressionAchievementContent.FirstGeode);
            }

            SetProgress(ProgressionAchievementContent.Geodes100, _geodesCracked);
        }

        private void OnPlayerPresence(PlayerCrewPresenceChangedEvent e)
        {
            _activePlayerCount = Math.Max(1, e.ActivePlayerCount);
        }

        private void EvaluateMachineAchievements()
        {
            int activePhantoms = 0;
            int activeDrones = 0;
            int operationalBells = 0;
            int repairedLogistics = 0;
            foreach (KeyValuePair<MachineInstanceId, MachineStateSnapshot> pair in _machineStates)
            {
                MachineStateSnapshot machine = pair.Value;
                bool operational = IsOperational(machine.OperationalState);
                bool active = machine.OperationalState == MachineOperationalState.Active;
                if (active && machine.Id.Kind == MachineKind.Phantom)
                {
                    activePhantoms++;
                }

                if (active && machine.Id.Kind == MachineKind.TransportDrone)
                {
                    activeDrones++;
                }

                if (operational && machine.Id.Kind == MachineKind.IntakeBell && machine.Id.Chamber == ChamberId.Strongroom)
                {
                    operationalBells++;
                }

                if (operational && machine.Id.Chamber == ChamberId.Vault && machine.Id.Kind == MachineKind.FloorFence && machine.Id.Index >= 0 && machine.Id.Index < 4)
                {
                    repairedLogistics++;
                }

                if (operational && machine.Id.Chamber == ChamberId.Vault && machine.Id.Kind == MachineKind.CargoLift)
                {
                    repairedLogistics++;
                }
            }

            int fullShiftProgress = Math.Min(6, activePhantoms) + Math.Min(6, activeDrones);
            SetProgress(ProgressionAchievementContent.FullShift, fullShiftProgress);
            if (activePhantoms >= 6 && activeDrones >= 6)
            {
                Unlock(ProgressionAchievementContent.FullShift);
            }

            SetProgress(ProgressionAchievementContent.AllBells, operationalBells);
            SetProgress(ProgressionAchievementContent.RepairsComplete, Math.Min(5, repairedLogistics));
            InferChuteRowsFromMachineStates();
        }

        private void InferChuteRowsFromMachineStates()
        {
            // Fallback inference assumes four chutes per row for machine indices 0..31. The preferred authoritative
            // path is FloorChuteRowOpenedEvent because the machines lane owns actual row grouping.
            for (int row = 0; row < 8; row++)
            {
                int open = 0;
                for (int lane = 0; lane < 4; lane++)
                {
                    var id = new MachineInstanceId(MachineKind.FloorChute, ChamberId.Hoard, row * 4 + lane);
                    if (_machineStates.TryGetValue(id, out MachineStateSnapshot? machine) && IsOperational(machine.OperationalState))
                    {
                        open++;
                    }
                }

                if (open >= 4)
                {
                    _openChuteRowMask |= 1 << row;
                }
            }

            EvaluateChuteRows();
        }

        private void EvaluateChuteRows()
        {
            int rows = Math.Min(8, CountBits(_openChuteRowMask & 0xFF));
            SetProgress(ProgressionAchievementContent.AllChuteRows, rows);
        }

        private int ResolveRareCaseIndex(string rareGemId)
        {
            // Content ids are stable and case indices are contiguous; deriving from injected content avoids
            // coupling the achievement service to the mutable rare tracker.
            for (int i = 0; i < _rareDefinitions.Count; i++)
            {
                if (string.Equals(_rareDefinitions[i].RareGemId, rareGemId, StringComparison.Ordinal))
                {
                    return _rareDefinitions[i].DisplayCaseIndex;
                }
            }

            return -1;
        }

        private void Unlock(string achievementId)
        {
            Unlock(achievementId, _clock.TickIndex);
        }

        private void Unlock(string achievementId, long tickIndex)
        {
            SetProgress(achievementId, long.MaxValue, tickIndex);
        }

        private void SetProgress(string achievementId, long progress)
        {
            SetProgress(achievementId, progress, _clock.TickIndex);
        }

        private void SetProgress(string achievementId, long progress, long tickIndex)
        {
            if (!_states.TryGetValue(achievementId, out State? state) || state.IsUnlocked)
            {
                return;
            }

            state.Progress = Math.Max(state.Progress, Math.Min(progress, state.Definition.TargetProgress));
            if (state.Progress < state.Definition.TargetProgress)
            {
                return;
            }

            state.IsUnlocked = true;
            state.UnlockedAtTick = tickIndex;
            state.Progress = state.Definition.TargetProgress;
            _eventBus.Publish(new AchievementUnlockedEvent(CopySnapshot(state)));
        }

        private AchievementSnapshot CopySnapshot(State state)
        {
            return new AchievementSnapshot
            {
                AchievementId = state.Definition.AchievementId,
                IsUnlocked = state.IsUnlocked,
                Progress = state.Progress,
                TargetProgress = state.Definition.TargetProgress,
                UnlockedAtTick = state.UnlockedAtTick
            };
        }

        private static bool IsOperational(MachineOperationalState state)
        {
            return state == MachineOperationalState.Repaired || state == MachineOperationalState.Idle || state == MachineOperationalState.Active;
        }

        private static int CountBits(int mask)
        {
            unchecked
            {
                int count = 0;
                uint value = (uint)mask;
                while (value != 0U)
                {
                    value &= value - 1U;
                    count++;
                }

                return count;
            }
        }
    }
}
