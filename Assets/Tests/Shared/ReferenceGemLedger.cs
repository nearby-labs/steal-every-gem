#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;

namespace StealEveryGem.TestSupport
{
    /// <summary>
    /// Exact sparse reference ledger. It stores one aggregate chunk per chamber rather than millions of objects while
    /// preserving exact per-gem/per-layer counts and deterministic layer exposure behavior for QA scenarios.
    /// </summary>
    public sealed class ReferenceGemLedger : IGemLedger
    {
        private readonly IEventBus _events;
        private readonly IGameClock _clock;
        private readonly Dictionary<ChamberId, ChamberState> _chambers = new Dictionary<ChamberId, ChamberState>();
        private readonly ChamberId[] _orderedChambers;

        public ReferenceGemLedger(GameCatalogSet catalogs, IEventBus events, IGameClock clock)
        {
            if (catalogs == null)
            {
                throw new ArgumentNullException(nameof(catalogs));
            }

            _events = events ?? throw new ArgumentNullException(nameof(events));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            var ordered = new List<ChamberId>();
            for (int i = 0; i < catalogs.VaultComplex.Chambers.Count; i++)
            {
                ChamberDefinition definition = catalogs.VaultComplex.Chambers[i];
                if (definition == null)
                {
                    continue;
                }

                _chambers.Add(definition.Id, new ChamberState(definition));
                ordered.Add(definition.Id);
            }

            ordered.Sort();
            _orderedChambers = ordered.ToArray();
        }

        public long GetOriginalCount(ChamberId chamber)
        {
            return GetChamber(chamber).Definition.TotalGemCount;
        }

        public long GetRemainingCount(ChamberId chamber)
        {
            return GetChamber(chamber).RemainingTotal;
        }

        public long GetRemainingCount(ChamberId chamber, GemId gem)
        {
            ChamberState state = GetChamber(chamber);
            int layer = state.LayerIndexForGem(gem);
            return layer < 0 ? 0L : state.RemainingByLayer[layer];
        }

        public IReadOnlyList<GemStack> GetRemainingByGem(ChamberId chamber)
        {
            ChamberState state = GetChamber(chamber);
            return CreateGemStacks(state);
        }

        public bool IsChamberEmpty(ChamberId chamber)
        {
            return GetChamber(chamber).RemainingTotal == 0L;
        }

        public GemExcavationResult Excavate(GemExcavationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            ChamberState state = GetChamber(request.Center.Chamber);
            var extractedByGem = new Dictionary<GemId, long>();
            long remainingToExtract = request.MaxCount;
            bool layerDepleted = false;
            int newlyExposedLayer = -1;

            if (request.Mode == ExcavationMode.SpecificGem && request.HasPreferredGem)
            {
                int layer = state.LayerIndexForGem(request.PreferredGem);
                if (layer >= 0)
                {
                    long taken = Math.Min(remainingToExtract, state.RemainingByLayer[layer]);
                    ExtractFromLayer(state, layer, taken, extractedByGem);
                    remainingToExtract -= taken;
                    if (state.RemainingByLayer[layer] == 0L && taken > 0)
                    {
                        layerDepleted = true;
                    }
                }
            }
            else
            {
                while (remainingToExtract > 0L)
                {
                    int activeLayer = state.FirstNonEmptyLayer;
                    if (activeLayer < 0)
                    {
                        break;
                    }

                    long taken = Math.Min(remainingToExtract, state.RemainingByLayer[activeLayer]);
                    ExtractFromLayer(state, activeLayer, taken, extractedByGem);
                    remainingToExtract -= taken;
                    if (state.RemainingByLayer[activeLayer] == 0L && taken > 0)
                    {
                        layerDepleted = true;
                        int next = state.FirstNonEmptyLayer;
                        if (next >= 0)
                        {
                            newlyExposedLayer = next;
                            _events.Publish(new GemLayerExposedEvent(state.Definition.Id, next, state.Definition.Layers[next].Gem, _clock.TickIndex));
                        }
                    }

                    if (taken == 0L)
                    {
                        break;
                    }
                }
            }

            var extracted = new GemStack[extractedByGem.Count];
            var keys = new List<GemId>(extractedByGem.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i++)
            {
                extracted[i] = new GemStack(keys[i], extractedByGem[keys[i]]);
            }

            bool chamberEmpty = state.RemainingTotal == 0L;
            var result = new GemExcavationResult(
                request,
                extracted,
                state.RemainingTotal,
                chamberEmpty,
                layerDepleted,
                newlyExposedLayer);
            _events.Publish(new GemsExcavatedEvent(request, result));

            if (chamberEmpty && !state.EmptyEventPublished)
            {
                state.EmptyEventPublished = true;
                _events.Publish(new ChamberEmptiedEvent(state.Definition.Id, _clock.TickIndex));
            }

            return result;
        }

        public GemLedgerSnapshot CaptureState()
        {
            var chambers = new ChamberLedgerSnapshot[_orderedChambers.Length];
            for (int chamberIndex = 0; chamberIndex < _orderedChambers.Length; chamberIndex++)
            {
                ChamberId id = _orderedChambers[chamberIndex];
                ChamberState state = _chambers[id];
                GemStack[] stacks = CreateGemStacks(state);
                chambers[chamberIndex] = new ChamberLedgerSnapshot
                {
                    Chamber = id,
                    OriginalCount = state.Definition.TotalGemCount,
                    RemainingCount = state.RemainingTotal,
                    RemainingByGem = stacks,
                    Chunks = new[]
                    {
                        new GemChunkLedgerState
                        {
                            Coordinate = new GemChunkCoordinate(id, 0, 0, 0),
                            OriginalCount = state.Definition.TotalGemCount,
                            RemainingCount = state.RemainingTotal,
                            RemainingByGem = CopyStacks(stacks)
                        }
                    }
                };
            }

            return new GemLedgerSnapshot { Chambers = chambers };
        }

        public void RestoreState(GemLedgerSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ChamberLedgerSnapshot[] chambers = snapshot.Chambers ?? Array.Empty<ChamberLedgerSnapshot>();
            if (chambers.Length != _orderedChambers.Length)
            {
                throw new ArgumentException("Ledger snapshot chamber count does not match the catalog.", nameof(snapshot));
            }

            var parsed = new Dictionary<ChamberId, long[]>();
            for (int i = 0; i < chambers.Length; i++)
            {
                ChamberLedgerSnapshot chamber = chambers[i];
                if (chamber == null || !_chambers.ContainsKey(chamber.Chamber) || parsed.ContainsKey(chamber.Chamber))
                {
                    throw new ArgumentException("Ledger snapshot has a missing, unknown, or duplicate chamber.", nameof(snapshot));
                }

                ChamberState state = _chambers[chamber.Chamber];
                if (chamber.OriginalCount != state.Definition.TotalGemCount)
                {
                    throw new ArgumentException("Ledger snapshot original count does not match the catalog.", nameof(snapshot));
                }

                var layers = new long[state.Definition.Layers.Count];
                GemStack[] stacks = chamber.RemainingByGem ?? Array.Empty<GemStack>();
                long sum = 0L;
                for (int stackIndex = 0; stackIndex < stacks.Length; stackIndex++)
                {
                    GemStack stack = stacks[stackIndex];
                    int layer = state.LayerIndexForGem(stack.Gem);
                    if (layer < 0 || stack.Count < 0)
                    {
                        throw new ArgumentException("Ledger snapshot contains an invalid gem stack.", nameof(snapshot));
                    }

                    if (layers[layer] != 0L)
                    {
                        throw new ArgumentException("Ledger snapshot contains duplicate gem layer state.", nameof(snapshot));
                    }

                    layers[layer] = stack.Count;
                    sum = checked(sum + stack.Count);
                }

                if (sum != chamber.RemainingCount)
                {
                    throw new ArgumentException("Ledger snapshot per-gem sum does not equal chamber remaining count.", nameof(snapshot));
                }

                parsed.Add(chamber.Chamber, layers);
            }

            for (int i = 0; i < _orderedChambers.Length; i++)
            {
                ChamberId id = _orderedChambers[i];
                long[]? layers;
                if (!parsed.TryGetValue(id, out layers) || layers == null)
                {
                    throw new ArgumentException("Ledger snapshot is missing chamber " + id + ".", nameof(snapshot));
                }

                ChamberState state = _chambers[id];
                for (int layer = 0; layer < layers.Length; layer++)
                {
                    state.RemainingByLayer[layer] = layers[layer];
                }

                state.RecomputeTotal();
                state.EmptyEventPublished = state.RemainingTotal == 0L;
            }
        }

        private ChamberState GetChamber(ChamberId chamber)
        {
            ChamberState? state;
            if (!_chambers.TryGetValue(chamber, out state) || state == null)
            {
                throw new ArgumentOutOfRangeException(nameof(chamber), "Unknown chamber " + chamber + ".");
            }

            return state;
        }

        private static GemStack[] CreateGemStacks(ChamberState state)
        {
            var result = new List<GemStack>(state.Definition.Layers.Count);
            for (int i = 0; i < state.Definition.Layers.Count; i++)
            {
                if (state.RemainingByLayer[i] > 0)
                {
                    result.Add(new GemStack(state.Definition.Layers[i].Gem, state.RemainingByLayer[i]));
                }
            }

            return result.ToArray();
        }

        private static GemStack[] CopyStacks(GemStack[] stacks)
        {
            return stacks != null ? (GemStack[])stacks.Clone() : Array.Empty<GemStack>();
        }

        private static void ExtractFromLayer(ChamberState state, int layer, long count, Dictionary<GemId, long> extractedByGem)
        {
            if (count <= 0)
            {
                return;
            }

            state.RemainingByLayer[layer] = checked(state.RemainingByLayer[layer] - count);
            state.RecomputeTotal();
            GemId gem = state.Definition.Layers[layer].Gem;
            long existing;
            extractedByGem.TryGetValue(gem, out existing);
            extractedByGem[gem] = checked(existing + count);
        }

        private sealed class ChamberState
        {
            public ChamberState(ChamberDefinition definition)
            {
                Definition = definition ?? throw new ArgumentNullException(nameof(definition));
                RemainingByLayer = new long[definition.Layers.Count];
                for (int i = 0; i < definition.Layers.Count; i++)
                {
                    RemainingByLayer[i] = definition.Layers[i].GemCount;
                }

                RecomputeTotal();
            }

            public ChamberDefinition Definition { get; }

            public long[] RemainingByLayer { get; }

            public long RemainingTotal { get; private set; }

            public bool EmptyEventPublished { get; set; }

            public int FirstNonEmptyLayer
            {
                get
                {
                    for (int i = 0; i < RemainingByLayer.Length; i++)
                    {
                        if (RemainingByLayer[i] > 0)
                        {
                            return i;
                        }
                    }

                    return -1;
                }
            }

            public int LayerIndexForGem(GemId gem)
            {
                for (int i = 0; i < Definition.Layers.Count; i++)
                {
                    if (Definition.Layers[i].Gem == gem)
                    {
                        return i;
                    }
                }

                return -1;
            }

            public void RecomputeTotal()
            {
                long total = 0L;
                for (int i = 0; i < RemainingByLayer.Length; i++)
                {
                    total = checked(total + RemainingByLayer[i]);
                }

                RemainingTotal = total;
            }
        }
    }
}
