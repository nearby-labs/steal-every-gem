#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Center-screen reticle plus context-sensitive input/verb prompt. The prompt includes dynamic keyboard/gamepad
    /// glyphs and a compact hold-progress bar whenever the interaction contract reports hold work.
    /// </summary>
    public sealed class InteractionPromptView : MonoBehaviour
    {
        private InteractionPromptStateService? _prompts;
        private InputGlyphService? _glyphs;
        private IUiSettingsService? _settings;
        private int _lastPromptVersion = -1;
        private int _lastSettingsVersion = -1;
        private UiControlScheme _lastScheme = UiControlScheme.Unknown;

        private RectTransform? _root;
        private Image? _crosshairHorizontal;
        private Image? _crosshairVertical;
        private RectTransform? _promptPanel;
        private Image? _promptPanelImage;
        private Text? _inputText;
        private Text? _verbText;
        private RectTransform? _progressFill;
        private Image? _progressFillImage;

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("Interaction Prompts", parent);

            RectTransform crosshair = UiFactory.CreateRect("Crosshair", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28.0f, 28.0f), Vector2.zero);
            _crosshairHorizontal = UiFactory.CreateImage("Horizontal", crosshair, UiTheme.Crosshair);
            _crosshairHorizontal.rectTransform.anchorMin = new Vector2(0.0f, 0.5f);
            _crosshairHorizontal.rectTransform.anchorMax = new Vector2(1.0f, 0.5f);
            _crosshairHorizontal.rectTransform.sizeDelta = new Vector2(0.0f, 2.0f);
            _crosshairHorizontal.rectTransform.anchoredPosition = Vector2.zero;
            _crosshairVertical = UiFactory.CreateImage("Vertical", crosshair, UiTheme.Crosshair);
            _crosshairVertical.rectTransform.anchorMin = new Vector2(0.5f, 0.0f);
            _crosshairVertical.rectTransform.anchorMax = new Vector2(0.5f, 1.0f);
            _crosshairVertical.rectTransform.sizeDelta = new Vector2(2.0f, 0.0f);
            _crosshairVertical.rectTransform.anchoredPosition = Vector2.zero;

            _promptPanel = UiFactory.CreateRect("Prompt", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.0f), new Vector2(380.0f, 52.0f), new Vector2(0.0f, -72.0f));
            _promptPanelImage = UiFactory.CreateImage("Background", _promptPanel, UiTheme.Panel);
            StretchFill(_promptPanelImage.rectTransform);

            _inputText = UiFactory.CreateText("Input", _promptPanel, string.Empty, 15, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            _inputText.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            _inputText.rectTransform.anchorMax = new Vector2(0.28f, 1.0f);
            _inputText.rectTransform.offsetMin = new Vector2(8.0f, 4.0f);
            _inputText.rectTransform.offsetMax = new Vector2(0.0f, -4.0f);

            _verbText = UiFactory.CreateText("Verb", _promptPanel, string.Empty, 18, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            _verbText.rectTransform.anchorMin = new Vector2(0.27f, 0.0f);
            _verbText.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            _verbText.rectTransform.offsetMin = new Vector2(4.0f, 4.0f);
            _verbText.rectTransform.offsetMax = new Vector2(-8.0f, -4.0f);

            RectTransform progressBack = UiFactory.CreateRect("Hold Progress", _promptPanel, new Vector2(0.5f, 0.0f), new Vector2(0.5f, 0.0f), new Vector2(0.5f, 1.0f), new Vector2(180.0f, 5.0f), new Vector2(0.0f, -3.0f));
            Image progressBackImage = UiFactory.CreateImage("Back", progressBack, new Color32(18, 26, 30, 255));
            StretchFill(progressBackImage.rectTransform);
            _progressFill = UiFactory.CreateRect("Fill", progressBack);
            _progressFill.anchorMin = new Vector2(0.0f, 0.0f);
            _progressFill.anchorMax = new Vector2(0.0f, 1.0f);
            _progressFill.offsetMin = Vector2.zero;
            _progressFill.offsetMax = Vector2.zero;
            _progressFillImage = _progressFill.gameObject.AddComponent<Image>();
            _progressFillImage.color = UiTheme.Focus;
            _progressFillImage.raycastTarget = false;
            gameObject.SetActive(false);
        }

        public void Bind(InteractionPromptStateService prompts, InputGlyphService glyphs, IUiSettingsService settings)
        {
            _prompts = prompts;
            _glyphs = glyphs;
            _settings = settings;
            _lastPromptVersion = -1;
            _lastSettingsVersion = -1;
            _lastScheme = UiControlScheme.Unknown;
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
            if (_prompts == null || _glyphs == null || _settings == null)
            {
                return;
            }

            UiControlScheme scheme = _glyphs.ActiveScheme;
            if (_prompts.StateVersion == _lastPromptVersion && _settings.Version == _lastSettingsVersion && scheme == _lastScheme)
            {
                return;
            }

            _lastPromptVersion = _prompts.StateVersion;
            _lastSettingsVersion = _settings.Version;
            _lastScheme = scheme;
            Apply(_prompts.CaptureSnapshot(), _settings.Current);
        }

        private void Apply(InteractionPromptSnapshot snapshot, UiSettingsSnapshot settings)
        {
            if (_promptPanel == null || _inputText == null || _verbText == null || _progressFill == null || _promptPanelImage == null ||
                _crosshairHorizontal == null || _crosshairVertical == null || _glyphs == null)
            {
                return;
            }

            bool hasPrompt = snapshot.Visible;
            _promptPanel.gameObject.SetActive(hasPrompt);
            Color crosshairColor = UiTheme.Crosshair;
            if (hasPrompt)
            {
                crosshairColor = snapshot.CanInteract ? UiTheme.Focus : UiTheme.Warning;
                UiInputGlyphStyle glyphStyle = settings.ShowInputGlyphs ? settings.InputGlyphStyle : UiInputGlyphStyle.TextOnly;
                _inputText.text = glyphStyle == UiInputGlyphStyle.TextOnly && snapshot.InputKind != PromptInputKind.Custom
                    ? _glyphs.GetGlyph(snapshot.InputKind, glyphStyle)
                    : snapshot.InputLabel;
                _verbText.text = !snapshot.CanInteract && !string.IsNullOrWhiteSpace(snapshot.ReasonLabel) ? snapshot.ReasonLabel : snapshot.ActionLabel;
                Color panel = UiTheme.PanelColor(settings.HighContrastHud);
                panel.a = snapshot.CanInteract ? panel.a : 0.94f;
                _promptPanelImage.color = panel;
            }

            _crosshairHorizontal.color = crosshairColor;
            _crosshairVertical.color = crosshairColor;

            bool showProgress = snapshot.IsHoldInteraction && snapshot.HoldProgress > 0.0f;
            _progressFill.parent.gameObject.SetActive(showProgress);
            if (showProgress)
            {
                float fill = Mathf.Clamp01(snapshot.HoldProgress);
                _progressFill.anchorMax = new Vector2(fill, 1.0f);
                _progressFill.offsetMin = Vector2.zero;
                _progressFill.offsetMax = Vector2.zero;
                if (_progressFillImage != null)
                {
                    _progressFillImage.color = snapshot.CanInteract ? UiTheme.Focus : UiTheme.Warning;
                }
            }
        }

        private static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
