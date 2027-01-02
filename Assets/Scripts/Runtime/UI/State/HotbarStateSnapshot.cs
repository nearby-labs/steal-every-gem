#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.UI
{
    public readonly struct HotbarSlotViewModel
    {
        public HotbarSlotViewModel(
            int slotIndex,
            ToolId tool,
            string displayName,
            string keyLabel,
            bool visible,
            bool unlocked,
            bool active,
            bool attention,
            bool interactable,
            long costCents = 0L,
            bool canAfford = false)
        {
            SlotIndex = slotIndex;
            Tool = tool;
            DisplayName = displayName ?? string.Empty;
            KeyLabel = keyLabel ?? string.Empty;
            Visible = visible;
            Unlocked = unlocked;
            Active = active;
            Attention = attention;
            Interactable = interactable;
            CostCents = costCents;
            CanAfford = canAfford;
        }

        public int SlotIndex { get; }

        public ToolId Tool { get; }

        public string DisplayName { get; }

        public string KeyLabel { get; }

        public bool Visible { get; }

        public bool Unlocked { get; }

        public bool Active { get; }

        public bool Attention { get; }

        public bool Interactable { get; }

        public long CostCents { get; }

        public bool CanAfford { get; }
    }

    public readonly struct HotbarStateSnapshot
    {
        public HotbarStateSnapshot(HotbarSlotViewModel[] slots, ToolId activeTool, string activeToolLabel, bool activeToolLabelVisible, int stateVersion)
        {
            Slots = slots ?? Array.Empty<HotbarSlotViewModel>();
            ActiveTool = activeTool;
            ActiveToolLabel = activeToolLabel ?? string.Empty;
            ActiveToolLabelVisible = activeToolLabelVisible;
            StateVersion = stateVersion;
        }

        public HotbarSlotViewModel[] Slots { get; }

        public ToolId ActiveTool { get; }

        public string ActiveToolLabel { get; }

        public bool ActiveToolLabelVisible { get; }

        public int StateVersion { get; }

        public static HotbarStateSnapshot Empty => new HotbarStateSnapshot(Array.Empty<HotbarSlotViewModel>(), ToolId.None, string.Empty, false, 0);
    }
}
