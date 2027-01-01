using System;
using System.Collections.Generic;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class LootBag
    {
        private readonly long[] _counts;

        public LootBag(long capacity)
        {
            if (capacity <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Bag capacity must be positive.");
            }

            Capacity = capacity;
            _counts = new long[GemCatalog.GemTypeCount];
        }

        private LootBag(long capacity, long[] counts)
            : this(capacity)
        {
            if (counts == null || counts.Length != GemCatalog.GemTypeCount)
            {
                throw new ArgumentException("Bag contents require exactly one count per gem type.", nameof(counts));
            }

            long total = 0L;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] < 0L)
                {
                    throw new ArgumentOutOfRangeException(nameof(counts), "Bag contents cannot contain negative gem counts.");
                }

                total = checked(total + counts[i]);
                _counts[i] = counts[i];
            }

            if (total > capacity)
            {
                throw new ArgumentException("Bag contents exceed the bag capacity.", nameof(counts));
            }

            TotalCount = total;
        }

        public long Capacity { get; }
        public long TotalCount { get; private set; }
        public long RemainingCapacity => Capacity - TotalCount;
        public bool IsFull => TotalCount >= Capacity;
        public bool IsEmpty => TotalCount == 0L;

        public int FillPermille => CalculatePermille(TotalCount, Capacity);

        public long GetCount(GemType gemType)
        {
            return _counts[GemCatalog.GetIndex(gemType)];
        }

        public long Add(GemType gemType, long requestedCount)
        {
            if (requestedCount < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(requestedCount), requestedCount, "Cannot add a negative number of gems.");
            }

            int index = GemCatalog.GetIndex(gemType);
            long accepted = Math.Min(requestedCount, RemainingCapacity);
            if (accepted == 0L)
            {
                return 0L;
            }

            _counts[index] = checked(_counts[index] + accepted);
            TotalCount = checked(TotalCount + accepted);
            return accepted;
        }

        public long AddMany(IEnumerable<GemStack> stacks)
        {
            if (stacks == null)
            {
                throw new ArgumentNullException(nameof(stacks));
            }

            long acceptedTotal = 0L;
            foreach (GemStack stack in stacks)
            {
                acceptedTotal = checked(acceptedTotal + Add(stack.GemType, stack.Count));
            }

            return acceptedTotal;
        }

        public IReadOnlyList<GemStack> GetComposition()
        {
            var composition = new List<GemStack>();
            for (int i = 0; i < _counts.Length; i++)
            {
                if (_counts[i] > 0L)
                {
                    composition.Add(new GemStack((GemType)i, _counts[i]));
                }
            }

            return composition;
        }

        public IReadOnlyList<BagCompositionSlice> GetCompositionSlices()
        {
            var slices = new List<BagCompositionSlice>();
            for (int i = 0; i < _counts.Length; i++)
            {
                if (_counts[i] > 0L)
                {
                    slices.Add(new BagCompositionSlice((GemType)i, _counts[i], CalculatePermille(_counts[i], Capacity)));
                }
            }

            return slices;
        }

        public IReadOnlyList<GemStack> RemoveAll()
        {
            var removed = GetComposition();
            Array.Clear(_counts, 0, _counts.Length);
            TotalCount = 0L;
            return removed;
        }

        public long[] CreateCountArray()
        {
            var copy = new long[GemCatalog.GemTypeCount];
            Array.Copy(_counts, copy, GemCatalog.GemTypeCount);
            return copy;
        }

        public static LootBag Restore(long capacity, long[] counts)
        {
            return new LootBag(capacity, counts);
        }

        private static int CalculatePermille(long count, long capacity)
        {
            if (count <= 0L)
            {
                return 0;
            }

            decimal value = decimal.Floor((count * 1000m) / capacity);
            if (value >= 1000m)
            {
                return 1000;
            }

            return (int)value;
        }
    }
}
