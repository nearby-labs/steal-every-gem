using System;
using System.Collections.Generic;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// Validates progression invariants that should survive independent implementation lanes.
    /// The validator returns every violation rather than stopping at the first failure.
    /// </summary>
    public static class ProgressionBalanceValidator
    {
        private static readonly long[] ExpectedChamberTotals = { 1_000_000L, 10_000_000L, 100_000_000L };

        public static IReadOnlyList<InvariantViolation> Validate(ProgressionBalanceSpec spec)
        {
            if (spec == null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            var violations = new List<InvariantViolation>();
            ValidateChambers(spec, violations);
            ValidateTools(spec, violations);
            ValidateBags(spec, violations);
            ValidateFacets(spec, violations);
            ValidateSecondaryCurrencies(spec, violations);
            return violations;
        }

        private static void ValidateChambers(ProgressionBalanceSpec spec, List<InvariantViolation> violations)
        {
            if (spec.ChamberGemTotals.Count != ExpectedChamberTotals.Length)
            {
                violations.Add(new InvariantViolation(
                    "chamber-count",
                    "chambers",
                    "The recreation must contain exactly three chambers."));
            }

            int comparedChambers = Math.Min(spec.ChamberGemTotals.Count, ExpectedChamberTotals.Length);
            for (int i = 0; i < comparedChambers; i++)
            {
                if (spec.ChamberGemTotals[i] != ExpectedChamberTotals[i])
                {
                    violations.Add(new InvariantViolation(
                        "chamber-total",
                        "chambers[" + i + "]",
                        "Expected " + ExpectedChamberTotals[i].ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + " gems but found " + spec.ChamberGemTotals[i].ToString(System.Globalization.CultureInfo.InvariantCulture) + "."));
                }
            }

            long fullClearTotal = 0L;
            for (int i = 0; i < spec.ChamberGemTotals.Count; i++)
            {
                if (spec.ChamberGemTotals[i] <= 0L)
                {
                    violations.Add(new InvariantViolation("chamber-positive", "chambers[" + i + "]", "Chamber gem totals must be positive."));
                }

                fullClearTotal = checked(fullClearTotal + Math.Max(0L, spec.ChamberGemTotals[i]));
            }

            if (fullClearTotal != 111_000_000L)
            {
                violations.Add(new InvariantViolation(
                    "full-clear-total",
                    "chambers",
                    "The full clear total must be 111,000,000 gems."));
            }

            if (spec.LayerCountsPerChamber.Count != 3)
            {
                violations.Add(new InvariantViolation(
                    "layer-count-shape",
                    "layers",
                    "Exactly three layer-count entries are required."));
            }

            for (int i = 0; i < spec.LayerCountsPerChamber.Count; i++)
            {
                if (spec.LayerCountsPerChamber[i] != 5)
                {
                    violations.Add(new InvariantViolation(
                        "layer-count",
                        "layers[" + i + "]",
                        "Each chamber must expose five value layers."));
                }
            }
        }

        private static void ValidateTools(ProgressionBalanceSpec spec, List<InvariantViolation> violations)
        {
            if (spec.Tools.Count != 9)
            {
                violations.Add(new InvariantViolation("tool-count", "tools", "Exactly nine carried tools are required."));
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < spec.Tools.Count; i++)
            {
                ToolBalanceDefinition tool = spec.Tools[i];
                if (tool == null)
                {
                    violations.Add(new InvariantViolation("tool-null", "tools[" + i + "]", "Tool entries cannot be null."));
                    continue;
                }

                if (!ids.Add(tool.Id))
                {
                    violations.Add(new InvariantViolation("tool-id-unique", "tools[" + i + "].id", "Tool ids must be unique."));
                }

                if (tool.CollectionRateGemsPerSecond <= 0m)
                {
                    violations.Add(new InvariantViolation("tool-rate-positive", "tools[" + i + "].rate", "Collection rates must be positive."));
                }

                if (tool.PriceCents < 0L)
                {
                    violations.Add(new InvariantViolation("tool-price-positive", "tools[" + i + "].price", "Tool prices cannot be negative."));
                }

                if (i > 0)
                {
                    ToolBalanceDefinition previous = spec.Tools[i - 1];
                    if (previous != null && tool.CollectionRateGemsPerSecond <= previous.CollectionRateGemsPerSecond)
                    {
                        violations.Add(new InvariantViolation(
                            "tool-rate-increasing",
                            "tools[" + i + "].rate",
                            "Tool collection rates must strictly increase across the escalation order."));
                    }

                    if (previous != null && tool.PriceCents < previous.PriceCents)
                    {
                        violations.Add(new InvariantViolation(
                            "tool-price-monotonic",
                            "tools[" + i + "].price",
                            "Tool prices cannot decrease across the escalation order."));
                    }
                }
            }

            RequireKnownPrice(spec, violations, 6, "net-launcher", 16_000_000_000L);
            RequireKnownPrice(spec, violations, 7, "tube-lance", 68_000_000_000L);
        }

        private static void RequireKnownPrice(
            ProgressionBalanceSpec spec,
            List<InvariantViolation> violations,
            int index,
            string id,
            long expectedPriceCents)
        {
            if (spec.Tools.Count <= index || spec.Tools[index] == null)
            {
                return;
            }

            if (!string.Equals(spec.Tools[index].Id, id, StringComparison.Ordinal))
            {
                violations.Add(new InvariantViolation(
                    "tool-order",
                    "tools[" + index + "].id",
                    "Expected '" + id + "' at this position in the escalation order."));
            }

            if (spec.Tools[index].PriceCents != expectedPriceCents)
            {
                violations.Add(new InvariantViolation(
                    "confirmed-tool-price",
                    "tools[" + index + "].price",
                    "Confirmed price for '" + id + "' is not preserved."));
            }
        }

        private static void ValidateBags(ProgressionBalanceSpec spec, List<InvariantViolation> violations)
        {
            if (spec.Bags.Count != 44)
            {
                violations.Add(new InvariantViolation("bag-count", "bags", "Exactly forty-four loot bag upgrades are required."));
            }

            for (int i = 0; i < spec.Bags.Count; i++)
            {
                BagUpgradeDefinition bag = spec.Bags[i];
                if (bag == null)
                {
                    violations.Add(new InvariantViolation("bag-null", "bags[" + i + "]", "Bag entries cannot be null."));
                    continue;
                }

                if (bag.Tier != i)
                {
                    violations.Add(new InvariantViolation("bag-tier-order", "bags[" + i + "].tier", "Bag tiers must be contiguous and zero-based."));
                }

                if (bag.Capacity <= 0L)
                {
                    violations.Add(new InvariantViolation("bag-capacity-positive", "bags[" + i + "].capacity", "Bag capacities must be positive."));
                }

                if (bag.PriceCents < 0L)
                {
                    violations.Add(new InvariantViolation("bag-price-positive", "bags[" + i + "].price", "Bag prices cannot be negative."));
                }

                if (i == 0 && bag.Capacity != 30L)
                {
                    violations.Add(new InvariantViolation("starting-bag-capacity", "bags[0].capacity", "The confirmed starting bag capacity is 30."));
                }

                if (i > 0)
                {
                    BagUpgradeDefinition previous = spec.Bags[i - 1];
                    if (previous != null && bag.Capacity <= previous.Capacity)
                    {
                        violations.Add(new InvariantViolation(
                            "bag-capacity-increasing",
                            "bags[" + i + "].capacity",
                            "Bag capacities must strictly increase."));
                    }

                    if (previous != null && bag.PriceCents < previous.PriceCents)
                    {
                        violations.Add(new InvariantViolation(
                            "bag-price-monotonic",
                            "bags[" + i + "].price",
                            "Bag prices cannot decrease."));
                    }
                }
            }
        }

        private static void ValidateFacets(ProgressionBalanceSpec spec, List<InvariantViolation> violations)
        {
            if (spec.FacetStones.Count != 20)
            {
                violations.Add(new InvariantViolation("facet-count", "facets", "Exactly twenty facet stones are required across two boards."));
            }

            int boardZeroCount = 0;
            int boardOneCount = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < spec.FacetStones.Count; i++)
            {
                FacetStoneDefinition stone = spec.FacetStones[i];
                if (stone == null)
                {
                    violations.Add(new InvariantViolation("facet-null", "facets[" + i + "]", "Facet entries cannot be null."));
                    continue;
                }

                if (!ids.Add(stone.Id))
                {
                    violations.Add(new InvariantViolation("facet-id-unique", "facets[" + i + "].id", "Facet stone ids must be unique."));
                }

                if (stone.RequiredCuts <= 0)
                {
                    violations.Add(new InvariantViolation("facet-cuts-positive", "facets[" + i + "].cuts", "Facet stones must require at least one cut."));
                }

                if (stone.BoardIndex == 0)
                {
                    boardZeroCount++;
                }
                else if (stone.BoardIndex == 1)
                {
                    boardOneCount++;
                }
                else
                {
                    violations.Add(new InvariantViolation("facet-board", "facets[" + i + "].board", "Facet stones must belong to board zero or one."));
                }
            }

            if (boardZeroCount != 10 || boardOneCount != 10)
            {
                violations.Add(new InvariantViolation("facet-board-count", "facets", "Each facet board must contain ten stones."));
            }
        }

        private static void ValidateSecondaryCurrencies(ProgressionBalanceSpec spec, List<InvariantViolation> violations)
        {
            if (spec.CaratProgressThresholdGems != 2257L)
            {
                violations.Add(new InvariantViolation(
                    "carat-threshold",
                    "carats.threshold",
                    "The evidence-backed first carat threshold is 2,257 gems."));
            }

            if (spec.CleanGetawayTarget != TimeSpan.FromMinutes(75.0))
            {
                violations.Add(new InvariantViolation(
                    "speedrun-target",
                    "cleanGetawayTarget",
                    "The Vault speedrun target must be exactly 75 minutes."));
            }
        }
    }
}
