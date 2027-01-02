using System;

namespace StealEveryGem.PlayableCore
{
    /// <summary>Player-facing FACETS state text, kept out of the view so it can be tested.</summary>
    public static class FacetLabels
    {
        public static string Tab(GameSimulation simulation, FacetBoardDefinition board)
        {
            if (!simulation.IsFacetBoardUnlocked(board))
            {
                return $"{board.DisplayName} · LOCKED";
            }

            int cuts = 0;
            foreach (FacetStoneDefinition stone in board.Stones)
            {
                cuts += simulation.Facets.CutsInStone(stone);
            }

            return $"{board.DisplayName} · {cuts}/{board.FacetCount}";
        }

        /// <summary>What blocks the whole stone, or an empty string when nothing does.</summary>
        public static string StoneLock(GameSimulation simulation, FacetStoneDefinition stone)
        {
            FacetBoardDefinition board = FacetCatalog.GetBoard(stone.Board);
            if (!simulation.IsFacetBoardUnlocked(board))
            {
                return $"REACH {board.DisplayName} TO UNLOCK";
            }

            return stone.RequiredTool.HasValue && !simulation.Economy.OwnsTool(stone.RequiredTool.Value)
                ? "BUY AT BLACK MARKET"
                : string.Empty;
        }

        public static string Action(GameSimulation simulation, FacetDefinition facet)
        {
            return simulation.GetFacetStatus(facet) switch
            {
                FacetStatus.Cut => "CUT",
                FacetStatus.Available => $"CUT FOR {facet.CostCarats} CT",
                FacetStatus.NeedsCarats => $"NEED {facet.CostCarats - simulation.CaratBalance} MORE CT",
                FacetStatus.RingLocked => $"CUT {facet.RequiredStoneCuts - simulation.Facets.CutsInStone(facet.Stone)} MORE HERE FIRST",
                FacetStatus.ToolLocked => "BUY THE TOOL FIRST",
                FacetStatus.BoardLocked => $"REACH {FacetCatalog.GetBoard(facet.Stone.Board).DisplayName} FIRST",
                _ => throw new ArgumentOutOfRangeException(nameof(facet)),
            };
        }

        /// <summary>True when a single-gem price bonus can no longer pay out because every such gem is sold.</summary>
        public static bool IsSoldOut(GameSimulation simulation, FacetEffect effect)
        {
            return effect.Kind == FacetEffectKind.GemValue
                && simulation.Economy.FencedCounts[effect.Gem] >= GemCatalog.Get(effect.Gem).Count;
        }
    }
}
