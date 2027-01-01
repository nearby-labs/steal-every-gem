using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Testing.SpikeQA
{
    public sealed class ToolBalanceDefinition
    {
        public ToolBalanceDefinition(string id, decimal collectionRateGemsPerSecond, long priceCents)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A tool id is required.", nameof(id));
            }

            Id = id.Trim();
            CollectionRateGemsPerSecond = collectionRateGemsPerSecond;
            PriceCents = priceCents;
        }

        public string Id { get; }
        public decimal CollectionRateGemsPerSecond { get; }
        public long PriceCents { get; }
    }

    public sealed class BagUpgradeDefinition
    {
        public BagUpgradeDefinition(int tier, long capacity, long priceCents)
        {
            Tier = tier;
            Capacity = capacity;
            PriceCents = priceCents;
        }

        public int Tier { get; }
        public long Capacity { get; }
        public long PriceCents { get; }
    }

    public sealed class FacetStoneDefinition
    {
        public FacetStoneDefinition(string id, int boardIndex, int requiredCuts)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A facet stone id is required.", nameof(id));
            }

            Id = id.Trim();
            BoardIndex = boardIndex;
            RequiredCuts = requiredCuts;
        }

        public string Id { get; }
        public int BoardIndex { get; }
        public int RequiredCuts { get; }
    }

    /// <summary>
    /// Data-only balance snapshot consumed by invariant tests. Values that are confirmed by the mechanics matrix
    /// are separated from provisional escalation values in ProgressionBalanceSpecFactory.
    /// </summary>
    public sealed class ProgressionBalanceSpec
    {
        public ProgressionBalanceSpec(
            IList<long> chamberGemTotals,
            IList<int> layerCountsPerChamber,
            IList<ToolBalanceDefinition> tools,
            IList<BagUpgradeDefinition> bags,
            IList<FacetStoneDefinition> facetStones,
            long caratProgressThresholdGems,
            TimeSpan cleanGetawayTarget)
        {
            ChamberGemTotals = new ReadOnlyCollection<long>(Copy(chamberGemTotals, nameof(chamberGemTotals)));
            LayerCountsPerChamber = new ReadOnlyCollection<int>(Copy(layerCountsPerChamber, nameof(layerCountsPerChamber)));
            Tools = new ReadOnlyCollection<ToolBalanceDefinition>(Copy(tools, nameof(tools)));
            Bags = new ReadOnlyCollection<BagUpgradeDefinition>(Copy(bags, nameof(bags)));
            FacetStones = new ReadOnlyCollection<FacetStoneDefinition>(Copy(facetStones, nameof(facetStones)));
            CaratProgressThresholdGems = caratProgressThresholdGems;
            CleanGetawayTarget = cleanGetawayTarget;
        }

        public ReadOnlyCollection<long> ChamberGemTotals { get; }
        public ReadOnlyCollection<int> LayerCountsPerChamber { get; }
        public ReadOnlyCollection<ToolBalanceDefinition> Tools { get; }
        public ReadOnlyCollection<BagUpgradeDefinition> Bags { get; }
        public ReadOnlyCollection<FacetStoneDefinition> FacetStones { get; }
        public long CaratProgressThresholdGems { get; }
        public TimeSpan CleanGetawayTarget { get; }

        private static List<T> Copy<T>(IEnumerable<T> values, string parameterName)
        {
            if (values == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            var copy = new List<T>(values);
            if (copy.Count == 0)
            {
                throw new ArgumentException("At least one value is required.", parameterName);
            }

            return copy;
        }
    }

    public static class ProgressionBalanceSpecFactory
    {
        /// <summary>
        /// Creates a baseline tuned to the confirmed mechanics matrix. Chamber totals, counts, tool order,
        /// starting capacity, net-launcher/tube-lance prices, carat threshold, and speedrun target are evidence-backed;
        /// intermediate rates/costs are provisional QA scaffolding until the data lane lands real tuning assets.
        /// </summary>
        public static ProgressionBalanceSpec CreateMechanicsMatrixBaseline()
        {
            var tools = new List<ToolBalanceDefinition>
            {
                new ToolBalanceDefinition("hands", 2m, 0L),
                new ToolBalanceDefinition("bucket", 8m, 400_000L),
                new ToolBalanceDefinition("suitcase", 24m, 1_200_000L),
                new ToolBalanceDefinition("gem-vac", 90m, 15_000_000L),
                new ToolBalanceDefinition("backpack-vac", 260m, 150_000_000L),
                new ToolBalanceDefinition("cargo-net", 700m, 1_000_000_000L),
                new ToolBalanceDefinition("net-launcher", 1168m, 16_000_000_000L),
                new ToolBalanceDefinition("tube-lance", 3200m, 68_000_000_000L),
                new ToolBalanceDefinition("laser-pointer", 5200m, 250_000_000_000L)
            };

            var bags = new List<BagUpgradeDefinition>(44);
            long capacity = 30L;
            long cost = 0L;
            for (int tier = 0; tier < 44; tier++)
            {
                bags.Add(new BagUpgradeDefinition(tier, capacity, cost));
                long nextCapacity = (long)Math.Round(capacity * 1.24d, MidpointRounding.AwayFromZero);
                capacity = Math.Max(capacity + 1L, nextCapacity);
                cost = tier == 0 ? 25_000L : Math.Max(cost + 1L, (long)Math.Round(cost * 1.36d, MidpointRounding.AwayFromZero));
            }

            int[] firstBoardCuts = { 14, 4, 6, 10, 11, 11, 5, 13, 14, 12 };
            string[] firstBoardIds =
            {
                "hands", "bucket", "suitcase", "gem-vac", "backpack-vac",
                "cargo-net", "phantoms", "bag", "fence", "drones"
            };
            var facetStones = new List<FacetStoneDefinition>(20);
            for (int i = 0; i < firstBoardIds.Length; i++)
            {
                facetStones.Add(new FacetStoneDefinition(firstBoardIds[i], 0, firstBoardCuts[i]));
            }

            for (int i = 0; i < 10; i++)
            {
                facetStones.Add(new FacetStoneDefinition("board-two-stone-" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 1, 10));
            }

            return new ProgressionBalanceSpec(
                new long[] { 1_000_000L, 10_000_000L, 100_000_000L },
                new[] { 5, 5, 5 },
                tools,
                bags,
                facetStones,
                caratProgressThresholdGems: 2257L,
                cleanGetawayTarget: TimeSpan.FromMinutes(75.0));
        }
    }
}
