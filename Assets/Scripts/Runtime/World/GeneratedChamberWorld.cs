#nullable enable

using StealEveryGem.Data;

namespace StealEveryGem.World
{
    internal sealed class GeneratedChamberWorld
    {
        public GeneratedChamberWorld(
            ChamberDefinition definition,
            ChamberSpatialProfile profile,
            bool[] activeColumns,
            int[] activeColumnIndices,
            GemLode[][] lodesByLayer,
            long[] originalCounts,
            int[] densityWeights)
        {
            Definition = definition;
            Profile = profile;
            ActiveColumns = activeColumns;
            ActiveColumnIndices = activeColumnIndices;
            LodesByLayer = lodesByLayer;
            OriginalCounts = originalCounts;
            DensityWeights = densityWeights;
        }

        public ChamberDefinition Definition { get; }

        public ChamberSpatialProfile Profile { get; }

        public bool[] ActiveColumns { get; }

        public int[] ActiveColumnIndices { get; }

        public GemLode[][] LodesByLayer { get; }

        /// <summary>Flat column-major counts: columnIndex * LayerCount + layerIndex.</summary>
        public long[] OriginalCounts { get; }

        /// <summary>Bounded relative count-density weight for each horizontal column, centered near 1024.</summary>
        public int[] DensityWeights { get; }

        public int GetCellIndex(int columnIndex, int layerIndex)
        {
            return columnIndex * WorldUnits.LayerCount + layerIndex;
        }
    }
}
