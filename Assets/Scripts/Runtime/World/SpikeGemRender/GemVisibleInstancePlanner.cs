using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>
    /// Converts exact cell counts into a bounded stable set of renderable gem slots.
    /// Slots have deterministic identities, so depletion removes them without popping or reshuffling survivors.
    /// </summary>
    public static class GemVisibleInstancePlanner
    {
        public static int PlanChunk(
            GemDensityField field,
            GemDensityChunk chunk,
            GemVisualPlanSettings settings,
            int lodStride,
            IList<GemInstanceTransform> output)
        {
            if (field == null)
            {
                throw new ArgumentNullException(nameof(field));
            }

            if (chunk == null)
            {
                throw new ArgumentNullException(nameof(chunk));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            settings.Validate();
            lodStride = Mathf.Clamp(lodStride, 1, 16);

            var side = field.Settings.CellsPerChunk;
            var cellCount = side * side;
            if (chunk.CellCount != cellCount)
            {
                throw new ArgumentException("Chunk cell count does not match the density field settings.", nameof(chunk));
            }

            var cellSize = field.Settings.CellSize;
            var jitterRange = cellSize * 0.62f;
            var written = 0;

            for (var cellIndex = 0; cellIndex < cellCount; cellIndex++)
            {
                var firstSlotIndex = (int)((long)cellIndex * settings.MaxInstancesPerChunk / cellCount);
                var endSlotIndex = (int)((long)(cellIndex + 1) * settings.MaxInstancesPerChunk / cellCount);
                var slotsPerCell = endSlotIndex - firstSlotIndex;
                if (slotsPerCell <= 0)
                {
                    continue;
                }

                var cell = chunk.GetCell(cellIndex);
                if (cell.RemainingCount <= 0 || cell.Density <= 0.0001f)
                {
                    continue;
                }

                var density = cell.VisualDensity;
                var layerIndex = field.GetVisibleLayerIndex(cell);
                var surfaceHeight = field.GetCellSurfaceHeight(cell);
                var cellCenter = field.GetCellWorldCenter(chunk.Coord, cellIndex);

                for (var slot = 0; slot < slotsPerCell; slot++)
                {
                    var stableSlotIndex = firstSlotIndex + slot;
                    if (lodStride > 1 && stableSlotIndex % lodStride != 0)
                    {
                        continue;
                    }

                    var baseThreshold = (slot + 0.5f) / slotsPerCell;
                    var thresholdJitter = (GemDensityMath.Hash01(chunk.Coord.X * 4099 + cellIndex, chunk.Coord.Z * 4099 + slot, 17, field.Settings.Seed) - 0.5f) * (0.28f / slotsPerCell);
                    var threshold = GemDensityMath.Clamp01(baseThreshold + thresholdJitter);
                    if (density < threshold)
                    {
                        continue;
                    }

                    var xRandom = GemDensityMath.Hash01(stableSlotIndex, 1, chunk.Coord.X, field.Settings.Seed + 19);
                    var zRandom = GemDensityMath.Hash01(stableSlotIndex, 2, chunk.Coord.Z, field.Settings.Seed + 23);
                    var heightRandom = GemDensityMath.Hash01(stableSlotIndex, 3, chunk.Coord.X + chunk.Coord.Z, field.Settings.Seed + 29);
                    var yawRandom = GemDensityMath.Hash01(stableSlotIndex, 4, chunk.Coord.X, field.Settings.Seed + 31);
                    var tiltXRandom = GemDensityMath.Hash01(stableSlotIndex, 5, chunk.Coord.Z, field.Settings.Seed + 37);
                    var tiltZRandom = GemDensityMath.Hash01(stableSlotIndex, 6, chunk.Coord.X - chunk.Coord.Z, field.Settings.Seed + 41);
                    var scaleRandom = GemDensityMath.Hash01(stableSlotIndex, 7, chunk.Coord.X + 31, field.Settings.Seed + 43);
                    var scaleXRandom = GemDensityMath.Hash01(stableSlotIndex, 8, chunk.Coord.Z + 37, field.Settings.Seed + 47);
                    var scaleZRandom = GemDensityMath.Hash01(stableSlotIndex, 9, chunk.Coord.X - chunk.Coord.Z + 41, field.Settings.Seed + 53);

                    var position = new Vector3(
                        cellCenter.x + (xRandom - 0.5f) * jitterRange,
                        surfaceHeight + settings.SurfaceLift * (0.65f + heightRandom * 0.7f),
                        cellCenter.y + (zRandom - 0.5f) * jitterRange);
                    var rotation = GemDensityMath.CreateUnityEulerQuaternion(
                        (tiltXRandom - 0.5f) * settings.MaxTiltDegrees,
                        yawRandom * 360f,
                        (tiltZRandom - 0.5f) * settings.MaxTiltDegrees);
                    var uniformScale = settings.MinimumScale + scaleRandom * settings.ScaleVariation;
                    var scale = new Vector3(
                        uniformScale * (0.9f + scaleXRandom * 0.2f),
                        uniformScale * (0.84f + heightRandom * 0.28f),
                        uniformScale * (0.9f + scaleZRandom * 0.2f));

                    output.Add(new GemInstanceTransform(position, rotation, scale, layerIndex, cellIndex, stableSlotIndex));
                    written++;
                }
            }

            return written;
        }
    }
}
