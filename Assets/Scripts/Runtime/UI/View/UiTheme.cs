#nullable enable

using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Original presentation tokens for the heist UI: dark glass, brass/gold accents, coral warnings, and readable
    /// cyan focus states. No reference bitmaps, glyphs, or layout assets are used.
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color32 Backdrop = new Color32(5, 12, 18, 218);
        public static readonly Color32 Panel = new Color32(12, 25, 34, 228);
        public static readonly Color32 PanelRaised = new Color32(20, 39, 51, 238);
        public static readonly Color32 PanelHighContrast = new Color32(0, 0, 0, 246);
        public static readonly Color32 TextPrimary = new Color32(244, 248, 244, 255);
        public static readonly Color32 TextMuted = new Color32(174, 194, 197, 255);
        public static readonly Color32 Brass = new Color32(226, 178, 72, 255);
        public static readonly Color32 BrassDark = new Color32(126, 91, 30, 255);
        public static readonly Color32 Focus = new Color32(72, 218, 220, 255);
        public static readonly Color32 Warning = new Color32(255, 98, 76, 255);
        public static readonly Color32 Success = new Color32(83, 215, 128, 255);
        public static readonly Color32 Locked = new Color32(82, 100, 116, 255);
        public static readonly Color32 Disabled = new Color32(70, 78, 82, 190);
        public static readonly Color32 Crosshair = new Color32(246, 248, 238, 235);
        public static readonly Color32 Transparent = new Color32(0, 0, 0, 0);

        private static Font? _defaultFont;

        public static Font DefaultFont
        {
            get
            {
                if (_defaultFont == null)
                {
                    _defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (_defaultFont == null)
                    {
                        _defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                    }
                }

                return _defaultFont!;
            }
        }

        public static Color32 PanelColor(bool highContrast)
        {
            return highContrast ? PanelHighContrast : Panel;
        }

        public static Color32 StateColor(bool available, bool attention, bool ownedOrComplete)
        {
            if (ownedOrComplete)
            {
                return Success;
            }

            if (attention)
            {
                return Focus;
            }

            return available ? Brass : Warning;
        }
    }
}
