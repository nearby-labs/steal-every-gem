#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.World
{
    /// <summary>
    /// Logical and presentation-scale spatial mapping for one chamber. X/Z are integer columns over an elliptical
    /// footprint; the contract coordinate Y is the logical gem layer index (0 is the uppermost layer).
    /// </summary>
    public sealed class ChamberSpatialProfile
    {
        public ChamberSpatialProfile(
            ChamberId chamber,
            int columnsX,
            int columnsZ,
            float radiusX,
            float radiusZ,
            float fillDepth,
            int lodeTrunkCount)
        {
            if (!IsFinite(radiusX) || radiusX <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radiusX));
            }

            if (!IsFinite(radiusZ) || radiusZ <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radiusZ));
            }

            if (!IsFinite(fillDepth) || fillDepth <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(fillDepth));
            }

            if (columnsX < 4)
            {
                throw new ArgumentOutOfRangeException(nameof(columnsX), "A chamber needs at least four X columns.");
            }

            if (columnsZ < 4)
            {
                throw new ArgumentOutOfRangeException(nameof(columnsZ), "A chamber needs at least four Z columns.");
            }

            if (lodeTrunkCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(lodeTrunkCount), "A chamber needs at least one lode trunk.");
            }

            Chamber = chamber;
            ColumnsX = columnsX;
            ColumnsZ = columnsZ;
            RadiusX = radiusX;
            RadiusZ = radiusZ;
            FillDepth = fillDepth;
            LodeTrunkCount = lodeTrunkCount;
            ActiveColumnCount = CountActiveColumns();
        }

        public ChamberId Chamber { get; }

        public int ColumnsX { get; }

        public int ColumnsZ { get; }

        public float RadiusX { get; }

        public float RadiusZ { get; }

        public float FillDepth { get; }

        public int LodeTrunkCount { get; }

        public int ActiveColumnCount { get; }

        public int HorizontalCellCount => ColumnsX * ColumnsZ;

        public float CellSizeX => (2.0f * RadiusX) / ColumnsX;

        public float CellSizeZ => (2.0f * RadiusZ) / ColumnsZ;

        public bool ContainsColumn(int x, int z)
        {
            return x >= 0 && x < ColumnsX && z >= 0 && z < ColumnsZ;
        }

        public bool IsColumnActive(int x, int z)
        {
            if (!ContainsColumn(x, z))
            {
                return false;
            }

            long dx = 2L * x + 1L - ColumnsX;
            long dz = 2L * z + 1L - ColumnsZ;
            long widthSquared = (long)ColumnsX * ColumnsX;
            long depthSquared = (long)ColumnsZ * ColumnsZ;
            return dx * dx * depthSquared + dz * dz * widthSquared <= widthSquared * depthSquared;
        }

        public int GetColumnIndex(int x, int z)
        {
            if (!ContainsColumn(x, z))
            {
                throw new ArgumentOutOfRangeException(nameof(x), "Column is outside the chamber grid.");
            }

            return z * ColumnsX + x;
        }

        public int GetX(int columnIndex)
        {
            return columnIndex % ColumnsX;
        }

        public int GetZ(int columnIndex)
        {
            return columnIndex / ColumnsX;
        }

        private int CountActiveColumns()
        {
            int count = 0;
            for (int z = 0; z < ColumnsZ; z++)
            {
                for (int x = 0; x < ColumnsX; x++)
                {
                    if (IsColumnActive(x, z))
                    {
                        count++;
                    }
                }
            }

            if (count == 0)
            {
                throw new InvalidOperationException($"Chamber {Chamber} spatial profile contains no active columns.");
            }

            return count;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
