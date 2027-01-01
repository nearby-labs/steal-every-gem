#nullable enable

using System;

namespace StealEveryGem.World
{
    /// <summary>
    /// Reusable single-threaded excavation scratch. Keeping allocation state here avoids per-tick temporary arrays;
    /// the public immutable result remains the only unavoidable small allocation per extraction call.
    /// </summary>
    internal sealed class ExcavationPlanBuffer
    {
        private readonly byte[] _allocatorActive;
        private readonly long[] _allocatorProposed;
        private readonly long[] _allocatorRemainder;
        private bool _inUse;

        public ExcavationPlanBuffer(int horizontalSlots, int maxColumns)
        {
            if (horizontalSlots <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(horizontalSlots));
            }

            if (maxColumns <= 0 || maxColumns > horizontalSlots)
            {
                throw new ArgumentOutOfRangeException(nameof(maxColumns));
            }

            HorizontalSlots = horizontalSlots;
            MaxColumns = maxColumns;
            Columns = new int[maxColumns];
            AmountsByColumnLayer = new long[maxColumns * WorldUnits.LayerCount];
            ExtractedByGem = new long[16];
            EntryIndexByColumn = new int[horizontalSlots];
            for (int i = 0; i < EntryIndexByColumn.Length; i++)
            {
                EntryIndexByColumn[i] = -1;
            }

            Capacities = new long[maxColumns];
            Weights = new int[maxColumns];
            ColumnAllocations = new long[maxColumns];
            LayerWeights = new long[WorldUnits.LayerCount];
            LayerCapacities = new long[WorldUnits.LayerCount];
            LayerAllocations = new long[WorldUnits.LayerCount];
            LayerProposed = new long[WorldUnits.LayerCount];
            LayerRemainders = new long[WorldUnits.LayerCount];
            BulkCursorNext = new int[WorldUnits.LayerCount];
            _allocatorActive = new byte[maxColumns];
            _allocatorProposed = new long[maxColumns];
            _allocatorRemainder = new long[maxColumns];
        }

        public int HorizontalSlots { get; }

        public int MaxColumns { get; }

        public int EntryCount { get; private set; }

        public long TotalAmount { get; set; }

        public long AvailableAmount { get; set; }

        public bool UsesBulkCursors { get; set; }

        public bool ExtractedLayersCountAsDiscovery { get; set; }

        public int[] Columns { get; }

        public long[] AmountsByColumnLayer { get; }

        public long[] ExtractedByGem { get; }

        public int[] EntryIndexByColumn { get; }

        public long[] Capacities { get; }

        public int[] Weights { get; }

        public long[] ColumnAllocations { get; }

        public long[] LayerWeights { get; }

        public long[] LayerCapacities { get; }

        public long[] LayerAllocations { get; }

        public long[] LayerProposed { get; }

        public long[] LayerRemainders { get; }

        public int[] BulkCursorNext { get; }

        public void Begin()
        {
            if (_inUse)
            {
                throw new InvalidOperationException("Excavation planning is not re-entrant.");
            }

            if (EntryCount != 0)
            {
                throw new InvalidOperationException("The previous excavation plan was not ended correctly.");
            }

            _inUse = true;
            TotalAmount = 0L;
            AvailableAmount = 0L;
            UsesBulkCursors = false;
            ExtractedLayersCountAsDiscovery = false;
            Array.Clear(ExtractedByGem, 0, ExtractedByGem.Length);
        }

        public int GetOrAddEntry(int columnIndex)
        {
            int existing = EntryIndexByColumn[columnIndex];
            if (existing >= 0)
            {
                return existing;
            }

            if (EntryCount >= MaxColumns)
            {
                throw new InvalidOperationException("Excavation scratch column capacity exceeded.");
            }

            int entry = EntryCount++;
            Columns[entry] = columnIndex;
            EntryIndexByColumn[columnIndex] = entry;
            Array.Clear(AmountsByColumnLayer, entry * WorldUnits.LayerCount, WorldUnits.LayerCount);
            return entry;
        }

        public void AddAmount(int entry, int layerIndex, long amount)
        {
            if (amount < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            AmountsByColumnLayer[entry * WorldUnits.LayerCount + layerIndex] += amount;
        }

        public long AllocateCappedProportional(long desired, int count)
        {
            Array.Clear(ColumnAllocations, 0, count);
            if (desired <= 0L || count == 0)
            {
                return 0L;
            }

            long totalCapacity = 0L;
            for (int i = 0; i < count; i++)
            {
                totalCapacity += Capacities[i];
            }

            if (desired >= totalCapacity)
            {
                long copied = 0L;
                for (int i = 0; i < count; i++)
                {
                    ColumnAllocations[i] = Capacities[i];
                    copied += Capacities[i];
                }

                return copied;
            }

            Array.Clear(_allocatorActive, 0, count);
            for (int i = 0; i < count; i++)
            {
                _allocatorActive[i] = Capacities[i] > 0L ? (byte)1 : (byte)0;
            }

            long remaining = desired;
            int guard = count * 2 + 4;
            while (remaining > 0L)
            {
                if (--guard < 0)
                {
                    throw new InvalidOperationException("Spatial excavation allocation failed to converge.");
                }

                long weightSum = 0L;
                int activeCount = 0;
                for (int i = 0; i < count; i++)
                {
                    if (_allocatorActive[i] == 0 || ColumnAllocations[i] >= Capacities[i])
                    {
                        continue;
                    }

                    activeCount++;
                    weightSum += Math.Max(0, Weights[i]);
                }

                if (activeCount == 0)
                {
                    break;
                }

                if (weightSum == 0L)
                {
                    long sequential = AllocateSequentially(count, remaining);
                    if (sequential == 0L)
                    {
                        break;
                    }

                    remaining -= sequential;
                    continue;
                }

                Array.Clear(_allocatorProposed, 0, count);
                Array.Clear(_allocatorRemainder, 0, count);
                long baseSum = 0L;
                for (int i = 0; i < count; i++)
                {
                    if (_allocatorActive[i] == 0 || ColumnAllocations[i] >= Capacities[i] || Weights[i] <= 0)
                    {
                        continue;
                    }

                    long product = remaining * Weights[i];
                    _allocatorProposed[i] = product / weightSum;
                    _allocatorRemainder[i] = product % weightSum;
                    baseSum += _allocatorProposed[i];
                }

                long residual = remaining - baseSum;
                while (residual > 0L)
                {
                    int best = -1;
                    long bestRemainder = -1L;
                    for (int i = 0; i < count; i++)
                    {
                        if (_allocatorActive[i] == 0)
                        {
                            continue;
                        }

                        long spare = Capacities[i] - ColumnAllocations[i];
                        if (_allocatorProposed[i] >= spare)
                        {
                            continue;
                        }

                        if (_allocatorRemainder[i] > bestRemainder)
                        {
                            bestRemainder = _allocatorRemainder[i];
                            best = i;
                        }
                    }

                    if (best < 0)
                    {
                        break;
                    }

                    _allocatorProposed[best]++;
                    residual--;
                }

                long roundAllocated = 0L;
                for (int i = 0; i < count; i++)
                {
                    if (_allocatorActive[i] == 0)
                    {
                        continue;
                    }

                    long spare = Capacities[i] - ColumnAllocations[i];
                    long take = Math.Min(spare, _allocatorProposed[i]);
                    ColumnAllocations[i] += take;
                    roundAllocated += take;
                    if (ColumnAllocations[i] >= Capacities[i])
                    {
                        _allocatorActive[i] = 0;
                    }
                }

                if (roundAllocated == 0L)
                {
                    roundAllocated = AllocateSequentially(count, remaining);
                    if (roundAllocated == 0L)
                    {
                        break;
                    }
                }

                remaining -= roundAllocated;
            }

            return desired - remaining;
        }

        public void End()
        {
            for (int i = 0; i < EntryCount; i++)
            {
                EntryIndexByColumn[Columns[i]] = -1;
            }

            EntryCount = 0;
            TotalAmount = 0L;
            AvailableAmount = 0L;
            UsesBulkCursors = false;
            ExtractedLayersCountAsDiscovery = false;
            Array.Clear(ExtractedByGem, 0, ExtractedByGem.Length);
            _inUse = false;
        }

        private long AllocateSequentially(int count, long desired)
        {
            long allocated = 0L;
            for (int i = 0; i < count && allocated < desired; i++)
            {
                if (_allocatorActive[i] == 0)
                {
                    continue;
                }

                long spare = Capacities[i] - ColumnAllocations[i];
                if (spare <= 0L)
                {
                    continue;
                }

                long take = Math.Min(spare, desired - allocated);
                ColumnAllocations[i] += take;
                allocated += take;
                if (ColumnAllocations[i] >= Capacities[i])
                {
                    _allocatorActive[i] = 0;
                }
            }

            return allocated;
        }
    }
}
