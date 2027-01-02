#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Random;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Save;

namespace StealEveryGem.Progression.Services
{
    public readonly struct GeodeStrikeTransition
    {
        public GeodeStrikeTransition(bool accepted, GeodeInstanceState state, bool becameCracked, GeodeTypeDefinition typeDefinition, string failureReason)
        {
            Accepted = accepted;
            State = state;
            BecameCracked = becameCracked;
            TypeDefinition = typeDefinition;
            FailureReason = failureReason ?? string.Empty;
        }

        public bool Accepted { get; }
        public GeodeInstanceState State { get; }
        public bool BecameCracked { get; }
        public GeodeTypeDefinition TypeDefinition { get; }
        public string FailureReason { get; }
    }

    /// <summary>
    /// Geode instance lifecycle and deterministic placement. Rewards are deliberately returned as facts rather than
    /// deposited here, letting the central progression service coordinate wallet/carats/statistics exactly once.
    /// </summary>
    public sealed class GeodeProgressionTracker
    {
        private const int SeamRequiredMilli = 1000;
        private const int BaseStrikeEnergyMilli = 500;

        private sealed class Instance
        {
            public GeodeSpawnDirective Directive;
            public GeodeInstanceState State;
            public int SeamProgressMilli;
            public GemChunkCoordinate LastCoordinate;
        }

        private sealed class TemporaryModifier
        {
            public string EffectKey = string.Empty;
            public double EffectValue;
            public double ExpiresAtScaledSeconds;
            public string SourceId = string.Empty;
        }

        private readonly IReadOnlyList<GeodeTypeDefinition> _typeDefinitions;
        private readonly Dictionary<GeodeType, GeodeTypeDefinition> _typeByType = new Dictionary<GeodeType, GeodeTypeDefinition>();
        private readonly Dictionary<string, Instance> _instances = new Dictionary<string, Instance>(StringComparer.Ordinal);
        private readonly List<GeodeSpawnDirective> _orderedDirectives = new List<GeodeSpawnDirective>();
        private readonly List<TemporaryModifier> _temporaryModifiers = new List<TemporaryModifier>();
        private readonly ulong _rootSeed;

        public GeodeProgressionTracker(IReadOnlyList<GeodeTypeDefinition> typeDefinitions, ulong rootSeed, int naturalStrongroomCount, int naturalHoardCount)
        {
            if (typeDefinitions == null)
            {
                throw new ArgumentNullException(nameof(typeDefinitions));
            }

            _typeDefinitions = typeDefinitions;
            _rootSeed = rootSeed == 0UL ? 1UL : rootSeed;
            for (int i = 0; i < typeDefinitions.Count; i++)
            {
                _typeByType[typeDefinitions[i].Type] = typeDefinitions[i];
            }

            Reset(naturalStrongroomCount, naturalHoardCount);
        }

        public long TotalCracked { get; private set; }

        public int NextRefillIndex { get; private set; }

        public IReadOnlyList<GeodeSpawnDirective> GetSpawnDirectives()
        {
            return _orderedDirectives;
        }

        public void Reset(int naturalStrongroomCount, int naturalHoardCount)
        {
            _instances.Clear();
            _orderedDirectives.Clear();
            _temporaryModifiers.Clear();
            TotalCracked = 0L;
            NextRefillIndex = 0;
            GenerateNatural(ChamberId.Strongroom, naturalStrongroomCount);
            GenerateNatural(ChamberId.Hoard, naturalHoardCount);
        }

        public bool TryGetGeode(string geodeId, out GeodeInstanceInfo info)
        {
            if (geodeId != null && _instances.TryGetValue(geodeId, out Instance? instance))
            {
                info = CreateInfo(instance);
                return true;
            }

            info = null!;
            return false;
        }

        public bool TryGetTypeDefinition(string geodeId, out GeodeTypeDefinition typeDefinition)
        {
            typeDefinition = null!;
            return geodeId != null && _instances.TryGetValue(geodeId, out Instance? instance) && _typeByType.TryGetValue(instance.Directive.GeodeType, out typeDefinition!);
        }

        public bool TryExposeGeode(string geodeId, GemChunkCoordinate coordinate, out GeodeInstanceState state)
        {
            state = GeodeInstanceState.Hidden;
            if (geodeId == null || !_instances.TryGetValue(geodeId, out Instance? instance))
            {
                return false;
            }

            if (instance.State != GeodeInstanceState.Hidden)
            {
                state = instance.State;
                return false;
            }

            instance.State = GeodeInstanceState.Exposed;
            instance.LastCoordinate = coordinate;
            state = instance.State;
            return true;
        }

        public GeodeStrikeTransition TryStrikeGeode(string geodeId, GemChunkCoordinate coordinate, double crackSpeedPercent)
        {
            if (geodeId == null || !_instances.TryGetValue(geodeId, out Instance? instance))
            {
                return new GeodeStrikeTransition(false, GeodeInstanceState.Hidden, false, null!, "Unknown geode.");
            }

            if (instance.State == GeodeInstanceState.Hidden)
            {
                return new GeodeStrikeTransition(false, instance.State, false, GetType(instance), "The shell is still buried.");
            }

            if (instance.State == GeodeInstanceState.Cracked)
            {
                return new GeodeStrikeTransition(false, instance.State, false, GetType(instance), "The shell is already cracked.");
            }

            instance.LastCoordinate = coordinate;
            double multiplier = Math.Max(0.0, 1.0 + crackSpeedPercent);
            int energy = Math.Max(1, (int)Math.Round(BaseStrikeEnergyMilli * multiplier, MidpointRounding.AwayFromZero));
            instance.SeamProgressMilli = Math.Min(SeamRequiredMilli, instance.SeamProgressMilli + energy);
            bool becameCracked = instance.SeamProgressMilli >= SeamRequiredMilli;
            instance.State = becameCracked ? GeodeInstanceState.Cracked : GeodeInstanceState.SeamStruck;
            if (becameCracked)
            {
                TotalCracked = checked(TotalCracked + 1L);
            }

            return new GeodeStrikeTransition(true, instance.State, becameCracked, GetType(instance), string.Empty);
        }

        public void AddTemporaryModifier(string effectKey, double effectValue, double durationSeconds, double nowScaledSeconds, string sourceId)
        {
            if (string.IsNullOrEmpty(effectKey) || effectValue == 0.0 || durationSeconds <= 0.0)
            {
                return;
            }

            _temporaryModifiers.Add(new TemporaryModifier
            {
                EffectKey = effectKey,
                EffectValue = effectValue,
                ExpiresAtScaledSeconds = nowScaledSeconds + durationSeconds,
                SourceId = sourceId ?? string.Empty
            });
        }

        public bool TickTemporaryModifiers(double nowScaledSeconds)
        {
            bool removed = false;
            for (int i = _temporaryModifiers.Count - 1; i >= 0; i--)
            {
                if (_temporaryModifiers[i].ExpiresAtScaledSeconds <= nowScaledSeconds)
                {
                    _temporaryModifiers.RemoveAt(i);
                    removed = true;
                }
            }

            return removed;
        }

        public IEnumerable<ProgressionEffect> EnumerateActiveTemporaryEffects()
        {
            for (int i = 0; i < _temporaryModifiers.Count; i++)
            {
                TemporaryModifier modifier = _temporaryModifiers[i];
                yield return new ProgressionEffect(modifier.EffectKey, modifier.EffectValue);
            }
        }

        public IReadOnlyList<GeodeSpawnDirective> GenerateRefillGeodes(ChamberId chamber, int count, ulong seed)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (chamber != ChamberId.Strongroom && chamber != ChamberId.Hoard)
            {
                throw new ArgumentException("Geode refill contracts are only defined for the Strongroom and Hoard.", nameof(chamber));
            }

            var result = new GeodeSpawnDirective[count];
            for (int i = 0; i < count; i++)
            {
                int refillIndex = NextRefillIndex++;
                ulong derived = DeterministicRandomUtility.DeriveSeed(seed == 0UL ? _rootSeed : seed, "progression.geode-refill." + refillIndex.ToString(CultureInfo.InvariantCulture));
                var random = new XorShift64Random(derived);
                string suffix = refillIndex.ToString("D4", CultureInfo.InvariantCulture);
                string id = "geode.refill." + ChamberKey(chamber) + "." + suffix;
                GeodeSpawnDirective directive = CreateDirective(random, id, chamber);
                RegisterInstance(directive, GeodeInstanceState.Hidden, 0, default);
                result[i] = directive;
            }

            // Keep refill batches deterministic while ordering all directives by id for stable world generation.
            _orderedDirectives.Sort((a, b) => string.CompareOrdinal(a.GeodeId, b.GeodeId));
            return result;
        }

        public int GetUncrackedCount(ChamberId chamber)
        {
            int count = 0;
            foreach (KeyValuePair<string, Instance> pair in _instances)
            {
                if (pair.Value.Directive.Chamber == chamber && pair.Value.State != GeodeInstanceState.Cracked)
                {
                    count++;
                }
            }

            return count;
        }

        public GeodeProgressionSaveState CaptureSaveState()
        {
            var instances = new List<Instance>(_instances.Values);
            instances.Sort((a, b) => string.CompareOrdinal(a.Directive.GeodeId, b.Directive.GeodeId));
            var instanceStates = new GeodeInstanceSaveState[instances.Count];
            for (int i = 0; i < instances.Count; i++)
            {
                Instance instance = instances[i];
                instanceStates[i] = new GeodeInstanceSaveState
                {
                    GeodeId = instance.Directive.GeodeId,
                    GeodeType = instance.Directive.GeodeType,
                    State = instance.State,
                    Chamber = instance.Directive.Chamber,
                    Depth01 = instance.Directive.Depth01,
                    AngleTurns = instance.Directive.AngleTurns,
                    Radius01 = instance.Directive.Radius01,
                    DeterministicSeed = instance.Directive.DeterministicSeed,
                    SeamProgressMilli = instance.SeamProgressMilli,
                    LastCoordinate = instance.LastCoordinate
                };
            }

            var temporaries = new TemporaryProgressionModifierSaveState[_temporaryModifiers.Count];
            for (int i = 0; i < _temporaryModifiers.Count; i++)
            {
                temporaries[i] = new TemporaryProgressionModifierSaveState
                {
                    EffectKey = _temporaryModifiers[i].EffectKey,
                    EffectValue = _temporaryModifiers[i].EffectValue,
                    ExpiresAtScaledSeconds = _temporaryModifiers[i].ExpiresAtScaledSeconds,
                    SourceId = _temporaryModifiers[i].SourceId
                };
            }

            return new GeodeProgressionSaveState
            {
                TotalCracked = TotalCracked,
                NextRefillIndex = NextRefillIndex,
                Instances = instanceStates,
                TemporaryModifiers = temporaries
            };
        }

        public void RestoreSaveState(GeodeProgressionSaveState? state)
        {
            _instances.Clear();
            _orderedDirectives.Clear();
            _temporaryModifiers.Clear();
            if (state == null)
            {
                TotalCracked = 0L;
                NextRefillIndex = 0;
                return;
            }

            if (state.Instances != null)
            {
                for (int i = 0; i < state.Instances.Length; i++)
                {
                    GeodeInstanceSaveState saved = state.Instances[i];
                    if (saved == null || string.IsNullOrEmpty(saved.GeodeId) || !_typeByType.ContainsKey(saved.GeodeType))
                    {
                        continue;
                    }

                    var directive = new GeodeSpawnDirective(saved.GeodeId, saved.GeodeType, saved.Chamber, saved.Depth01, saved.AngleTurns, saved.Radius01, saved.DeterministicSeed);
                    RegisterInstance(directive, saved.State, Math.Max(0, Math.Min(SeamRequiredMilli, saved.SeamProgressMilli)), saved.LastCoordinate);
                }
            }

            if (state.TemporaryModifiers != null)
            {
                for (int i = 0; i < state.TemporaryModifiers.Length; i++)
                {
                    TemporaryProgressionModifierSaveState saved = state.TemporaryModifiers[i];
                    if (saved == null || string.IsNullOrEmpty(saved.EffectKey))
                    {
                        continue;
                    }

                    _temporaryModifiers.Add(new TemporaryModifier
                    {
                        EffectKey = saved.EffectKey,
                        EffectValue = saved.EffectValue,
                        ExpiresAtScaledSeconds = saved.ExpiresAtScaledSeconds,
                        SourceId = saved.SourceId
                    });
                }
            }

            TotalCracked = Math.Max(0L, state.TotalCracked);
            NextRefillIndex = Math.Max(0, state.NextRefillIndex);
        }

        public bool TryGetLastCoordinate(string geodeId, out GemChunkCoordinate coordinate)
        {
            if (geodeId != null && _instances.TryGetValue(geodeId, out Instance? instance))
            {
                coordinate = instance.LastCoordinate;
                return true;
            }

            coordinate = default;
            return false;
        }

        private void GenerateNatural(ChamberId chamber, int count)
        {
            ulong seed = DeterministicRandomUtility.DeriveSeed(_rootSeed, "progression.geode-natural." + ChamberKey(chamber) + ".v1");
            var random = new XorShift64Random(seed);
            for (int i = 0; i < count; i++)
            {
                string id = "geode.natural." + ChamberKey(chamber) + "." + i.ToString("D4", CultureInfo.InvariantCulture);
                RegisterInstance(CreateDirective(random, id, chamber), GeodeInstanceState.Hidden, 0, default);
            }
        }

        private GeodeSpawnDirective CreateDirective(XorShift64Random random, string geodeId, ChamberId chamber)
        {
            GeodeType type = ChooseType(random);
            float depth01 = (float)random.NextDouble();
            float angleTurns = (float)random.NextDouble();
            float radius01 = 0.18f + ((float)random.NextDouble() * 0.72f);
            int deterministicSeed = random.NextInt32(1, int.MaxValue);
            return new GeodeSpawnDirective(geodeId, type, chamber, depth01, angleTurns, radius01, deterministicSeed);
        }

        private GeodeType ChooseType(IRandomSource random)
        {
            int roll = random.NextInt32(0, 1000);
            int cumulative = 0;
            for (int i = 0; i < _typeDefinitions.Count; i++)
            {
                cumulative += _typeDefinitions[i].SpawnWeightMilli;
                if (roll < cumulative)
                {
                    return _typeDefinitions[i].Type;
                }
            }

            return _typeDefinitions.Count > 0 ? _typeDefinitions[_typeDefinitions.Count - 1].Type : GeodeType.CommonShell;
        }

        private void RegisterInstance(GeodeSpawnDirective directive, GeodeInstanceState state, int seamProgressMilli, GemChunkCoordinate coordinate)
        {
            var instance = new Instance
            {
                Directive = directive,
                State = state,
                SeamProgressMilli = seamProgressMilli,
                LastCoordinate = coordinate
            };
            _instances[directive.GeodeId] = instance;
            _orderedDirectives.Add(directive);
        }

        private GeodeInstanceInfo CreateInfo(Instance instance)
        {
            return new GeodeInstanceInfo(instance.Directive, instance.State);
        }

        private GeodeTypeDefinition GetType(Instance instance)
        {
            return _typeByType[instance.Directive.GeodeType];
        }

        private static string ChamberKey(ChamberId chamber)
        {
            return chamber.ToString().ToLowerInvariant();
        }
    }
}
