using System;
using System.Collections.Generic;

namespace StealEveryGem.World.SpikeGemRender
{
    public static class GemDensityFieldValidation
    {
        public static string[] Validate(GemDensityField field)
        {
            if (field == null)
            {
                throw new ArgumentNullException(nameof(field));
            }

            var errors = new List<string>();
            var expectedChunks = field.Settings.ChunksX * field.Settings.ChunksZ;
            var expectedCells = field.Settings.CellsPerChunk * field.Settings.CellsPerChunk;
            if (field.ChunkCount != expectedChunks)
            {
                errors.Add($"Expected {expectedChunks} chunks but found {field.ChunkCount}.");
            }

            var initialSum = 0L;
            var remainingSum = 0L;
            foreach (var chunk in field.Chunks)
            {
                if (chunk.Coord.X < 0 || chunk.Coord.X >= field.Settings.ChunksX || chunk.Coord.Z < 0 || chunk.Coord.Z >= field.Settings.ChunksZ)
                {
                    errors.Add($"Chunk {chunk.Coord} is outside the configured grid.");
                }

                if (chunk.CellCount != expectedCells)
                {
                    errors.Add($"Chunk {chunk.Coord} has {chunk.CellCount} cells instead of {expectedCells}.");
                }

                if (chunk.RemainingCount < 0 || chunk.RemainingCount > chunk.InitialCount)
                {
                    errors.Add($"Chunk {chunk.Coord} has invalid remaining count {chunk.RemainingCount} / {chunk.InitialCount}.");
                }

                var chunkInitial = 0L;
                var chunkRemaining = 0L;
                for (var cellIndex = 0; cellIndex < chunk.CellCount; cellIndex++)
                {
                    var cell = chunk.GetCell(cellIndex);
                    if (cell.RemainingCount < 0 || cell.RemainingCount > cell.InitialCount)
                    {
                        errors.Add($"Chunk {chunk.Coord} cell {cellIndex} has invalid remaining count {cell.RemainingCount} / {cell.InitialCount}.");
                    }

                    if (cell.InitialVisualDensity < 0f || cell.InitialVisualDensity > 1.001f)
                    {
                        errors.Add($"Chunk {chunk.Coord} cell {cellIndex} has invalid visual density {cell.InitialVisualDensity}.");
                    }

                    var layer = field.GetVisibleLayerIndex(cell);
                    if (layer < 0 || layer >= field.Settings.LayerCount)
                    {
                        errors.Add($"Chunk {chunk.Coord} cell {cellIndex} resolves to invalid layer {layer}.");
                    }

                    chunkInitial += cell.InitialCount;
                    chunkRemaining += cell.RemainingCount;
                }

                if (chunkInitial != chunk.InitialCount || chunkRemaining != chunk.RemainingCount)
                {
                    errors.Add($"Chunk {chunk.Coord} totals do not match its cells.");
                }

                initialSum += chunk.InitialCount;
                remainingSum += chunk.RemainingCount;
            }

            if (initialSum != field.InitialCount)
            {
                errors.Add($"Field initial total {field.InitialCount} does not match chunk sum {initialSum}.");
            }

            if (remainingSum != field.RemainingCount)
            {
                errors.Add($"Field remaining total {field.RemainingCount} does not match chunk sum {remainingSum}.");
            }

            var initialLayerSum = Sum(field.GetInitialLayerTotals());
            if (initialLayerSum != field.InitialCount)
            {
                errors.Add($"Field initial layer total {initialLayerSum} does not match exact initial count {field.InitialCount}.");
            }

            var remainingLayerSum = Sum(field.GetRemainingLayerTotals());
            if (remainingLayerSum != field.RemainingCount)
            {
                errors.Add($"Field remaining layer total {remainingLayerSum} does not match exact remaining count {field.RemainingCount}.");
            }

            return errors.ToArray();
        }

        private static long Sum(long[] values)
        {
            var sum = 0L;
            for (var i = 0; i < values.Length; i++)
            {
                sum += values[i];
            }

            return sum;
        }
    }
}
