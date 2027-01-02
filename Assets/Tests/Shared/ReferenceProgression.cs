#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;

namespace StealEveryGem.TestSupport
{
    /// <summary>
    /// Reference progression reducer used by validation runtimes. Chamber completion is deliberately fenced-ledger
    /// based: excavation alone does not complete a chamber because gems must actually be stolen and sold.
    /// FACETS uses the corrected 10/6/4 three-board structure and exact 416-cut total. Per-stone cut counts are
    /// deterministic evidence-compatible reference tuning; exact per-stone distribution remains research-inferred.
    /// </summary>
    public sealed class ReferenceProgressionService : IProgressionService, IShutdownService
    {
        private static readonly int[] FacetBoardSizes = { 10, 6, 4 };
        private static readonly string[] FacetStoneNames =
        {
            "hands", "bucket", "suitcase", "gem-vac", "backpack-vac", "cargo-net", "phantoms", "bag", "fence", "drones",
            "launcher", "lance", "intakes", "squad", "geodes", "strongroom",
            "pointer", "swarm", "chutes", "counting-house"
        };
        private static readonly int[] FacetRequiredCuts =
        {
            24, 24, 24, 24, 24, 24, 16, 24, 16, 17,
            16, 24, 16, 16, 15, 24,
            16, 24, 24, 24
        };

        private readonly IEventBus _events;
        private readonly VaultComplexDefinition _vault;
        private readonly Dictionary<ChamberId, ChamberProgressSnapshot> _chambers = new Dictionary<ChamberId, ChamberProgressSnapshot>();
        private readonly Dictionary<string, ObjectiveSnapshot> _objectives = new Dictionary<string, ObjectiveSnapshot>(StringComparer.Ordinal);
        private readonly List<FacetStoneSnapshot> _facetStones = new List<FacetStoneSnapshot>();
        private readonly List<RareGemSnapshot> _rareGems = new List<RareGemSnapshot>();
        private readonly List<EventSubscription> _subscriptions = new List<EventSubscription>();
        private ChamberId _currentChamber = ChamberId.Vault;
        private long _geodesCracked;

        public ReferenceProgressionService(GameCatalogSet catalogs, IEventBus events)
        {
            if (catalogs == null)
            {
                throw new ArgumentNullException(nameof(catalogs));
            }

            _vault = catalogs.VaultComplex;
            _events = events ?? throw new ArgumentNullException(nameof(events));
            InitializeChambers();
            InitializeObjectives();
            InitializeFacetStones();
            InitializeRareGems(catalogs.VaultComplex.RareGemCount);
            _subscriptions.Add(events.Subscribe<GemsFencedEvent>(OnGemsFenced));
            _subscriptions.Add(events.Subscribe<GemLayerExposedEvent>(OnLayerExposed));
            _subscriptions.Add(events.Subscribe<GeodeCrackedEvent>(OnGeodeCracked));
            _subscriptions.Add(events.Subscribe<RareGemCollectedEvent>(OnRareGemCollected));
            _subscriptions.Add(events.Subscribe<FacetCutCompletedEvent>(OnFacetCutCompleted));
        }

        public long GeodesCracked => _geodesCracked;

        public ChamberProgressState GetChamberState(ChamberId chamber)
        {
            ChamberProgressSnapshot? snapshot;
            return _chambers.TryGetValue(chamber, out snapshot) && snapshot != null ? snapshot.State : ChamberProgressState.Locked;
        }

        public int GetHighestExposedLayer(ChamberId chamber)
        {
            ChamberProgressSnapshot? snapshot;
            return _chambers.TryGetValue(chamber, out snapshot) && snapshot != null ? snapshot.HighestExposedLayer : -1;
        }

        public bool TryGetObjective(string objectiveId, out ObjectiveSnapshot snapshot)
        {
            ObjectiveSnapshot? found;
            if (!string.IsNullOrWhiteSpace(objectiveId) && _objectives.TryGetValue(objectiveId, out found) && found != null)
            {
                snapshot = Copy(found);
                return true;
            }

            snapshot = null!;
            return false;
        }

        public bool IsRareGemCollected(string rareGemId)
        {
            for (int i = 0; i < _rareGems.Count; i++)
            {
                if (string.Equals(_rareGems[i].RareGemId, rareGemId, StringComparison.Ordinal))
                {
                    return _rareGems[i].Collected;
                }
            }

            return false;
        }

        public bool TryGetFacetStone(string stoneId, out FacetStoneSnapshot snapshot)
        {
            for (int i = 0; i < _facetStones.Count; i++)
            {
                if (string.Equals(_facetStones[i].StoneId, stoneId, StringComparison.Ordinal))
                {
                    snapshot = Copy(_facetStones[i]);
                    return true;
                }
            }

            snapshot = null!;
            return false;
        }

        public ProgressionSnapshot CaptureState()
        {
            return new ProgressionSnapshot
            {
                CurrentChamber = _currentChamber,
                GeodesCracked = _geodesCracked,
                Chambers = CreateChamberArray(),
                Objectives = CreateObjectiveArray(),
                FacetStones = CreateFacetArray(),
                RareGems = CreateRareArray()
            };
        }

        public void RestoreState(ProgressionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (!Enum.IsDefined(typeof(ChamberId), snapshot.CurrentChamber) || snapshot.CurrentChamber == ChamberId.None || snapshot.GeodesCracked < 0)
            {
                throw new ArgumentException("Progression snapshot has invalid current chamber/geode state.", nameof(snapshot));
            }

            ChamberProgressSnapshot[] chambers = snapshot.Chambers ?? Array.Empty<ChamberProgressSnapshot>();
            if (chambers.Length != _chambers.Count)
            {
                throw new ArgumentException("Progression snapshot chamber count does not match the catalog.", nameof(snapshot));
            }

            var replacementChambers = new Dictionary<ChamberId, ChamberProgressSnapshot>();
            for (int i = 0; i < chambers.Length; i++)
            {
                ChamberProgressSnapshot chamber = chambers[i];
                if (chamber == null || !_chambers.ContainsKey(chamber.Chamber) || replacementChambers.ContainsKey(chamber.Chamber) ||
                    !Enum.IsDefined(typeof(ChamberProgressState), chamber.State) || chamber.HighestExposedLayer < -1 || chamber.HighestExposedLayer >= 5 ||
                    chamber.GemsFencedFromChamber < 0)
                {
                    throw new ArgumentException("Progression snapshot contains invalid chamber state.", nameof(snapshot));
                }

                replacementChambers.Add(chamber.Chamber, Copy(chamber));
            }

            ObjectiveSnapshot[] objectives = snapshot.Objectives ?? Array.Empty<ObjectiveSnapshot>();
            var replacementObjectives = new Dictionary<string, ObjectiveSnapshot>(StringComparer.Ordinal);
            for (int i = 0; i < objectives.Length; i++)
            {
                ObjectiveSnapshot objective = objectives[i];
                if (objective == null || string.IsNullOrWhiteSpace(objective.ObjectiveId) || !Enum.IsDefined(typeof(ObjectiveStatus), objective.Status) ||
                    objective.Progress < 0 || objective.TargetProgress < 0 || replacementObjectives.ContainsKey(objective.ObjectiveId))
                {
                    throw new ArgumentException("Progression snapshot contains invalid objective state.", nameof(snapshot));
                }

                replacementObjectives.Add(objective.ObjectiveId, Copy(objective));
            }

            FacetStoneSnapshot[] facets = snapshot.FacetStones ?? Array.Empty<FacetStoneSnapshot>();
            if (facets.Length != _facetStones.Count)
            {
                throw new ArgumentException("Progression snapshot FACETS count does not match the 20-stone catalog.", nameof(snapshot));
            }

            RareGemSnapshot[] rares = snapshot.RareGems ?? Array.Empty<RareGemSnapshot>();
            if (rares.Length != _rareGems.Count)
            {
                throw new ArgumentException("Progression snapshot rare gem count does not match the catalog.", nameof(snapshot));
            }

            _chambers.Clear();
            foreach (KeyValuePair<ChamberId, ChamberProgressSnapshot> pair in replacementChambers)
            {
                _chambers.Add(pair.Key, pair.Value);
            }

            _objectives.Clear();
            foreach (KeyValuePair<string, ObjectiveSnapshot> pair in replacementObjectives)
            {
                _objectives.Add(pair.Key, pair.Value);
            }

            for (int i = 0; i < facets.Length; i++)
            {
                if (facets[i] == null || string.IsNullOrWhiteSpace(facets[i].StoneId))
                {
                    throw new ArgumentException("Progression snapshot contains invalid FACETS stone state.", nameof(snapshot));
                }

                _facetStones[i] = Copy(facets[i]);
            }

            for (int i = 0; i < rares.Length; i++)
            {
                if (rares[i] == null || string.IsNullOrWhiteSpace(rares[i].RareGemId))
                {
                    throw new ArgumentException("Progression snapshot contains invalid rare gem state.", nameof(snapshot));
                }

                _rareGems[i] = Copy(rares[i]);
            }

            _currentChamber = snapshot.CurrentChamber;
            _geodesCracked = snapshot.GeodesCracked;
        }

        public void Shutdown()
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions.Clear();
        }

        private void OnGemsFenced(GemsFencedEvent evt)
        {
            SaleResult result = evt.Result;
            if (result == null || !result.Completed || result.Quote == null)
            {
                return;
            }

            bool firstSaleCompleted = false;
            IReadOnlyList<SaleLine> lines = result.Quote.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                GemId gem = lines[i].Gems.Gem;
                ChamberId chamber = ChamberForGem(gem);
                ChamberProgressSnapshot? chamberState;
                if (!_chambers.TryGetValue(chamber, out chamberState) || chamberState == null)
                {
                    continue;
                }

                chamberState.GemsFencedFromChamber = checked(chamberState.GemsFencedFromChamber + lines[i].Gems.Count);
                ChamberDefinition definition;
                if (_vault.TryGetChamber(chamber, out definition) && chamberState.GemsFencedFromChamber >= definition.TotalGemCount && chamberState.State != ChamberProgressState.Emptied)
                {
                    chamberState.State = ChamberProgressState.Emptied;
                    UnlockNextChamber(chamber);
                }

                firstSaleCompleted = true;
            }

            if (firstSaleCompleted)
            {
                UpdateObjective("first-sale", 1L);
                UpdateChamberCompletionObjectives();
            }
        }

        private void OnLayerExposed(GemLayerExposedEvent evt)
        {
            ChamberProgressSnapshot? chamber;
            if (_chambers.TryGetValue(evt.Chamber, out chamber) && chamber != null && evt.LayerIndex > chamber.HighestExposedLayer)
            {
                chamber.HighestExposedLayer = evt.LayerIndex;
            }
        }

        private void OnGeodeCracked(GeodeCrackedEvent evt)
        {
            _geodesCracked = Math.Max(_geodesCracked, evt.TotalGeodesCracked);
        }

        private void OnRareGemCollected(RareGemCollectedEvent evt)
        {
            for (int i = 0; i < _rareGems.Count; i++)
            {
                if (!string.Equals(_rareGems[i].RareGemId, evt.RareGemId, StringComparison.Ordinal) || _rareGems[i].Collected)
                {
                    continue;
                }

                int slot = 0;
                var used = new HashSet<int>();
                for (int slotIndex = 0; slotIndex < _rareGems.Count; slotIndex++)
                {
                    if (_rareGems[slotIndex].Collected && _rareGems[slotIndex].DisplayCaseIndex >= 0)
                    {
                        used.Add(_rareGems[slotIndex].DisplayCaseIndex);
                    }
                }

                while (used.Contains(slot))
                {
                    slot++;
                }

                _rareGems[i].Collected = true;
                _rareGems[i].DisplayCaseIndex = slot;
                return;
            }
        }

        private void OnFacetCutCompleted(FacetCutCompletedEvent evt)
        {
            for (int i = 0; i < _facetStones.Count; i++)
            {
                if (!string.Equals(_facetStones[i].StoneId, evt.StoneId, StringComparison.Ordinal))
                {
                    continue;
                }

                _facetStones[i].CompletedCuts = Math.Max(_facetStones[i].CompletedCuts, evt.CompletedCuts);
                if (_facetStones[i].CompletedCuts >= _facetStones[i].RequiredCuts)
                {
                    _facetStones[i].CompletedCuts = _facetStones[i].RequiredCuts;
                    _facetStones[i].IsComplete = true;
                }

                UpdateObjective("first-cut", 1L);
                return;
            }
        }

        private void UnlockNextChamber(ChamberId completed)
        {
            if (completed == ChamberId.Vault)
            {
                Unlock(ChamberId.Strongroom);
            }
            else if (completed == ChamberId.Strongroom)
            {
                Unlock(ChamberId.Hoard);
            }
        }

        private void Unlock(ChamberId chamber)
        {
            ChamberProgressSnapshot? state;
            if (!_chambers.TryGetValue(chamber, out state) || state == null || state.State != ChamberProgressState.Locked)
            {
                return;
            }

            state.State = ChamberProgressState.Unlocked;
            if ((int)chamber > (int)_currentChamber)
            {
                _currentChamber = chamber;
            }

            _events.Publish(new ChamberUnlockedEvent(chamber, 0L));
        }

        private void UpdateObjective(string id, long progress)
        {
            ObjectiveSnapshot? objective;
            if (!_objectives.TryGetValue(id, out objective) || objective == null)
            {
                return;
            }

            objective.Progress = Math.Max(objective.Progress, progress);
            if (objective.TargetProgress > 0 && objective.Progress >= objective.TargetProgress && objective.Status != ObjectiveStatus.Completed)
            {
                objective.Status = ObjectiveStatus.Completed;
                _events.Publish(new ObjectiveStatusChangedEvent(Copy(objective)));
            }
            else if (objective.Status == ObjectiveStatus.Available || objective.Status == ObjectiveStatus.Hidden)
            {
                objective.Status = ObjectiveStatus.Active;
                _events.Publish(new ObjectiveStatusChangedEvent(Copy(objective)));
            }
        }

        private void UpdateChamberCompletionObjectives()
        {
            long emptied = 0L;
            foreach (KeyValuePair<ChamberId, ChamberProgressSnapshot> pair in _chambers)
            {
                if (pair.Value.State == ChamberProgressState.Emptied || pair.Value.State == ChamberProgressState.Exited)
                {
                    emptied++;
                }
            }

            UpdateObjective("empty-vault", _chambers[ChamberId.Vault].State == ChamberProgressState.Emptied ? 1L : 0L);
            UpdateObjective("empty-all-chambers", emptied);
        }

        private void InitializeChambers()
        {
            for (int i = 0; i < _vault.Chambers.Count; i++)
            {
                ChamberDefinition definition = _vault.Chambers[i];
                _chambers.Add(definition.Id, new ChamberProgressSnapshot
                {
                    Chamber = definition.Id,
                    State = definition.Id == ChamberId.Vault ? ChamberProgressState.Unlocked : ChamberProgressState.Locked,
                    HighestExposedLayer = 0,
                    GemsFencedFromChamber = 0L
                });
            }
        }

        private void InitializeObjectives()
        {
            AddObjective("first-sale", ObjectiveStatus.Active, 1L);
            AddObjective("first-cut", ObjectiveStatus.Active, 1L);
            AddObjective("empty-vault", ObjectiveStatus.Available, 1L);
            AddObjective("empty-all-chambers", ObjectiveStatus.Available, 3L);
        }

        private void AddObjective(string id, ObjectiveStatus status, long target)
        {
            _objectives.Add(id, new ObjectiveSnapshot
            {
                ObjectiveId = id,
                Status = status,
                Progress = 0L,
                TargetProgress = target
            });
        }

        private void InitializeFacetStones()
        {
            int stoneIndex = 0;
            for (int board = 0; board < FacetBoardSizes.Length; board++)
            {
                for (int indexOnBoard = 0; indexOnBoard < FacetBoardSizes[board]; indexOnBoard++, stoneIndex++)
                {
                    _facetStones.Add(new FacetStoneSnapshot
                    {
                        StoneId = "facet-" + FacetStoneNames[stoneIndex],
                        BoardIndex = board,
                        CompletedCuts = 0,
                        RequiredCuts = FacetRequiredCuts[stoneIndex],
                        InvestedCaratMilliUnits = 0L,
                        IsComplete = false
                    });
                }
            }
        }

        private void InitializeRareGems(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _rareGems.Add(new RareGemSnapshot
                {
                    RareGemId = "rare-" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Collected = false,
                    DisplayCaseIndex = -1
                });
            }
        }

        private static ChamberId ChamberForGem(GemId gem)
        {
            int value = (int)gem;
            if (value >= 1 && value <= 5)
            {
                return ChamberId.Vault;
            }

            if (value >= 6 && value <= 10)
            {
                return ChamberId.Strongroom;
            }

            return ChamberId.Hoard;
        }

        private ChamberProgressSnapshot[] CreateChamberArray()
        {
            var ids = new List<ChamberId>(_chambers.Keys);
            ids.Sort();
            var result = new ChamberProgressSnapshot[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                result[i] = Copy(_chambers[ids[i]]);
            }

            return result;
        }

        private ObjectiveSnapshot[] CreateObjectiveArray()
        {
            var ids = new List<string>(_objectives.Keys);
            ids.Sort(StringComparer.Ordinal);
            var result = new ObjectiveSnapshot[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                result[i] = Copy(_objectives[ids[i]]);
            }

            return result;
        }

        private FacetStoneSnapshot[] CreateFacetArray()
        {
            var result = new FacetStoneSnapshot[_facetStones.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = Copy(_facetStones[i]);
            }

            return result;
        }

        private RareGemSnapshot[] CreateRareArray()
        {
            var result = new RareGemSnapshot[_rareGems.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = Copy(_rareGems[i]);
            }

            return result;
        }

        private static ChamberProgressSnapshot Copy(ChamberProgressSnapshot value)
        {
            return new ChamberProgressSnapshot
            {
                Chamber = value.Chamber,
                State = value.State,
                HighestExposedLayer = value.HighestExposedLayer,
                GemsFencedFromChamber = value.GemsFencedFromChamber
            };
        }

        private static ObjectiveSnapshot Copy(ObjectiveSnapshot value)
        {
            return new ObjectiveSnapshot
            {
                ObjectiveId = value.ObjectiveId,
                Status = value.Status,
                Progress = value.Progress,
                TargetProgress = value.TargetProgress
            };
        }

        private static FacetStoneSnapshot Copy(FacetStoneSnapshot value)
        {
            return new FacetStoneSnapshot
            {
                StoneId = value.StoneId,
                BoardIndex = value.BoardIndex,
                CompletedCuts = value.CompletedCuts,
                RequiredCuts = value.RequiredCuts,
                InvestedCaratMilliUnits = value.InvestedCaratMilliUnits,
                IsComplete = value.IsComplete
            };
        }

        private static RareGemSnapshot Copy(RareGemSnapshot value)
        {
            return new RareGemSnapshot
            {
                RareGemId = value.RareGemId,
                Collected = value.Collected,
                DisplayCaseIndex = value.DisplayCaseIndex
            };
        }
    }

    public sealed class ReferenceAchievementService : IAchievementService, IShutdownService
    {
        private readonly IEventBus _events;
        private readonly ReferenceProgressionService _progression;
        private readonly Dictionary<string, AchievementSnapshot> _achievements = new Dictionary<string, AchievementSnapshot>(StringComparer.Ordinal);
        private readonly List<EventSubscription> _subscriptions = new List<EventSubscription>();

        public ReferenceAchievementService(IEventBus events, ReferenceProgressionService progression)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _progression = progression ?? throw new ArgumentNullException(nameof(progression));
            Add("first-sale", 1L);
            Add("first-purchase", 1L);
            Add("vault-cleared", 1L);
            Add("all-rare-gems", 9L);
            Add("flawless-vault-facets", 10L);
            _subscriptions.Add(events.Subscribe<GemsFencedEvent>(_ => UpdateFromProgression()));
            _subscriptions.Add(events.Subscribe<PurchaseCompletedEvent>(evt =>
            {
                if (evt.Result != null && evt.Result.Completed)
                {
                    UnlockProgress("first-purchase", 1L);
                }
            }));
            _subscriptions.Add(events.Subscribe<RareGemCollectedEvent>(_ => UpdateFromProgression()));
            _subscriptions.Add(events.Subscribe<FacetCutCompletedEvent>(_ => UpdateFromProgression()));
        }

        public bool IsUnlocked(string achievementId)
        {
            AchievementSnapshot snapshot;
            return TryGetAchievement(achievementId, out snapshot) && snapshot.IsUnlocked;
        }

        public bool TryGetAchievement(string achievementId, out AchievementSnapshot snapshot)
        {
            AchievementSnapshot? found;
            if (!string.IsNullOrWhiteSpace(achievementId) && _achievements.TryGetValue(achievementId, out found) && found != null)
            {
                snapshot = Copy(found);
                return true;
            }

            snapshot = null!;
            return false;
        }

        public IReadOnlyList<AchievementSnapshot> GetAll()
        {
            return CreateArray();
        }

        public AchievementBookSnapshot CaptureState()
        {
            return new AchievementBookSnapshot { Achievements = CreateArray() };
        }

        public void RestoreState(AchievementBookSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            AchievementSnapshot[] achievements = snapshot.Achievements ?? Array.Empty<AchievementSnapshot>();
            var replacement = new Dictionary<string, AchievementSnapshot>(StringComparer.Ordinal);
            for (int i = 0; i < achievements.Length; i++)
            {
                AchievementSnapshot achievement = achievements[i];
                if (achievement == null || string.IsNullOrWhiteSpace(achievement.AchievementId) || achievement.Progress < 0 || achievement.TargetProgress < 0 ||
                    replacement.ContainsKey(achievement.AchievementId))
                {
                    throw new ArgumentException("Achievement snapshot contains invalid state.", nameof(snapshot));
                }

                replacement.Add(achievement.AchievementId, Copy(achievement));
            }

            _achievements.Clear();
            foreach (KeyValuePair<string, AchievementSnapshot> pair in replacement)
            {
                _achievements.Add(pair.Key, pair.Value);
            }
        }

        public void Shutdown()
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions.Clear();
        }

        private void Add(string id, long target)
        {
            _achievements.Add(id, new AchievementSnapshot
            {
                AchievementId = id,
                IsUnlocked = false,
                Progress = 0L,
                TargetProgress = target,
                UnlockedAtTick = -1L
            });
        }

        private void UpdateFromProgression()
        {
            ProgressionSnapshot progression = _progression.CaptureState();
            long rareCount = 0L;
            for (int i = 0; i < progression.RareGems.Length; i++)
            {
                if (progression.RareGems[i].Collected)
                {
                    rareCount++;
                }
            }

            long completeVaultFacets = 0L;
            for (int i = 0; i < progression.FacetStones.Length; i++)
            {
                if (progression.FacetStones[i].BoardIndex == 0 && progression.FacetStones[i].IsComplete)
                {
                    completeVaultFacets++;
                }
            }

            UnlockProgress("first-sale", progression.Objectives.Length > 0 && progression.Chambers.Length > 0 && progression.GeodesCracked >= 0 && FirstSaleComplete(progression) ? 1L : 0L);
            UnlockProgress("vault-cleared", progression.Chambers.Length > 0 && progression.Chambers[0].State == ChamberProgressState.Emptied ? 1L : 0L);
            UnlockProgress("all-rare-gems", rareCount);
            UnlockProgress("flawless-vault-facets", completeVaultFacets);
        }

        private static bool FirstSaleComplete(ProgressionSnapshot progression)
        {
            for (int i = 0; i < progression.Objectives.Length; i++)
            {
                if (progression.Objectives[i].ObjectiveId == "first-sale")
                {
                    return progression.Objectives[i].Status == ObjectiveStatus.Completed;
                }
            }

            return false;
        }

        private void UnlockProgress(string id, long progress)
        {
            AchievementSnapshot? achievement;
            if (!_achievements.TryGetValue(id, out achievement) || achievement == null || achievement.IsUnlocked)
            {
                return;
            }

            achievement.Progress = Math.Max(achievement.Progress, progress);
            if (achievement.TargetProgress > 0 && achievement.Progress >= achievement.TargetProgress)
            {
                achievement.IsUnlocked = true;
                achievement.UnlockedAtTick = 0L;
                _events.Publish(new AchievementUnlockedEvent(Copy(achievement)));
            }
        }

        private AchievementSnapshot[] CreateArray()
        {
            var ids = new List<string>(_achievements.Keys);
            ids.Sort(StringComparer.Ordinal);
            var result = new AchievementSnapshot[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                result[i] = Copy(_achievements[ids[i]]);
            }

            return result;
        }

        private static AchievementSnapshot Copy(AchievementSnapshot value)
        {
            return new AchievementSnapshot
            {
                AchievementId = value.AchievementId,
                IsUnlocked = value.IsUnlocked,
                Progress = value.Progress,
                TargetProgress = value.TargetProgress,
                UnlockedAtTick = value.UnlockedAtTick
            };
        }
    }
}
