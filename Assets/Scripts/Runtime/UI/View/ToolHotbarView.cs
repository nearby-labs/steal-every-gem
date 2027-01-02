#nullable enable

using StealEveryGem.Core.Contracts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Nine-slot tool hotbar with explicit state separation: locked, unaffordable, affordable, owned, active, and
    /// attention. Slot numbers adapt to text-only accessibility mode while clicks still route through the toolbelt contract.
    /// </summary>
    public sealed class ToolHotbarView : MonoBehaviour
    {
        private ToolHotbarStateService? _hotbar;
        private InputGlyphService? _glyphs;
        private UiFormattingService? _formatting;
        private IUiSettingsService? _settings;
        private int _lastHotbarVersion = -1;
        private int _lastSettingsVersion = -1;

        private RectTransform? _root;
        private HotbarSlot[] _slots = new HotbarSlot[0];

        public void Build(Transform parent)
        {
            _root = UiFactory.CreateRect("Tool Hotbar", parent, new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.0f), new Vector2(506.0f, 82.0f), new Vector2(18.0f, 18.0f));
            UiFactory.AddHorizontalLayout(_root.gameObject, 6.0f, TextAnchor.MiddleLeft);
            _slots = new HotbarSlot[9];
            var selectables = new Selectable[9];
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = CreateSlot(_root, i);
                selectables[i] = _slots[i].Button;
            }

            UiFactory.ConfigureGridNavigation(selectables, 9);
            gameObject.SetActive(false);
        }

        public void Bind(ToolHotbarStateService hotbar, InputGlyphService glyphs, UiFormattingService formatting, IUiSettingsService settings)
        {
            _hotbar = hotbar;
            _glyphs = glyphs;
            _formatting = formatting;
            _settings = settings;
            _lastHotbarVersion = -1;
            _lastSettingsVersion = -1;
        }

        public void SetGameplayVisible(bool visible)
        {
            if (_root != null)
            {
                _root.gameObject.SetActive(visible);
            }
        }

        private void Update()
        {
            if (_hotbar == null || _settings == null || _formatting == null)
            {
                return;
            }

            if (_hotbar.StateVersion == _lastHotbarVersion && _settings.Version == _lastSettingsVersion)
            {
                return;
            }

            _lastHotbarVersion = _hotbar.StateVersion;
            _lastSettingsVersion = _settings.Version;
            Apply(_hotbar.CaptureSnapshot(), _settings.Current);
        }

        private void Apply(HotbarStateSnapshot snapshot, UiSettingsSnapshot settings)
        {
            if (_formatting == null)
            {
                return;
            }

            for (int i = 0; i < _slots.Length && i < snapshot.Slots.Length; i++)
            {
                HotbarSlotViewModel model = snapshot.Slots[i];
                HotbarSlot slot = _slots[i];
                slot.Number.text = settings.ShowInputGlyphs ? model.KeyLabel : (i + 1).ToString();
                slot.Name.text = IconAbbreviation(model.DisplayName);
                slot.Name.color = model.Unlocked ? UiTheme.TextPrimary : UiTheme.TextMuted;
                slot.Cost.text = model.Unlocked || model.CostCents <= 0L ? string.Empty : _formatting.FormatDollarCents(model.CostCents, settings.NumberFormat);
                slot.Cost.gameObject.SetActive(!string.IsNullOrEmpty(slot.Cost.text));
                slot.Button.interactable = model.Unlocked;

                Color baseColor;
                if (model.Active)
                {
                    baseColor = new Color(0.09f, 0.38f, 0.40f, 0.96f);
                }
                else if (!model.Unlocked && model.CanAfford)
                {
                    baseColor = new Color(0.28f, 0.20f, 0.07f, 0.94f);
                }
                else if (!model.Unlocked)
                {
                    baseColor = new Color(0.10f, 0.13f, 0.15f, 0.88f);
                }
                else
                {
                    baseColor = UiTheme.PanelRaised;
                }

                slot.Background.color = settings.HighContrastHud && baseColor.a < 1.0f ? new Color(baseColor.r, baseColor.g, baseColor.b, 1.0f) : baseColor;
                slot.Border.color = model.Attention ? UiTheme.Focus : model.Active ? UiTheme.Brass : new Color32(38, 58, 66, 255);
                slot.Locked.text = model.Unlocked ? string.Empty : "LOCK";
                slot.Locked.color = model.CanAfford ? UiTheme.Brass : UiTheme.TextMuted;
            }
        }

        private HotbarSlot CreateSlot(RectTransform parent, int index)
        {
            RectTransform root = UiFactory.CreateRect("Slot " + (index + 1), parent);
            UiFactory.AddLayoutElement(root.gameObject, 50.0f, 72.0f);
            Image border = UiFactory.CreateImage("Border", root, new Color32(38, 58, 66, 255));
            StretchFill(border.rectTransform);
            RectTransform inner = UiFactory.CreateRect("Inner", root);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = new Vector2(2.0f, 2.0f);
            inner.offsetMax = new Vector2(-2.0f, -2.0f);
            Image background = inner.gameObject.AddComponent<Image>();
            background.color = UiTheme.PanelRaised;
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            int captured = index;
            button.onClick.AddListener(() =>
            {
                if (_hotbar != null)
                {
                    _hotbar.TrySelectSlot(captured);
                }

                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
            });

            Text number = UiFactory.CreateText("Number", inner, (index + 1).ToString(), 12, UiTheme.Brass, TextAnchor.UpperLeft, FontStyle.Bold);
            number.rectTransform.anchorMin = new Vector2(0.0f, 0.72f);
            number.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            number.rectTransform.offsetMin = new Vector2(5.0f, 0.0f);
            number.rectTransform.offsetMax = new Vector2(-3.0f, -1.0f);

            Text name = UiFactory.CreateText("Glyph", inner, string.Empty, 20, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            name.rectTransform.anchorMin = new Vector2(0.0f, 0.22f);
            name.rectTransform.anchorMax = new Vector2(1.0f, 0.76f);
            name.rectTransform.offsetMin = Vector2.zero;
            name.rectTransform.offsetMax = Vector2.zero;

            Text locked = UiFactory.CreateText("Locked", inner, string.Empty, 9, UiTheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
            locked.rectTransform.anchorMin = new Vector2(0.0f, 0.18f);
            locked.rectTransform.anchorMax = new Vector2(1.0f, 0.36f);
            locked.rectTransform.offsetMin = Vector2.zero;
            locked.rectTransform.offsetMax = Vector2.zero;

            Text cost = UiFactory.CreateText("Cost", inner, string.Empty, 10, UiTheme.Brass, TextAnchor.MiddleCenter);
            cost.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            cost.rectTransform.anchorMax = new Vector2(1.0f, 0.20f);
            cost.rectTransform.offsetMin = Vector2.zero;
            cost.rectTransform.offsetMax = Vector2.zero;
            return new HotbarSlot(border, background, button, number, name, locked, cost);
        }

        private static string IconAbbreviation(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                return "?";
            }

            string[] words = displayName.Split(' ');
            if (words.Length == 1)
            {
                return words[0].Length <= 2 ? words[0].ToUpperInvariant() : words[0].Substring(0, 2).ToUpperInvariant();
            }

            string first = words[0].Length > 0 ? words[0].Substring(0, 1) : string.Empty;
            string second = words[1].Length > 0 ? words[1].Substring(0, 1) : string.Empty;
            return (first + second).ToUpperInvariant();
        }

        private static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private sealed class HotbarSlot
        {
            public HotbarSlot(Image border, Image background, Button button, Text number, Text name, Text locked, Text cost)
            {
                Border = border;
                Background = background;
                Button = button;
                Number = number;
                Name = name;
                Locked = locked;
                Cost = cost;
            }

            public Image Border { get; }

            public Image Background { get; }

            public Button Button { get; }

            public Text Number { get; }

            public Text Name { get; }

            public Text Locked { get; }

            public Text Cost { get; }
        }
    }
}
