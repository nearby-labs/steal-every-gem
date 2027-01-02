#nullable enable

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// 3×3 rare-gem collection case. Collected stones expose permanent buff copy; empty sockets still identify their
    /// collection goal, so the case works as both reward display and progression checklist.
    /// </summary>
    public sealed class RareGemCaseView : MonoBehaviour
    {
        private RareGemCaseStateService? _caseService;
        private InputGlyphService? _glyphs;
        private IUiSettingsService? _settings;
        private int _lastCaseVersion = -1;
        private int _lastSettingsVersion = -1;

        private RectTransform? _root;
        private Text? _completionText;
        private Text? _detailTitle;
        private Text? _detailBenefit;
        private Text? _detailFlavor;
        private Text? _detailState;
        private Text? _closeHintText;
        private RareSlot[] _slots = new RareSlot[0];

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("Rare Gem Case", parent);
            Image dim = UiFactory.CreateImage("Dim", _root, new Color(0.0f, 0.0f, 0.0f, 0.76f));
            StretchFill(dim.rectTransform);
            dim.raycastTarget = true;

            RectTransform panel = UiFactory.CreateRect("Panel", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(900.0f, 600.0f), Vector2.zero);
            Image panelImage = UiFactory.CreateImage("Panel", panel, UiTheme.PanelHighContrast);
            StretchFill(panelImage.rectTransform);

            Text title = UiFactory.CreateText("Title", panel, "RARE GEM CASE", 30, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            title.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            title.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            title.rectTransform.sizeDelta = new Vector2(0.0f, 62.0f);
            title.rectTransform.anchoredPosition = new Vector2(0.0f, -8.0f);

            _completionText = UiFactory.CreateText("Completion", panel, "0 / 9", 16, UiTheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
            _completionText.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            _completionText.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            _completionText.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            _completionText.rectTransform.sizeDelta = new Vector2(0.0f, 28.0f);
            _completionText.rectTransform.anchoredPosition = new Vector2(0.0f, -70.0f);

            RectTransform gridHost = UiFactory.CreateRect("Grid", panel, new Vector2(0.0f, 0.5f), new Vector2(0.0f, 0.5f), new Vector2(0.0f, 0.5f), new Vector2(440.0f, 430.0f), new Vector2(34.0f, -16.0f));
            GridLayoutGroup grid = gridHost.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(132.0f, 132.0f);
            grid.spacing = new Vector2(12.0f, 12.0f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;
            _slots = new RareSlot[9];
            for (int i = 0; i < 9; i++)
            {
                _slots[i] = CreateSlot(gridHost, i);
            }

            BuildDetail(panel);
            gameObject.SetActive(false);
        }

        public void Bind(RareGemCaseStateService caseService, InputGlyphService glyphs, IUiSettingsService settings)
        {
            _caseService = caseService;
            _glyphs = glyphs;
            _settings = settings;
            _lastCaseVersion = -1;
            _lastSettingsVersion = -1;
        }

        public void SetOpen(bool open)
        {
            if (_root != null)
            {
                _root.gameObject.SetActive(open);
            }

            if (open)
            {
                _lastCaseVersion = -1;
            }
        }

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        private void Update()
        {
            if (_caseService == null || _settings == null || !IsOpen)
            {
                return;
            }

            if (_caseService.StateVersion == _lastCaseVersion && _settings.Version == _lastSettingsVersion)
            {
                return;
            }

            _lastCaseVersion = _caseService.StateVersion;
            _lastSettingsVersion = _settings.Version;
            Apply(_caseService.CaptureSnapshot(), _settings.Current);
        }

        private void Apply(RareGemCaseSnapshot snapshot, UiSettingsSnapshot settings)
        {
            if (_completionText == null)
            {
                return;
            }

            _completionText.text = snapshot.CollectedCount + " / " + snapshot.TotalCount + (snapshot.IsComplete ? " COMPLETE" : string.Empty);
            _completionText.color = snapshot.IsComplete ? UiTheme.Success : UiTheme.TextMuted;
            for (int i = 0; i < _slots.Length; i++)
            {
                bool visible = i < snapshot.Slots.Length;
                _slots[i].Root.gameObject.SetActive(visible);
                if (!visible)
                {
                    continue;
                }

                ApplySlot(_slots[i], snapshot.Slots[i]);
            }

            ApplyDetail(snapshot);
            ConfigureNavigation(snapshot.Slots.Length);
            if (_closeHintText != null)
            {
                string cancel = _glyphs != null ? _glyphs.GetGlyph(PromptInputKind.Cancel, settings.ShowInputGlyphs ? settings.InputGlyphStyle : UiInputGlyphStyle.TextOnly) : "ESC";
                _closeHintText.text = cancel + " CLOSE";
            }
        }

        private void ApplySlot(RareSlot slot, RareGemCaseSlotViewModel model)
        {
            slot.Border.color = model.Selected ? UiTheme.Focus : model.Collected ? model.AccentColor : new Color32(52, 65, 70, 255);
            slot.Background.color = model.Collected ? WithAlpha(model.AccentColor, 74) : new Color32(13, 19, 23, 245);
            slot.Name.text = model.DisplayName;
            slot.Name.color = model.Collected ? UiTheme.TextPrimary : UiTheme.TextMuted;
            slot.State.text = model.Collected ? "RECOVERED" : "EMPTY SOCKET";
            slot.State.color = model.Collected ? UiTheme.Success : UiTheme.TextMuted;
            slot.Glyph.text = model.Collected ? IconAbbreviation(model.DisplayName) : "?";
            slot.Glyph.color = model.Collected ? model.AccentColor : UiTheme.Locked;
        }

        private void ApplyDetail(RareGemCaseSnapshot snapshot)
        {
            if (_detailTitle == null || _detailBenefit == null || _detailFlavor == null || _detailState == null)
            {
                return;
            }

            if (snapshot.SelectedSlotIndex < 0 || snapshot.SelectedSlotIndex >= snapshot.Slots.Length)
            {
                _detailTitle.text = "NO SOCKET SELECTED";
                _detailBenefit.text = string.Empty;
                _detailFlavor.text = string.Empty;
                _detailState.text = string.Empty;
                return;
            }

            RareGemCaseSlotViewModel model = snapshot.Slots[snapshot.SelectedSlotIndex];
            _detailTitle.text = model.DisplayName;
            _detailState.text = model.Collected ? "PERMANENT BONUS ACTIVE" : "COLLECTION GOAL";
            _detailState.color = model.Collected ? UiTheme.Success : UiTheme.Brass;
            _detailBenefit.text = model.Collected
                ? string.IsNullOrWhiteSpace(model.BenefitText) ? "Benefit detail requires progression presentation data." : model.BenefitText
                : "Recover this rare stone to activate its permanent bonus.";
            _detailFlavor.text = string.IsNullOrWhiteSpace(model.FlavorText) ? string.Empty : model.FlavorText;
        }

        private RareSlot CreateSlot(Transform parent, int index)
        {
            RectTransform root = UiFactory.CreateRect("Socket " + index, parent);
            Image border = UiFactory.CreateImage("Border", root, UiTheme.Locked);
            StretchFill(border.rectTransform);
            RectTransform inner = UiFactory.CreateRect("Inner", root);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = new Vector2(3.0f, 3.0f);
            inner.offsetMax = new Vector2(-3.0f, -3.0f);
            Image background = inner.gameObject.AddComponent<Image>();
            background.color = UiTheme.PanelRaised;
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            int captured = index;
            button.onClick.AddListener(() => _caseService?.SelectSlot(captured));

            Text glyph = UiFactory.CreateText("Glyph", inner, "?", 36, UiTheme.Locked, TextAnchor.MiddleCenter, FontStyle.Bold);
            glyph.rectTransform.anchorMin = new Vector2(0.0f, 0.34f);
            glyph.rectTransform.anchorMax = new Vector2(1.0f, 0.86f);
            glyph.rectTransform.offsetMin = Vector2.zero;
            glyph.rectTransform.offsetMax = Vector2.zero;
            Text name = UiFactory.CreateText("Name", inner, string.Empty, 12, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            name.rectTransform.anchorMin = new Vector2(0.0f, 0.15f);
            name.rectTransform.anchorMax = new Vector2(1.0f, 0.36f);
            name.rectTransform.offsetMin = new Vector2(4.0f, 0.0f);
            name.rectTransform.offsetMax = new Vector2(-4.0f, 0.0f);
            Text state = UiFactory.CreateText("State", inner, string.Empty, 9, UiTheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
            state.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            state.rectTransform.anchorMax = new Vector2(1.0f, 0.17f);
            state.rectTransform.offsetMin = Vector2.zero;
            state.rectTransform.offsetMax = Vector2.zero;
            return new RareSlot(root, border, background, button, glyph, name, state);
        }

        private void BuildDetail(RectTransform panel)
        {
            RectTransform detail = UiFactory.CreateRect("Detail", panel, new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(344.0f, 430.0f), new Vector2(-34.0f, -16.0f));
            Image image = UiFactory.CreateImage("Panel", detail, new Color32(17, 28, 35, 245));
            StretchFill(image.rectTransform);
            _detailTitle = UiFactory.CreateText("Title", detail, string.Empty, 25, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_detailTitle, 0.78f, 0.93f, 18.0f);
            _detailState = UiFactory.CreateText("State", detail, string.Empty, 14, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_detailState, 0.69f, 0.79f, 18.0f);
            _detailBenefit = UiFactory.CreateText("Benefit", detail, string.Empty, 18, UiTheme.TextPrimary, TextAnchor.UpperCenter);
            _detailBenefit.horizontalOverflow = HorizontalWrapMode.Wrap;
            AnchorText(_detailBenefit, 0.42f, 0.70f, 24.0f);
            _detailFlavor = UiFactory.CreateText("Flavor", detail, string.Empty, 14, UiTheme.TextMuted, TextAnchor.UpperCenter);
            _detailFlavor.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detailFlavor.fontStyle = FontStyle.Italic;
            AnchorText(_detailFlavor, 0.15f, 0.43f, 24.0f);
            _closeHintText = UiFactory.CreateText("Close Hint", detail, string.Empty, 12, UiTheme.TextMuted, TextAnchor.MiddleCenter);
            AnchorText(_closeHintText, 0.02f, 0.10f, 18.0f);
        }

        private void ConfigureNavigation(int count)
        {
            var selectables = new Selectable[Mathf.Min(count, _slots.Length)];
            for (int i = 0; i < selectables.Length; i++)
            {
                selectables[i] = _slots[i].Button;
            }

            UiFactory.ConfigureGridNavigation(selectables, 3);
            if (selectables.Length > 0 && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            {
                EventSystem.current.SetSelectedGameObject(selectables[0].gameObject);
            }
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

            return (words[0].Substring(0, 1) + words[1].Substring(0, 1)).ToUpperInvariant();
        }

        private static Color WithAlpha(Color32 color, byte alpha)
        {
            return new Color(color.r / 255.0f, color.g / 255.0f, color.b / 255.0f, alpha / 255.0f);
        }

        private static void AnchorText(Text text, float yMin, float yMax, float inset)
        {
            text.rectTransform.anchorMin = new Vector2(0.0f, yMin);
            text.rectTransform.anchorMax = new Vector2(1.0f, yMax);
            text.rectTransform.offsetMin = new Vector2(inset, 0.0f);
            text.rectTransform.offsetMax = new Vector2(-inset, 0.0f);
        }

        private static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private sealed class RareSlot
        {
            public RareSlot(RectTransform root, Image border, Image background, Button button, Text glyph, Text name, Text state)
            {
                Root = root;
                Border = border;
                Background = background;
                Button = button;
                Glyph = glyph;
                Name = name;
                State = state;
            }

            public RectTransform Root { get; }

            public Image Border { get; }

            public Image Background { get; }

            public Button Button { get; }

            public Text Glyph { get; }

            public Text Name { get; }

            public Text State { get; }
        }
    }
}
