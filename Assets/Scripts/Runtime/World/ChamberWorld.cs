#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.World
{
    internal sealed class ChamberMutationSummary
    {
        public ChamberMutationSummary(long[] beforeLayerRemaining, long beforeChamberRemaining)
        {
            BeforeLayerRemaining = (long[])beforeLayerRemaining.Clone();
            ChamberRemainingBefore = beforeChamberRemaining;
        }

        public long[] BeforeLayerRemaining { get; }

        public long ChamberRemainingBefore { get; }

        public long ChamberRemainingAfter { get; set; }

        public bool ChamberBecameEmpty { get; set; }

        public bool AnyLayerDepleted { get; set; }

        public int DeepestNewlyExposedLayer { get; set; } = -1;

        public int NewlyExposedCount { get; private set; }

        public int[] NewlyExposedLayers { get; } = new int[WorldUnits.LayerCount];

        public int DepletedCount { get; private set; }

        public int[] DepletedLayers { get; } = new int[WorldUnits.LayerCount];

        public void AddNewlyExposed(int layerIndex)
        {
            NewlyExposedLayers[NewlyExposedCount++] = layerIndex;
            if (layerIndex > DeepestNewlyExposedLayer)
            {
                DeepestNewlyExposedLayer = layerIndex;
            }
        }

        public void AddDepleted(int layerIndex)
        {
            DepletedLayers[DepletedCount++] = layerIndex;
            AnyLayerDepleted = true;
        }
    }

    /// <summary>
    /// Mutable exact state for one chamber. State is column/layer exact; vertical height is a deterministic derived
    /// top-down fill representation, matching the loose-cascade excavation model without per-gem objects.
    /// </summary>
    internal sealed class ChamberWorld
    {
        private readonly GeneratedChamberWorld _generated;
        private readonly long[] _remaining;
        private readonly long[] _remainingByLayer;
        private readonly long[] _originalByColumn;
        private readonly long[] _remainingByColumn;
        private readonly bool[] _layerDiscovered;
        private readonly int[] _bulkCursorByLayer;
        private long _remainingTotal;

        public ChamberWorld(GeneratedChamberWorld generated)
        {
            _generated = generated ?? throw new ArgumentNullException(nameof(generated));
            _remaining = (long[])generated.OriginalCounts.Clone();
            _remainingByLayer = new long[WorldUnits.LayerCount];
            _originalByColumn = new long[generated.Profile.HorizontalCellCount];
            _remainingByColumn = new long[generated.Profile.HorizontalCellCount];
            _layerDiscovered = new bool[WorldUnits.LayerCount];
            _bulkCursorByLayer = new int[WorldUnits.LayerCount];
            RebuildTotals();
            InitializeDiscovery();
        }

        public GeneratedChamberWorld Generated => _generated;

        public ChamberDefinition Definition => _generated.Definition;

        public ChamberSpatialProfile Profile => _generated.Profile;

        public long RemainingTotal => _remainingTotal;

        public long OriginalTotal => Definition.TotalGemCount;

        public int ActiveChunkCount => _generated.ActiveColumnIndices.Length * WorldUnits.LayerCount;

        public long GetRemainingByLayer(int layerIndex)
        {
            ValidateLayerIndex(layerIndex);
            return _remainingByLayer[layerIndex];
        }

        public bool IsLayerDiscovered(int layerIndex)
        {
            ValidateLayerIndex(layerIndex);
            return _layerDiscovered[layerIndex];
        }

        public bool IsValidCoordinate(GemChunkCoordinate coordinate)
        {
            return coordinate.Chamber == Definition.Id &&
                   coordinate.Y >= 0 &&
                   coordinate.Y < WorldUnits.LayerCount &&
                   Profile.ContainsColumn(coordinate.X, coordinate.Z) &&
                   _generated.ActiveColumns[Profile.GetColumnIndex(coordinate.X, coordinate.Z)];
        }

        public bool TryGetLayerIndex(GemId gem, out int layerIndex)
        {
            for (int i = 0; i < Definition.Layers.Count; i++)
            {
                if (Definition.Layers[i].Gem == gem)
                {
                    layerIndex = i;
                    return true;
                }
            }

            layerIndex = -1;
            return false;
        }

        public long GetOriginal(int columnIndex, int layerIndex)
        {
            return _generated.OriginalCounts[_generated.GetCellIndex(columnIndex, layerIndex)];
        }

        public long GetRemaining(int columnIndex, int layerIndex)
        {
            return _remaining[_generated.GetCellIndex(columnIndex, layerIndex)];
        }

        public long GetOriginalColumnTotal(int columnIndex)
        {
            return _originalByColumn[columnIndex];
        }

        public long GetRemainingColumnTotal(int columnIndex)
        {
            return _remainingByColumn[columnIndex];
        }

        public int GetTopmostRemainingLayer(int columnIndex)
        {
            int baseIndex = columnIndex * WorldUnits.LayerCount;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                if (_remaining[baseIndex + layer] > 0L)
                {
                    return layer;
                }
            }

            return -1;
        }

        public void CopyOriginalCounts(int columnIndex, long[] destination)
        {
            ValidateCompositionArray(destination);
            int baseIndex = columnIndex * WorldUnits.LayerCount;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                destination[layer] = _generated.OriginalCounts[baseIndex + layer];
            }
        }

        public void CopyRemainingCounts(int columnIndex, long[] destination)
        {
            ValidateCompositionArray(destination);
            int baseIndex = columnIndex * WorldUnits.LayerCount;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                destination[layer] = _remaining[baseIndex + layer];
            }
        }

        public GemColumnSummary BuildSummary(int x, int z)
        {
            int column = RequireActiveColumn(x, z);
            int surfaceDepthFixed = GetSurfaceDepthFixed(column);
            int volumeFixed = _originalByColumn[column] <= 0L
                ? 0
                : (int)(_remainingByColumn[column] * WorldUnits.FixedPointScale / _originalByColumn[column]);
            return new GemColumnSummary(
                Definition.Id,
                x,
                z,
                _originalByColumn[column],
                _remainingByColumn[column],
                GetTopmostRemainingLayer(column),
                WorldUnits.FixedToFloat(surfaceDepthFixed),
                WorldUnits.FixedToFloat(volumeFixed));
        }

        public GemLayerState BuildLayerState(int layerIndex)
        {
            ValidateLayerIndex(layerIndex);
            int totalColumns = 0;
            int exposedColumns = 0;
            for (int i = 0; i < _generated.ActiveColumnIndices.Length; i++)
            {
                int column = _generated.ActiveColumnIndices[i];
                if (GetOriginal(column, layerIndex) > 0L)
                {
                    totalColumns++;
                }

                if (GetTopmostRemainingLayer(column) == layerIndex)
                {
                    exposedColumns++;
                }
            }

            return new GemLayerState(
                Definition.Id,
                layerIndex,
                Definition.Layers[layerIndex].Gem,
                Definition.Layers[layerIndex].GemCount,
                _remainingByLayer[layerIndex],
                _layerDiscovered[layerIndex],
                exposedColumns,
                totalColumns);
        }

        public int GetDeepestDiscoveredLayer()
        {
            int deepest = -1;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                if (_layerDiscovered[layer])
                {
                    deepest = layer;
                }
            }

            return deepest;
        }

        public int GetSurfaceDepthFixed(int columnIndex)
        {
            long originalTotal = _originalByColumn[columnIndex];
            if (originalTotal <= 0L)
            {
                return WorldUnits.FixedPointScale;
            }

            long topDepth = 0L;
            int baseIndex = columnIndex * WorldUnits.LayerCount;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                long original = _generated.OriginalCounts[baseIndex + layer];
                if (original <= 0L)
                {
                    continue;
                }

                long thickness = original * WorldUnits.FixedPointScale / originalTotal;
                long remaining = _remaining[baseIndex + layer];
                if (remaining > 0L)
                {
                    long removedInsideLayer = original - remaining;
                    long removedFraction = removedInsideLayer * WorldUnits.FixedPointScale / original;
                    return (int)(topDepth + thickness * removedFraction / WorldUnits.FixedPointScale);
                }

                topDepth += thickness;
            }

            return WorldUnits.FixedPointScale;
        }

        public int GetLayerTopDepthFixed(int columnIndex, int layerIndex)
        {
            ValidateLayerIndex(layerIndex);
            long originalTotal = _originalByColumn[columnIndex];
            if (originalTotal <= 0L)
            {
                return WorldUnits.FixedPointScale;
            }

            long depth = 0L;
            int baseIndex = columnIndex * WorldUnits.LayerCount;
            for (int layer = 0; layer < layerIndex; layer++)
            {
                depth += _generated.OriginalCounts[baseIndex + layer] * WorldUnits.FixedPointScale / originalTotal;
            }

            return (int)Math.Min(WorldUnits.FixedPointScale, depth);
        }

        public int GetLayerBottomDepthFixed(int columnIndex, int layerIndex)
        {
            ValidateLayerIndex(layerIndex);
            long originalTotal = _originalByColumn[columnIndex];
            if (originalTotal <= 0L)
            {
                return WorldUnits.FixedPointScale;
            }

            int top = GetLayerTopDepthFixed(columnIndex, layerIndex);
            long thickness = GetOriginal(columnIndex, layerIndex) * WorldUnits.FixedPointScale / originalTotal;
            return (int)Math.Min(WorldUnits.FixedPointScale, top + thickness);
        }

        public void PlanExcavation(GemExcavationRequest request, ExcavationPlanBuffer plan)
        {
            plan.ExtractedLayersCountAsDiscovery = request.Mode == ExcavationMode.Surface;
            switch (request.Mode)
            {
                case ExcavationMode.Surface:
                case ExcavationMode.Volume:
                case ExcavationMode.SpecificGem:
                    PlanSpatial(request, plan);
                    break;
                case ExcavationMode.Bulk:
                    PlanBulk(request, plan);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(request), "Unknown excavation mode.");
            }

            FinalizePlanComposition(plan);
        }

        public void PlanRemoveExact(GemId gem, long count, ExcavationPlanBuffer plan)
        {
            if (!TryGetLayerIndex(gem, out int layerIndex))
            {
                plan.AvailableAmount = 0L;
                plan.TotalAmount = 0L;
                FinalizePlanComposition(plan);
                return;
            }

            plan.UsesBulkCursors = true;
            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                plan.BulkCursorNext[layer] = _bulkCursorByLayer[layer];
            }

            long desired = Math.Min(count, _remainingByLayer[layerIndex]);
            plan.AvailableAmount = _remainingByLayer[layerIndex];
            PlaceBulkLayerAmount(plan, layerIndex, desired);
            FinalizePlanComposition(plan);
        }

        public ChamberMutationSummary ApplyPlan(ExcavationPlanBuffer plan)
        {
            var summary = new ChamberMutationSummary(_remainingByLayer, _remainingTotal);
            long removedTotal = 0L;
            for (int entry = 0; entry < plan.EntryCount; entry++)
            {
                int column = plan.Columns[entry];
                long columnRemoved = 0L;
                int baseEntryIndex = entry * WorldUnits.LayerCount;
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    long amount = plan.AmountsByColumnLayer[baseEntryIndex + layer];
                    if (amount == 0L)
                    {
                        continue;
                    }

                    int cell = column * WorldUnits.LayerCount + layer;
                    if (amount < 0L || amount > _remaining[cell])
                    {
                        throw new InvalidOperationException($"Excavation plan removes {amount} from cell with {_remaining[cell]} remaining.");
                    }

                    _remaining[cell] -= amount;
                    _remainingByLayer[layer] -= amount;
                    _remainingByColumn[column] -= amount;
                    _remainingTotal -= amount;
                    columnRemoved += amount;
                    if (plan.ExtractedLayersCountAsDiscovery && !_layerDiscovered[layer])
                    {
                        _layerDiscovered[layer] = true;
                        summary.AddNewlyExposed(layer);
                    }
                }

                removedTotal += columnRemoved;
                if (columnRemoved > 0L)
                {
                    int exposed = GetTopmostRemainingLayer(column);
                    if (exposed >= 0 && !_layerDiscovered[exposed])
                    {
                        _layerDiscovered[exposed] = true;
                        summary.AddNewlyExposed(exposed);
                    }
                }
            }

            if (removedTotal != plan.TotalAmount)
            {
                throw new InvalidOperationException($"Excavation plan total mismatch: planned {plan.TotalAmount}, applied {removedTotal}.");
            }

            if (plan.UsesBulkCursors)
            {
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    _bulkCursorByLayer[layer] = plan.BulkCursorNext[layer];
                }
            }

            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                if (summary.BeforeLayerRemaining[layer] > 0L && _remainingByLayer[layer] == 0L)
                {
                    summary.AddDepleted(layer);
                }
            }

            summary.ChamberRemainingAfter = _remainingTotal;
            summary.ChamberBecameEmpty = summary.ChamberRemainingBefore > 0L && _remainingTotal == 0L;
            return summary;
        }

        public void CaptureFlat(long[] destination)
        {
            if (destination == null || destination.Length != _remaining.Length)
            {
                throw new ArgumentException("Destination length must match the flat world state length.", nameof(destination));
            }

            Array.Copy(_remaining, destination, _remaining.Length);
        }

        public void RestoreFlat(long[] source, bool[] layerDiscovered)
        {
            if (source == null || source.Length != _remaining.Length)
            {
                throw new ArgumentException($"Chamber {Definition.Id} save state must contain {_remaining.Length} flat counts.", nameof(source));
            }

            if (layerDiscovered == null || layerDiscovered.Length != WorldUnits.LayerCount)
            {
                throw new ArgumentException($"Chamber {Definition.Id} save state must contain {WorldUnits.LayerCount} discovery flags.", nameof(layerDiscovered));
            }

            for (int column = 0; column < Profile.HorizontalCellCount; column++)
            {
                bool active = _generated.ActiveColumns[column];
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    long value = source[column * WorldUnits.LayerCount + layer];
                    if (value < 0L)
                    {
                        throw new ArgumentException($"Chamber {Definition.Id} contains a negative saved count.", nameof(source));
                    }

                    if (!active && value != 0L)
                    {
                        throw new ArgumentException($"Chamber {Definition.Id} contains saved gems in an inactive column.", nameof(source));
                    }

                    if (active && value > _generated.OriginalCounts[column * WorldUnits.LayerCount + layer])
                    {
                        throw new ArgumentException($"Chamber {Definition.Id} saved count exceeds generated original count.", nameof(source));
                    }
                }
            }

            Array.Copy(source, _remaining, _remaining.Length);
            Array.Copy(layerDiscovered, _layerDiscovered, WorldUnits.LayerCount);
            RebuildTotals();
        }

        public void ClearRemaining()
        {
            Array.Clear(_remaining, 0, _remaining.Length);
        }

        public void SetRemainingCell(GemChunkCoordinate coordinate, long count)
        {
            if (!IsValidCoordinate(coordinate))
            {
                throw new ArgumentException($"Invalid world chunk coordinate {coordinate.X},{coordinate.Y},{coordinate.Z} for {coordinate.Chamber}.", nameof(coordinate));
            }

            int column = Profile.GetColumnIndex(coordinate.X, coordinate.Z);
            int cell = column * WorldUnits.LayerCount + coordinate.Y;
            if (count < 0L || count > _generated.OriginalCounts[cell])
            {
                throw new ArgumentOutOfRangeException(nameof(count), "Restored chunk count must be between zero and the original count.");
            }

            _remaining[cell] = count;
        }

        public void RebuildTotals()
        {
            Array.Clear(_remainingByLayer, 0, _remainingByLayer.Length);
            Array.Clear(_remainingByColumn, 0, _remainingByColumn.Length);
            _remainingTotal = 0L;
            for (int i = 0; i < _generated.ActiveColumnIndices.Length; i++)
            {
                int column = _generated.ActiveColumnIndices[i];
                long columnTotal = 0L;
                int baseIndex = column * WorldUnits.LayerCount;
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    long value = _remaining[baseIndex + layer];
                    _remainingByLayer[layer] += value;
                    columnTotal += value;
                }

                _remainingByColumn[column] = columnTotal;
                _remainingTotal += columnTotal;
            }

            for (int i = 0; i < _generated.ActiveColumnIndices.Length; i++)
            {
                int column = _generated.ActiveColumnIndices[i];
                long originalColumnTotal = 0L;
                int baseIndex = column * WorldUnits.LayerCount;
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    originalColumnTotal += _generated.OriginalCounts[baseIndex + layer];
                }

                _originalByColumn[column] = originalColumnTotal;
            }

            Array.Clear(_bulkCursorByLayer, 0, _bulkCursorByLayer.Length);
        }

        public void RebuildDiscoveryFromCurrentState()
        {
            Array.Clear(_layerDiscovered, 0, _layerDiscovered.Length);
            for (int i = 0; i < _generated.ActiveColumnIndices.Length; i++)
            {
                int exposed = GetTopmostRemainingLayer(_generated.ActiveColumnIndices[i]);
                if (exposed >= 0)
                {
                    _layerDiscovered[exposed] = true;
                }
            }

            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                if (Definition.Layers[layer].GemCount > 0L && _remainingByLayer[layer] == 0L)
                {
                    _layerDiscovered[layer] = true;
                }
            }
        }

        public int GetFirstActiveColumn()
        {
            return _generated.ActiveColumnIndices[0];
        }

        public int GetActiveColumnCount()
        {
            return _generated.ActiveColumnIndices.Length;
        }

        public int GetActiveColumnAt(int activeIndex)
        {
            return _generated.ActiveColumnIndices[activeIndex];
        }

        public void Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            long[] actualLayer = new long[WorldUnits.LayerCount];
            long total = 0L;
            for (int i = 0; i < _generated.ActiveColumnIndices.Length; i++)
            {
                int column = _generated.ActiveColumnIndices[i];
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    long original = GetOriginal(column, layer);
                    long remaining = GetRemaining(column, layer);
                    if (original < 0L || remaining < 0L)
                    {
                        errors.Add($"Chamber {Definition.Id} column {column} layer {layer} has a negative count.");
                    }

                    if (remaining > original)
                    {
                        errors.Add($"Chamber {Definition.Id} column {column} layer {layer} remaining {remaining} exceeds original {original}.");
                    }

                    actualLayer[layer] += remaining;
                    total += remaining;
                }
            }

            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                if (actualLayer[layer] != _remainingByLayer[layer])
                {
                    errors.Add($"Chamber {Definition.Id} layer {layer} aggregate mismatch: cells {actualLayer[layer]}, cached {_remainingByLayer[layer]}.");
                }

                long originalLayerTotal = 0L;
                for (int i = 0; i < _generated.ActiveColumnIndices.Length; i++)
                {
                    originalLayerTotal += GetOriginal(_generated.ActiveColumnIndices[i], layer);
                }

                if (originalLayerTotal != Definition.Layers[layer].GemCount)
                {
                    errors.Add($"Chamber {Definition.Id} layer {layer} original total {originalLayerTotal} does not equal catalog {Definition.Layers[layer].GemCount}.");
                }
            }

            if (total != _remainingTotal)
            {
                errors.Add($"Chamber {Definition.Id} total mismatch: cells {total}, cached {_remainingTotal}.");
            }
        }

        private void PlanSpatial(GemExcavationRequest request, ExcavationPlanBuffer plan)
        {
            int centerColumn = Profile.GetColumnIndex(request.Center.X, request.Center.Z);
            if (!_generated.ActiveColumns[centerColumn])
            {
                throw new ArgumentException("Excavation center must be an active chamber column.", nameof(request));
            }

            int radiusFixed = GetClampedRadiusFixed(request.Radius);
            int cellRadius = radiusFixed == 0 ? 0 : (radiusFixed + WorldUnits.ChunkRadiusScale - 1) / WorldUnits.ChunkRadiusScale;
            long radiusSquared = (long)radiusFixed * radiusFixed;
            int minX = Math.Max(0, request.Center.X - cellRadius);
            int maxX = Math.Min(Profile.ColumnsX - 1, request.Center.X + cellRadius);
            int minZ = Math.Max(0, request.Center.Z - cellRadius);
            int maxZ = Math.Min(Profile.ColumnsZ - 1, request.Center.Z + cellRadius);
            long available = 0L;

            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int column = Profile.GetColumnIndex(x, z);
                    if (!_generated.ActiveColumns[column])
                    {
                        continue;
                    }

                    long dx = (x - request.Center.X) * (long)WorldUnits.ChunkRadiusScale;
                    long dz = (z - request.Center.Z) * (long)WorldUnits.ChunkRadiusScale;
                    long distanceSquared = dx * dx + dz * dz;
                    if (distanceSquared > radiusSquared)
                    {
                        continue;
                    }

                    long capacity = GetSpatialCapacity(request, column);
                    if (capacity <= 0L)
                    {
                        continue;
                    }

                    int entry = plan.GetOrAddEntry(column);
                    plan.Capacities[entry] = capacity;
                    plan.Weights[entry] = ComputeSpatialWeight(request, column, distanceSquared, radiusSquared);
                    available += capacity;
                }
            }

            plan.AvailableAmount = available;
            if (plan.EntryCount == 0 || available == 0L)
            {
                return;
            }

            long desired = Math.Min(request.MaxCount, available);
            plan.AllocateCappedProportional(desired, plan.EntryCount);
            for (int entry = 0; entry < plan.EntryCount; entry++)
            {
                long columnAmount = plan.ColumnAllocations[entry];
                if (columnAmount <= 0L)
                {
                    continue;
                }

                int column = plan.Columns[entry];
                switch (request.Mode)
                {
                    case ExcavationMode.Surface:
                        AllocateSurfaceColumnAmount(plan, entry, column, columnAmount);
                        break;
                    case ExcavationMode.Volume:
                        AllocateVolumeColumnAmount(plan, entry, column, columnAmount, request);
                        break;
                    case ExcavationMode.SpecificGem:
                        if (!TryGetLayerIndex(request.PreferredGem, out int preferredLayer))
                        {
                            throw new InvalidOperationException("Specific-gem excavation was validated against a gem absent from this chamber.");
                        }

                        plan.AddAmount(entry, preferredLayer, columnAmount);
                        break;
                }
            }
        }

        private void PlanBulk(GemExcavationRequest request, ExcavationPlanBuffer plan)
        {
            plan.UsesBulkCursors = true;
            long available = _remainingTotal;
            plan.AvailableAmount = available;
            long desired = Math.Min(request.MaxCount, available);
            if (desired <= 0L)
            {
                return;
            }

            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                plan.LayerCapacities[layer] = _remainingByLayer[layer];
                plan.LayerWeights[layer] = _remainingByLayer[layer];
                plan.BulkCursorNext[layer] = _bulkCursorByLayer[layer];
            }

            ExactDistribution.DistributeCapped(
                desired,
                plan.LayerCapacities,
                plan.LayerWeights,
                plan.LayerAllocations,
                plan.LayerProposed,
                plan.LayerRemainders,
                WorldUnits.LayerCount);

            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                PlaceBulkLayerAmount(plan, layer, plan.LayerAllocations[layer]);
            }
        }

        private void PlaceBulkLayerAmount(ExcavationPlanBuffer plan, int layerIndex, long amount)
        {
            long remainingToPlace = amount;
            int cursor = plan.BulkCursorNext[layerIndex];
            while (remainingToPlace > 0L && cursor < _generated.ActiveColumnIndices.Length)
            {
                int column = _generated.ActiveColumnIndices[cursor];
                long available = GetRemaining(column, layerIndex);
                if (available <= 0L)
                {
                    cursor++;
                    continue;
                }

                long take = Math.Min(available, remainingToPlace);
                int entry = plan.GetOrAddEntry(column);
                plan.AddAmount(entry, layerIndex, take);
                remainingToPlace -= take;
                if (take == available)
                {
                    cursor++;
                }
            }

            if (remainingToPlace != 0L)
            {
                throw new InvalidOperationException($"Bulk extraction could not place {remainingToPlace} gems in {Definition.Id} layer {layerIndex}.");
            }

            plan.BulkCursorNext[layerIndex] = cursor;
        }

        private void AllocateSurfaceColumnAmount(ExcavationPlanBuffer plan, int entry, int column, long amount)
        {
            long remainingToTake = amount;
            for (int layer = 0; layer < WorldUnits.LayerCount && remainingToTake > 0L; layer++)
            {
                long take = Math.Min(GetRemaining(column, layer), remainingToTake);
                if (take > 0L)
                {
                    plan.AddAmount(entry, layer, take);
                    remainingToTake -= take;
                }
            }

            if (remainingToTake != 0L)
            {
                throw new InvalidOperationException("Surface column allocation exceeded exact column capacity.");
            }
        }

        private void AllocateVolumeColumnAmount(ExcavationPlanBuffer plan, int entry, int column, long amount, GemExcavationRequest request)
        {
            int focus = WorldUnits.ClampLayerIndex(request.Center.Y);
            int preferredLayer = -1;
            if (request.HasPreferredGem)
            {
                TryGetLayerIndex(request.PreferredGem, out preferredLayer);
            }

            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                long count = GetRemaining(column, layer);
                int distance = Math.Abs(layer - focus);
                int bias = 1 + Math.Max(0, 3 - distance) * 2;
                if (layer == preferredLayer)
                {
                    bias *= 3;
                }

                plan.LayerCapacities[layer] = count;
                plan.LayerWeights[layer] = count * bias;
            }

            ExactDistribution.DistributeCapped(
                amount,
                plan.LayerCapacities,
                plan.LayerWeights,
                plan.LayerAllocations,
                plan.LayerProposed,
                plan.LayerRemainders,
                WorldUnits.LayerCount);

            for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
            {
                if (plan.LayerAllocations[layer] > 0L)
                {
                    plan.AddAmount(entry, layer, plan.LayerAllocations[layer]);
                }
            }
        }

        private long GetSpatialCapacity(GemExcavationRequest request, int column)
        {
            switch (request.Mode)
            {
                case ExcavationMode.Surface:
                case ExcavationMode.Volume:
                    return _remainingByColumn[column];
                case ExcavationMode.SpecificGem:
                    return TryGetLayerIndex(request.PreferredGem, out int layer) ? GetRemaining(column, layer) : 0L;
                default:
                    return 0L;
            }
        }

        private int ComputeSpatialWeight(GemExcavationRequest request, int column, long distanceSquared, long radiusSquared)
        {
            int radial = WorldUnits.ChunkRadiusScale;
            if (radiusSquared > 0L)
            {
                long q = distanceSquared * WorldUnits.ChunkRadiusScale / radiusSquared;
                long falloff = WorldUnits.ChunkRadiusScale - q;
                radial = 256 + (int)(falloff * 768L / WorldUnits.ChunkRadiusScale);
            }

            int density = Math.Max(1, _generated.DensityWeights[column]);
            int weight = (int)((long)radial * density / WorldUnits.ChunkRadiusScale);
            if (request.Mode == ExcavationMode.Surface && request.HasPreferredGem && TryGetLayerIndex(request.PreferredGem, out int preferredLayer))
            {
                if (GetRemaining(column, preferredLayer) > 0L)
                {
                    weight *= 2;
                }
            }

            return Math.Max(1, weight);
        }

        private int GetClampedRadiusFixed(float radius)
        {
            float maximumUsefulRadius = Profile.ColumnsX + Profile.ColumnsZ + 1.0f;
            float clamped = Math.Min(radius, maximumUsefulRadius);
            if (clamped <= 0.0f)
            {
                return 0;
            }

            int value = (int)(clamped * WorldUnits.ChunkRadiusScale + 0.5f);
            return Math.Max(1, value);
        }

        private void FinalizePlanComposition(ExcavationPlanBuffer plan)
        {
            long total = 0L;
            for (int entry = 0; entry < plan.EntryCount; entry++)
            {
                int baseIndex = entry * WorldUnits.LayerCount;
                for (int layer = 0; layer < WorldUnits.LayerCount; layer++)
                {
                    long amount = plan.AmountsByColumnLayer[baseIndex + layer];
                    if (amount <= 0L)
                    {
                        continue;
                    }

                    GemId gem = Definition.Layers[layer].Gem;
                    plan.ExtractedByGem[(int)gem] += amount;
                    total += amount;
                }
            }

            plan.TotalAmount = total;
        }

        private void InitializeDiscovery()
        {
            Array.Clear(_layerDiscovered, 0, _layerDiscovered.Length);
            for (int i = 0; i < _generated.ActiveColumnIndices.Length; i++)
            {
                int exposed = GetTopmostRemainingLayer(_generated.ActiveColumnIndices[i]);
                if (exposed >= 0)
                {
                    _layerDiscovered[exposed] = true;
                }
            }
        }

        private int RequireActiveColumn(int x, int z)
        {
            if (!Profile.ContainsColumn(x, z))
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"Column {x},{z} is outside {Definition.Id}.");
            }

            int column = Profile.GetColumnIndex(x, z);
            if (!_generated.ActiveColumns[column])
            {
                throw new ArgumentException($"Column {x},{z} is outside the active elliptical footprint of {Definition.Id}.", nameof(x));
            }

            return column;
        }

        private static void ValidateLayerIndex(int layerIndex)
        {
            if (layerIndex < 0 || layerIndex >= WorldUnits.LayerCount)
            {
                throw new ArgumentOutOfRangeException(nameof(layerIndex));
            }
        }

        private static void ValidateCompositionArray(long[] destination)
        {
            if (destination == null || destination.Length < WorldUnits.LayerCount)
            {
                throw new ArgumentException($"Destination must contain at least {WorldUnits.LayerCount} slots.", nameof(destination));
            }
        }
    }
}
