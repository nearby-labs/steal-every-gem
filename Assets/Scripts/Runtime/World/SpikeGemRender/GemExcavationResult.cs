using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    public sealed class GemExcavationResult
    {
        public GemExcavationResult(Vector3 center, float radius, long requestedCount, long removedCount, long remainingCount, GemChunkExtraction[] chunks, long[] removedByLayer = null)
        {
            Center = center;
            Radius = radius;
            RequestedCount = requestedCount;
            RemovedCount = removedCount;
            RemainingCount = remainingCount;
            Chunks = chunks ?? Array.Empty<GemChunkExtraction>();
            RemovedByLayer = removedByLayer != null ? (long[])removedByLayer.Clone() : Array.Empty<long>();
        }

        public Vector3 Center { get; }
        public float Radius { get; }
        public long RequestedCount { get; }
        public long RemovedCount { get; }
        public long RemainingCount { get; }
        public GemChunkExtraction[] Chunks { get; }
        public long[] RemovedByLayer { get; }
        public bool RemovedAny => RemovedCount > 0;
    }
}
