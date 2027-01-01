#nullable enable

using StealEveryGem.Data;

namespace StealEveryGem.Progression.Content
{
    /// <summary>
    /// Original collectible rare-stone content. Names and text are intentionally distinct from reference evidence.
    /// </summary>
    public sealed class RareGemDefinition
    {
        public RareGemDefinition(
            string rareGemId,
            int displayCaseIndex,
            string displayName,
            string flavorText,
            string bonusText,
            ChamberId chamber,
            int hostLayerIndex,
            ProgressionEffect effect)
        {
            RareGemId = rareGemId ?? string.Empty;
            DisplayCaseIndex = displayCaseIndex;
            DisplayName = displayName ?? string.Empty;
            FlavorText = flavorText ?? string.Empty;
            BonusText = bonusText ?? string.Empty;
            Chamber = chamber;
            HostLayerIndex = hostLayerIndex;
            Effect = effect;
        }

        public string RareGemId { get; }

        public int DisplayCaseIndex { get; }

        public string DisplayName { get; }

        public string FlavorText { get; }

        public string BonusText { get; }

        public ChamberId Chamber { get; }

        public int HostLayerIndex { get; }

        public ProgressionEffect Effect { get; }
    }
}
