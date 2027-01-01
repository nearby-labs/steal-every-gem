using System;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public readonly struct GemChunkExtraction
    {
        public GemChunkExtraction(GemChunkCoord coord, long removedCount, long remainingCount, int version)
        {
            Coord = coord;
            RemovedCount = removedCount;
            RemainingCount = remainingCount;
            Version = version;
        }

        public GemChunkCoord Coord { get; }
        public long RemovedCount { get; }
        public long RemainingCount { get; }
        public int Version { get; }
    }
}
