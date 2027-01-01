#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Progression.Save;

namespace StealEveryGem.Progression.Services
{
    public readonly struct ChamberCompletionInfo
    {
        public ChamberCompletionInfo(ChamberId chamber, ChamberId destinationChamber, double chamberElapsedSeconds)
        {
            Chamber = chamber;
            DestinationChamber = destinationChamber;
            ChamberElapsedSeconds = chamberElapsedSeconds;
        }

        public ChamberId Chamber { get; }
        public ChamberId DestinationChamber { get; }
        public double ChamberElapsedSeconds { get; }
    }

    /// <summary>
    /// Exact fenced-ledger chamber progression. Excavation can expose layers, but only fenced gem totals clear a
    /// chamber and open its hatch, matching the corrected research constraint.
    /// </summary>
    public sealed class ChamberProgressionTracker
    {
        private readonly VaultComplexDefinition _vaultComplex;
        private readonly Dictionary<GemId, ChamberId> _chamberByGem = new Dictionary<GemId, ChamberId>();
        private readonly Dictionary<ChamberId, long> _targetCountByChamber = new Dictionary<ChamberId, long>();
        private readonly ChamberProgressionSaveState[] _states;

        public ChamberProgressionTracker(GameCatalogSet catalogs)
        {
            if (catalogs == null)
            {
                throw new ArgumentNullException(nameof(catalogs));
            }

            _vaultComplex = catalogs.VaultComplex;
            for (int i = 0; i < catalogs.Gems.Gems.Count; i++)
            {
                GemDefinition gem = catalogs.Gems.Gems[i];
                _chamberByGem[gem.Id] = gem.Chamber;
            }

            for (int i = 0; i < _vaultComplex.Chambers.Count; i++)
            {
                ChamberDefinition chamber = _vaultComplex.Chambers[i];
                _targetCountByChamber[chamber.Id] = chamber.TotalGemCount;
            }

            _states = new[]
            {
                NewState(ChamberId.Vault),
                NewState(ChamberId.Strongroom),
                NewState(ChamberId.Hoard)
            };
            Reset(0.0);
        }

        public ChamberId CurrentChamber { get; private set; }

        public void Reset(double nowSeconds)
        {
            CurrentChamber = ChamberId.Vault;
            for (int i = 0; i < _states.Length; i++)
            {
                ChamberProgressionSaveState state = _states[i];
                state.State = state.Chamber == ChamberId.Vault ? ChamberProgressState.Unlocked : ChamberProgressState.Locked;
                state.HighestExposedLayer = state.Chamber == ChamberId.Vault ? 0 : -1;
                state.GemsFencedFromChamber = 0L;
                state.HatchOpen = false;
                state.HatchUsed = false;
                state.EnteredAtSeconds = state.Chamber == ChamberId.Vault ? nowSeconds : -1.0;
                state.CompletedAtSeconds = -1.0;
                state.ExitedAtSeconds = -1.0;
            }
        }

        public ChamberProgressState GetChamberState(ChamberId chamber)
        {
            return GetState(chamber).State;
        }

        public int GetHighestExposedLayer(ChamberId chamber)
        {
            return GetState(chamber).HighestExposedLayer;
        }

        public bool IsHatchOpen(ChamberId chamber)
        {
            return GetState(chamber).HatchOpen;
        }

        public bool TryGetState(ChamberId chamber, out ChamberProgressionSaveState state)
        {
            for (int i = 0; i < _states.Length; i++)
            {
                if (_states[i].Chamber == chamber)
                {
                    state = _states[i];
                    return true;
                }
            }

            state = null!;
            return false;
        }

        public void OnLayerExposed(ChamberId chamber, int layerIndex)
        {
            ChamberProgressionSaveState state = GetState(chamber);
            if (state.State == ChamberProgressState.Locked)
            {
                state.State = ChamberProgressState.Unlocked;
                if (state.EnteredAtSeconds < 0.0)
                {
                    state.EnteredAtSeconds = 0.0;
                }
            }

            if (layerIndex > state.HighestExposedLayer)
            {
                state.HighestExposedLayer = layerIndex;
            }
        }

        public ChamberCompletionInfo ProcessSale(SaleResult sale, double nowSeconds)
        {
            var completions = new List<ChamberCompletionInfo>(3);
            ProcessSale(sale, nowSeconds, completions);
            return completions.Count == 0 ? default : completions[0];
        }

        /// <summary>Processes a sale once and reports every chamber whose fenced total crosses completion in deterministic line order.</summary>
        public int ProcessSale(SaleResult sale, double nowSeconds, List<ChamberCompletionInfo> completions)
        {
            if (completions == null)
            {
                throw new ArgumentNullException(nameof(completions));
            }

            completions.Clear();
            if (sale == null || !sale.Completed || sale.Quote == null)
            {
                return 0;
            }

            IReadOnlyList<SaleLine> lines = sale.Quote.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                GemStack stack = lines[i].Gems;
                if (stack.Count <= 0 || !_chamberByGem.TryGetValue(stack.Gem, out ChamberId chamber))
                {
                    continue;
                }

                ChamberProgressionSaveState state = GetState(chamber);
                state.GemsFencedFromChamber = checked(state.GemsFencedFromChamber + stack.Count);
                long target = GetTargetCount(chamber);
                if (state.State != ChamberProgressState.Emptied && state.State != ChamberProgressState.Exited && state.GemsFencedFromChamber >= target)
                {
                    state.State = ChamberProgressState.Emptied;
                    state.CompletedAtSeconds = nowSeconds;
                    ChamberId destination = GetDestinationChamber(chamber);
                    state.HatchOpen = destination != ChamberId.None;
                    double enteredAt = state.EnteredAtSeconds >= 0.0 ? state.EnteredAtSeconds : 0.0;
                    double elapsed = Math.Max(0.0, nowSeconds - enteredAt);
                    completions.Add(new ChamberCompletionInfo(chamber, destination, elapsed));
                }
            }

            return completions.Count;
        }

        public bool CanDescend(ChamberId sourceChamber)
        {
            ChamberProgressionSaveState state = GetState(sourceChamber);
            return state.HatchOpen && !state.HatchUsed && GetDestinationChamber(sourceChamber) != ChamberId.None && CurrentChamber == sourceChamber;
        }

        public bool TryDescend(ChamberId sourceChamber, double nowSeconds, out ChamberId destinationChamber)
        {
            destinationChamber = ChamberId.None;
            if (!CanDescend(sourceChamber))
            {
                return false;
            }

            ChamberProgressionSaveState source = GetState(sourceChamber);
            destinationChamber = GetDestinationChamber(sourceChamber);
            ChamberProgressionSaveState destination = GetState(destinationChamber);
            source.HatchUsed = true;
            source.ExitedAtSeconds = nowSeconds;
            source.State = ChamberProgressState.Exited;
            destination.State = ChamberProgressState.Unlocked;
            destination.EnteredAtSeconds = nowSeconds;
            if (destination.HighestExposedLayer < 0)
            {
                destination.HighestExposedLayer = 0;
            }

            CurrentChamber = destinationChamber;
            return true;
        }

        public ChamberProgressSnapshot[] CaptureContractSnapshots()
        {
            var result = new ChamberProgressSnapshot[_states.Length];
            for (int i = 0; i < _states.Length; i++)
            {
                result[i] = new ChamberProgressSnapshot
                {
                    Chamber = _states[i].Chamber,
                    State = _states[i].State,
                    HighestExposedLayer = _states[i].HighestExposedLayer,
                    GemsFencedFromChamber = _states[i].GemsFencedFromChamber
                };
            }

            return result;
        }

        public ChamberProgressionSaveState[] CaptureSaveStates()
        {
            var result = new ChamberProgressionSaveState[_states.Length];
            for (int i = 0; i < _states.Length; i++)
            {
                ChamberProgressionSaveState source = _states[i];
                result[i] = new ChamberProgressionSaveState
                {
                    Chamber = source.Chamber,
                    State = source.State,
                    HighestExposedLayer = source.HighestExposedLayer,
                    GemsFencedFromChamber = source.GemsFencedFromChamber,
                    HatchOpen = source.HatchOpen,
                    HatchUsed = source.HatchUsed,
                    EnteredAtSeconds = source.EnteredAtSeconds,
                    CompletedAtSeconds = source.CompletedAtSeconds,
                    ExitedAtSeconds = source.ExitedAtSeconds
                };
            }

            return result;
        }

        public void RestoreSaveStates(ChamberId currentChamber, ChamberProgressionSaveState[]? states)
        {
            Reset(0.0);
            CurrentChamber = currentChamber == ChamberId.None ? ChamberId.Vault : currentChamber;
            if (states == null)
            {
                return;
            }

            for (int i = 0; i < states.Length; i++)
            {
                ChamberProgressionSaveState restored = states[i];
                if (restored == null || !TryGetState(restored.Chamber, out ChamberProgressionSaveState target))
                {
                    continue;
                }

                target.State = restored.State;
                target.HighestExposedLayer = Math.Max(-1, restored.HighestExposedLayer);
                target.GemsFencedFromChamber = Math.Max(0L, restored.GemsFencedFromChamber);
                target.HatchOpen = restored.HatchOpen;
                target.HatchUsed = restored.HatchUsed;
                target.EnteredAtSeconds = restored.EnteredAtSeconds;
                target.CompletedAtSeconds = restored.CompletedAtSeconds;
                target.ExitedAtSeconds = restored.ExitedAtSeconds;
            }
        }

        public long GetTargetCount(ChamberId chamber)
        {
            return _targetCountByChamber.TryGetValue(chamber, out long count) ? count : 0L;
        }

        public static ChamberId GetDestinationChamber(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.Vault: return ChamberId.Strongroom;
                case ChamberId.Strongroom: return ChamberId.Hoard;
                default: return ChamberId.None;
            }
        }

        private ChamberProgressionSaveState GetState(ChamberId chamber)
        {
            if (TryGetState(chamber, out ChamberProgressionSaveState state))
            {
                return state;
            }

            throw new ArgumentOutOfRangeException(nameof(chamber), chamber, "Unknown chamber.");
        }

        private static ChamberProgressionSaveState NewState(ChamberId chamber)
        {
            return new ChamberProgressionSaveState { Chamber = chamber };
        }
    }
}
