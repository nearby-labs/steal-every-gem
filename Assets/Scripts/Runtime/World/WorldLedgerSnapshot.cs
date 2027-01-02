#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.World
{
    /// <summary>
    /// Rich world snapshot. The flat count array is indexed as columnIndex * LayerCount + layerIndex and includes
    /// inactive slots as zeroes so corruption cannot silently shift columns.
    /// </summary>
    [Serializable]
    public sealed class ChamberWorldSnapshot
    {
        public ChamberId Chamber;
        public long[] RemainingByColumnLayer = Array.Empty<long>();
        public bool[] LayerDiscovered = Array.Empty<bool>();
    }

    [Serializable]
    public sealed class WorldLedgerSnapshot
    {
        public long GenerationSeedBits;
        public ChamberWorldSnapshot[] Chambers = Array.Empty<ChamberWorldSnapshot>();
    }
}
