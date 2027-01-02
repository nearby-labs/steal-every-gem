#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;

namespace StealEveryGem.Progression.Content
{
    /// <summary>
    /// Immutable progression/content baseline. The content is code-owned first-pass tuning so every lane can test
    /// against stable ids before authored data assets exist; validation catches malformed rows deterministically.
    /// </summary>
    public sealed class ProgressionContentCatalog
    {
        public const int ExpectedAchievementCount = 38;
        public const int ExpectedFacetStoneCount = 20;
        public const int ExpectedVaultFacetStoneCount = 10;
        public const int ExpectedStrongroomFacetStoneCount = 6;
        public const int ExpectedHoardFacetStoneCount = 4;
        public const int ExpectedVaultFacetCount = 200;
        public const int ExpectedStrongroomFacetCount = 132;
        public const int ExpectedHoardFacetCount = 84;
        public const int ExpectedFacetCount = 416;
        public const int ExpectedRareGemCount = 9;
        public const int NaturalStrongroomGeodeCount = 120;
        public const int NaturalHoardGeodeCount = 80;

        private readonly Dictionary<string, ObjectiveDefinition> _objectivesById;
        private readonly Dictionary<string, AchievementDefinition> _achievementsById;
        private readonly Dictionary<string, FacetStoneDefinition> _stonesById;
        private readonly Dictionary<string, FacetDefinition> _facetsById;
        private readonly Dictionary<string, RareGemDefinition> _rareGemsById;
        private readonly Dictionary<GeodeType, GeodeTypeDefinition> _geodeTypesByType;

        private ProgressionContentCatalog(
            ObjectiveDefinition[] objectives,
            AchievementDefinition[] achievements,
            FacetStoneDefinition[] facetStones,
            RareGemDefinition[] rareGems,
            GeodeTypeDefinition[] geodeTypes)
        {
            Objectives = objectives != null ? (ObjectiveDefinition[])objectives.Clone() : Array.Empty<ObjectiveDefinition>();
            Achievements = achievements != null ? (AchievementDefinition[])achievements.Clone() : Array.Empty<AchievementDefinition>();
            FacetStones = facetStones != null ? (FacetStoneDefinition[])facetStones.Clone() : Array.Empty<FacetStoneDefinition>();
            RareGems = rareGems != null ? (RareGemDefinition[])rareGems.Clone() : Array.Empty<RareGemDefinition>();
            GeodeTypes = geodeTypes != null ? (GeodeTypeDefinition[])geodeTypes.Clone() : Array.Empty<GeodeTypeDefinition>();

            _objectivesById = new Dictionary<string, ObjectiveDefinition>(StringComparer.Ordinal);
            _achievementsById = new Dictionary<string, AchievementDefinition>(StringComparer.Ordinal);
            _stonesById = new Dictionary<string, FacetStoneDefinition>(StringComparer.Ordinal);
            _facetsById = new Dictionary<string, FacetDefinition>(StringComparer.Ordinal);
            _rareGemsById = new Dictionary<string, RareGemDefinition>(StringComparer.Ordinal);
            _geodeTypesByType = new Dictionary<GeodeType, GeodeTypeDefinition>();

            for (int i = 0; i < Objectives.Count; i++)
            {
                _objectivesById[Objectives[i].ObjectiveId] = Objectives[i];
            }

            for (int i = 0; i < Achievements.Count; i++)
            {
                _achievementsById[Achievements[i].AchievementId] = Achievements[i];
            }

            for (int i = 0; i < FacetStones.Count; i++)
            {
                FacetStoneDefinition stone = FacetStones[i];
                _stonesById[stone.StoneId] = stone;
                for (int facetIndex = 0; facetIndex < stone.Facets.Length; facetIndex++)
                {
                    _facetsById[stone.Facets[facetIndex].FacetId] = stone.Facets[facetIndex];
                }
            }

            for (int i = 0; i < RareGems.Count; i++)
            {
                _rareGemsById[RareGems[i].RareGemId] = RareGems[i];
            }

            for (int i = 0; i < GeodeTypes.Count; i++)
            {
                _geodeTypesByType[GeodeTypes[i].Type] = GeodeTypes[i];
            }
        }

        public IReadOnlyList<ObjectiveDefinition> Objectives { get; }

        public IReadOnlyList<AchievementDefinition> Achievements { get; }

        public IReadOnlyList<FacetStoneDefinition> FacetStones { get; }

        public IReadOnlyList<RareGemDefinition> RareGems { get; }

        public IReadOnlyList<GeodeTypeDefinition> GeodeTypes { get; }

        public static ProgressionContentCatalog CreateDefault()
        {
            return new ProgressionContentCatalog(
                ProgressionObjectiveContent.CreateDefault(),
                ProgressionAchievementContent.CreateDefault(),
                ProgressionFacetContent.CreateDefault(),
                ProgressionRareGemContent.CreateDefault(),
                ProgressionGeodeContent.CreateDefault());
        }

        public bool TryGetObjective(string objectiveId, out ObjectiveDefinition definition)
        {
            if (objectiveId != null && _objectivesById.TryGetValue(objectiveId, out ObjectiveDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = null!;
            return false;
        }

        public bool TryGetAchievement(string achievementId, out AchievementDefinition definition)
        {
            if (achievementId != null && _achievementsById.TryGetValue(achievementId, out AchievementDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = null!;
            return false;
        }

        public bool TryGetFacetStone(string stoneId, out FacetStoneDefinition definition)
        {
            if (stoneId != null && _stonesById.TryGetValue(stoneId, out FacetStoneDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = null!;
            return false;
        }

        public bool TryGetFacet(string facetId, out FacetDefinition definition)
        {
            if (facetId != null && _facetsById.TryGetValue(facetId, out FacetDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = null!;
            return false;
        }

        public bool TryGetRareGem(string rareGemId, out RareGemDefinition definition)
        {
            if (rareGemId != null && _rareGemsById.TryGetValue(rareGemId, out RareGemDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = null!;
            return false;
        }

        public bool TryGetGeodeType(GeodeType type, out GeodeTypeDefinition definition)
        {
            if (_geodeTypesByType.TryGetValue(type, out GeodeTypeDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = null!;
            return false;
        }

        public bool Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            ValidateObjectives(errors);
            ValidateAchievements(errors);
            ValidateFacets(errors);
            ValidateRareGems(errors);
            ValidateGeodeTypes(errors);
            return errors.Count == 0;
        }

        private void ValidateObjectives(List<string> errors)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Objectives.Count; i++)
            {
                ObjectiveDefinition objective = Objectives[i];
                if (string.IsNullOrWhiteSpace(objective.ObjectiveId) || !ids.Add(objective.ObjectiveId))
                {
                    errors.Add($"Objective entry {i} has an empty or duplicated id '{objective.ObjectiveId}'.");
                }

                if (string.IsNullOrWhiteSpace(objective.Title) || string.IsNullOrWhiteSpace(objective.Description))
                {
                    errors.Add($"Objective '{objective.ObjectiveId}' must have user-facing title and description text.");
                }

                if (objective.TargetProgress <= 0)
                {
                    errors.Add($"Objective '{objective.ObjectiveId}' target progress must be positive.");
                }

                for (int prerequisiteIndex = 0; prerequisiteIndex < objective.PrerequisiteObjectiveIds.Length; prerequisiteIndex++)
                {
                    string prerequisite = objective.PrerequisiteObjectiveIds[prerequisiteIndex];
                    if (!_objectivesById.ContainsKey(prerequisite))
                    {
                        errors.Add($"Objective '{objective.ObjectiveId}' references missing prerequisite '{prerequisite}'.");
                    }

                    if (string.Equals(prerequisite, objective.ObjectiveId, StringComparison.Ordinal))
                    {
                        errors.Add($"Objective '{objective.ObjectiveId}' cannot prerequisite itself.");
                    }
                }
            }

            for (int i = 0; i < Objectives.Count; i++)
            {
                if (HasObjectiveCycle(Objectives[i].ObjectiveId, new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal)))
                {
                    errors.Add($"Objective '{Objectives[i].ObjectiveId}' contains a prerequisite cycle.");
                }
            }
        }

        private bool HasObjectiveCycle(string objectiveId, HashSet<string> visiting, HashSet<string> visited)
        {
            if (visited.Contains(objectiveId))
            {
                return false;
            }

            if (!visiting.Add(objectiveId))
            {
                return true;
            }

            ObjectiveDefinition definition;
            if (!_objectivesById.TryGetValue(objectiveId, out definition))
            {
                return false;
            }

            for (int i = 0; i < definition.PrerequisiteObjectiveIds.Length; i++)
            {
                if (HasObjectiveCycle(definition.PrerequisiteObjectiveIds[i], visiting, visited))
                {
                    return true;
                }
            }

            visiting.Remove(objectiveId);
            visited.Add(objectiveId);
            return false;
        }

        private void ValidateAchievements(List<string> errors)
        {
            if (Achievements.Count != ExpectedAchievementCount)
            {
                errors.Add($"Expected {ExpectedAchievementCount} achievements; found {Achievements.Count}.");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var sortOrders = new HashSet<int>();
            for (int i = 0; i < Achievements.Count; i++)
            {
                AchievementDefinition achievement = Achievements[i];
                if (string.IsNullOrWhiteSpace(achievement.AchievementId) || !ids.Add(achievement.AchievementId))
                {
                    errors.Add($"Achievement entry {i} has an empty or duplicated id '{achievement.AchievementId}'.");
                }

                if (!sortOrders.Add(achievement.SortOrder))
                {
                    errors.Add($"Achievement '{achievement.AchievementId}' duplicates sort order {achievement.SortOrder}.");
                }

                if (string.IsNullOrWhiteSpace(achievement.DisplayName) || string.IsNullOrWhiteSpace(achievement.Description))
                {
                    errors.Add($"Achievement '{achievement.AchievementId}' must have user-facing name and description.");
                }

                if (achievement.TargetProgress <= 0)
                {
                    errors.Add($"Achievement '{achievement.AchievementId}' target progress must be positive.");
                }
            }
        }

        private void ValidateFacets(List<string> errors)
        {
            if (FacetStones.Count != ExpectedFacetStoneCount)
            {
                errors.Add($"Expected {ExpectedFacetStoneCount} facet stones; found {FacetStones.Count}.");
            }

            int vaultCount = 0;
            int strongroomCount = 0;
            int hoardCount = 0;
            int totalFacets = 0;
            var stoneIds = new HashSet<string>(StringComparer.Ordinal);
            var facetIds = new HashSet<string>(StringComparer.Ordinal);
            for (int stoneIndex = 0; stoneIndex < FacetStones.Count; stoneIndex++)
            {
                FacetStoneDefinition stone = FacetStones[stoneIndex];
                if (string.IsNullOrWhiteSpace(stone.StoneId) || !stoneIds.Add(stone.StoneId))
                {
                    errors.Add($"Facet stone entry {stoneIndex} has an empty or duplicated id '{stone.StoneId}'.");
                }

                if (string.IsNullOrWhiteSpace(stone.DisplayName))
                {
                    errors.Add($"Facet stone '{stone.StoneId}' requires a display name.");
                }

                if (stone.BoardChamber == ChamberId.Vault)
                {
                    vaultCount++;
                    if (stone.Facets.Length != 20)
                    {
                        errors.Add($"Vault stone '{stone.StoneId}' must contain 20 facets in this adaptation; found {stone.Facets.Length}.");
                    }
                }
                else if (stone.BoardChamber == ChamberId.Strongroom)
                {
                    strongroomCount++;
                    if (stone.Facets.Length != 22)
                    {
                        errors.Add($"Strongroom stone '{stone.StoneId}' must contain 22 facets in this adaptation; found {stone.Facets.Length}.");
                    }
                }
                else if (stone.BoardChamber == ChamberId.Hoard)
                {
                    hoardCount++;
                    if (stone.Facets.Length != 21)
                    {
                        errors.Add($"Hoard stone '{stone.StoneId}' must contain 21 facets in this adaptation; found {stone.Facets.Length}.");
                    }
                }
                else
                {
                    errors.Add($"Facet stone '{stone.StoneId}' has invalid board chamber {stone.BoardChamber}.");
                }

                totalFacets += stone.Facets.Length;
                var localIndexes = new HashSet<int>();
                for (int facetIndex = 0; facetIndex < stone.Facets.Length; facetIndex++)
                {
                    FacetDefinition facet = stone.Facets[facetIndex];
                    if (!string.Equals(facet.StoneId, stone.StoneId, StringComparison.Ordinal))
                    {
                        errors.Add($"Facet '{facet.FacetId}' parent stone id does not match '{stone.StoneId}'.");
                    }

                    if (string.IsNullOrWhiteSpace(facet.FacetId) || !facetIds.Add(facet.FacetId))
                    {
                        errors.Add($"Facet id '{facet.FacetId}' is empty or duplicated.");
                    }

                    if (!localIndexes.Add(facet.StoneFacetIndex))
                    {
                        errors.Add($"Facet '{facet.FacetId}' duplicates local stone index {facet.StoneFacetIndex}.");
                    }

                    if (string.IsNullOrWhiteSpace(facet.DisplayName) || string.IsNullOrWhiteSpace(facet.Description))
                    {
                        errors.Add($"Facet '{facet.FacetId}' requires user-facing text.");
                    }

                    if (facet.CostCaratMilliUnits <= 0)
                    {
                        errors.Add($"Facet '{facet.FacetId}' cost must be positive.");
                    }

                    if (!ProgressionEffectCatalog.TryGet(facet.Effect.Key, out _))
                    {
                        errors.Add($"Facet '{facet.FacetId}' uses unregistered effect key '{facet.Effect.Key}'.");
                    }
                    else if (!IsFinite(facet.Effect.Value))
                    {
                        errors.Add($"Facet '{facet.FacetId}' effect value must be finite.");
                    }

                    if (!string.IsNullOrEmpty(facet.PrerequisiteFacetId) && !_facetsById.ContainsKey(facet.PrerequisiteFacetId))
                    {
                        errors.Add($"Facet '{facet.FacetId}' references missing prerequisite facet '{facet.PrerequisiteFacetId}'.");
                    }
                }
            }

            if (vaultCount != ExpectedVaultFacetStoneCount || strongroomCount != ExpectedStrongroomFacetStoneCount || hoardCount != ExpectedHoardFacetStoneCount)
            {
                errors.Add($"Facet board distribution must be 10/6/4; found {vaultCount}/{strongroomCount}/{hoardCount}.");
            }

            if (totalFacets != ExpectedFacetCount)
            {
                errors.Add($"Expected {ExpectedFacetCount} total facets; found {totalFacets}.");
            }
        }

        private void ValidateRareGems(List<string> errors)
        {
            if (RareGems.Count != ExpectedRareGemCount)
            {
                errors.Add($"Expected {ExpectedRareGemCount} rare gems; found {RareGems.Count}.");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var caseIndexes = new HashSet<int>();
            for (int i = 0; i < RareGems.Count; i++)
            {
                RareGemDefinition rare = RareGems[i];
                if (string.IsNullOrWhiteSpace(rare.RareGemId) || !ids.Add(rare.RareGemId))
                {
                    errors.Add($"Rare gem entry {i} has an empty or duplicated id '{rare.RareGemId}'.");
                }

                if (!caseIndexes.Add(rare.DisplayCaseIndex) || rare.DisplayCaseIndex < 0 || rare.DisplayCaseIndex >= ExpectedRareGemCount)
                {
                    errors.Add($"Rare gem '{rare.RareGemId}' has invalid or duplicate display case index {rare.DisplayCaseIndex}.");
                }

                if (rare.HostLayerIndex < 0 || rare.HostLayerIndex > 4)
                {
                    errors.Add($"Rare gem '{rare.RareGemId}' host layer must be 0-4.");
                }

                if (string.IsNullOrWhiteSpace(rare.DisplayName) || string.IsNullOrWhiteSpace(rare.BonusText))
                {
                    errors.Add($"Rare gem '{rare.RareGemId}' requires user-facing text.");
                }

                if (!ProgressionEffectCatalog.Contains(rare.Effect.Key))
                {
                    errors.Add($"Rare gem '{rare.RareGemId}' uses unregistered effect key '{rare.Effect.Key}'.");
                }
            }
        }

        private void ValidateGeodeTypes(List<string> errors)
        {
            if (GeodeTypes.Count != 4)
            {
                errors.Add($"Expected four geode types; found {GeodeTypes.Count}.");
            }

            int totalWeight = 0;
            for (int i = 0; i < GeodeTypes.Count; i++)
            {
                GeodeTypeDefinition type = GeodeTypes[i];
                totalWeight += type.SpawnWeightMilli;
                if (string.IsNullOrWhiteSpace(type.DisplayName) || type.SpawnWeightMilli <= 0)
                {
                    errors.Add($"Geode type '{type.ContentId}' requires a display name and positive spawn weight.");
                }

                if (type.BaseCaratMilliUnits < 0 || type.BaseCashCents < 0 || type.TemporaryEffectSeconds < 0.0)
                {
                    errors.Add($"Geode type '{type.ContentId}' rewards cannot be negative.");
                }

                if (!string.IsNullOrEmpty(type.TemporaryEffect.Key) && !ProgressionEffectCatalog.Contains(type.TemporaryEffect.Key))
                {
                    errors.Add($"Geode type '{type.ContentId}' uses unregistered temporary effect '{type.TemporaryEffect.Key}'.");
                }
            }

            if (totalWeight != 1000)
            {
                errors.Add($"Geode spawn weights must total 1000 milli-weight; found {totalWeight}.");
            }
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
