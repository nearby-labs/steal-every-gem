#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Random;
using StealEveryGem.Data;

namespace StealEveryGem.World
{
    /// <summary>
    /// Builds immutable deterministic chamber topology. Exact layer totals are distributed with largest-remainder
    /// integer apportionment over coherent noise and vertically meandering lode trunks.
    /// </summary>
    internal static class ChamberWorldGenerator
    {
        private const int Scale = WorldUnits.FixedPointScale;

        public static GeneratedChamberWorld Generate(
            ChamberDefinition definition,
            ChamberSpatialProfile profile,
            ulong worldSeed)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            if (definition.Id != profile.Chamber)
            {
                throw new ArgumentException($"Spatial profile {profile.Chamber} cannot generate chamber {definition.Id}.", nameof(profile));
            }

            if (definition.Layers.Count != WorldUnits.LayerCount)
            {
                throw new ArgumentException($"Chamber {definition.Id} must contain exactly {WorldUnits.LayerCount} layers.", nameof(definition));
            }

            ulong chamberSeed = DeterministicRandomUtility.DeriveSeed(worldSeed, "world.chamber." + (int)definition.Id);
            int horizontalSlots = profile.HorizontalCellCount;
            var activeColumns = new bool[horizontalSlots];
            var activeList = new List<int>(profile.ActiveColumnCount);
            for (int z = 0; z < profile.ColumnsZ; z++)
            {
                for (int x = 0; x < profile.ColumnsX; x++)
                {
                    int column = profile.GetColumnIndex(x, z);
                    if (profile.IsColumnActive(x, z))
                    {
                        activeColumns[column] = true;
                        activeList.Add(column);
                    }
                }
            }

            int[] activeColumnIndices = activeList.ToArray();
            if (activeColumnIndices.Length != profile.ActiveColumnCount)
            {
                throw new InvalidOperationException($"Active column cache mismatch in {definition.Id}.");
            }

            GemLode[][] lodes = GenerateLodes(definition, profile, DeterministicRandomUtility.DeriveSeed(chamberSeed, "lodes"));
            long[] original = new long[horizontalSlots * WorldUnits.LayerCount];
            for (int layerIndex = 0; layerIndex < WorldUnits.LayerCount; layerIndex++)
            {
                DistributeLayerExactly(definition, profile, activeColumnIndices, lodes[layerIndex], chamberSeed, layerIndex, original);
            }

            int[] densityWeights = BuildDensityWeights(profile, activeColumnIndices, original, definition.TotalGemCount);
            return new GeneratedChamberWorld(
                definition,
                profile,
                activeColumns,
                activeColumnIndices,
                lodes,
                original,
                densityWeights);
        }

        private static void DistributeLayerExactly(
            ChamberDefinition definition,
            ChamberSpatialProfile profile,
            int[] activeColumnIndices,
            GemLode[] lodes,
            ulong chamberSeed,
            int layerIndex,
            long[] original)
        {
            ChamberLayerDefinition layer = definition.Layers[layerIndex];
            if (layer.GemCount <= 0L)
            {
                throw new ArgumentException($"Chamber {definition.Id} layer {layerIndex} must contain a positive exact count.", nameof(definition));
            }

            ulong layerSeed = DeterministicRandomUtility.DeriveSeed(chamberSeed, "layer." + layerIndex);
            int horizontalSlots = profile.HorizontalCellCount;
            var weights = new int[horizontalSlots];
            long totalWeight = 0L;
            for (int i = 0; i < activeColumnIndices.Length; i++)
            {
                int column = activeColumnIndices[i];
                int x = profile.GetX(column);
                int z = profile.GetZ(column);
                int weight = ComputeColumnWeight(profile, lodes, layerSeed, layerIndex, x, z);
                weights[column] = weight;
                totalWeight += weight;
            }

            if (totalWeight <= 0L)
            {
                throw new InvalidOperationException($"Chamber {definition.Id} layer {layerIndex} generated zero total weight.");
            }

            var remainders = new long[horizontalSlots];
            long assigned = 0L;
            for (int i = 0; i < activeColumnIndices.Length; i++)
            {
                int column = activeColumnIndices[i];
                long product = layer.GemCount * (long)weights[column];
                long count = product / totalWeight;
                remainders[column] = product % totalWeight;
                original[column * WorldUnits.LayerCount + layerIndex] = count;
                assigned += count;
            }

            long remainderGems = layer.GemCount - assigned;
            if (remainderGems < 0L || remainderGems >= activeColumnIndices.Length)
            {
                throw new InvalidOperationException($"Largest-remainder distribution invariant failed for {definition.Id} layer {layerIndex}.");
            }

            int[] order = (int[])activeColumnIndices.Clone();
            Array.Sort(order, (left, right) =>
            {
                int compare = remainders[right].CompareTo(remainders[left]);
                return compare != 0 ? compare : left.CompareTo(right);
            });

            for (int i = 0; i < remainderGems; i++)
            {
                original[order[i] * WorldUnits.LayerCount + layerIndex]++;
                assigned++;
            }

            if (assigned != layer.GemCount)
            {
                throw new InvalidOperationException($"Chamber {definition.Id} layer {layerIndex} assigned {assigned}, expected {layer.GemCount}.");
            }
        }

        private static int ComputeColumnWeight(
            ChamberSpatialProfile profile,
            GemLode[] lodes,
            ulong layerSeed,
            int layerIndex,
            int x,
            int z)
        {
            int centerX = CenterFixed(x, profile.ColumnsX);
            int centerZ = CenterFixed(z, profile.ColumnsZ);
            int noise = DeterministicNoise2D.SampleFbm01(layerSeed, x, z, profile.ColumnsX, profile.ColumnsZ, 17 + layerIndex * 31);
            int weight = (Scale * 3 / 4) + noise / 2;

            for (int i = 0; i < lodes.Length; i++)
            {
                GemLode lode = lodes[i];
                long dx = centerX - lode.CenterXFixed;
                long dz = centerZ - lode.CenterZFixed;
                long radiusX2 = (long)lode.RadiusXFixed * lode.RadiusXFixed;
                long radiusZ2 = (long)lode.RadiusZFixed * lode.RadiusZFixed;
                if (radiusX2 <= 0L || radiusZ2 <= 0L)
                {
                    continue;
                }

                long qx = dx * dx * Scale / radiusX2;
                long qz = dz * dz * Scale / radiusZ2;
                long q = qx + qz;
                if (q >= Scale)
                {
                    continue;
                }

                long linearFalloff = Scale - q;
                int smoothFalloff = (int)(linearFalloff * linearFalloff / Scale);
                weight += (int)((long)lode.StrengthFixed * smoothFalloff / Scale);
            }

            if (weight < Scale / 4)
            {
                return Scale / 4;
            }

            return weight > Scale * 3 ? Scale * 3 : weight;
        }

        private static int[] BuildDensityWeights(
            ChamberSpatialProfile profile,
            int[] activeColumnIndices,
            long[] original,
            long totalGemCount)
        {
            var result = new int[profile.HorizontalCellCount];
            long average = Math.Max(1L, totalGemCount / Math.Max(1, activeColumnIndices.Length));
            for (int i = 0; i < activeColumnIndices.Length; i++)
            {
                int column = activeColumnIndices[i];
                long total = 0L;
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    total += original[column * WorldUnits.LayerCount + layer];
                }

                int weight = total <= 0L ? 1 : (int)(total * 1024L / average);
                if (weight < 512)
                {
                    weight = 512;
                }
                else if (weight > 1536)
                {
                    weight = 1536;
                }

                result[column] = weight;
            }

            return result;
        }

        private static GemLode[][] GenerateLodes(ChamberDefinition definition, ChamberSpatialProfile profile, ulong seed)
        {
            var random = new XorShift64Random(seed);
            var trunksX = new int[profile.LodeTrunkCount];
            var trunksZ = new int[profile.LodeTrunkCount];
            var trunkIntensity = new int[profile.LodeTrunkCount];
            for (int trunk = 0; trunk < profile.LodeTrunkCount; trunk++)
            {
                int x = Scale / 2;
                int z = Scale / 2;
                for (int attempt = 0; attempt < 64; attempt++)
                {
                    x = random.NextInt32(Scale / 10, Scale * 9 / 10 + 1);
                    z = random.NextInt32(Scale / 10, Scale * 9 / 10 + 1);
                    if (IsInsideInnerEllipse(x, z))
                    {
                        break;
                    }
                }

                trunksX[trunk] = x;
                trunksZ[trunk] = z;
                trunkIntensity[trunk] = Scale * 3 / 4 + random.NextInt32(0, Scale / 2);
            }

            var lists = new List<GemLode>[WorldUnits.LayerCount];
            for (int i = 0; i < lists.Length; i++)
            {
                lists[i] = new List<GemLode>();
            }

            int driftLimit = Scale / 13;
            for (int trunk = 0; trunk < profile.LodeTrunkCount; trunk++)
            {
                for (int layerIndex = 0; layerIndex < WorldUnits.LayerCount; layerIndex++)
                {
                    if (random.NextInt32(0, 100) < 22)
                    {
                        continue;
                    }

                    int centerX = Clamp(
                        trunksX[trunk] + random.NextInt32(-driftLimit, driftLimit + 1),
                        Scale / 10,
                        Scale * 9 / 10);
                    int centerZ = Clamp(
                        trunksZ[trunk] + random.NextInt32(-driftLimit, driftLimit + 1),
                        Scale / 10,
                        Scale * 9 / 10);
                    int radiusX = random.NextInt32(Scale / 8, Scale / 4 + 1);
                    int radiusZ = random.NextInt32(Scale / 8, Scale / 4 + 1);
                    int strengthBase = Scale * 13 / 20 + random.NextInt32(0, Scale * 7 / 10);
                    int strength = (int)((long)strengthBase * trunkIntensity[trunk] / Scale);
                    strength = Clamp(strength, Scale * 2 / 5, Scale * 2);
                    lists[layerIndex].Add(new GemLode(
                        definition.Id,
                        layerIndex,
                        definition.Layers[layerIndex].Gem,
                        trunk,
                        centerX,
                        centerZ,
                        radiusX,
                        radiusZ,
                        strength));
                }
            }

            var result = new GemLode[WorldUnits.LayerCount][];
            for (int layerIndex = 0; layerIndex < WorldUnits.LayerCount; layerIndex++)
            {
                if (lists[layerIndex].Count == 0)
                {
                    lists[layerIndex].Add(new GemLode(
                        definition.Id,
                        layerIndex,
                        definition.Layers[layerIndex].Gem,
                        0,
                        trunksX[0],
                        trunksZ[0],
                        Scale / 6,
                        Scale / 6,
                        Scale));
                }

                result[layerIndex] = lists[layerIndex].ToArray();
            }

            return result;
        }

        private static bool IsInsideInnerEllipse(int xFixed, int zFixed)
        {
            long nx = 2L * xFixed - Scale;
            long nz = 2L * zFixed - Scale;
            long limit = Scale * 72 / 100;
            return nx * nx + nz * nz <= limit * limit;
        }

        private static int CenterFixed(int coordinate, int dimension)
        {
            return (int)((2L * coordinate + 1L) * Scale / (2L * dimension));
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
