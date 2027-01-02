#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Save;

namespace StealEveryGem.Progression.Services
{
    /// <summary>
    /// Authoritative progression facade. Small deterministic trackers own individual rule sets; this service orders
    /// cross-system consequences and publishes integration events exactly once.
    /// </summary>
    public sealed class ProgressionRuntimeService :
        IProgressionService,
        IObjectiveFeedService,
        IFacetBoardService,
        IRareGemCollectionService,
        IGeodeService,
        IHatchProgressionService,
        IInitializableService,
        ITickableService,
        IDisposable
    {
        private readonly ProgressionContentCatalog _content;
        private readonly IEventBus _eventBus;
        private readonly IGameClock _clock;
        private readonly IRandomSource _random;
        private readonly IWallet? _wallet;
        private readonly ChamberProgressionTracker _chambers;
        private readonly ObjectiveProgressionTracker _objectives;
        private readonly FacetProgressionTracker _facets;
        private readonly RareGemCollectionTracker _rareGems;
        private readonly GeodeProgressionTracker _geodes;
        private readonly ProgressionModifierSet _modifiers = new ProgressionModifierSet();
        private readonly List<EventSubscription> _subscriptions = new List<EventSubscription>();
        private readonly List<ObjectiveProgressDelta> _objectiveDeltas = new List<ObjectiveProgressDelta>();
        private readonly List<ChamberCompletionInfo> _chamberCompletions = new List<ChamberCompletionInfo>(3);
        private readonly Dictionary<MachineInstanceId, MachineStateSnapshot> _machineStates = new Dictionary<MachineInstanceId, MachineStateSnapshot>();
        private int _activePlayerCount = 1;
        private int _contributionPlayerMask = 1;
        private long _saleCount;
        private long _bagFillCount;
        private long _machineProcessedCount;
        private int _openChuteRowMask;
        private bool _modifierSnapshotPending;

        public ProgressionRuntimeService(
            GameCatalogSet gameCatalogs,
            ProgressionContentCatalog content,
            IEventBus eventBus,
            IGameClock clock,
            IRandomSource random,
            IWallet? wallet)
        {
            if (gameCatalogs == null) throw new ArgumentNullException(nameof(gameCatalogs));
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _wallet = wallet;

            ulong rootSeed = random.State == 0UL ? 1UL : random.State;
            _chambers = new ChamberProgressionTracker(gameCatalogs);
            _objectives = new ObjectiveProgressionTracker(content.Objectives);
            _facets = new FacetProgressionTracker(content.FacetStones, wallet);
            _rareGems = new RareGemCollectionTracker(content.RareGems, rootSeed);
            _geodes = new GeodeProgressionTracker(
                content.GeodeTypes,
                rootSeed,
                ProgressionContentCatalog.NaturalStrongroomGeodeCount,
                ProgressionContentCatalog.NaturalHoardGeodeCount);
            RebuildModifiers(publish: false);
        }

        public long GeodesCracked => _geodes.TotalCracked;

        public long FallbackCashCents { get; private set; }

        public int ActiveObjectiveLimit => _objectives.ActiveObjectiveLimit;

        public IReadOnlyList<FacetStoneDefinition> Stones => _facets.Stones;

        public long SpendableCaratMilliUnits => _facets.SpendableCaratMilliUnits;

        public long NextCaratIndex => _facets.NextCaratIndex;

        public long CaratProgressMilliUnits => _facets.CaratProgressMilliUnits;

        public long CaratTargetMilliUnits => _facets.CaratTargetMilliUnits;

        public int CollectedRareGemCount => _rareGems.CollectedRareGemCount;

        public bool IsCaseComplete => _rareGems.IsCaseComplete;

        public long TotalGeodesCracked => _geodes.TotalCracked;

        public void Initialize(GameRuntimeContext context)
        {
            _subscriptions.Add(_eventBus.Subscribe<GemsExcavatedEvent>(OnGemsExcavated));
            _subscriptions.Add(_eventBus.Subscribe<GemLayerExposedEvent>(OnLayerExposed));
            _subscriptions.Add(_eventBus.Subscribe<BagFilledEvent>(OnBagFilled));
            _subscriptions.Add(_eventBus.Subscribe<GemsFencedEvent>(OnGemsFenced));
            _subscriptions.Add(_eventBus.Subscribe<PurchaseCompletedEvent>(OnPurchaseCompleted));
            _subscriptions.Add(_eventBus.Subscribe<FacetBoardOpenedEvent>(OnFacetBoardOpened));
            _subscriptions.Add(_eventBus.Subscribe<MachineStateChangedEvent>(OnMachineStateChanged));
            _subscriptions.Add(_eventBus.Subscribe<MachineProcessedGemsEvent>(OnMachineProcessedGems));
            _subscriptions.Add(_eventBus.Subscribe<FloorChuteRowOpenedEvent>(OnFloorChuteRowOpened));
            _subscriptions.Add(_eventBus.Subscribe<PlayerCrewPresenceChangedEvent>(OnPlayerPresence));
            _subscriptions.Add(_eventBus.Subscribe<ProgressionSystemUnlockedEvent>(OnExternalSystemUnlocked));
        }

        public void Tick(GameTick tick)
        {
            if (_geodes.TickTemporaryModifiers(tick.ScaledTime))
            {
                RebuildModifiers(publish: true);
            }
            else if (_modifierSnapshotPending)
            {
                PublishModifierSnapshot();
            }
        }

        public ChamberProgressState GetChamberState(ChamberId chamber) => _chambers.GetChamberState(chamber);

        public int GetHighestExposedLayer(ChamberId chamber) => _chambers.GetHighestExposedLayer(chamber);

        public bool TryGetObjective(string objectiveId, out ObjectiveSnapshot snapshot) => _objectives.TryGetSnapshot(objectiveId, out snapshot);

        public bool IsRareGemCollected(string rareGemId) => _rareGems.IsCollected(rareGemId);

        public bool TryGetFacetStone(string stoneId, out FacetStoneSnapshot snapshot) => _facets.TryGetStoneSnapshot(stoneId, out snapshot);

        public IReadOnlyList<ObjectiveFeedEntry> GetFeedEntries() => _objectives.GetFeedEntries();

        public IReadOnlyList<ObjectiveFeedEntry> GetActiveFeedEntries() => _objectives.GetActiveFeedEntries();

        public bool TryGetFeedEntry(string objectiveId, out ObjectiveFeedEntry entry) => _objectives.TryGetFeedEntry(objectiveId, out entry);

        public bool SetObjectivePinned(string objectiveId, bool pinned)
        {
            _objectiveDeltas.Clear();
            bool result = _objectives.SetPinned(objectiveId, pinned, _objectiveDeltas);
            PublishObjectiveDeltas();
            return result;
        }

        public bool IsBoardUnlocked(ChamberId boardChamber) => _facets.IsBoardUnlocked(boardChamber);

        public FacetCutEvaluation EvaluateCut(string facetId) => _facets.EvaluateCut(facetId);

        public FacetCutResult TryCutFacet(string facetId, int playerIndex)
        {
            if (!_facets.TryCutFacet(facetId, out FacetCutOutcome outcome, out FacetCutEvaluation evaluation))
            {
                return new FacetCutResult(false, evaluation, FailureText(evaluation.Status));
            }

            FacetDefinition facet = outcome.Definition;
            _eventBus.Publish(new FacetCutDetailedEvent(facet.FacetId, facet.StoneId, GetBoardChamber(facet.StoneId), playerIndex, facet.CostCaratMilliUnits));
            _eventBus.Publish(new FacetCutCompletedEvent(facet.StoneId, _facets.GetCutCountForStone(facet.StoneId), outcome.StoneNewlyCompleted));
            _eventBus.Publish(new CaratSpentEvent(facet.CostCaratMilliUnits, facet.FacetId, playerIndex));
            if (outcome.VaultBoardNewlyCompleted)
            {
                _eventBus.Publish(new VaultFacetBoardCompletedEvent(_clock.TickIndex, playerIndex));
            }

            RebuildModifiers(publish: true);
            ApplyObjectiveProgress(ObjectiveMeasureKind.FacetCutCount, string.Empty, CountAllCutFacets(), valueIsTotal: true);
            ChamberId boardChamber = GetBoardChamber(facet.StoneId);
            ApplyObjectiveProgress(ObjectiveMeasureKind.FacetCutCount, ChamberKey(boardChamber), _facets.CountCutFacetsOnBoard(boardChamber), valueIsTotal: true);
            return new FacetCutResult(true, evaluation, string.Empty);
        }

        public bool IsFacetCut(string facetId) => _facets.IsFacetCut(facetId);

        public void NotifySystemUnlocked(string systemKey, string sourceId)
        {
            NotifySystemUnlockedInternal(systemKey, sourceId, publishEvent: true);
        }

        public bool IsSystemUnlocked(string systemKey) => _facets.IsSystemUnlocked(systemKey);

        public double GetModifier(string effectKey) => _modifiers.GetValue(effectKey);

        public bool TryGetModifier(string effectKey, out ProgressionModifierValue value) => _modifiers.TryGetValue(effectKey, out value);

        public IReadOnlyList<ProgressionModifierValue> GetAllModifiers() => _modifiers.GetSortedValues();

        public IReadOnlyList<RareGemSpawnDirective> GetSpawnPlan() => _rareGems.GetSpawnPlan();

        public IReadOnlyList<RareGemCaseEntry> GetCaseEntries() => _rareGems.GetCaseEntries();

        public bool TryCollectRareGem(string rareGemId, int playerIndex, GemChunkCoordinate sourceCoordinate)
        {
            if (!_rareGems.TryCollectRareGem(rareGemId, playerIndex, sourceCoordinate, out RareGemDefinition definition))
            {
                return false;
            }

            _eventBus.Publish(new RareGemCollectedEvent(definition.RareGemId, playerIndex, sourceCoordinate));
            _eventBus.Publish(new RareGemCaseChangedEvent(definition.RareGemId, definition.DisplayCaseIndex, _rareGems.CollectedRareGemCount, _rareGems.IsCaseComplete));
            RebuildModifiers(publish: true);
            ApplyObjectiveProgress(ObjectiveMeasureKind.RareGemCount, string.Empty, _rareGems.CollectedRareGemCount, valueIsTotal: true);
            return true;
        }

        public bool TryGetCaseEntry(string rareGemId, out RareGemCaseEntry entry) => _rareGems.TryGetCaseEntry(rareGemId, out entry);

        public IReadOnlyList<GeodeSpawnDirective> GetSpawnDirectives() => _geodes.GetSpawnDirectives();

        public IReadOnlyList<GeodeSpawnDirective> GenerateRefillGeodes(ChamberId chamber, int count, ulong seed) => _geodes.GenerateRefillGeodes(chamber, count, seed);

        public bool TryGetGeode(string geodeId, out GeodeInstanceInfo info) => _geodes.TryGetGeode(geodeId, out info);

        public bool TryExposeGeode(string geodeId, int playerIndex, GemChunkCoordinate coordinate)
        {
            if (!_geodes.TryExposeGeode(geodeId, coordinate, out GeodeInstanceState state) || !_geodes.TryGetTypeDefinition(geodeId, out GeodeTypeDefinition type))
            {
                return false;
            }

            _eventBus.Publish(new GeodeStateChangedEvent(geodeId, type.Type, state, coordinate));
            return true;
        }

        public GeodeStrikeResult TryStrikeGeode(string geodeId, int playerIndex, GemChunkCoordinate coordinate)
        {
            double crackSpeed = GetModifier("geode.crack_speed_percent");
            GeodeStrikeTransition transition = _geodes.TryStrikeGeode(geodeId, coordinate, crackSpeed);
            if (!transition.Accepted)
            {
                return new GeodeStrikeResult(false, transition.State, transition.FailureReason, 0L, 0L);
            }

            GeodeTypeDefinition type = transition.TypeDefinition;
            _eventBus.Publish(new GeodeStateChangedEvent(geodeId, type.Type, transition.State, coordinate));
            if (!transition.BecameCracked)
            {
                return new GeodeStrikeResult(true, transition.State, string.Empty, 0L, 0L);
            }

            long caratMilliUnits = type.BaseCaratMilliUnits + (long)Math.Round(Math.Max(0.0, GetModifier("economy.geode_carat_flat")) * 1000.0, MidpointRounding.AwayFromZero);
            long cashCents = Math.Max(0L, type.BaseCashCents);
            _facets.AwardCarats(caratMilliUnits, CaratAwardSource.Geode);
            if (_wallet != null)
            {
                _wallet.Deposit(new CurrencyAmount(CurrencyKind.Dollars, cashCents), CurrencyTransactionReason.GeodeReward);
            }
            else
            {
                FallbackCashCents = checked(FallbackCashCents + cashCents);
            }

            if (!string.IsNullOrEmpty(type.TemporaryEffect.Key) && type.TemporaryEffect.Value != 0.0)
            {
                _geodes.AddTemporaryModifier(type.TemporaryEffect.Key, type.TemporaryEffect.Value, type.TemporaryEffectSeconds, _clock.ScaledTime, geodeId);
            }

            _eventBus.Publish(new CaratAwardedEvent(caratMilliUnits, CaratAwardSource.Geode, _facets.TotalPassiveGemsCounted));
            _eventBus.Publish(new GeodeCrackedEvent(playerIndex, coordinate, caratMilliUnits, _geodes.TotalCracked));
            _eventBus.Publish(new GeodeRewardGrantedEvent(geodeId, playerIndex, caratMilliUnits, cashCents, type.TemporaryEffect.Key, type.TemporaryEffectSeconds));
            RebuildModifiers(publish: true);
            ApplyObjectiveProgress(ObjectiveMeasureKind.GeodeCrackedCount, string.Empty, _geodes.TotalCracked, valueIsTotal: true);
            return new GeodeStrikeResult(true, transition.State, string.Empty, caratMilliUnits, cashCents);
        }

        public IInteractionTarget CreateInteractionTarget(string geodeId)
        {
            return new GeodeInteractionTarget(this, geodeId);
        }

        public int GetUncrackedCount(ChamberId chamber) => _geodes.GetUncrackedCount(chamber);

        public bool IsHatchOpen(ChamberId chamber) => _chambers.IsHatchOpen(chamber);

        public bool CanDescend(ChamberId sourceChamber) => _chambers.CanDescend(sourceChamber);

        public bool TryDescend(ChamberId sourceChamber, int playerIndex)
        {
            if (!_chambers.TryDescend(sourceChamber, _clock.ScaledTime, out ChamberId destination))
            {
                return false;
            }

            _eventBus.Publish(new HatchDescentPerformedEvent(sourceChamber, destination, playerIndex, _clock.TickIndex));
            _eventBus.Publish(new ChamberUnlockedEvent(destination, _clock.TickIndex));
            _facets.NotifyBoardUnlocked(destination);
            ApplyObjectiveProgress(ObjectiveMeasureKind.ChamberDescended, ChamberKey(destination), 1L, valueIsTotal: true);
            return true;
        }

        public IInteractionTarget GetHatchInteractionTarget(ChamberId chamber)
        {
            return new HatchInteractionTarget(this, chamber);
        }

        public ProgressionSnapshot CaptureState()
        {
            return new ProgressionSnapshot
            {
                CurrentChamber = _chambers.CurrentChamber,
                GeodesCracked = _geodes.TotalCracked,
                Chambers = _chambers.CaptureContractSnapshots(),
                Objectives = _objectives.CaptureSnapshots(),
                FacetStones = _facets.CaptureContractSnapshots(),
                RareGems = _rareGems.CaptureContractSnapshots()
            };
        }

        public void RestoreState(ProgressionSnapshot snapshot)
        {
            // Contract snapshots are intended for fast-forward/query compatibility. The detailed progression save
            // section is the authoritative full restore path; this best-effort path preserves all represented state.
            var detailed = CaptureDetailedState();
            detailed.CurrentChamber = snapshot?.CurrentChamber ?? ChamberId.Vault;
            if (snapshot?.Chambers != null)
            {
                detailed.Chambers = ConvertChamberSnapshots(snapshot.Chambers, detailed.Chambers);
            }

            if (snapshot?.Objectives != null)
            {
                detailed.Objectives = ConvertObjectiveSnapshots(snapshot.Objectives, detailed.Objectives);
            }

            if (snapshot?.RareGems != null)
            {
                var ids = new List<string>();
                for (int i = 0; i < snapshot.RareGems.Length; i++)
                {
                    if (snapshot.RareGems[i] != null && snapshot.RareGems[i].Collected)
                    {
                        ids.Add(snapshot.RareGems[i].RareGemId);
                    }
                }

                detailed.RareGems.CollectedRareGemIds = ids.ToArray();
            }

            RestoreDetailedState(detailed);
        }

        public ProgressionCoreSaveDto CaptureDetailedState()
        {
            return new ProgressionCoreSaveDto
            {
                CurrentChamber = _chambers.CurrentChamber,
                FallbackCashCents = FallbackCashCents,
                ActivePlayerCount = _activePlayerCount,
                ContributionPlayerMask = _contributionPlayerMask,
                SaleCount = _saleCount,
                BagFillCount = _bagFillCount,
                MachineProcessedCount = _machineProcessedCount,
                OpenChuteRowMask = _openChuteRowMask,
                Chambers = _chambers.CaptureSaveStates(),
                Objectives = _objectives.CaptureSaveStates(),
                Facets = _facets.CaptureSaveState(),
                RareGems = _rareGems.CaptureSaveState(),
                Geodes = _geodes.CaptureSaveState(),
                MachineStates = CaptureMachineSaveStates()
            };
        }

        public void RestoreDetailedState(ProgressionCoreSaveDto snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            _chambers.RestoreSaveStates(snapshot.CurrentChamber, snapshot.Chambers);
            _objectiveDeltas.Clear();
            _objectives.RestoreSaveStates(snapshot.Objectives, _objectiveDeltas);
            _objectiveDeltas.Clear(); // Restores never publish objective diffs as player-facing feed animation.
            _facets.RestoreSaveState(snapshot.Facets);
            _rareGems.RestoreSaveState(snapshot.RareGems);
            _geodes.RestoreSaveState(snapshot.Geodes);
            FallbackCashCents = Math.Max(0L, snapshot.FallbackCashCents);
            _activePlayerCount = Math.Max(1, snapshot.ActivePlayerCount);
            _contributionPlayerMask = snapshot.ContributionPlayerMask == 0 ? 1 : snapshot.ContributionPlayerMask;
            _saleCount = Math.Max(0L, snapshot.SaleCount);
            _bagFillCount = Math.Max(0L, snapshot.BagFillCount);
            _machineProcessedCount = Math.Max(0L, snapshot.MachineProcessedCount);
            _openChuteRowMask = snapshot.OpenChuteRowMask;
            _machineStates.Clear();
            RestoreMachineSaveStates(snapshot.MachineStates);
            RebuildModifiers(publish: false);
        }

        public void Dispose()
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions.Clear();
        }

        private AchievementMachineSaveState[] CaptureMachineSaveStates()
        {
            var keys = new List<MachineInstanceId>(_machineStates.Keys);
            keys.Sort((a, b) =>
            {
                int kind = a.Kind.CompareTo(b.Kind);
                if (kind != 0) return kind;
                int chamber = a.Chamber.CompareTo(b.Chamber);
                return chamber != 0 ? chamber : a.Index.CompareTo(b.Index);
            });
            var result = new AchievementMachineSaveState[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                MachineStateSnapshot machine = _machineStates[keys[i]];
                result[i] = new AchievementMachineSaveState
                {
                    Id = machine.Id,
                    OperationalState = machine.OperationalState,
                    UpgradeLevel = machine.UpgradeLevel
                };
            }

            return result;
        }

        private void RestoreMachineSaveStates(AchievementMachineSaveState[] states)
        {
            if (states == null)
            {
                return;
            }

            for (int i = 0; i < states.Length; i++)
            {
                AchievementMachineSaveState machine = states[i];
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

        private void OnGemsExcavated(GemsExcavatedEvent e)
        {
            MarkContribution(e.Request.PlayerIndex);
            long count = Math.Max(0L, e.Result.ExtractedTotal);
            if (count == 0L)
            {
                return;
            }

            ApplyObjectiveProgress(ObjectiveMeasureKind.ExcavationCount, string.Empty, count, valueIsTotal: false);
            string toolKey = "tool." + e.Request.Tool.ToString().ToLowerInvariant();
            ApplyObjectiveProgress(ObjectiveMeasureKind.ExcavationCount, toolKey, count, valueIsTotal: false);
        }

        private void OnLayerExposed(GemLayerExposedEvent e)
        {
            _chambers.OnLayerExposed(e.Chamber, e.LayerIndex);
            ApplyObjectiveProgress(ObjectiveMeasureKind.LayerReached, ChamberKey(e.Chamber) + "." + e.LayerIndex.ToString(System.Globalization.CultureInfo.InvariantCulture), 1L, valueIsTotal: true);
        }

        private void OnBagFilled(BagFilledEvent e)
        {
            MarkContribution(e.PlayerIndex);
            _bagFillCount++;
            ApplyObjectiveProgress(ObjectiveMeasureKind.BagFilledCount, string.Empty, _bagFillCount, valueIsTotal: true);
        }

        private void OnGemsFenced(GemsFencedEvent e)
        {
            if (e.Result == null || !e.Result.Completed || e.Result.Quote == null)
            {
                return;
            }

            MarkContribution(e.Result.PlayerIndex);
            _saleCount++;
            ApplyObjectiveProgress(ObjectiveMeasureKind.SaleCount, string.Empty, _saleCount, valueIsTotal: true);
            if (_activePlayerCount >= 2)
            {
                ApplyObjectiveProgress(ObjectiveMeasureKind.CrewSaleCount, string.Empty, _saleCount, valueIsTotal: true);
            }

            int completionCount = _chambers.ProcessSale(e.Result, _clock.ScaledTime, _chamberCompletions);
            for (int i = 0; i < completionCount; i++)
            {
                ChamberCompletionInfo completion = _chamberCompletions[i];
                _eventBus.Publish(new ChamberProgressionCompletedEvent(
                    completion.Chamber,
                    _clock.TickIndex,
                    completion.ChamberElapsedSeconds,
                    _clock.ScaledTime,
                    _activePlayerCount,
                    _contributionPlayerMask));
                if (completion.DestinationChamber != ChamberId.None)
                {
                    _eventBus.Publish(new HatchOpenedEvent(completion.Chamber, completion.DestinationChamber, _clock.TickIndex));
                }

                ApplyObjectiveProgress(ObjectiveMeasureKind.ChamberCompleted, ChamberKey(completion.Chamber), 1L, valueIsTotal: true);
            }

            CaratAccrualResult carats = _facets.AccruePassiveCarats(Math.Max(0L, e.Result.Quote.TotalGemCount), GetModifier("economy.carats_from_gems_percent"));
            if (carats.CaratMilliUnitsAwarded > 0L)
            {
                _eventBus.Publish(new CaratAwardedEvent(carats.CaratMilliUnitsAwarded, CaratAwardSource.PassiveGemRecovery, _facets.TotalPassiveGemsCounted));
            }
        }

        private void OnPurchaseCompleted(PurchaseCompletedEvent e)
        {
            if (!e.Result.Completed || !ProgressionPurchaseClassifier.TryClassify(e.Result.OfferId, out ProgressionPurchaseKey key))
            {
                return;
            }

            ApplyObjectiveProgress(ObjectiveMeasureKind.PurchaseUnlock, key.CanonicalKey, 1L, valueIsTotal: true);
            if (key.Kind == ProgressionPurchaseKind.Tool || key.Kind == ProgressionPurchaseKind.Machine || key.Kind == ProgressionPurchaseKind.SwarmUpgrade || key.Kind == ProgressionPurchaseKind.Repair)
            {
                NotifySystemUnlockedInternal(key.CanonicalKey, e.Result.OfferId, publishEvent: true);
            }
        }

        private void OnFacetBoardOpened(FacetBoardOpenedEvent e)
        {
            ApplyObjectiveProgress(ObjectiveMeasureKind.FacetBoardOpenedCount, string.Empty, 1L, valueIsTotal: true);
        }

        private void OnMachineStateChanged(MachineStateChangedEvent e)
        {
            if (e.After == null)
            {
                return;
            }

            _machineStates[e.After.Id] = e.After;
            EvaluateMachineObjectives();
        }

        private void OnMachineProcessedGems(MachineProcessedGemsEvent e)
        {
            _machineProcessedCount++;
            string key = e.Machine.Kind.ToString().ToLowerInvariant();
            ApplyObjectiveProgress(ObjectiveMeasureKind.MachineProcessedCount, key, _machineProcessedCount, valueIsTotal: true);
        }

        private void OnFloorChuteRowOpened(FloorChuteRowOpenedEvent e)
        {
            if (e.RowIndex >= 0 && e.RowIndex < 31 && e.OpenChuteCount >= e.TotalChutesInRow)
            {
                _openChuteRowMask |= 1 << e.RowIndex;
            }

            ApplyObjectiveProgress(ObjectiveMeasureKind.MachineRowOpenedCount, string.Empty, Math.Min(8, CountBits(_openChuteRowMask & 0xFF)), valueIsTotal: true);
        }

        private void OnPlayerPresence(PlayerCrewPresenceChangedEvent e)
        {
            _activePlayerCount = Math.Max(1, e.ActivePlayerCount);
            if (e.IsActive)
            {
                MarkContribution(e.PlayerIndex);
            }
        }

        private void OnExternalSystemUnlocked(ProgressionSystemUnlockedEvent e)
        {
            NotifySystemUnlockedInternal(e.SystemKey, e.SourceId, publishEvent: false);
        }

        private void NotifySystemUnlockedInternal(string systemKey, string sourceId, bool publishEvent)
        {
            string normalized = FacetProgressionTracker.NormalizeUnlockKey(systemKey);
            if (normalized.Length == 0)
            {
                return;
            }

            bool wasUnlocked = _facets.IsSystemUnlocked(normalized);
            _facets.NotifySystemUnlocked(normalized, sourceId);
            if (!wasUnlocked)
            {
                ApplyObjectiveProgress(ObjectiveMeasureKind.SystemUnlocked, normalized, 1L, valueIsTotal: true);
            }

            if (publishEvent)
            {
                _eventBus.Publish(new ProgressionSystemUnlockedEvent(normalized, sourceId ?? string.Empty));
            }
        }

        private void EvaluateMachineObjectives()
        {
            int intakeBells = 0;
            int floorChutes = 0;
            int tubePorts = 0;
            int drones = 0;
            int phantoms = 0;
            int repairedLogistics = 0;
            foreach (KeyValuePair<MachineInstanceId, MachineStateSnapshot> pair in _machineStates)
            {
                MachineStateSnapshot machine = pair.Value;
                if (!IsOperational(machine.OperationalState))
                {
                    continue;
                }

                switch (machine.Id.Kind)
                {
                    case MachineKind.IntakeBell: intakeBells++; break;
                    case MachineKind.FloorChute: floorChutes++; break;
                    case MachineKind.TubePort: tubePorts++; break;
                    case MachineKind.TransportDrone: drones++; break;
                    case MachineKind.Phantom: phantoms++; break;
                    case MachineKind.FloorFence:
                        if (machine.Id.Chamber == ChamberId.Vault && machine.Id.Index >= 0 && machine.Id.Index < 4) repairedLogistics++;
                        break;
                    case MachineKind.CargoLift:
                        if (machine.Id.Chamber == ChamberId.Vault) repairedLogistics++;
                        break;
                }
            }

            ApplyObjectiveProgress(ObjectiveMeasureKind.MachineOperationalCount, "intakebell", intakeBells, valueIsTotal: true);
            ApplyObjectiveProgress(ObjectiveMeasureKind.MachineOperationalCount, "floorchute", floorChutes, valueIsTotal: true);
            ApplyObjectiveProgress(ObjectiveMeasureKind.MachineOperationalCount, "tubeport", tubePorts, valueIsTotal: true);
            ApplyObjectiveProgress(ObjectiveMeasureKind.MachineOperationalCount, "drone", drones, valueIsTotal: true);
            ApplyObjectiveProgress(ObjectiveMeasureKind.MachineOperationalCount, "phantom", phantoms, valueIsTotal: true);
            ApplyObjectiveProgress(ObjectiveMeasureKind.RepairCompletedCount, string.Empty, Math.Min(5, repairedLogistics), valueIsTotal: true);

            // Fallback row inference mirrors achievements; FloorChuteRowOpenedEvent remains the authoritative hook.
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

            ApplyObjectiveProgress(ObjectiveMeasureKind.MachineRowOpenedCount, string.Empty, Math.Min(8, CountBits(_openChuteRowMask & 0xFF)), valueIsTotal: true);
        }

        private void ApplyObjectiveProgress(ObjectiveMeasureKind kind, string key, long value, bool valueIsTotal)
        {
            _objectiveDeltas.Clear();
            _objectives.ApplyProgress(kind, key, value, valueIsTotal, _objectiveDeltas);
            PublishObjectiveDeltas();
        }

        private void PublishObjectiveDeltas()
        {
            for (int i = 0; i < _objectiveDeltas.Count; i++)
            {
                ObjectiveProgressDelta delta = _objectiveDeltas[i];
                if (delta.Delta != 0L)
                {
                    _eventBus.Publish(new ObjectiveProgressedEvent(delta.Snapshot, delta.Delta));
                }

                if (delta.StatusChanged)
                {
                    _eventBus.Publish(new ObjectiveStatusChangedEvent(delta.Snapshot));
                }
            }

            _objectiveDeltas.Clear();
        }

        private void RebuildModifiers(bool publish)
        {
            _modifiers.Clear();
            foreach (ProgressionEffect effect in _facets.EnumerateCutEffects())
            {
                _modifiers.Add(effect);
            }

            foreach (ProgressionEffect effect in _rareGems.EnumerateCollectedEffects())
            {
                _modifiers.Add(effect);
            }

            foreach (ProgressionEffect effect in _geodes.EnumerateActiveTemporaryEffects())
            {
                _modifiers.Add(effect);
            }

            if (publish)
            {
                PublishModifierSnapshot();
            }
            else
            {
                _modifierSnapshotPending = true;
            }
        }

        private void PublishModifierSnapshot()
        {
            _modifiers.GetSortedKeyValueArrays(out string[] keys, out double[] values);
            _eventBus.Publish(new FacetModifiersChangedEvent(keys, values));
            _modifierSnapshotPending = false;
        }

        private ChamberId GetBoardChamber(string stoneId)
        {
            return _content.TryGetFacetStone(stoneId, out FacetStoneDefinition stone) ? stone.BoardChamber : ChamberId.None;
        }

        private int CountAllCutFacets()
        {
            return _facets.CountCutFacetsOnBoard(ChamberId.Vault) + _facets.CountCutFacetsOnBoard(ChamberId.Strongroom) + _facets.CountCutFacetsOnBoard(ChamberId.Hoard);
        }

        private void MarkContribution(int playerIndex)
        {
            if (playerIndex >= 0 && playerIndex < 31)
            {
                _contributionPlayerMask |= 1 << playerIndex;
            }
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

        private static string ChamberKey(ChamberId chamber)
        {
            return chamber.ToString().ToLowerInvariant();
        }

        private static string FailureText(FacetCutStatus status)
        {
            switch (status)
            {
                case FacetCutStatus.AlreadyCut: return "That facet is already cut.";
                case FacetCutStatus.UnknownFacet: return "Unknown facet.";
                case FacetCutStatus.BoardLocked: return "This FACETS page is still locked.";
                case FacetCutStatus.SystemLocked: return "The required tool or machine is not unlocked.";
                case FacetCutStatus.PrerequisiteMissing: return "Cut the previous linked facet first.";
                case FacetCutStatus.InsufficientCarats: return "Not enough carats.";
                default: return string.Empty;
            }
        }

        private static ChamberProgressionSaveState[] ConvertChamberSnapshots(ChamberProgressSnapshot[] source, ChamberProgressionSaveState[] existing)
        {
            var result = existing != null ? (ChamberProgressionSaveState[])existing.Clone() : Array.Empty<ChamberProgressionSaveState>();
            for (int i = 0; i < source.Length; i++)
            {
                ChamberProgressSnapshot item = source[i];
                if (item == null)
                {
                    continue;
                }

                bool found = false;
                for (int j = 0; j < result.Length; j++)
                {
                    if (result[j].Chamber == item.Chamber)
                    {
                        result[j].State = item.State;
                        result[j].HighestExposedLayer = item.HighestExposedLayer;
                        result[j].GemsFencedFromChamber = item.GemsFencedFromChamber;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    Array.Resize(ref result, result.Length + 1);
                    result[result.Length - 1] = new ChamberProgressionSaveState
                    {
                        Chamber = item.Chamber,
                        State = item.State,
                        HighestExposedLayer = item.HighestExposedLayer,
                        GemsFencedFromChamber = item.GemsFencedFromChamber
                    };
                }
            }

            return result;
        }

        private static ObjectiveProgressionSaveState[] ConvertObjectiveSnapshots(ObjectiveSnapshot[] source, ObjectiveProgressionSaveState[] existing)
        {
            var result = existing != null ? (ObjectiveProgressionSaveState[])existing.Clone() : Array.Empty<ObjectiveProgressionSaveState>();
            for (int i = 0; i < source.Length; i++)
            {
                ObjectiveSnapshot item = source[i];
                if (item == null)
                {
                    continue;
                }

                bool found = false;
                for (int j = 0; j < result.Length; j++)
                {
                    if (result[j].ObjectiveId == item.ObjectiveId)
                    {
                        result[j].Status = item.Status;
                        result[j].Progress = item.Progress;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    Array.Resize(ref result, result.Length + 1);
                    result[result.Length - 1] = new ObjectiveProgressionSaveState
                    {
                        ObjectiveId = item.ObjectiveId,
                        Status = item.Status,
                        Progress = item.Progress
                    };
                }
            }

            return result;
        }

        private sealed class HatchInteractionTarget : IInteractionTarget
        {
            private readonly ProgressionRuntimeService _service;
            private readonly ChamberId _chamber;

            public HatchInteractionTarget(ProgressionRuntimeService service, ChamberId chamber)
            {
                _service = service;
                _chamber = chamber;
            }

            public string InteractionId => "progression.hatch." + _chamber.ToString().ToLowerInvariant();

            public InteractionKind Kind => InteractionKind.Traversal;

            public string GetPrompt(PlayerInteractionContext context)
            {
                if (!_service.IsHatchOpen(_chamber))
                {
                    return "Fence every gem in this chamber to open the hatch";
                }

                ChamberId destination = ChamberProgressionTracker.GetDestinationChamber(_chamber);
                return destination == ChamberId.None ? "The heist is complete" : "Descend into the " + destination;
            }

            public InteractionAvailability Evaluate(PlayerInteractionContext context)
            {
                return _service.CanDescend(_chamber)
                    ? InteractionAvailability.Available
                    : InteractionAvailability.Unavailable("The hatch is not open.");
            }

            public InteractionResult Interact(PlayerInteractionContext context)
            {
                return _service.TryDescend(_chamber, context.PlayerIndex)
                    ? new InteractionResult(true, true, "Descent started.")
                    : new InteractionResult(false, true, "The hatch is not open.");
            }
        }

        private sealed class GeodeInteractionTarget : IInteractionTarget
        {
            private readonly ProgressionRuntimeService _service;
            private readonly string _geodeId;

            public GeodeInteractionTarget(ProgressionRuntimeService service, string geodeId)
            {
                _service = service;
                _geodeId = geodeId ?? string.Empty;
            }

            public string InteractionId => "progression.geode." + _geodeId;

            public InteractionKind Kind => InteractionKind.Collectible;

            public string GetPrompt(PlayerInteractionContext context)
            {
                return _service.TryGetGeode(_geodeId, out GeodeInstanceInfo info) && info.State != GeodeInstanceState.Cracked
                    ? "Strike the geode seam"
                    : "No geode seam";
            }

            public InteractionAvailability Evaluate(PlayerInteractionContext context)
            {
                if (!_service.TryGetGeode(_geodeId, out GeodeInstanceInfo info))
                {
                    return InteractionAvailability.Unavailable("Unknown geode.");
                }

                return info.State == GeodeInstanceState.Exposed || info.State == GeodeInstanceState.SeamStruck
                    ? InteractionAvailability.Available
                    : InteractionAvailability.Unavailable(info.State == GeodeInstanceState.Hidden ? "The shell is still buried." : "The shell is already cracked.");
            }

            public InteractionResult Interact(PlayerInteractionContext context)
            {
                _service._geodes.TryGetLastCoordinate(_geodeId, out GemChunkCoordinate coordinate);
                GeodeStrikeResult result = _service.TryStrikeGeode(_geodeId, context.PlayerIndex, coordinate);
                string feedback = result.Accepted
                    ? (result.State == GeodeInstanceState.Cracked ? "The geode splits open." : "The seam starts to give.")
                    : result.FailureReason;
                return new InteractionResult(result.Accepted, true, feedback);
            }
        }
    }
}
