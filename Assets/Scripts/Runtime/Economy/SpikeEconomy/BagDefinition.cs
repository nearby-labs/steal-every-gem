using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class BagDefinition
    {
        public BagDefinition(string id, string displayName, int tierIndex, long capacity)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("Bag id is required.", nameof(id));
            }

            if (capacity <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Bag capacity must be positive.");
            }

            Id = id;
            DisplayName = displayName;
            TierIndex = tierIndex;
            Capacity = capacity;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public int TierIndex { get; }
        public long Capacity { get; }
    }
}
