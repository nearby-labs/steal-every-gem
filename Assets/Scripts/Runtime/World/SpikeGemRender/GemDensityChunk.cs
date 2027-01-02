using System;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public sealed class GemDensityChunk
    {
        private readonly GemDepositCell[] _cells;

        public GemDensityChunk(GemChunkCoord coord, GemDepositCell[] cells)
            : this(coord, cells, 0)
        {
        }

        internal GemDensityChunk(GemChunkCoord coord, GemDepositCell[] cells, int version)
        {
            Coord = coord;
            _cells = cells != null ? (GemDepositCell[])cells.Clone() : throw new ArgumentNullException(nameof(cells));
            Version = version;
            RecountTotals();
        }

        public GemChunkCoord Coord { get; }
        public int CellCount => _cells.Length;
        public long InitialCount { get; private set; }
        public long RemainingCount { get; private set; }
        public int Version { get; private set; }
        public float Density => InitialCount <= 0 ? 0f : Math.Min(1f, RemainingCount / (float)InitialCount);

        public GemDepositCell GetCell(int index)
        {
            if (index < 0 || index >= _cells.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _cells[index];
        }

        internal long RemoveFromCell(int index, long requestedCount)
        {
            if (requestedCount <= 0)
            {
                return 0;
            }

            var cell = _cells[index];
            var removed = Math.Min(requestedCount, cell.RemainingCount);
            if (removed <= 0)
            {
                return 0;
            }

            cell.RemainingCount -= removed;
            _cells[index] = cell;
            RemainingCount -= removed;
            return removed;
        }

        internal void RestoreCellRemaining(int index, long remainingCount)
        {
            if (index < 0 || index >= _cells.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            GemDepositCell cell = _cells[index];
            if (remainingCount < 0 || remainingCount > cell.InitialCount)
            {
                throw new ArgumentOutOfRangeException(nameof(remainingCount), "Cell remaining count must stay within its initial count.");
            }

            cell.RemainingCount = remainingCount;
            _cells[index] = cell;
        }

        internal void MarkExcavated()
        {
            Version++;
        }

        internal void RecountTotals()
        {
            var initial = 0L;
            var remaining = 0L;
            for (var i = 0; i < _cells.Length; i++)
            {
                initial += _cells[i].InitialCount;
                remaining += _cells[i].RemainingCount;
            }

            InitialCount = initial;
            RemainingCount = remaining;
        }

        internal GemDepositCell[] CopyCells()
        {
            return (GemDepositCell[])_cells.Clone();
        }
    }
}
