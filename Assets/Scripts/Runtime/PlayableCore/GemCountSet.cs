using System;

namespace StealEveryGem.PlayableCore
{
    /// <summary>
    /// Exact integer counts indexed by <see cref="GemTypeId"/>. This type deliberately uses
    /// integer arithmetic only; gem inventory, world state, and sale ledgers must never be floats.
    /// </summary>
    public sealed class GemCountSet
    {
        private readonly ulong[] counts = new ulong[GemCatalog.GemTypeCount];

        public ulong this[GemTypeId type]
        {
            get => counts[(int)type];
            set => counts[(int)type] = value;
        }

        public ulong Total
        {
            get
            {
                ulong total = 0;
                for (int i = 0; i < counts.Length; i++)
                {
                    total = checked(total + counts[i]);
                }

                return total;
            }
        }

        public bool IsEmpty => Total == 0;

        public void Clear()
        {
            Array.Clear(counts, 0, counts.Length);
        }

        public void Add(GemTypeId type, ulong amount)
        {
            counts[(int)type] = checked(counts[(int)type] + amount);
        }

        public void Add(GemCountSet other)
        {
            for (int i = 0; i < counts.Length; i++)
            {
                _ = checked(counts[i] + other.counts[i]);
            }

            for (int i = 0; i < counts.Length; i++)
            {
                counts[i] += other.counts[i];
            }
        }

        public bool CanSubtract(GemCountSet other)
        {
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] < other.counts[i])
                {
                    return false;
                }
            }

            return true;
        }

        public void Subtract(GemCountSet other)
        {
            if (!CanSubtract(other))
            {
                throw new InvalidOperationException("Cannot subtract more gems than the set contains.");
            }

            for (int i = 0; i < counts.Length; i++)
            {
                counts[i] -= other.counts[i];
            }
        }

        public void CopyFrom(GemCountSet other)
        {
            Array.Copy(other.counts, counts, counts.Length);
        }

        public GemCountSet Clone()
        {
            var clone = new GemCountSet();
            clone.CopyFrom(this);
            return clone;
        }

        public ulong[] ToArray()
        {
            var copy = new ulong[counts.Length];
            Array.Copy(counts, copy, counts.Length);
            return copy;
        }

        public void LoadArray(ulong[] values)
        {
            if (values == null || values.Length != counts.Length)
            {
                throw new ArgumentException($"Expected exactly {counts.Length} gem counts.", nameof(values));
            }

            Array.Copy(values, counts, counts.Length);
        }
    }
}
