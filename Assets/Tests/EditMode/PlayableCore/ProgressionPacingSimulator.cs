#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.PlayableCore;

namespace StealEveryGem.Tests.PlayableCore
{
    /// <summary>
    /// Plays a whole run through the real GameSimulation with a fixed, deterministic player:
    /// best owned tool for the exposed gem, full-bag fence trips, and all shopping done at the fence.
    /// </summary>
    internal sealed class ProgressionPacingSimulator
    {
        public const int FenceTripSeconds = 10;

        private const int MaxFenceTrips = 200_000;
        private static readonly FacetStatus[] Unlocked = { FacetStatus.Available, FacetStatus.NeedsCarats };
        private readonly GameSimulation simulation = new GameSimulation();
        private readonly Func<FacetDefinition, int>? facetPriority;
        private readonly ulong[] gemsDugByTool = new ulong[EconomyCatalog.ToolCount];
        private readonly Dictionary<FacetDefinition, ulong> usesAtPurchase = new Dictionary<FacetDefinition, ulong>();

        private ProgressionPacingSimulator(Func<FacetDefinition, int>? facetPriority)
        {
            this.facetPriority = facetPriority;
        }

        /// <summary>Runs all three chambers. Lower priority values are cut first, then cheaper cuts; null never cuts.</summary>
        public static ProgressionPacingReport Run(Func<FacetDefinition, int>? facetPriority)
        {
            return new ProgressionPacingSimulator(facetPriority).Play();
        }

        public static decimal GemsPerSecond(GameSimulation simulation, ToolId tool, GemTypeId gem)
        {
            ToolDefinition definition = EconomyCatalog.GetTool(tool);
            decimal output = (decimal)simulation.GetToolOutputMicroGems(tool) * HardnessBasisPoints(definition, gem)
                / 10_000m / GameSimulation.MicroGemsPerGem;
            return definition.UseMode == ToolUseMode.Hold
                ? output
                : output * GameSimulation.MicrosecondsPerSecond / simulation.GetToolRechargeMicroseconds(tool);
        }

        private ProgressionPacingReport Play()
        {
            var report = new ProgressionPacingReport();
            for (int trip = 0; trip < MaxFenceTrips; trip++)
            {
                DigUntilBagFullOrChamberEmpty(report);
                simulation.Tick(FenceTripSeconds * GameSimulation.FixedTicksPerSecond);
                simulation.FenceBag();
                report.FenceTrips++;
                Shop(report);

                if (!simulation.IsHatchOpen(simulation.CurrentChamber))
                {
                    continue;
                }

                report.Chambers.Add(new ChamberPacing(simulation));
                if (!simulation.TryDescend())
                {
                    foreach (KeyValuePair<FacetDefinition, ulong> cut in usesAtPurchase)
                    {
                        report.GemsAffectedByCut[cut.Key] = Uses(cut.Key.Effect) - cut.Value;
                    }

                    report.GemsDugByTool = gemsDugByTool;
                    return report;
                }

                Shop(report);
            }

            throw new InvalidOperationException($"Run stalled in {simulation.CurrentChamber}.");
        }

        private void DigUntilBagFullOrChamberEmpty(ProgressionPacingReport report)
        {
            long start = simulation.ElapsedMicroseconds;
            GemTypeId? toolChosenFor = null;
            while (!simulation.Economy.IsBagFull)
            {
                GemTypeId? exposed = simulation.Vault.GetExposedType(simulation.CurrentChamber);
                if (!exposed.HasValue)
                {
                    break;
                }

                if (exposed != toolChosenFor)
                {
                    EquipBestTool(exposed.Value);
                    toolChosenFor = exposed;
                }

                ulong before = simulation.LifetimeExtractedGems;
                simulation.ExtractBurst();
                simulation.SetToolActive(true);
                simulation.Tick();
                gemsDugByTool[(int)simulation.Economy.EquippedTool] += simulation.LifetimeExtractedGems - before;
            }

            simulation.SetToolActive(false);
            report.DiggingMicroseconds += simulation.ElapsedMicroseconds - start;
        }

        private void EquipBestTool(GemTypeId gem)
        {
            ToolId best = ToolId.BareHands;
            foreach (ToolDefinition tool in EconomyCatalog.Tools)
            {
                if (simulation.Economy.OwnsTool(tool.Id) && GemsPerSecond(simulation, tool.Id, gem) > GemsPerSecond(simulation, best, gem))
                {
                    best = tool.Id;
                }
            }

            simulation.Economy.TryEquip(best);
        }

        private void Shop(ProgressionPacingReport report)
        {
            bool bought;
            do
            {
                bought = false;
                foreach (ToolDefinition tool in EconomyCatalog.Tools)
                {
                    if (simulation.Economy.TryPurchaseTool(tool.Id))
                    {
                        report.ToolMinutes[tool.Id] = Minutes(simulation.ElapsedMicroseconds);
                        bought = true;
                    }
                }

                if (WantsNextBag())
                {
                    bought |= simulation.Economy.TryPurchaseNextBag();
                }
            }
            while (bought);

            while (facetPriority != null && NextFacet() is { } facet && simulation.TryCutFacet(facet))
            {
                usesAtPurchase.Add(facet, Uses(facet.Effect));
                report.LastCutAtGems = simulation.LifetimeExtractedGems;
            }
        }

        /// <summary>Saves for the next tool once a bag would cost more than half the wallet.</summary>
        private bool WantsNextBag()
        {
            int next = simulation.Economy.BagIndex + 1;
            if (next >= EconomyCatalog.BagCount)
            {
                return false;
            }

            bool savingForTool = false;
            foreach (ToolDefinition tool in EconomyCatalog.Tools)
            {
                savingForTool |= !simulation.Economy.OwnsTool(tool.Id) && tool.UnlockChamber <= simulation.CurrentChamber;
            }

            return !savingForTool || EconomyCatalog.GetBag(next).PriceCents * 2L <= simulation.Economy.WalletCents;
        }

        private FacetDefinition? NextFacet()
        {
            FacetDefinition? best = null;
            foreach (FacetDefinition facet in FacetCatalog.Facets)
            {
                if (Array.IndexOf(Unlocked, simulation.GetFacetStatus(facet)) >= 0
                    && (best == null || Compare(facet, best) < 0))
                {
                    best = facet;
                }
            }

            return best;
        }

        private int Compare(FacetDefinition left, FacetDefinition right)
        {
            int priority = facetPriority!(left).CompareTo(facetPriority(right));
            if (priority != 0)
            {
                return priority;
            }

            int cost = left.CostCarats.CompareTo(right.CostCarats);
            return cost != 0 ? cost : left.Index.CompareTo(right.Index);
        }

        private ulong Uses(FacetEffect effect)
        {
            return effect.Kind switch
            {
                FacetEffectKind.ToolOutput => gemsDugByTool[effect.Target],
                FacetEffectKind.ToolRecharge => gemsDugByTool[effect.Target],
                FacetEffectKind.GemValue => simulation.Economy.FencedCounts[effect.Gem],
                _ => simulation.LifetimeExtractedGems,
            };
        }

        private static int HardnessBasisPoints(ToolDefinition tool, GemTypeId gem)
        {
            return GameSimulation.GetHardnessBasisPoints(tool, GemCatalog.Get(gem));
        }

        internal static double Minutes(long microseconds) => microseconds / 60_000_000d;
    }

    internal sealed class ProgressionPacingReport
    {
        public List<ChamberPacing> Chambers { get; } = new List<ChamberPacing>();
        public Dictionary<ToolId, double> ToolMinutes { get; } = new Dictionary<ToolId, double>();

        /// <summary>Gems each cut actually applied to after it was bought. Zero means the carats were wasted.</summary>
        public Dictionary<FacetDefinition, ulong> GemsAffectedByCut { get; } = new Dictionary<FacetDefinition, ulong>();
        public long DiggingMicroseconds { get; set; }
        public int FenceTrips { get; set; }
        public ulong LastCutAtGems { get; set; }
        public ulong[] GemsDugByTool { get; set; } = Array.Empty<ulong>();
        public double TotalMinutes => Chambers[Chambers.Count - 1].ClearMinutes;
    }

    internal readonly struct ChamberPacing
    {
        public ChamberPacing(GameSimulation simulation)
        {
            Chamber = simulation.CurrentChamber;
            ClearMinutes = ProgressionPacingSimulator.Minutes(simulation.ElapsedMicroseconds);
            CaratsEarned = simulation.LifetimeCaratsEarned;
            CaratsUnspent = simulation.CaratBalance;
            CutCount = simulation.Facets.CutCount;
            BagIndex = simulation.Economy.BagIndex;
            FencedCents = simulation.Economy.LifetimeFencedCents;
        }

        public ChamberId Chamber { get; }
        public double ClearMinutes { get; }
        public ulong CaratsEarned { get; }
        public ulong CaratsUnspent { get; }
        public int CutCount { get; }
        public int BagIndex { get; }
        public long FencedCents { get; }
    }
}
