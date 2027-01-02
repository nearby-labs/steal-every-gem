#nullable enable

using StealEveryGem.Data;

namespace StealEveryGem.Progression.Content
{
    /// <summary>
    /// One individually purchasable polygon/face on the cutting board.
    /// </summary>
    public sealed class FacetDefinition
    {
        public FacetDefinition(
            string facetId,
            string stoneId,
            int stoneFacetIndex,
            int chainIndex,
            int chainStep,
            string displayName,
            string description,
            long costCaratMilliUnits,
            ProgressionEffect effect,
            string previewBefore,
            string previewAfter,
            string requiredUnlockKey,
            string prerequisiteFacetId,
            bool isCapstone)
        {
            FacetId = facetId ?? string.Empty;
            StoneId = stoneId ?? string.Empty;
            StoneFacetIndex = stoneFacetIndex;
            ChainIndex = chainIndex;
            ChainStep = chainStep;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            CostCaratMilliUnits = costCaratMilliUnits;
            Effect = effect;
            PreviewBefore = previewBefore ?? string.Empty;
            PreviewAfter = previewAfter ?? string.Empty;
            RequiredUnlockKey = requiredUnlockKey ?? string.Empty;
            PrerequisiteFacetId = prerequisiteFacetId ?? string.Empty;
            IsCapstone = isCapstone;
        }

        public string FacetId { get; }

        public string StoneId { get; }

        public int StoneFacetIndex { get; }

        public int ChainIndex { get; }

        public int ChainStep { get; }

        public string DisplayName { get; }

        public string Description { get; }

        public long CostCaratMilliUnits { get; }

        public ProgressionEffect Effect { get; }

        public string PreviewBefore { get; }

        public string PreviewAfter { get; }

        public string RequiredUnlockKey { get; }

        public string PrerequisiteFacetId { get; }

        public bool IsCapstone { get; }
    }

    public sealed class FacetStoneDefinition
    {
        public FacetStoneDefinition(
            string stoneId,
            string displayName,
            string subtitle,
            ChamberId boardChamber,
            int boardPageIndex,
            int stoneIndexOnBoard,
            int globalStoneIndex,
            string systemUnlockKey,
            string accentColorHex,
            FacetDefinition[] facets)
        {
            StoneId = stoneId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Subtitle = subtitle ?? string.Empty;
            BoardChamber = boardChamber;
            BoardPageIndex = boardPageIndex;
            StoneIndexOnBoard = stoneIndexOnBoard;
            GlobalStoneIndex = globalStoneIndex;
            SystemUnlockKey = systemUnlockKey ?? string.Empty;
            AccentColorHex = accentColorHex ?? string.Empty;
            Facets = facets != null ? (FacetDefinition[])facets.Clone() : new FacetDefinition[0];
        }

        public string StoneId { get; }

        public string DisplayName { get; }

        public string Subtitle { get; }

        public ChamberId BoardChamber { get; }

        public int BoardPageIndex { get; }

        public int StoneIndexOnBoard { get; }

        public int GlobalStoneIndex { get; }

        public string SystemUnlockKey { get; }

        public string AccentColorHex { get; }

        public FacetDefinition[] Facets { get; }
    }
}
