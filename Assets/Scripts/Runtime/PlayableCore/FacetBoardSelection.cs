using System;

namespace StealEveryGem.PlayableCore
{
    /// <summary>Keyboard/mouse focus on the FACETS boards, independent of any UI toolkit.</summary>
    public sealed class FacetBoardSelection
    {
        public const int StonesPerRow = 5;
        public const int SocketRows = FacetCatalog.VaultStoneFacetCount / FacetCatalog.FacetsPerRing;

        public FacetBoardDefinition Board { get; private set; } = FacetCatalog.Boards[0];
        public FacetDefinition Facet { get; private set; } = FacetCatalog.Boards[0].Stones[0].Facets[0];

        public void SelectBoard(int index)
        {
            Board = FacetCatalog.Boards[Math.Clamp(index, 0, FacetCatalog.Boards.Count - 1)];
            Facet = Board.Stones[0].Facets[0];
        }

        public void CycleBoard(int direction)
        {
            int count = FacetCatalog.Boards.Count;
            SelectBoard((((int)Board.Id + direction) % count + count) % count);
        }

        public void Focus(FacetDefinition facet)
        {
            Board = FacetCatalog.GetBoard(facet.Stone.Board);
            Facet = facet;
        }

        /// <summary>Moves across sockets and stones as one grid, skipping gaps; stops at the edge.</summary>
        public bool Move(int columns, int rows)
        {
            if (columns == 0 && rows == 0)
            {
                return false;
            }

            int stone = 0;
            while (!ReferenceEquals(Board.Stones[stone], Facet.Stone))
            {
                stone++;
            }

            int column = stone % StonesPerRow * FacetCatalog.FacetsPerRing + Facet.IndexInStone % FacetCatalog.FacetsPerRing;
            int row = stone / StonesPerRow * SocketRows + Facet.Ring;
            int columnCount = StonesPerRow * FacetCatalog.FacetsPerRing;
            int rowCount = (Board.Stones.Count + StonesPerRow - 1) / StonesPerRow * SocketRows;
            while (true)
            {
                column += columns;
                row += rows;
                if (column < 0 || row < 0 || column >= columnCount || row >= rowCount)
                {
                    return false;
                }

                int targetStone = row / SocketRows * StonesPerRow + column / FacetCatalog.FacetsPerRing;
                int socket = row % SocketRows * FacetCatalog.FacetsPerRing + column % FacetCatalog.FacetsPerRing;
                if (targetStone < Board.Stones.Count && socket < Board.Stones[targetStone].Facets.Count)
                {
                    Facet = Board.Stones[targetStone].Facets[socket];
                    return true;
                }
            }
        }
    }
}
