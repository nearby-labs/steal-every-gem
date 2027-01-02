#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Save;

namespace StealEveryGem.Progression.Services
{
    public readonly struct CaratAccrualResult
    {
        public CaratAccrualResult(long caratMilliUnitsAwarded, int caratCountAwarded, long progressMilliUnits, long targetMilliUnits)
        {
            CaratMilliUnitsAwarded = caratMilliUnitsAwarded;
            CaratCountAwarded = caratCountAwarded;
            ProgressMilliUnits = progressMilliUnits;
            TargetMilliUnits = targetMilliUnits;
        }

        public long CaratMilliUnitsAwarded { get; }
        public int CaratCountAwarded { get; }
        public long ProgressMilliUnits { get; }
        public long TargetMilliUnits { get; }
    }

    public readonly struct FacetCutOutcome
    {
        public FacetCutOutcome(FacetDefinition definition, bool stoneNewlyCompleted, bool vaultBoardNewlyCompleted, long investedCaratMilliUnits)
        {
            Definition = definition;
            StoneNewlyCompleted = stoneNewlyCompleted;
            VaultBoardNewlyCompleted = vaultBoardNewlyCompleted;
            InvestedCaratMilliUnits = investedCaratMilliUnits;
        }

        public FacetDefinition Definition { get; }
        public bool StoneNewlyCompleted { get; }
        public bool VaultBoardNewlyCompleted { get; }
        public long InvestedCaratMilliUnits { get; }
    }

    /// <summary>
    /// FACETS/carats rules. It deliberately has no Unity dependency and no random use; costs, prerequisites,
    /// board access, and passive carat recovery are deterministic data-driven state.
    /// </summary>
    public sealed class FacetProgressionTracker
    {
        private const string StrongroomBoardUnlockKey = "board.strongroom";
        private const string HoardBoardUnlockKey = "board.hoard";

        private readonly IReadOnlyList<FacetStoneDefinition> _stones;
        private readonly Dictionary<string, FacetStoneDefinition> _stoneById = new Dictionary<string, FacetStoneDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, FacetDefinition> _facetById = new Dictionary<string, FacetDefinition>(StringComparer.Ordinal);
        private readonly HashSet<string> _cutFacetIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _unlockedSystemKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _cutCountByStone = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> _investedByStone = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly HashSet<string> _completedStoneIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly IWallet? _wallet;

        public FacetProgressionTracker(IReadOnlyList<FacetStoneDefinition> stones, IWallet? wallet)
        {
            if (stones == null)
            {
                throw new ArgumentNullException(nameof(stones));
            }

            _stones = stones;
            _wallet = wallet;
            for (int i = 0; i < stones.Count; i++)
            {
                FacetStoneDefinition stone = stones[i];
                _stoneById.Add(stone.StoneId, stone);
                _cutCountByStone[stone.StoneId] = 0;
                _investedByStone[stone.StoneId] = 0L;
                for (int facetIndex = 0; facetIndex < stone.Facets.Length; facetIndex++)
                {
                    _facetById.Add(stone.Facets[facetIndex].FacetId, stone.Facets[facetIndex]);
                }
            }

            Reset();
        }

        public long NextCaratIndex { get; private set; }

        public long CaratProgressMilliUnits { get; private set; }

        public long CaratTargetMilliUnits { get; private set; }

        public long FallbackCaratMilliUnits { get; private set; }

        public long TotalCaratMilliUnitsEarned { get; private set; }

        public long TotalCaratMilliUnitsSpent { get; private set; }

        public long TotalPassiveGemsCounted { get; private set; }

        public bool VaultBoardCompleted { get; private set; }

        public long SpendableCaratMilliUnits => _wallet != null ? _wallet.GetBalance(CurrencyKind.Carats) : FallbackCaratMilliUnits;

        public IReadOnlyList<FacetStoneDefinition> Stones => _stones;

        public void Reset()
        {
            _cutFacetIds.Clear();
            _unlockedSystemKeys.Clear();
            _completedStoneIds.Clear();
            foreach (string stoneId in _stoneById.Keys)
            {
                _cutCountByStone[stoneId] = 0;
                _investedByStone[stoneId] = 0L;
            }

            NextCaratIndex = 1L;
            CaratProgressMilliUnits = 0L;
            CaratTargetMilliUnits = CalculateCaratTarget(NextCaratIndex);
            FallbackCaratMilliUnits = 0L;
            TotalCaratMilliUnitsEarned = 0L;
            TotalCaratMilliUnitsSpent = 0L;
            TotalPassiveGemsCounted = 0L;
            VaultBoardCompleted = false;
        }

        public bool IsBoardUnlocked(ChamberId boardChamber)
        {
            switch (boardChamber)
            {
                case ChamberId.Vault:
                    return true;
                case ChamberId.Strongroom:
                    return _unlockedSystemKeys.Contains(StrongroomBoardUnlockKey);
                case ChamberId.Hoard:
                    return _unlockedSystemKeys.Contains(HoardBoardUnlockKey);
                default:
                    return false;
            }
        }

        public void NotifyBoardUnlocked(ChamberId chamber)
        {
            if (chamber == ChamberId.Strongroom)
            {
                NotifySystemUnlocked(StrongroomBoardUnlockKey, "chamber.strongroom");
            }
            else if (chamber == ChamberId.Hoard)
            {
                NotifySystemUnlocked(HoardBoardUnlockKey, "chamber.hoard");
            }
        }

        public void NotifySystemUnlocked(string systemKey, string sourceId)
        {
            string normalized = NormalizeUnlockKey(systemKey);
            if (normalized.Length == 0)
            {
                return;
            }

            _unlockedSystemKeys.Add(normalized);
        }

        public bool IsSystemUnlocked(string systemKey)
        {
            return _unlockedSystemKeys.Contains(NormalizeUnlockKey(systemKey));
        }

        public bool IsFacetCut(string facetId)
        {
            return facetId != null && _cutFacetIds.Contains(facetId);
        }

        public FacetCutEvaluation EvaluateCut(string facetId)
        {
            if (facetId == null || !_facetById.TryGetValue(facetId, out FacetDefinition? facet))
            {
                return new FacetCutEvaluation(FacetCutStatus.UnknownFacet, facetId ?? string.Empty, 0L, SpendableCaratMilliUnits, string.Empty, string.Empty);
            }

            FacetStoneDefinition stone = _stoneById[facet.StoneId];
            long spendable = SpendableCaratMilliUnits;
            if (_cutFacetIds.Contains(facet.FacetId))
            {
                return new FacetCutEvaluation(FacetCutStatus.AlreadyCut, facet.FacetId, facet.CostCaratMilliUnits, spendable, string.Empty, facet.RequiredUnlockKey);
            }

            if (!IsBoardUnlocked(stone.BoardChamber))
            {
                return new FacetCutEvaluation(FacetCutStatus.BoardLocked, facet.FacetId, facet.CostCaratMilliUnits, spendable, string.Empty, facet.RequiredUnlockKey);
            }

            string requiredUnlock = NormalizeUnlockKey(facet.RequiredUnlockKey);
            if (requiredUnlock.Length > 0 && !_unlockedSystemKeys.Contains(requiredUnlock))
            {
                return new FacetCutEvaluation(FacetCutStatus.SystemLocked, facet.FacetId, facet.CostCaratMilliUnits, spendable, string.Empty, facet.RequiredUnlockKey);
            }

            if (facet.PrerequisiteFacetId.Length > 0 && !_cutFacetIds.Contains(facet.PrerequisiteFacetId))
            {
                return new FacetCutEvaluation(FacetCutStatus.PrerequisiteMissing, facet.FacetId, facet.CostCaratMilliUnits, spendable, facet.PrerequisiteFacetId, facet.RequiredUnlockKey);
            }

            if (spendable < facet.CostCaratMilliUnits)
            {
                return new FacetCutEvaluation(FacetCutStatus.InsufficientCarats, facet.FacetId, facet.CostCaratMilliUnits, spendable, string.Empty, facet.RequiredUnlockKey);
            }

            return new FacetCutEvaluation(FacetCutStatus.Cuttable, facet.FacetId, facet.CostCaratMilliUnits, spendable, string.Empty, facet.RequiredUnlockKey);
        }

        public bool TryCutFacet(string facetId, out FacetCutOutcome outcome, out FacetCutEvaluation evaluation)
        {
            evaluation = EvaluateCut(facetId);
            outcome = default;
            if (!evaluation.CanCut || !_facetById.TryGetValue(facetId, out FacetDefinition? facet))
            {
                return false;
            }

            bool spent = _wallet != null
                ? _wallet.TrySpend(new CurrencyAmount(CurrencyKind.Carats, facet.CostCaratMilliUnits), CurrencyTransactionReason.FacetInvestment)
                : SpendFallback(facet.CostCaratMilliUnits);
            if (!spent)
            {
                evaluation = EvaluateCut(facetId);
                return false;
            }

            _cutFacetIds.Add(facet.FacetId);
            _cutCountByStone[facet.StoneId] = _cutCountByStone[facet.StoneId] + 1;
            _investedByStone[facet.StoneId] = checked(_investedByStone[facet.StoneId] + facet.CostCaratMilliUnits);
            TotalCaratMilliUnitsSpent = checked(TotalCaratMilliUnitsSpent + facet.CostCaratMilliUnits);

            bool stoneNewlyCompleted = false;
            FacetStoneDefinition stone = _stoneById[facet.StoneId];
            if (_cutCountByStone[facet.StoneId] >= stone.Facets.Length && _completedStoneIds.Add(facet.StoneId))
            {
                stoneNewlyCompleted = true;
            }

            bool vaultBoardNewlyCompleted = false;
            if (!VaultBoardCompleted && CountCutFacetsOnBoard(ChamberId.Vault) >= ProgressionContentCatalog.ExpectedVaultFacetCount)
            {
                VaultBoardCompleted = true;
                vaultBoardNewlyCompleted = true;
            }

            outcome = new FacetCutOutcome(facet, stoneNewlyCompleted, vaultBoardNewlyCompleted, _investedByStone[facet.StoneId]);
            return true;
        }

        public CaratAccrualResult AccruePassiveCarats(long gemCount, double bonusPercent)
        {
            if (gemCount <= 0)
            {
                return new CaratAccrualResult(0L, 0, CaratProgressMilliUnits, CaratTargetMilliUnits);
            }

            TotalPassiveGemsCounted = checked(TotalPassiveGemsCounted + gemCount);
            double exactUnits = gemCount * 1000.0 * Math.Max(0.0, 1.0 + bonusPercent);
            long recoveredUnits = Math.Max(0L, (long)Math.Round(exactUnits, MidpointRounding.AwayFromZero));
            CaratProgressMilliUnits = checked(CaratProgressMilliUnits + recoveredUnits);

            int count = 0;
            long awarded = 0L;
            while (CaratProgressMilliUnits >= CaratTargetMilliUnits)
            {
                CaratProgressMilliUnits -= CaratTargetMilliUnits;
                awarded = checked(awarded + 1000L);
                count++;
                NextCaratIndex = checked(NextCaratIndex + 1L);
                CaratTargetMilliUnits = CalculateCaratTarget(NextCaratIndex);
            }

            if (awarded > 0L)
            {
                AwardCarats(awarded, CaratAwardSource.PassiveGemRecovery);
            }

            return new CaratAccrualResult(awarded, count, CaratProgressMilliUnits, CaratTargetMilliUnits);
        }

        public void AwardCarats(long caratMilliUnits, CaratAwardSource source)
        {
            if (caratMilliUnits <= 0)
            {
                return;
            }

            TotalCaratMilliUnitsEarned = checked(TotalCaratMilliUnitsEarned + caratMilliUnits);
            if (_wallet != null)
            {
                _wallet.Deposit(new CurrencyAmount(CurrencyKind.Carats, caratMilliUnits), ToWalletReason(source));
            }
            else
            {
                FallbackCaratMilliUnits = checked(FallbackCaratMilliUnits + caratMilliUnits);
            }
        }

        public FacetStoneSnapshot[] CaptureContractSnapshots()
        {
            var result = new FacetStoneSnapshot[_stones.Count];
            for (int i = 0; i < _stones.Count; i++)
            {
                result[i] = CaptureStoneSnapshot(_stones[i]);
            }

            return result;
        }

        public bool TryGetStoneSnapshot(string stoneId, out FacetStoneSnapshot snapshot)
        {
            if (stoneId != null && _stoneById.TryGetValue(stoneId, out FacetStoneDefinition? stone))
            {
                snapshot = CaptureStoneSnapshot(stone);
                return true;
            }

            snapshot = null!;
            return false;
        }

        public FacetProgressionSaveState CaptureSaveState()
        {
            return new FacetProgressionSaveState
            {
                CutFacetIds = CopySorted(_cutFacetIds),
                UnlockedSystemKeys = CopySorted(_unlockedSystemKeys),
                NextCaratIndex = NextCaratIndex,
                CaratProgressMilliUnits = CaratProgressMilliUnits,
                FallbackCaratMilliUnits = FallbackCaratMilliUnits,
                TotalCaratMilliUnitsEarned = TotalCaratMilliUnitsEarned,
                TotalCaratMilliUnitsSpent = TotalCaratMilliUnitsSpent,
                TotalPassiveGemsCounted = TotalPassiveGemsCounted
            };
        }

        public void RestoreSaveState(FacetProgressionSaveState? state)
        {
            Reset();
            if (state == null)
            {
                return;
            }

            if (state.CutFacetIds != null)
            {
                for (int i = 0; i < state.CutFacetIds.Length; i++)
                {
                    string facetId = state.CutFacetIds[i];
                    if (!_facetById.TryGetValue(facetId, out FacetDefinition? facet) || !_cutFacetIds.Add(facetId))
                    {
                        continue;
                    }

                    _cutCountByStone[facet.StoneId] = _cutCountByStone[facet.StoneId] + 1;
                    _investedByStone[facet.StoneId] = checked(_investedByStone[facet.StoneId] + facet.CostCaratMilliUnits);
                }
            }

            if (state.UnlockedSystemKeys != null)
            {
                for (int i = 0; i < state.UnlockedSystemKeys.Length; i++)
                {
                    NotifySystemUnlocked(state.UnlockedSystemKeys[i], "restore");
                }
            }

            for (int i = 0; i < _stones.Count; i++)
            {
                FacetStoneDefinition stone = _stones[i];
                if (_cutCountByStone[stone.StoneId] >= stone.Facets.Length)
                {
                    _completedStoneIds.Add(stone.StoneId);
                }
            }

            NextCaratIndex = Math.Max(1L, state.NextCaratIndex);
            CaratTargetMilliUnits = CalculateCaratTarget(NextCaratIndex);
            CaratProgressMilliUnits = Math.Max(0L, Math.Min(state.CaratProgressMilliUnits, CaratTargetMilliUnits - 1L));
            FallbackCaratMilliUnits = Math.Max(0L, state.FallbackCaratMilliUnits);
            TotalCaratMilliUnitsEarned = Math.Max(0L, state.TotalCaratMilliUnitsEarned);
            TotalCaratMilliUnitsSpent = Math.Max(0L, state.TotalCaratMilliUnitsSpent);
            TotalPassiveGemsCounted = Math.Max(0L, state.TotalPassiveGemsCounted);
            VaultBoardCompleted = CountCutFacetsOnBoard(ChamberId.Vault) >= ProgressionContentCatalog.ExpectedVaultFacetCount;
        }

        public IEnumerable<ProgressionEffect> EnumerateCutEffects()
        {
            for (int i = 0; i < _stones.Count; i++)
            {
                FacetDefinition[] facets = _stones[i].Facets;
                for (int facetIndex = 0; facetIndex < facets.Length; facetIndex++)
                {
                    FacetDefinition facet = facets[facetIndex];
                    if (_cutFacetIds.Contains(facet.FacetId))
                    {
                        yield return facet.Effect;
                    }
                }
            }
        }

        public int CountCutFacetsOnBoard(ChamberId chamber)
        {
            int count = 0;
            for (int i = 0; i < _stones.Count; i++)
            {
                FacetStoneDefinition stone = _stones[i];
                if (stone.BoardChamber != chamber)
                {
                    continue;
                }

                count += _cutCountByStone[stone.StoneId];
            }

            return count;
        }

        public int GetCutCountForStone(string stoneId)
        {
            return stoneId != null && _cutCountByStone.TryGetValue(stoneId, out int count) ? count : 0;
        }

        public static long CalculateCaratTarget(long nextCaratIndex)
        {
            // Deep-research baseline: the next-carat gem threshold is 100 + 35 * lifetime carats.
            // The value is stored in milli-gem units so fractional carat-yield modifiers remain deterministic.
            long lifetimeCarats = Math.Max(0L, nextCaratIndex - 1L);
            return checked((100L + (35L * lifetimeCarats)) * 1000L);
        }

        public static string NormalizeUnlockKey(string? key)
        {
            return string.IsNullOrWhiteSpace(key) ? string.Empty : key.Trim().ToLowerInvariant();
        }

        private FacetStoneSnapshot CaptureStoneSnapshot(FacetStoneDefinition stone)
        {
            int cuts = _cutCountByStone[stone.StoneId];
            return new FacetStoneSnapshot
            {
                StoneId = stone.StoneId,
                BoardIndex = stone.BoardPageIndex,
                CompletedCuts = cuts,
                RequiredCuts = stone.Facets.Length,
                InvestedCaratMilliUnits = _investedByStone[stone.StoneId],
                IsComplete = cuts >= stone.Facets.Length
            };
        }

        private bool SpendFallback(long amount)
        {
            if (FallbackCaratMilliUnits < amount)
            {
                return false;
            }

            FallbackCaratMilliUnits -= amount;
            return true;
        }

        private static CurrencyTransactionReason ToWalletReason(CaratAwardSource source)
        {
            switch (source)
            {
                case CaratAwardSource.Geode: return CurrencyTransactionReason.GeodeReward;
                case CaratAwardSource.RareGemBonus: return CurrencyTransactionReason.RareGemBonus;
                default: return CurrencyTransactionReason.Restore;
            }
        }

        private static string[] CopySorted(HashSet<string> source)
        {
            var values = new List<string>(source);
            values.Sort(StringComparer.Ordinal);
            return values.ToArray();
        }
    }
}
