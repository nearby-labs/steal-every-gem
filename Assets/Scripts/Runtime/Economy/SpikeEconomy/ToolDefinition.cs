using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class ToolDefinition
    {
        public ToolDefinition(
            string id,
            string displayName,
            string interactionVerb,
            ToolCollectionMode collectionMode,
            int hotbarOrder,
            long typicalUnitsPerAction,
            long baseGemsPerSecond,
            long fullyFacetedGemsPerSecond)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("Tool id is required.", nameof(id));
            }

            if (typicalUnitsPerAction <= 0L || baseGemsPerSecond <= 0L || fullyFacetedGemsPerSecond < baseGemsPerSecond)
            {
                throw new ArgumentOutOfRangeException(nameof(typicalUnitsPerAction), "Tool collection tuning must be positive and the faceted rate cannot be lower than the base rate.");
            }

            Id = id;
            DisplayName = displayName;
            InteractionVerb = interactionVerb;
            CollectionMode = collectionMode;
            HotbarOrder = hotbarOrder;
            TypicalUnitsPerAction = typicalUnitsPerAction;
            BaseGemsPerSecond = baseGemsPerSecond;
            FullyFacetedGemsPerSecond = fullyFacetedGemsPerSecond;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string InteractionVerb { get; }
        public ToolCollectionMode CollectionMode { get; }
        public int HotbarOrder { get; }

        /// <summary>
        /// The tuning batch represented by one click, throw, pulse, or one second of a continuous beam.
        /// Rate-controlled extraction should use BaseGemsPerSecond; this value is for readable feedback batching.
        /// </summary>
        public long TypicalUnitsPerAction { get; }

        public long BaseGemsPerSecond { get; }
        public long FullyFacetedGemsPerSecond { get; }
    }
}
