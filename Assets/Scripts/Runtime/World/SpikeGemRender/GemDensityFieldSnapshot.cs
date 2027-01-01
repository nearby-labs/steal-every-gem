using System;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public sealed class GemDensityFieldSnapshot
    {
        public GemDensityFieldSnapshot()
        {
            Chunks = Array.Empty<GemDensityChunkSnapshot>();
        }

        public GemDensityFieldSnapshot(GemDensityFieldSettings settings, GemDensityChunkSnapshot[] chunks)
        {
            Settings = settings;
            Chunks = chunks ?? Array.Empty<GemDensityChunkSnapshot>();
        }

        public GemDensityFieldSettings Settings;
        public GemDensityChunkSnapshot[] Chunks;
    }

    [Serializable]
    public sealed class GemDensityChunkSnapshot
    {
        public GemDensityChunkSnapshot()
        {
            Cells = Array.Empty<GemDepositCell>();
        }

        public GemDensityChunkSnapshot(GemChunkCoord coord, GemDepositCell[] cells, int version)
        {
            Coord = coord;
            Cells = cells != null ? (GemDepositCell[])cells.Clone() : Array.Empty<GemDepositCell>();
            Version = version;
        }

        public GemChunkCoord Coord;
        public GemDepositCell[] Cells;
        public int Version;
    }
}
