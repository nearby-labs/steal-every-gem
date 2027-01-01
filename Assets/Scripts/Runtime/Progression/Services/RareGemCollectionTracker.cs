#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Random;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Save;

namespace StealEveryGem.Progression.Services
{
    /// <summary>
    /// Rare-gem placement plan and display-case state. Placement is emitted as normalized deterministic directives;
    /// world generation owns conversion into actual chamber coordinates and representation.
    /// </summary>
    public sealed class RareGemCollectionTracker
    {
        private readonly IReadOnlyList<RareGemDefinition> _definitions;
        private readonly Dictionary<string, RareGemDefinition> _definitionsById = new Dictionary<string, RareGemDefinition>(StringComparer.Ordinal);
        private readonly HashSet<string> _collectedIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<RareGemSpawnDirective> _spawnPlan = new List<RareGemSpawnDirective>();
        private readonly List<RareGemCaseEntry> _caseEntries = new List<RareGemCaseEntry>();

        public RareGemCollectionTracker(IReadOnlyList<RareGemDefinition> definitions, ulong rootSeed)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            _definitions = definitions;
            for (int i = 0; i < definitions.Count; i++)
            {
                _definitionsById.Add(definitions[i].RareGemId, definitions[i]);
            }

            GenerateSpawnPlan(rootSeed);
        }

        public int CollectedRareGemCount => _collectedIds.Count;

        public bool IsCaseComplete => _collectedIds.Count == _definitions.Count;

        public IReadOnlyList<RareGemSpawnDirective> GetSpawnPlan()
        {
            return _spawnPlan;
        }

        public bool IsCollected(string rareGemId)
        {
            return rareGemId != null && _collectedIds.Contains(rareGemId);
        }

        public bool TryCollectRareGem(string rareGemId, int playerIndex, GemChunkCoordinate sourceCoordinate, out RareGemDefinition definition)
        {
            definition = null!;
            if (rareGemId == null || !_definitionsById.TryGetValue(rareGemId, out RareGemDefinition? found))
            {
                return false;
            }

            definition = found;
            return _collectedIds.Add(found.RareGemId);
        }

        public IReadOnlyList<RareGemCaseEntry> GetCaseEntries()
        {
            _caseEntries.Clear();
            for (int i = 0; i < _definitions.Count; i++)
            {
                RareGemDefinition definition = _definitions[i];
                _caseEntries.Add(new RareGemCaseEntry(definition, _collectedIds.Contains(definition.RareGemId)));
            }

            return _caseEntries;
        }

        public bool TryGetCaseEntry(string rareGemId, out RareGemCaseEntry entry)
        {
            if (rareGemId != null && _definitionsById.TryGetValue(rareGemId, out RareGemDefinition? definition))
            {
                entry = new RareGemCaseEntry(definition, _collectedIds.Contains(definition.RareGemId));
                return true;
            }

            entry = null!;
            return false;
        }

        public IEnumerable<ProgressionEffect> EnumerateCollectedEffects()
        {
            for (int i = 0; i < _definitions.Count; i++)
            {
                RareGemDefinition definition = _definitions[i];
                if (_collectedIds.Contains(definition.RareGemId))
                {
                    yield return definition.Effect;
                }
            }
        }

        public RareGemSnapshot[] CaptureContractSnapshots()
        {
            var result = new RareGemSnapshot[_definitions.Count];
            for (int i = 0; i < _definitions.Count; i++)
            {
                RareGemDefinition definition = _definitions[i];
                result[i] = new RareGemSnapshot
                {
                    RareGemId = definition.RareGemId,
                    Collected = _collectedIds.Contains(definition.RareGemId),
                    DisplayCaseIndex = definition.DisplayCaseIndex
                };
            }

            return result;
        }

        public RareGemProgressionSaveState CaptureSaveState()
        {
            var collected = new List<string>(_collectedIds);
            collected.Sort(StringComparer.Ordinal);
            return new RareGemProgressionSaveState { CollectedRareGemIds = collected.ToArray() };
        }

        public void RestoreSaveState(RareGemProgressionSaveState? state)
        {
            _collectedIds.Clear();
            if (state?.CollectedRareGemIds == null)
            {
                return;
            }

            for (int i = 0; i < state.CollectedRareGemIds.Length; i++)
            {
                string rareGemId = state.CollectedRareGemIds[i];
                if (_definitionsById.ContainsKey(rareGemId))
                {
                    _collectedIds.Add(rareGemId);
                }
            }
        }

        private void GenerateSpawnPlan(ulong rootSeed)
        {
            ulong seed = DeterministicRandomUtility.DeriveSeed(rootSeed == 0UL ? 1UL : rootSeed, "progression.raregem-placement.v1");
            var random = new XorShift64Random(seed);
            _spawnPlan.Clear();
            for (int i = 0; i < _definitions.Count; i++)
            {
                RareGemDefinition definition = _definitions[i];
                float depth01 = (float)random.NextDouble();
                float angleTurns = (float)random.NextDouble();
                float radius01 = 0.22f + ((float)random.NextDouble() * 0.68f);
                int deterministicSeed = random.NextInt32(1, int.MaxValue);
                _spawnPlan.Add(new RareGemSpawnDirective(
                    definition.RareGemId,
                    definition.Chamber,
                    definition.HostLayerIndex,
                    depth01,
                    angleTurns,
                    radius01,
                    deterministicSeed));
            }
        }
    }
}
