#nullable enable

namespace StealEveryGem.World
{
    /// <summary>
    /// Shared integer units used by the deterministic world simulation.
    /// Fixed-point normalized coordinates are 16.16; excavation radii are milli-chunk-scaled at 1/1024 chunks.
    /// </summary>
    public static class WorldUnits
    {
        public const int LayerCount = 5;
        public const int FixedPointScale = 65536;
        public const int ChunkRadiusScale = 1024;

        public static float FixedToFloat(int value)
        {
            return value / (float)FixedPointScale;
        }

        public static int ClampLayerIndex(int layerIndex)
        {
            if (layerIndex < 0)
            {
                return 0;
            }

            return layerIndex >= LayerCount ? LayerCount - 1 : layerIndex;
        }
    }
}
