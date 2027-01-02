#nullable enable

namespace StealEveryGem.Progression.Content
{
    public enum AchievementCategory
    {
        Onboarding = 0,
        Depth = 1,
        Tools = 2,
        Cutting = 3,
        Collection = 4,
        Automation = 5,
        Economy = 6,
        Completion = 7,
        Crew = 8
    }

    /// <summary>
    /// Immutable user-facing achievement content. Runtime trigger evaluation lives in AchievementService.
    /// </summary>
    public sealed class AchievementDefinition
    {
        public AchievementDefinition(
            string achievementId,
            int sortOrder,
            string displayName,
            string description,
            long targetProgress,
            AchievementCategory category,
            string progressUnit)
        {
            AchievementId = achievementId ?? string.Empty;
            SortOrder = sortOrder;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            TargetProgress = targetProgress;
            Category = category;
            ProgressUnit = progressUnit ?? string.Empty;
        }

        public string AchievementId { get; }

        public int SortOrder { get; }

        public string DisplayName { get; }

        public string Description { get; }

        public long TargetProgress { get; }

        public AchievementCategory Category { get; }

        public string ProgressUnit { get; }
    }
}
