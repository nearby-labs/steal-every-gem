#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.UI
{
    public readonly struct RareGemCaseSlotViewModel
    {
        public RareGemCaseSlotViewModel(
            int slotIndex,
            string rareGemId,
            string displayName,
            bool collected,
            string benefitText,
            string flavorText,
            Color32 accentColor,
            bool selected)
        {
            SlotIndex = slotIndex;
            RareGemId = rareGemId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Collected = collected;
            BenefitText = benefitText ?? string.Empty;
            FlavorText = flavorText ?? string.Empty;
            AccentColor = accentColor;
            Selected = selected;
        }

        public int SlotIndex { get; }

        public string RareGemId { get; }

        public string DisplayName { get; }

        public bool Collected { get; }

        public string BenefitText { get; }

        public string FlavorText { get; }

        public Color32 AccentColor { get; }

        public bool Selected { get; }
    }

    public readonly struct RareGemCaseSnapshot
    {
        public RareGemCaseSnapshot(RareGemCaseSlotViewModel[] slots, int selectedSlotIndex, int collectedCount, int totalCount, int stateVersion)
        {
            Slots = slots ?? Array.Empty<RareGemCaseSlotViewModel>();
            SelectedSlotIndex = selectedSlotIndex;
            CollectedCount = Math.Max(0, collectedCount);
            TotalCount = Math.Max(0, totalCount);
            StateVersion = stateVersion;
        }

        public RareGemCaseSlotViewModel[] Slots { get; }

        public int SelectedSlotIndex { get; }

        public int CollectedCount { get; }

        public int TotalCount { get; }

        public bool IsComplete => TotalCount > 0 && CollectedCount >= TotalCount;

        public int StateVersion { get; }

        public static RareGemCaseSnapshot Empty => new RareGemCaseSnapshot(Array.Empty<RareGemCaseSlotViewModel>(), -1, 0, 0, 0);
    }
}
