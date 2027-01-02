#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Deterministic FACETS board presentation model. It supports any number of board pages reported by progression
    /// (including the corrected 10+6+4 research layout), never invents effect previews, and delegates cuts to an
    /// authoritative command adapter when one is registered.
    /// </summary>
    public sealed class FacetBoardStateService : IInitializableService, IStartableService, ITickableService, IShutdownService
    {
        private readonly UiSubscriptionBag _subscriptions = new UiSubscriptionBag();
        private readonly Dictionary<string, FacetStoneRecord> _stones = new Dictionary<string, FacetStoneRecord>(StringComparer.Ordinal);
        private readonly List<FacetStoneRecord> _orderedScratch = new List<FacetStoneRecord>(24);
        private readonly List<int> _boardIndicesScratch = new List<int>(4);
        private readonly List<FacetNodeViewModel> _nodeScratch = new List<FacetNodeViewModel>(16);

        private IEventBus? _events;
        private IProgressionService? _progression;
        private IEconomyService? _economy;
        private IFacetCutCommandService? _cutCommands;
        private IFacetPresentationProvider? _presentation;
        private UiFormattingService? _formatting;
        private long _caratMilliUnits;
        private int _boardOrderIndex;
        private string _selectedStoneId = string.Empty;
        private string _statusMessage = string.Empty;
        private bool _dirty = true;

        public int LocalPlayerIndex { get; set; }

        public FacetBoardFilter Filter { get; private set; } = FacetBoardFilter.All;

        public int StateVersion { get; private set; }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            context.Services.TryResolve(out _progression);
            context.Services.TryResolve(out _economy);
            context.Services.TryResolve(out _cutCommands);
            context.Services.TryResolve(out _presentation);
            context.Services.TryResolve(out _formatting);

            _subscriptions.Add(context.Events.Subscribe<WalletBalanceChangedEvent>(OnWalletBalanceChanged));
            _subscriptions.Add(context.Events.Subscribe<FacetCutCompletedEvent>(OnFacetCutCompleted));
        }

        public void Start()
        {
            SyncFromProgression();
            FlushChanges();
        }

        public void Tick(GameTick tick)
        {
            FlushChanges();
        }

        public void Shutdown()
        {
            _subscriptions.Dispose();
        }

        public void SyncFromProgression()
        {
            if (_economy != null)
            {
                _caratMilliUnits = _economy.SharedWallet.GetBalance(CurrencyKind.Carats);
            }

            if (_progression == null)
            {
                MarkDirty();
                return;
            }

            ProgressionSnapshot snapshot = _progression.CaptureState();
            FacetStoneSnapshot[] stones = snapshot.FacetStones ?? Array.Empty<FacetStoneSnapshot>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < stones.Length; i++)
            {
                if (stones[i] == null || string.IsNullOrWhiteSpace(stones[i].StoneId))
                {
                    continue;
                }

                seen.Add(stones[i].StoneId);
                UpsertStone(stones[i], i);
            }

            if (seen.Count > 0)
            {
                var remove = new List<string>();
                foreach (KeyValuePair<string, FacetStoneRecord> pair in _stones)
                {
                    if (!seen.Contains(pair.Key))
                    {
                        remove.Add(pair.Key);
                    }
                }

                for (int i = 0; i < remove.Count; i++)
                {
                    _stones.Remove(remove[i]);
                }
            }

            ClampBoardAndSelection();
            MarkDirty();
        }

        public void CycleBoard(int delta)
        {
            RebuildBoardIndices();
            if (_boardIndicesScratch.Count == 0)
            {
                return;
            }

            int count = _boardIndicesScratch.Count;
            _boardOrderIndex = ((_boardOrderIndex + delta) % count + count) % count;
            _selectedStoneId = string.Empty;
            ClampBoardAndSelection();
            MarkDirty();
        }

        public void SetFilter(FacetBoardFilter filter)
        {
            if (!Enum.IsDefined(typeof(FacetBoardFilter), filter) || Filter == filter)
            {
                return;
            }

            Filter = filter;
            ClampSelectionOnly();
            MarkDirty();
        }

        public void SelectStone(string stoneId)
        {
            if (!string.IsNullOrWhiteSpace(stoneId) && _stones.ContainsKey(stoneId) && !string.Equals(_selectedStoneId, stoneId, StringComparison.Ordinal))
            {
                _selectedStoneId = stoneId;
                MarkDirty();
            }
        }

        public void SelectNext(int delta)
        {
            FacetBoardSnapshot snapshot = CaptureSnapshot();
            if (snapshot.Nodes.Length == 0)
            {
                return;
            }

            int current = snapshot.SelectedNodeIndex >= 0 ? snapshot.SelectedNodeIndex : 0;
            int next = ((current + delta) % snapshot.Nodes.Length + snapshot.Nodes.Length) % snapshot.Nodes.Length;
            _selectedStoneId = snapshot.Nodes[next].StoneId;
            MarkDirty();
        }

        public bool TryCutSelected(out string failureReason)
        {
            FacetBoardSnapshot snapshot = CaptureSnapshot();
            if (snapshot.SelectedNodeIndex < 0 || snapshot.SelectedNodeIndex >= snapshot.Nodes.Length)
            {
                failureReason = "No facet stone is selected.";
                _statusMessage = failureReason;
                MarkDirty();
                return false;
            }

            FacetNodeViewModel node = snapshot.Nodes[snapshot.SelectedNodeIndex];
            if (node.VisualState == FacetNodeVisualState.Cut)
            {
                failureReason = "That stone is already fully cut.";
                _statusMessage = failureReason;
                MarkDirty();
                return false;
            }

            if (_cutCommands == null)
            {
                failureReason = "Facet cutting requires the progression command integration service.";
                _statusMessage = failureReason;
                MarkDirty();
                return false;
            }

            FacetCutCommandResult result = _cutCommands.TryCut(node.StoneId, LocalPlayerIndex);
            if (!result.Accepted)
            {
                failureReason = string.IsNullOrWhiteSpace(result.FailureReason) ? "The cut was not accepted." : result.FailureReason;
                _statusMessage = failureReason;
                MarkDirty();
                return false;
            }

            failureReason = string.Empty;
            _statusMessage = "Cut accepted.";
            MarkDirty();
            return true;
        }

        public FacetBoardSnapshot CaptureSnapshot()
        {
            RebuildBoardIndices();
            int boardCount = Math.Max(1, _boardIndicesScratch.Count);
            int boardIndex = _boardIndicesScratch.Count == 0 ? 0 : _boardIndicesScratch[Math.Min(_boardOrderIndex, _boardIndicesScratch.Count - 1)];
            BuildVisibleNodes(boardIndex, _nodeScratch);

            int selectedIndex = -1;
            for (int i = 0; i < _nodeScratch.Count; i++)
            {
                if (string.Equals(_nodeScratch[i].StoneId, _selectedStoneId, StringComparison.Ordinal))
                {
                    selectedIndex = i;
                    break;
                }
            }

            if (selectedIndex < 0 && _nodeScratch.Count > 0)
            {
                selectedIndex = 0;
            }

            var nodes = new FacetNodeViewModel[_nodeScratch.Count];
            for (int i = 0; i < _nodeScratch.Count; i++)
            {
                FacetNodeViewModel node = _nodeScratch[i];
                nodes[i] = new FacetNodeViewModel(
                    node.StoneId,
                    node.DisplayName,
                    node.Category,
                    node.BoardIndex,
                    node.CompletedCuts,
                    node.RequiredCuts,
                    node.InvestedCaratMilliUnits,
                    node.VisualState,
                    node.EffectSummary,
                    node.CurrentValueText,
                    node.NextValueText,
                    node.NextCutCostMilliCarats,
                    node.UnavailableReason,
                    i == selectedIndex);
            }

            if (selectedIndex >= 0 && selectedIndex < nodes.Length)
            {
                _selectedStoneId = nodes[selectedIndex].StoneId;
            }

            return new FacetBoardSnapshot(
                boardIndex,
                boardCount,
                _caratMilliUnits,
                -1L,
                nodes,
                selectedIndex,
                Filter,
                _statusMessage,
                "CLOSE",
                StateVersion);
        }

        public void FlushChanges()
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            StateVersion++;
            _events?.Publish(new FacetBoardStateChangedEvent(StateVersion));
        }

        private void BuildVisibleNodes(int boardIndex, List<FacetNodeViewModel> output)
        {
            output.Clear();
            _orderedScratch.Clear();
            foreach (KeyValuePair<string, FacetStoneRecord> pair in _stones)
            {
                if (pair.Value.Snapshot.BoardIndex == boardIndex)
                {
                    _orderedScratch.Add(pair.Value);
                }
            }

            _orderedScratch.Sort(CompareRecords);
            for (int i = 0; i < _orderedScratch.Count; i++)
            {
                FacetNodeViewModel node = BuildNode(_orderedScratch[i]);
                if (PassesFilter(node))
                {
                    output.Add(node);
                }
            }
        }

        private FacetNodeViewModel BuildNode(FacetStoneRecord record)
        {
            FacetStoneSnapshot snapshot = record.Snapshot;
            int nextCutIndex = Math.Min(snapshot.CompletedCuts + 1, Math.Max(1, snapshot.RequiredCuts));
            FacetPresentation presentation = default;
            bool hasPresentation = _presentation != null && _presentation.TryGetPresentation(snapshot.StoneId, nextCutIndex, out presentation);
            string displayName = hasPresentation && !string.IsNullOrWhiteSpace(presentation.DisplayName)
                ? presentation.DisplayName
                : UiTextUtility.HumanizeIdentifier(snapshot.StoneId, "Facet Stone");
            string category = hasPresentation && !string.IsNullOrWhiteSpace(presentation.Category)
                ? presentation.Category
                : InferCategory(snapshot.StoneId);

            bool canCommand = false;
            string commandReason = "Facet cutting requires the progression command integration service.";
            if (_cutCommands != null)
            {
                canCommand = _cutCommands.CanCut(snapshot.StoneId, LocalPlayerIndex, out commandReason);
            }

            FacetNodeVisualState state;
            string unavailable = string.Empty;
            if (snapshot.IsComplete || (snapshot.RequiredCuts > 0 && snapshot.CompletedCuts >= snapshot.RequiredCuts))
            {
                state = FacetNodeVisualState.Cut;
                unavailable = "CUT";
            }
            else if (hasPresentation && presentation.IsLocked)
            {
                state = FacetNodeVisualState.Locked;
                unavailable = string.IsNullOrWhiteSpace(presentation.LockedReason) ? "LOCKED" : presentation.LockedReason;
            }
            else
            {
                bool affordable = hasPresentation && _caratMilliUnits >= presentation.NextCutCostMilliCarats;
                if (!hasPresentation)
                {
                    affordable = false;
                    unavailable = "PREVIEW DATA REQUIRED";
                }
                else if (!affordable)
                {
                    unavailable = "NEED " + FormatCarats(presentation.NextCutCostMilliCarats - _caratMilliUnits) + " MORE";
                }
                else if (!canCommand)
                {
                    unavailable = string.IsNullOrWhiteSpace(commandReason) ? "CUT UNAVAILABLE" : commandReason;
                }

                state = affordable && canCommand ? FacetNodeVisualState.UncutAffordable : FacetNodeVisualState.UncutUnaffordable;
            }

            return new FacetNodeViewModel(
                snapshot.StoneId,
                displayName,
                category,
                snapshot.BoardIndex,
                snapshot.CompletedCuts,
                snapshot.RequiredCuts,
                snapshot.InvestedCaratMilliUnits,
                state,
                hasPresentation ? presentation.EffectSummary : string.Empty,
                hasPresentation ? presentation.CurrentValueText : string.Empty,
                hasPresentation ? presentation.NextValueText : string.Empty,
                hasPresentation ? presentation.NextCutCostMilliCarats : 0L,
                unavailable,
                false);
        }

        private bool PassesFilter(FacetNodeViewModel node)
        {
            switch (Filter)
            {
                case FacetBoardFilter.All:
                    return node.VisualState != FacetNodeVisualState.Hidden;
                case FacetBoardFilter.Affordable:
                    return node.VisualState == FacetNodeVisualState.UncutAffordable;
                case FacetBoardFilter.Uncut:
                    return node.VisualState == FacetNodeVisualState.UncutAffordable || node.VisualState == FacetNodeVisualState.UncutUnaffordable;
                case FacetBoardFilter.Tools:
                    return string.Equals(node.Category, "Tools", StringComparison.OrdinalIgnoreCase);
                case FacetBoardFilter.Economy:
                    return string.Equals(node.Category, "Economy", StringComparison.OrdinalIgnoreCase);
                case FacetBoardFilter.Automation:
                    return string.Equals(node.Category, "Automation", StringComparison.OrdinalIgnoreCase);
                default:
                    return true;
            }
        }

        private void UpsertStone(FacetStoneSnapshot source, int sequence)
        {
            FacetStoneRecord existing;
            if (_stones.TryGetValue(source.StoneId, out existing))
            {
                existing.Update(source);
                return;
            }

            _stones.Add(source.StoneId, new FacetStoneRecord(Clone(source), sequence));
        }

        private void OnWalletBalanceChanged(WalletBalanceChangedEvent eventData)
        {
            if (eventData.Kind == CurrencyKind.Carats)
            {
                _caratMilliUnits = eventData.BalanceMinorUnits;
                MarkDirty();
            }
        }

        private void OnFacetCutCompleted(FacetCutCompletedEvent eventData)
        {
            FacetStoneRecord record;
            if (_stones.TryGetValue(eventData.StoneId, out record))
            {
                record.Snapshot.CompletedCuts = eventData.CompletedCuts;
                record.Snapshot.IsComplete = eventData.StoneComplete;
            }

            SyncFromProgression();
        }

        private void RebuildBoardIndices()
        {
            _boardIndicesScratch.Clear();
            foreach (KeyValuePair<string, FacetStoneRecord> pair in _stones)
            {
                int board = pair.Value.Snapshot.BoardIndex;
                bool present = false;
                for (int i = 0; i < _boardIndicesScratch.Count; i++)
                {
                    if (_boardIndicesScratch[i] == board)
                    {
                        present = true;
                        break;
                    }
                }

                if (!present)
                {
                    _boardIndicesScratch.Add(board);
                }
            }

            _boardIndicesScratch.Sort();
        }

        private void ClampBoardAndSelection()
        {
            RebuildBoardIndices();
            if (_boardIndicesScratch.Count == 0)
            {
                _boardOrderIndex = 0;
            }
            else
            {
                _boardOrderIndex = Math.Max(0, Math.Min(_boardOrderIndex, _boardIndicesScratch.Count - 1));
            }

            ClampSelectionOnly();
        }

        private void ClampSelectionOnly()
        {
            if (string.IsNullOrEmpty(_selectedStoneId))
            {
                return;
            }

            if (!_stones.ContainsKey(_selectedStoneId))
            {
                _selectedStoneId = string.Empty;
            }
        }

        private static int CompareRecords(FacetStoneRecord left, FacetStoneRecord right)
        {
            int board = left.Snapshot.BoardIndex.CompareTo(right.Snapshot.BoardIndex);
            if (board != 0)
            {
                return board;
            }

            int sequence = left.Sequence.CompareTo(right.Sequence);
            return sequence != 0 ? sequence : string.CompareOrdinal(left.Snapshot.StoneId, right.Snapshot.StoneId);
        }

        private static string InferCategory(string stoneId)
        {
            string key = UiTextUtility.NormalizeKey(stoneId);
            if (key.Contains("phantom") || key.Contains("drone") || key.Contains("intake") || key.Contains("chute") ||
                key.Contains("swarm") || key.Contains("pointer") || key.Contains("lance") || key.Contains("launcher") || key.Contains("lift"))
            {
                return "Automation";
            }

            if (key.Contains("hand") || key.Contains("bucket") || key.Contains("suitcase") || key.Contains("vac") || key.Contains("net") || key.Contains("tool"))
            {
                return "Tools";
            }

            if (key.Contains("bag") || key.Contains("fence") || key.Contains("carat") || key.Contains("value") || key.Contains("momentum") || key.Contains("counting"))
            {
                return "Economy";
            }

            return "General";
        }

        private string FormatCarats(long milliUnits)
        {
            decimal carats = milliUnits / 1000m;
            return carats.ToString("0.###", _formatting != null ? _formatting.Culture : System.Globalization.CultureInfo.InvariantCulture) + " ct";
        }

        private static FacetStoneSnapshot Clone(FacetStoneSnapshot source)
        {
            return new FacetStoneSnapshot
            {
                StoneId = source.StoneId,
                BoardIndex = source.BoardIndex,
                CompletedCuts = source.CompletedCuts,
                RequiredCuts = source.RequiredCuts,
                InvestedCaratMilliUnits = source.InvestedCaratMilliUnits,
                IsComplete = source.IsComplete
            };
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private sealed class FacetStoneRecord
        {
            public FacetStoneRecord(FacetStoneSnapshot snapshot, int sequence)
            {
                Snapshot = snapshot;
                Sequence = sequence;
            }

            public FacetStoneSnapshot Snapshot { get; private set; }

            public int Sequence { get; }

            public void Update(FacetStoneSnapshot source)
            {
                Snapshot.StoneId = source.StoneId;
                Snapshot.BoardIndex = source.BoardIndex;
                Snapshot.CompletedCuts = source.CompletedCuts;
                Snapshot.RequiredCuts = source.RequiredCuts;
                Snapshot.InvestedCaratMilliUnits = source.InvestedCaratMilliUnits;
                Snapshot.IsComplete = source.IsComplete;
            }
        }
    }
}
