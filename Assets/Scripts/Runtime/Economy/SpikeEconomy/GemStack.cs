using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    [Serializable]
    public struct GemStack : IEquatable<GemStack>
    {
        public GemType GemType;
        public long Count;

        public GemStack(GemType gemType, long count)
        {
            if (!GemCatalog.IsDefined(gemType))
            {
                throw new ArgumentOutOfRangeException(nameof(gemType), gemType, "Unknown gem type.");
            }

            if (count < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Gem stack count cannot be negative.");
            }

            GemType = gemType;
            Count = count;
        }

        public bool Equals(GemStack other)
        {
            return GemType == other.GemType && Count == other.Count;
        }

        public override bool Equals(object obj)
        {
            return obj is GemStack other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)GemType * 397) ^ Count.GetHashCode();
            }
        }

        public override string ToString()
        {
            return string.Format("{0} x{1}", GemCatalog.Get(GemType).DisplayName, Count);
        }
    }
}
