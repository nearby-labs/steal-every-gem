using System;
using System.Collections.Generic;

namespace StealEveryGem.PlayableCore
{
    public enum FacetStatus
    {
        Available,
        NeedsCarats,
        RingLocked,
        ToolLocked,
        BoardLocked,
        Cut,
    }

    /// <summary>
    /// Permanent cut state plus the modifier totals derived from it. Only cut ids are saved;
    /// totals are always rebuilt from the catalog so a bonus can never be applied twice.
    /// </summary>
    public sealed class FacetProgression
    {
        private readonly bool[] cut = new bool[FacetCatalog.TotalFacetCount];
        private readonly int[] cutsByStone = new int[FacetCatalog.Stones.Count];
        private readonly int[] toolOutputBasisPoints = new int[EconomyCatalog.ToolCount];
        private readonly int[] toolRechargeBasisPoints = new int[EconomyCatalog.ToolCount];
        private readonly int[] gemValueBasisPoints = new int[GemCatalog.GemTypeCount];
        private int allToolOutputBasisPoints;
        private int allGemValueBasisPoints;

        public int CutCount { get; private set; }
        public ulong CaratsSpent { get; private set; }
        public int BagCapacityBonusBasisPoints { get; private set; }
        public int CaratCadenceBonusBasisPoints { get; private set; }

        public bool IsCut(FacetDefinition facet) => cut[facet.Index];

        public int CutsInStone(FacetStoneDefinition stone) => cutsByStone[stone.Index];

        public int ToolOutputBonusBasisPoints(ToolId tool) => toolOutputBasisPoints[(int)tool] + allToolOutputBasisPoints;

        public int ToolRechargeReductionBasisPoints(ToolId tool) => toolRechargeBasisPoints[(int)tool];

        public int GemValueBonusBasisPoints(GemTypeId gem) => gemValueBasisPoints[(int)gem] + allGemValueBasisPoints;

        /// <summary>The running total that the given effect adds to.</summary>
        public int CurrentBasisPoints(FacetEffect effect)
        {
            return effect.Kind switch
            {
                FacetEffectKind.ToolOutput => toolOutputBasisPoints[effect.Target] + allToolOutputBasisPoints,
                FacetEffectKind.AllToolOutput => allToolOutputBasisPoints,
                FacetEffectKind.ToolRecharge => toolRechargeBasisPoints[effect.Target],
                FacetEffectKind.BagCapacity => BagCapacityBonusBasisPoints,
                FacetEffectKind.GemValue => gemValueBasisPoints[effect.Target] + allGemValueBasisPoints,
                FacetEffectKind.AllGemValue => allGemValueBasisPoints,
                FacetEffectKind.CaratCadence => CaratCadenceBonusBasisPoints,
                _ => 0,
            };
        }

        public FacetStatus GetStatus(FacetDefinition facet, ulong caratBalance, PlayerEconomy economy, ChamberId reachedChamber)
        {
            if (cut[facet.Index])
            {
                return FacetStatus.Cut;
            }

            if (reachedChamber < FacetCatalog.GetBoard(facet.Stone.Board).UnlockChamber)
            {
                return FacetStatus.BoardLocked;
            }

            if (facet.Stone.RequiredTool.HasValue && !economy.OwnsTool(facet.Stone.RequiredTool.Value))
            {
                return FacetStatus.ToolLocked;
            }

            if (cutsByStone[facet.Stone.Index] < facet.RequiredStoneCuts)
            {
                return FacetStatus.RingLocked;
            }

            return caratBalance < facet.CostCarats ? FacetStatus.NeedsCarats : FacetStatus.Available;
        }

        public string[] CaptureCutIds()
        {
            var ids = new List<string>(CutCount);
            foreach (FacetDefinition facet in FacetCatalog.Facets)
            {
                if (cut[facet.Index])
                {
                    ids.Add(facet.Id);
                }
            }

            return ids.ToArray();
        }

        internal void ApplyCut(FacetDefinition facet)
        {
            if (cut[facet.Index])
            {
                throw new InvalidOperationException($"Facet '{facet.Id}' is already cut.");
            }

            cut[facet.Index] = true;
            cutsByStone[facet.Stone.Index]++;
            CutCount++;
            CaratsSpent += facet.CostCarats;

            FacetEffect effect = facet.Effect;
            switch (effect.Kind)
            {
                case FacetEffectKind.ToolOutput:
                    toolOutputBasisPoints[effect.Target] += effect.BasisPoints;
                    break;
                case FacetEffectKind.AllToolOutput:
                    allToolOutputBasisPoints += effect.BasisPoints;
                    break;
                case FacetEffectKind.ToolRecharge:
                    toolRechargeBasisPoints[effect.Target] += effect.BasisPoints;
                    break;
                case FacetEffectKind.BagCapacity:
                    BagCapacityBonusBasisPoints += effect.BasisPoints;
                    break;
                case FacetEffectKind.GemValue:
                    gemValueBasisPoints[effect.Target] += effect.BasisPoints;
                    break;
                case FacetEffectKind.AllGemValue:
                    allGemValueBasisPoints += effect.BasisPoints;
                    break;
                case FacetEffectKind.CaratCadence:
                    CaratCadenceBonusBasisPoints += effect.BasisPoints;
                    break;
            }
        }

        /// <summary>Replays saved cuts ring by ring; rejects anything that could not have been purchased.</summary>
        internal void Restore(string[] cutIds, PlayerEconomy economy, ChamberId reachedChamber, ulong lifetimeCaratsEarned)
        {
            var facets = new List<FacetDefinition>(cutIds.Length);
            foreach (string id in cutIds)
            {
                if (id == null || !FacetCatalog.TryGetFacet(id, out FacetDefinition facet))
                {
                    throw new InvalidOperationException($"Unknown facet id '{id}' in save data.");
                }

                facets.Add(facet);
            }

            facets.Sort((left, right) => left.Index.CompareTo(right.Index));
            foreach (FacetDefinition facet in facets)
            {
                FacetStatus status = GetStatus(facet, ulong.MaxValue, economy, reachedChamber);
                if (status != FacetStatus.Available)
                {
                    throw new InvalidOperationException($"Invalid cut facet '{facet.Id}' in save data: {status}.");
                }

                ApplyCut(facet);
            }

            if (CaratsSpent > lifetimeCaratsEarned)
            {
                throw new InvalidOperationException($"Cut facets cost {CaratsSpent} carats but only {lifetimeCaratsEarned} were ever earned.");
            }
        }
    }
}
