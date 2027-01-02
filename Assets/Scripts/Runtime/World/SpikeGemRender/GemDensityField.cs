using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>
    /// Exact virtual-gem storage for this rendering spike. Counts are authoritative integers;
    /// renderable instances are only a bounded, deterministic view over this density field.
    /// </summary>
    public sealed class GemDensityField
    {
        private readonly Dictionary<GemChunkCoord, GemDensityChunk> _chunks = new Dictionary<GemChunkCoord, GemDensityChunk>();
        private long _remainingCount;

        public GemDensityField(GemDensityFieldSettings settings)
        {
            settings.Validate();
            Settings = settings;
            Generate();
        }

        public GemDensityFieldSettings Settings { get; }
        public long InitialCount { get; private set; }
        public long RemainingCount => _remainingCount;
        public int ChunkCount => _chunks.Count;
        public IEnumerable<GemDensityChunk> Chunks => _chunks.Values;

        public bool TryGetChunk(GemChunkCoord coord, out GemDensityChunk chunk)
        {
            return _chunks.TryGetValue(coord, out chunk);
        }

        public GemChunkCoord[] GetChunkCoordsSorted()
        {
            var coords = new GemChunkCoord[_chunks.Count];
            var index = 0;
            foreach (var coord in _chunks.Keys)
            {
                coords[index++] = coord;
            }

            Array.Sort(coords, CompareChunkCoords);
            return coords;
        }

        public Vector2 GetCellWorldCenter(GemChunkCoord coord, int localCellIndex)
        {
            var side = Settings.CellsPerChunk;
            if (localCellIndex < 0 || localCellIndex >= side * side)
            {
                throw new ArgumentOutOfRangeException(nameof(localCellIndex));
            }

            var localX = localCellIndex % side;
            var localZ = localCellIndex / side;
            var cellX = coord.X * side + localX;
            var cellZ = coord.Z * side + localZ;
            return new Vector2(
                Settings.OriginX + (cellX + 0.5f) * Settings.CellSize,
                Settings.OriginZ + (cellZ + 0.5f) * Settings.CellSize);
        }

        public bool TryGetCellAtWorld(Vector2 worldPosition, out GemChunkCoord coord, out int localCellIndex)
        {
            var cellX = (int)Math.Floor((worldPosition.x - Settings.OriginX) / Settings.CellSize);
            var cellZ = (int)Math.Floor((worldPosition.y - Settings.OriginZ) / Settings.CellSize);
            var cellsX = Settings.ChunksX * Settings.CellsPerChunk;
            var cellsZ = Settings.ChunksZ * Settings.CellsPerChunk;
            if (cellX < 0 || cellX >= cellsX || cellZ < 0 || cellZ >= cellsZ)
            {
                coord = default;
                localCellIndex = -1;
                return false;
            }

            var side = Settings.CellsPerChunk;
            coord = new GemChunkCoord(cellX / side, cellZ / side);
            var localX = cellX % side;
            var localZ = cellZ % side;
            localCellIndex = localZ * side + localX;
            return true;
        }

        public Bounds GetChunkWorldBounds(GemChunkCoord coord)
        {
            var centerX = Settings.OriginX + (coord.X + 0.5f) * Settings.ChunkSize;
            var centerZ = Settings.OriginZ + (coord.Z + 0.5f) * Settings.ChunkSize;
            var verticalPadding = 1.5f + Settings.SurfaceAmplitude;
            var centerY = -Settings.ExcavationDepthScale * 0.5f;
            var sizeY = Settings.ExcavationDepthScale + verticalPadding * 2f;
            return new Bounds(
                new Vector3(centerX, centerY, centerZ),
                new Vector3(Settings.ChunkSize, sizeY, Settings.ChunkSize));
        }

        public float GetCellSurfaceHeight(in GemDepositCell cell)
        {
            return cell.HeightBias - cell.Depletion * Settings.ExcavationDepthScale;
        }

        public int GetVisibleLayerIndex(in GemDepositCell cell)
        {
            return GemDensityMath.CalculateVisibleLayerIndex(cell.LayerCoordinate, cell.Depletion, Settings.LayerCount, Settings.LayerDepthStride);
        }

        public long[] GetInitialLayerTotals()
        {
            return CalculateLayerTotals(false);
        }

        public long[] GetRemainingLayerTotals()
        {
            return CalculateLayerTotals(true);
        }

        public bool HasAvailableGemsInCircle(Vector3 center, float radius)
        {
            if (!float.IsFinite(center.x) || !float.IsFinite(center.z))
            {
                throw new ArgumentOutOfRangeException(nameof(center), "Excavation center must be finite.");
            }

            if (!float.IsFinite(radius) || radius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "Excavation radius must be finite and positive.");
            }

            if (_remainingCount == 0)
            {
                return false;
            }

            var center2 = new Vector2(center.x, center.z);
            var minChunkX = ClampChunkX((int)Math.Floor((center.x - radius - Settings.OriginX) / Settings.ChunkSize));
            var maxChunkX = ClampChunkX((int)Math.Floor((center.x + radius - Settings.OriginX) / Settings.ChunkSize));
            var minChunkZ = ClampChunkZ((int)Math.Floor((center.z - radius - Settings.OriginZ) / Settings.ChunkSize));
            var maxChunkZ = ClampChunkZ((int)Math.Floor((center.z + radius - Settings.OriginZ) / Settings.ChunkSize));
            var halfCell = Settings.CellSize * 0.5f;

            for (var chunkZ = minChunkZ; chunkZ <= maxChunkZ; chunkZ++)
            {
                for (var chunkX = minChunkX; chunkX <= maxChunkX; chunkX++)
                {
                    var coord = new GemChunkCoord(chunkX, chunkZ);
                    if (!_chunks.TryGetValue(coord, out var chunk) || chunk.RemainingCount <= 0)
                    {
                        continue;
                    }

                    for (var cellIndex = 0; cellIndex < chunk.CellCount; cellIndex++)
                    {
                        var cell = chunk.GetCell(cellIndex);
                        if (cell.RemainingCount <= 0)
                        {
                            continue;
                        }

                        var cellCenter = GetCellWorldCenter(coord, cellIndex);
                        if (GemDensityMath.CircleCellOverlap01(center2, radius, cellCenter, halfCell) > 0f)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public static long ClampToSafeLong(ulong count)
        {
            return count >= (ulong)long.MaxValue ? long.MaxValue : (long)count;
        }

        public GemExcavationResult ExcavateCircle(Vector3 center, float radius, long requestedCount)
        {
            return ExcavateCircleInternal(center, radius, requestedCount, spillAcrossField: false);
        }

        public GemExcavationResult ExcavateCircleWithSpillover(Vector3 center, float radius, long requestedCount)
        {
            return ExcavateCircleInternal(center, radius, requestedCount, spillAcrossField: true);
        }

        public GemExcavationResult ExcavateExact(Vector3 center, float radius, ulong requestedCount)
        {
            return ExcavateCircleInternal(center, radius, ClampToSafeLong(requestedCount), spillAcrossField: true);
        }

        private GemExcavationResult ExcavateCircleInternal(Vector3 center, float radius, long requestedCount, bool spillAcrossField)
        {
            if (!float.IsFinite(center.x) || !float.IsFinite(center.z))
            {
                throw new ArgumentOutOfRangeException(nameof(center), "Excavation center must be finite.");
            }

            if (!float.IsFinite(radius) || radius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "Excavation radius must be finite and positive.");
            }

            if (requestedCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requestedCount), "Requested excavation count cannot be negative.");
            }

            if (requestedCount == 0 || _remainingCount == 0)
            {
                return CreateEmptyResult(center, radius, requestedCount);
            }

            var center2 = new Vector2(center.x, center.z);
            var minChunkX = ClampChunkX((int)Math.Floor((center.x - radius - Settings.OriginX) / Settings.ChunkSize));
            var maxChunkX = ClampChunkX((int)Math.Floor((center.x + radius - Settings.OriginX) / Settings.ChunkSize));
            var minChunkZ = ClampChunkZ((int)Math.Floor((center.z - radius - Settings.OriginZ) / Settings.ChunkSize));
            var maxChunkZ = ClampChunkZ((int)Math.Floor((center.z + radius - Settings.OriginZ) / Settings.ChunkSize));

            var weights = new List<double>(256);
            var caps = new List<long>(256);
            var coords = new List<GemChunkCoord>(256);
            var cellIndices = new List<int>(256);
            var halfCell = Settings.CellSize * 0.5f;

            for (var chunkZ = minChunkZ; chunkZ <= maxChunkZ; chunkZ++)
            {
                for (var chunkX = minChunkX; chunkX <= maxChunkX; chunkX++)
                {
                    var coord = new GemChunkCoord(chunkX, chunkZ);
                    if (!_chunks.TryGetValue(coord, out var chunk) || chunk.RemainingCount <= 0)
                    {
                        continue;
                    }

                    for (var cellIndex = 0; cellIndex < chunk.CellCount; cellIndex++)
                    {
                        var cell = chunk.GetCell(cellIndex);
                        if (cell.RemainingCount <= 0)
                        {
                            continue;
                        }

                        var cellCenter = GetCellWorldCenter(coord, cellIndex);
                        var overlap = GemDensityMath.CircleCellOverlap01(center2, radius, cellCenter, halfCell);
                        if (overlap <= 0f)
                        {
                            continue;
                        }

                        weights.Add(overlap * cell.RemainingCount);
                        caps.Add(cell.RemainingCount);
                        coords.Add(coord);
                        cellIndices.Add(cellIndex);
                    }
                }
            }

            var removedByChunk = new Dictionary<GemChunkCoord, long>();
            var removedByLayer = new long[Settings.LayerCount];
            var cellRemovedByLayer = new long[Settings.LayerCount];
            var removedTotal = 0L;

            if (weights.Count > 0)
            {
                var allocations = GemDensityMath.DistributeProportionalWithCaps(weights.ToArray(), caps.ToArray(), requestedCount);
                for (var i = 0; i < allocations.Length; i++)
                {
                    if (allocations[i] <= 0)
                    {
                        continue;
                    }

                    removedTotal += ApplyCellRemoval(coords[i], cellIndices[i], allocations[i], removedByChunk, removedByLayer, cellRemovedByLayer);
                }
            }

            var remainingToSpill = requestedCount - removedTotal;
            if (spillAcrossField && remainingToSpill > 0 && _remainingCount - removedTotal > 0)
            {
                removedTotal += ApplyDeterministicSpillover(center2, remainingToSpill, removedByChunk, removedByLayer, cellRemovedByLayer);
            }

            if (removedTotal == 0)
            {
                return CreateEmptyResult(center, radius, requestedCount);
            }

            _remainingCount -= removedTotal;
            var changedCoords = new GemChunkCoord[removedByChunk.Count];
            var changedIndex = 0;
            foreach (var coord in removedByChunk.Keys)
            {
                changedCoords[changedIndex++] = coord;
            }

            Array.Sort(changedCoords, CompareChunkCoords);
            var extractions = new GemChunkExtraction[changedCoords.Length];
            for (var i = 0; i < changedCoords.Length; i++)
            {
                var coord = changedCoords[i];
                var chunk = _chunks[coord];
                chunk.MarkExcavated();
                extractions[i] = new GemChunkExtraction(coord, removedByChunk[coord], chunk.RemainingCount, chunk.Version);
            }

            return new GemExcavationResult(center, radius, requestedCount, removedTotal, _remainingCount, extractions, removedByLayer);
        }

        private long ApplyCellRemoval(
            GemChunkCoord coord,
            int cellIndex,
            long amount,
            Dictionary<GemChunkCoord, long> removedByChunk,
            long[] removedByLayer,
            long[] cellRemovedByLayer)
        {
            var chunk = _chunks[coord];
            var cellBeforeRemoval = chunk.GetCell(cellIndex);
            var extractedBefore = cellBeforeRemoval.InitialCount - cellBeforeRemoval.RemainingCount;
            var removed = chunk.RemoveFromCell(cellIndex, amount);
            if (removed <= 0)
            {
                return 0L;
            }

            GemDensityMath.CountExactLayerOrdinals(
                cellBeforeRemoval.InitialCount,
                extractedBefore,
                extractedBefore + removed,
                cellBeforeRemoval.LayerCoordinate,
                Settings.LayerCount,
                Settings.LayerDepthStride,
                cellRemovedByLayer);
            for (var layerIndex = 0; layerIndex < removedByLayer.Length; layerIndex++)
            {
                removedByLayer[layerIndex] += cellRemovedByLayer[layerIndex];
            }

            removedByChunk.TryGetValue(coord, out var existing);
            removedByChunk[coord] = existing + removed;
            return removed;
        }

        private long ApplyDeterministicSpillover(
            Vector2 center2,
            long remainingToSpill,
            Dictionary<GemChunkCoord, long> removedByChunk,
            long[] removedByLayer,
            long[] cellRemovedByLayer)
        {
            var candidates = new List<SpillCandidate>();
            for (var chunkZ = 0; chunkZ < Settings.ChunksZ; chunkZ++)
            {
                for (var chunkX = 0; chunkX < Settings.ChunksX; chunkX++)
                {
                    var coord = new GemChunkCoord(chunkX, chunkZ);
                    if (!_chunks.TryGetValue(coord, out var chunk) || chunk.RemainingCount <= 0)
                    {
                        continue;
                    }

                    for (var cellIndex = 0; cellIndex < chunk.CellCount; cellIndex++)
                    {
                        var cell = chunk.GetCell(cellIndex);
                        if (cell.RemainingCount <= 0)
                        {
                            continue;
                        }

                        var cellCenter = GetCellWorldCenter(coord, cellIndex);
                        var dx = (double)cellCenter.x - center2.x;
                        var dz = (double)cellCenter.y - center2.y;
                        candidates.Add(new SpillCandidate(coord, cellIndex, dx * dx + dz * dz));
                    }
                }
            }

            candidates.Sort(CompareSpillCandidates);
            var spilledTotal = 0L;
            for (var i = 0; i < candidates.Count && remainingToSpill > 0; i++)
            {
                var candidate = candidates[i];
                var chunk = _chunks[candidate.Coord];
                var available = chunk.GetCell(candidate.CellIndex).RemainingCount;
                if (available <= 0)
                {
                    continue;
                }

                var toTake = Math.Min(available, remainingToSpill);
                var removed = ApplyCellRemoval(candidate.Coord, candidate.CellIndex, toTake, removedByChunk, removedByLayer, cellRemovedByLayer);
                spilledTotal += removed;
                remainingToSpill -= removed;
            }

            return spilledTotal;
        }

        private readonly struct SpillCandidate
        {
            public readonly GemChunkCoord Coord;
            public readonly int CellIndex;
            public readonly double DistanceSquared;

            public SpillCandidate(GemChunkCoord coord, int cellIndex, double distanceSquared)
            {
                Coord = coord;
                CellIndex = cellIndex;
                DistanceSquared = distanceSquared;
            }
        }

        private static int CompareSpillCandidates(SpillCandidate left, SpillCandidate right)
        {
            var distanceComparison = left.DistanceSquared.CompareTo(right.DistanceSquared);
            if (distanceComparison != 0)
            {
                return distanceComparison;
            }

            var chunkComparison = CompareChunkCoords(left.Coord, right.Coord);
            return chunkComparison != 0 ? chunkComparison : left.CellIndex.CompareTo(right.CellIndex);
        }

        public GemDensityFieldSnapshot CreateSnapshot()
        {
            var coords = GetChunkCoordsSorted();
            var chunks = new GemDensityChunkSnapshot[coords.Length];
            for (var i = 0; i < coords.Length; i++)
            {
                var chunk = _chunks[coords[i]];
                chunks[i] = new GemDensityChunkSnapshot(chunk.Coord, chunk.CopyCells(), chunk.Version);
            }

            return new GemDensityFieldSnapshot(Settings, chunks);
        }

        public long[] CreateRemainingCountSnapshot()
        {
            GemChunkCoord[] coords = GetChunkCoordsSorted();
            int cellsPerChunk = Settings.CellsPerChunk * Settings.CellsPerChunk;
            var counts = new long[coords.Length * cellsPerChunk];
            var writeIndex = 0;
            for (var chunkIndex = 0; chunkIndex < coords.Length; chunkIndex++)
            {
                GemDensityChunk chunk = _chunks[coords[chunkIndex]];
                for (var cellIndex = 0; cellIndex < cellsPerChunk; cellIndex++)
                {
                    counts[writeIndex++] = chunk.GetCell(cellIndex).RemainingCount;
                }
            }

            return counts;
        }

        public void RestoreRemainingCounts(long[] counts)
        {
            if (counts == null)
            {
                throw new ArgumentNullException(nameof(counts));
            }

            GemChunkCoord[] coords = GetChunkCoordsSorted();
            int cellsPerChunk = Settings.CellsPerChunk * Settings.CellsPerChunk;
            int expectedCount = coords.Length * cellsPerChunk;
            if (counts.Length != expectedCount)
            {
                throw new ArgumentException($"Density save has {counts.Length} cells instead of {expectedCount}.", nameof(counts));
            }

            var readIndex = 0;
            for (var chunkIndex = 0; chunkIndex < coords.Length; chunkIndex++)
            {
                GemDensityChunk chunk = _chunks[coords[chunkIndex]];
                for (var cellIndex = 0; cellIndex < cellsPerChunk; cellIndex++)
                {
                    long remaining = counts[readIndex++];
                    long initial = chunk.GetCell(cellIndex).InitialCount;
                    if (remaining < 0 || remaining > initial)
                    {
                        throw new ArgumentOutOfRangeException(nameof(counts), "Cell remaining count must stay within its initial count.");
                    }
                }
            }

            readIndex = 0;
            long remainingTotal = 0L;
            for (var chunkIndex = 0; chunkIndex < coords.Length; chunkIndex++)
            {
                GemDensityChunk chunk = _chunks[coords[chunkIndex]];
                for (var cellIndex = 0; cellIndex < cellsPerChunk; cellIndex++)
                {
                    long remaining = counts[readIndex++];
                    chunk.RestoreCellRemaining(cellIndex, remaining);
                    remainingTotal += remaining;
                }

                chunk.RecountTotals();
                chunk.MarkExcavated();
            }

            _remainingCount = remainingTotal;
        }

        public void RestoreSnapshot(GemDensityFieldSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (!HasSameLayout(snapshot.Settings))
            {
                throw new ArgumentException("Snapshot settings do not match this density field layout.", nameof(snapshot));
            }

            if (snapshot.Chunks.Length != Settings.ChunksX * Settings.ChunksZ)
            {
                throw new ArgumentException("Snapshot chunk count does not match this density field layout.", nameof(snapshot));
            }

            _chunks.Clear();
            var initial = 0L;
            var remaining = 0L;
            for (var i = 0; i < snapshot.Chunks.Length; i++)
            {
                var chunkSnapshot = snapshot.Chunks[i];
                var chunk = new GemDensityChunk(chunkSnapshot.Coord, chunkSnapshot.Cells, chunkSnapshot.Version);
                if (chunk.CellCount != Settings.CellsPerChunk * Settings.CellsPerChunk)
                {
                    throw new ArgumentException($"Snapshot chunk {chunk.Coord} has an invalid cell count.", nameof(snapshot));
                }

                _chunks.Add(chunk.Coord, chunk);
                initial += chunk.InitialCount;
                remaining += chunk.RemainingCount;
            }

            InitialCount = initial;
            _remainingCount = remaining;
        }

        private void Generate()
        {
            _chunks.Clear();
            var side = Settings.CellsPerChunk;
            var cellsPerChunk = side * side;
            var totalCells = Settings.ChunksX * Settings.ChunksZ * cellsPerChunk;
            var weights = new float[totalCells];
            var generatedCells = new GemDepositCell[totalCells];

            for (var chunkZ = 0; chunkZ < Settings.ChunksZ; chunkZ++)
            {
                for (var chunkX = 0; chunkX < Settings.ChunksX; chunkX++)
                {
                    for (var localZ = 0; localZ < side; localZ++)
                    {
                        for (var localX = 0; localX < side; localX++)
                        {
                            var localIndex = localZ * side + localX;
                            var chunkIndex = chunkZ * Settings.ChunksX + chunkX;
                            var flatIndex = chunkIndex * cellsPerChunk + localIndex;
                            var cellX = chunkX * side + localX;
                            var cellZ = chunkZ * side + localZ;
                            var worldX = Settings.OriginX + (cellX + 0.5f) * Settings.CellSize;
                            var worldZ = Settings.OriginZ + (cellZ + 0.5f) * Settings.CellSize;
                            var offsetX = worldX - Settings.Center.x;
                            var offsetZ = worldZ - Settings.Center.y;
                            float radiusXScale = Settings.ChamberRadiusXScale <= 0f ? 1f : Settings.ChamberRadiusXScale;
                            float radiusZScale = Settings.ChamberRadiusZScale <= 0f ? 1f : Settings.ChamberRadiusZScale;
                            float normalizedX = offsetX / (Settings.ChamberRadius * radiusXScale);
                            float normalizedZ = offsetZ / (Settings.ChamberRadius * radiusZScale);
                            var radial = Mathf.Sqrt(normalizedX * normalizedX + normalizedZ * normalizedZ);

                            var broadLayer = GemDensityMath.Fbm2D(worldX * Settings.LayerFrequency, worldZ * Settings.LayerFrequency, Settings.Seed + 101, 3);
                            var veinNoise = GemDensityMath.Fbm2D(worldX * Settings.LodeFrequency * 2.3f + 17.19f, worldZ * Settings.LodeFrequency * 2.3f - 9.73f, Settings.Seed + 303, 3);
                            var lodeNoise = GemDensityMath.Fbm2D(worldX * Settings.LodeFrequency, worldZ * Settings.LodeFrequency, Settings.Seed, 4);
                            var lodeExposure = GemDensityMath.Smoothstep01((veinNoise - 0.58f) / 0.28f) * 1.2f;
                            var broadExposure = GemDensityMath.Smoothstep01((broadLayer - 0.64f) / 0.28f) * 0.85f;
                            var layerCoordinate = radial * 0.18f + lodeExposure + broadExposure + (lodeNoise - 0.5f) * 0.18f;
                            layerCoordinate = Mathf.Clamp(layerCoordinate, 0f, Settings.LayerCount - 0.001f);

                            var heightNoise = GemDensityMath.Fbm2D(worldX * Settings.LodeFrequency * 0.73f, worldZ * Settings.LodeFrequency * 0.73f, Settings.Seed + 707, 3);
                            var heightBias = (heightNoise - 0.5f) * Settings.SurfaceAmplitude - radial * radial * Settings.SurfaceAmplitude * 0.35f;

                            var rimFalloff = Mathf.Pow(GemDensityMath.Clamp01(1f - radial), 0.18f);
                            var weight = radial <= 1f
                                ? (0.28f + 1.85f * lodeNoise) * (0.22f + 0.78f * rimFalloff)
                                : 0f;

                            generatedCells[flatIndex] = new GemDepositCell
                            {
                                InitialCount = 0,
                                RemainingCount = 0,
                                LayerCoordinate = layerCoordinate,
                                HeightBias = heightBias
                            };
                            weights[flatIndex] = weight;
                        }
                    }
                }
            }

            var exactCounts = GemDensityMath.AllocateExactCounts(weights, Settings.TotalVirtualGems);
            var maxWeight = 0f;
            for (var i = 0; i < weights.Length; i++)
            {
                maxWeight = Mathf.Max(maxWeight, weights[i]);
            }

            var initial = 0L;
            for (var i = 0; i < generatedCells.Length; i++)
            {
                var normalizedWeight = maxWeight > 0f ? weights[i] / maxWeight : 0f;
                generatedCells[i].InitialCount = exactCounts[i];
                generatedCells[i].RemainingCount = exactCounts[i];
                generatedCells[i].InitialVisualDensity = exactCounts[i] > 0 ? 0.25f + 0.75f * Mathf.Sqrt(normalizedWeight) : 0f;
                initial += exactCounts[i];
            }

            for (var chunkZ = 0; chunkZ < Settings.ChunksZ; chunkZ++)
            {
                for (var chunkX = 0; chunkX < Settings.ChunksX; chunkX++)
                {
                    var chunkIndex = chunkZ * Settings.ChunksX + chunkX;
                    var cells = new GemDepositCell[cellsPerChunk];
                    Array.Copy(generatedCells, chunkIndex * cellsPerChunk, cells, 0, cellsPerChunk);
                    var coord = new GemChunkCoord(chunkX, chunkZ);
                    _chunks.Add(coord, new GemDensityChunk(coord, cells));
                }
            }

            InitialCount = initial;
            _remainingCount = initial;
        }

        private long[] CalculateLayerTotals(bool remainingOnly)
        {
            var totals = new long[Settings.LayerCount];
            var cellTotals = new long[Settings.LayerCount];
            foreach (var chunk in _chunks.Values)
            {
                for (var cellIndex = 0; cellIndex < chunk.CellCount; cellIndex++)
                {
                    var cell = chunk.GetCell(cellIndex);
                    if (cell.InitialCount <= 0 || (remainingOnly && cell.RemainingCount <= 0))
                    {
                        continue;
                    }

                    var startOrdinal = remainingOnly ? cell.InitialCount - cell.RemainingCount : 0L;
                    GemDensityMath.CountExactLayerOrdinals(
                        cell.InitialCount,
                        startOrdinal,
                        cell.InitialCount,
                        cell.LayerCoordinate,
                        Settings.LayerCount,
                        Settings.LayerDepthStride,
                        cellTotals);
                    for (var layerIndex = 0; layerIndex < totals.Length; layerIndex++)
                    {
                        totals[layerIndex] += cellTotals[layerIndex];
                    }
                }
            }

            return totals;
        }

        private GemExcavationResult CreateEmptyResult(Vector3 center, float radius, long requestedCount)
        {
            return new GemExcavationResult(center, radius, requestedCount, 0, _remainingCount, Array.Empty<GemChunkExtraction>(), new long[Settings.LayerCount]);
        }

        private bool HasSameLayout(GemDensityFieldSettings other)
        {
            return Settings.Seed == other.Seed
                && Settings.Center == other.Center
                && Settings.ChunksX == other.ChunksX
                && Settings.ChunksZ == other.ChunksZ
                && Settings.CellsPerChunk == other.CellsPerChunk
                && Mathf.Approximately(Settings.ChunkSize, other.ChunkSize)
                && Mathf.Approximately(Settings.ChamberRadius, other.ChamberRadius)
                && Settings.LayerCount == other.LayerCount
                && Settings.TotalVirtualGems == other.TotalVirtualGems;
        }

        private int ClampChunkX(int value)
        {
            return Mathf.Clamp(value, 0, Settings.ChunksX - 1);
        }

        private int ClampChunkZ(int value)
        {
            return Mathf.Clamp(value, 0, Settings.ChunksZ - 1);
        }

        private static int CompareChunkCoords(GemChunkCoord a, GemChunkCoord b)
        {
            var z = a.Z.CompareTo(b.Z);
            return z != 0 ? z : a.X.CompareTo(b.X);
        }
    }
}
