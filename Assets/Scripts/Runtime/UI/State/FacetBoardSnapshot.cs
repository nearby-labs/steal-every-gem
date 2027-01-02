#nullable enable

using System;

namespace StealEveryGem.UI
{
    public readonly struct FacetNodeViewModel
    {
        public FacetNodeViewModel(
            string stoneId,
            string displayName,
            string category,
            int boardIndex,
            int completedCuts,
            int requiredCuts,
            long investedCaratMilliUnits,
            FacetNodeVisualState visualState,
            string effectSummary,
            string currentValueText,
            string nextValueText,
            long nextCutCostMilliCarats,
            string unavailableReason,
            bool selected)
        {
            StoneId = stoneId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Category = category ?? string.Empty;
            BoardIndex = boardIndex;
            CompletedCuts = completedCuts;
            RequiredCuts = requiredCuts;
            InvestedCaratMilliUnits = investedCaratMilliUnits;
            VisualState = visualState;
            EffectSummary = effectSummary ?? string.Empty;
            CurrentValueText = currentValueText ?? string.Empty;
            NextValueText = nextValueText ?? string.Empty;
            NextCutCostMilliCarats = nextCutCostMilliCarats;
            UnavailableReason = unavailableReason ?? string.Empty;
            Selected = selected;
        }

        public string StoneId { get; }

        public string DisplayName { get; }

        public string Category { get; }

        public int BoardIndex { get; }

        public int CompletedCuts { get; }

        public int RequiredCuts { get; }

        public long InvestedCaratMilliUnits { get; }

        public FacetNodeVisualState VisualState { get; }

        public string EffectSummary { get; }

        public string CurrentValueText { get; }

        public string NextValueText { get; }

        public long NextCutCostMilliCarats { get; }

        public string UnavailableReason { get; }

        public bool Selected { get; }

        public string ProgressText => RequiredCuts > 0 ? CompletedCuts + "/" + RequiredCuts : "0/0";
    }

    public readonly struct FacetBoardSnapshot
    {
        public FacetBoardSnapshot(
            int boardIndex,
            int boardCount,
            long caratMilliUnits,
            long gemsToNextCarat,
            FacetNodeViewModel[] nodes,
            int selectedNodeIndex,
            FacetBoardFilter filter,
            string statusMessage,
            string closeHint,
            int stateVersion)
        {
            BoardIndex = boardIndex;
            BoardCount = Math.Max(1, boardCount);
            CaratMilliUnits = caratMilliUnits;
            GemsToNextCarat = gemsToNextCarat;
            Nodes = nodes ?? Array.Empty<FacetNodeViewModel>();
            SelectedNodeIndex = selectedNodeIndex;
            Filter = filter;
            StatusMessage = statusMessage ?? string.Empty;
            CloseHint = closeHint ?? string.Empty;
            StateVersion = stateVersion;
        }

        public int BoardIndex { get; }

        public int BoardCount { get; }

        public long CaratMilliUnits { get; }

        /// <summary>-1 means the progression contract has not exposed this value yet.</summary>
        public long GemsToNextCarat { get; }

        public FacetNodeViewModel[] Nodes { get; }

        public int SelectedNodeIndex { get; }

        public FacetBoardFilter Filter { get; }

        public string StatusMessage { get; }

        public string CloseHint { get; }

        public int StateVersion { get; }

        public static FacetBoardSnapshot Empty => new FacetBoardSnapshot(
            0,
            1,
            0L,
            -1L,
            Array.Empty<FacetNodeViewModel>(),
            -1,
            FacetBoardFilter.All,
            string.Empty,
            string.Empty,
            0);
    }
}
