#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Fully functional settings/accessibility panel. Every control writes directly to UiSettingsService immediately;
    /// unavailable platform features are omitted rather than presented as dead controls.
    /// </summary>
    public sealed class UiSettingsPanelView : MonoBehaviour
    {
        private readonly List<IRefreshableRow> _rows = new List<IRefreshableRow>(32);
        private IUiSettingsService? _settings;
        private int _lastVersion = -1;
        private RectTransform? _root;
        private RectTransform? _content;
        private Button? _backButton;

        public event Action? BackRequested;

        public void Build(Transform parent)
        {
            _root = UiFactory.CreateRect("Settings Panel", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(780.0f, 590.0f), Vector2.zero);
            Image panel = UiFactory.CreateImage("Panel", _root, UiTheme.PanelHighContrast);
            StretchFill(panel.rectTransform);

            Text title = UiFactory.CreateText("Title", _root, "SETTINGS & ACCESS", 28, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            title.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            title.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            title.rectTransform.sizeDelta = new Vector2(0.0f, 54.0f);
            title.rectTransform.anchoredPosition = Vector2.zero;

            RectTransform viewport = UiFactory.CreateRect("Viewport", _root);
            viewport.anchorMin = new Vector2(0.0f, 0.0f);
            viewport.anchorMax = new Vector2(1.0f, 1.0f);
            viewport.offsetMin = new Vector2(18.0f, 62.0f);
            viewport.offsetMax = new Vector2(-18.0f, -60.0f);
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color32(0, 0, 0, 30);
            viewportImage.raycastTarget = true;
            Mask mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28.0f;

            _content = UiFactory.CreateRect("Content", viewport);
            _content.anchorMin = new Vector2(0.0f, 1.0f);
            _content.anchorMax = new Vector2(1.0f, 1.0f);
            _content.pivot = new Vector2(0.5f, 1.0f);
            _content.offsetMin = new Vector2(0.0f, 0.0f);
            _content.offsetMax = new Vector2(0.0f, 0.0f);
            VerticalLayoutGroup layout = UiFactory.AddVerticalLayout(_content.gameObject, 7.0f, TextAnchor.UpperCenter);
            layout.padding = new RectOffset(8, 8, 8, 8);
            ContentSizeFitter fitter = _content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = _content;
            scroll.viewport = viewport;

            _backButton = UiFactory.CreateButton("Back", _root, "BACK", 18);
            RectTransform backRect = (RectTransform)_backButton.transform;
            backRect.anchorMin = new Vector2(0.0f, 0.0f);
            backRect.anchorMax = new Vector2(0.0f, 0.0f);
            backRect.pivot = new Vector2(0.0f, 0.0f);
            backRect.sizeDelta = new Vector2(150.0f, 42.0f);
            backRect.anchoredPosition = new Vector2(18.0f, 12.0f);
            _backButton.onClick.AddListener(() => BackRequested?.Invoke());
            gameObject.SetActive(false);
        }

        public void Bind(IUiSettingsService settings)
        {
            _settings = settings;
            _lastVersion = -1;
            if (_content != null && _rows.Count == 0)
            {
                BuildRows(_content);
            }
        }

        public Selectable? FirstSelectable => _backButton;

        private void Update()
        {
            if (_settings == null || _settings.Version == _lastVersion)
            {
                return;
            }

            _lastVersion = _settings.Version;
            UiSettingsSnapshot snapshot = _settings.Current;
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].Refresh(snapshot);
            }
        }

        private void BuildRows(RectTransform parent)
        {
            if (_settings == null)
            {
                return;
            }

            AddHeader(parent, "READABILITY");
            AddSlider(parent, "UI scale", 0.80f, 1.30f, s => s.UiScale, (s, v) => s.UiScale = v, v => Mathf.RoundToInt(v * 100.0f) + "%");
            AddToggle(parent, "High-contrast HUD", s => s.HighContrastHud, (s, v) => s.HighContrastHud = v);
            AddToggle(parent, "Colorblind-safe palette", s => s.ColorblindSafePalette, (s, v) => s.ColorblindSafePalette = v);
            AddToggle(parent, "Show input glyphs", s => s.ShowInputGlyphs, (s, v) => s.ShowInputGlyphs = v);
            AddEnumCycle(parent, "Number format", s => s.NumberFormat, (s, v) => s.NumberFormat = v);
            AddEnumCycle(parent, "Tutorial verbosity", s => s.TutorialVerbosity, (s, v) => s.TutorialVerbosity = v);
            AddSlider(parent, "Subtitle scale", 0.80f, 1.40f, s => s.SubtitleScale, (s, v) => s.SubtitleScale = v, v => Mathf.RoundToInt(v * 100.0f) + "%");

            AddHeader(parent, "MOTION & EFFECTS");
            AddToggle(parent, "Reduced motion", s => s.ReducedMotion, (s, v) => s.ReducedMotion = v);
            AddToggle(parent, "Reduced flashing", s => s.ReducedFlashing, (s, v) => s.ReducedFlashing = v);
            AddToggle(parent, "Reduced particles", s => s.ReducedParticles, (s, v) => s.ReducedParticles = v);
            AddToggle(parent, "Head bob", s => s.HeadBob, (s, v) => s.HeadBob = v);
            AddToggle(parent, "Screen shake", s => s.ScreenShake, (s, v) => s.ScreenShake = v);
            AddSlider(parent, "Shake intensity", 0.0f, 1.0f, s => s.ScreenShakeIntensity, (s, v) => s.ScreenShakeIntensity = v, Percent);
            AddToggle(parent, "Auto-pause on focus loss", s => s.AutoPauseOnFocusLoss, (s, v) => s.AutoPauseOnFocusLoss = v);

            AddHeader(parent, "CONTROLS");
            AddSlider(parent, "Mouse sensitivity", 0.20f, 3.0f, s => s.MouseSensitivity, (s, v) => s.MouseSensitivity = v, v => v.ToString("0.00"));
            AddToggle(parent, "Invert Y axis", s => s.InvertLookY, (s, v) => s.InvertLookY = v);
            AddSlider(parent, "Field of view", 55.0f, 110.0f, s => s.FieldOfView, (s, v) => s.FieldOfView = v, v => Mathf.RoundToInt(v) + "°");
            AddEnumCycle(parent, "Use mode", s => s.UseMode, (s, v) => s.UseMode = v);
            AddEnumCycle(parent, "Interaction outlines", s => s.OutlineMode, (s, v) => s.OutlineMode = v);
            AddEnumCycle(parent, "Glyph style", s => s.InputGlyphStyle, (s, v) => s.InputGlyphStyle = v);

            AddHeader(parent, "AUDIO");
            AddSlider(parent, "Master volume", 0.0f, 1.0f, s => s.MasterVolume, (s, v) => s.MasterVolume = v, Percent);
            AddSlider(parent, "Music volume", 0.0f, 1.0f, s => s.MusicVolume, (s, v) => s.MusicVolume = v, Percent);
            AddSlider(parent, "Effects volume", 0.0f, 1.0f, s => s.EffectsVolume, (s, v) => s.EffectsVolume = v, Percent);
            AddSlider(parent, "UI volume", 0.0f, 1.0f, s => s.UiVolume, (s, v) => s.UiVolume = v, Percent);

            AddHeader(parent, "PERFORMANCE");
            AddToggle(parent, "Low-spec mode", s => s.LowSpecMode, (s, v) => s.LowSpecMode = v);
            AddSlider(parent, "Render scale", 0.50f, 1.00f, s => s.RenderScale, (s, v) => s.RenderScale = v, Percent);
        }

        private void AddHeader(Transform parent, string title)
        {
            RectTransform row = UiFactory.CreateRect("Header " + title, parent);
            UiFactory.AddLayoutElement(row.gameObject, -1.0f, 34.0f);
            Text label = UiFactory.CreateText("Label", row, title, 15, UiTheme.Focus, TextAnchor.MiddleLeft, FontStyle.Bold);
            StretchFill(label.rectTransform);
        }

        private void AddSlider(Transform parent, string label, float min, float max, Func<UiSettingsSnapshot, float> getter, Action<UiSettingsSnapshot, float> setter, Func<float, string> formatter)
        {
            var row = new SliderRow(parent, label, min, max, getter, setter, formatter, MutateSettings);
            _rows.Add(row);
        }

        private void AddToggle(Transform parent, string label, Func<UiSettingsSnapshot, bool> getter, Action<UiSettingsSnapshot, bool> setter)
        {
            var row = new ToggleRow(parent, label, getter, setter, MutateSettings);
            _rows.Add(row);
        }

        private void AddEnumCycle<TEnum>(Transform parent, string label, Func<UiSettingsSnapshot, TEnum> getter, Action<UiSettingsSnapshot, TEnum> setter) where TEnum : struct
        {
            var row = new EnumCycleRow<TEnum>(parent, label, getter, setter, MutateSettings);
            _rows.Add(row);
        }

        private void MutateSettings(Action<UiSettingsSnapshot> mutate)
        {
            if (_settings == null)
            {
                return;
            }

            _settings.Update(mutate);
            _lastVersion = -1;
        }

        private static string Percent(float value)
        {
            return Mathf.RoundToInt(value * 100.0f) + "%";
        }

        private static RectTransform CreateRowRoot(Transform parent, string name, float height)
        {
            RectTransform row = UiFactory.CreateRect(name, parent);
            UiFactory.AddLayoutElement(row.gameObject, -1.0f, height);
            Image background = UiFactory.CreateImage("Background", row, new Color32(14, 27, 34, 220));
            StretchFill(background.rectTransform);
            return row;
        }

        private static Text CreateRowLabel(RectTransform row, string label)
        {
            Text text = UiFactory.CreateText("Label", row, label, 15, UiTheme.TextPrimary, TextAnchor.MiddleLeft);
            text.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            text.rectTransform.anchorMax = new Vector2(0.48f, 1.0f);
            text.rectTransform.offsetMin = new Vector2(12.0f, 0.0f);
            text.rectTransform.offsetMax = Vector2.zero;
            return text;
        }

        private static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private interface IRefreshableRow
        {
            void Refresh(UiSettingsSnapshot snapshot);
        }

        private sealed class SliderRow : IRefreshableRow
        {
            private readonly Slider _slider;
            private readonly Text _value;
            private readonly Func<UiSettingsSnapshot, float> _getter;
            private readonly Action<UiSettingsSnapshot, float> _setter;
            private readonly Func<float, string> _formatter;
            private bool _suppress;

            public SliderRow(Transform parent, string label, float min, float max, Func<UiSettingsSnapshot, float> getter, Action<UiSettingsSnapshot, float> setter, Func<float, string> formatter, Action<Action<UiSettingsSnapshot>> mutate)
            {
                _getter = getter;
                _setter = setter;
                _formatter = formatter;
                RectTransform root = CreateRowRoot(parent, "Slider " + label, 46.0f);
                CreateRowLabel(root, label);
                RectTransform control = UiFactory.CreateRect("Control", root);
                control.anchorMin = new Vector2(0.50f, 0.0f);
                control.anchorMax = new Vector2(0.82f, 1.0f);
                control.offsetMin = Vector2.zero;
                control.offsetMax = Vector2.zero;
                _slider = control.gameObject.AddComponent<Slider>();
                _slider.minValue = min;
                _slider.maxValue = max;
                _slider.wholeNumbers = false;

                Image back = UiFactory.CreateImage("Back", control, new Color32(30, 42, 48, 255));
                back.rectTransform.anchorMin = new Vector2(0.0f, 0.45f);
                back.rectTransform.anchorMax = new Vector2(1.0f, 0.55f);
                back.rectTransform.offsetMin = Vector2.zero;
                back.rectTransform.offsetMax = Vector2.zero;
                RectTransform fill = UiFactory.CreateRect("Fill", control);
                fill.anchorMin = new Vector2(0.0f, 0.45f);
                fill.anchorMax = new Vector2(0.5f, 0.55f);
                fill.offsetMin = Vector2.zero;
                fill.offsetMax = Vector2.zero;
                Image fillImage = fill.gameObject.AddComponent<Image>();
                fillImage.color = UiTheme.Focus;
                RectTransform handle = UiFactory.CreateRect("Handle", control);
                handle.sizeDelta = new Vector2(18.0f, 26.0f);
                Image handleImage = handle.gameObject.AddComponent<Image>();
                handleImage.color = UiTheme.Brass;
                _slider.fillRect = fill;
                _slider.handleRect = handle;
                _slider.targetGraphic = handleImage;
                _slider.direction = Slider.Direction.LeftToRight;
                _slider.onValueChanged.AddListener(value =>
                {
                    if (_suppress)
                    {
                        return;
                    }

                    _value.text = _formatter(value);
                    mutate(snapshot => _setter(snapshot, value));
                });

                _value = UiFactory.CreateText("Value", root, string.Empty, 14, UiTheme.Brass, TextAnchor.MiddleRight, FontStyle.Bold);
                _value.rectTransform.anchorMin = new Vector2(0.82f, 0.0f);
                _value.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
                _value.rectTransform.offsetMin = Vector2.zero;
                _value.rectTransform.offsetMax = new Vector2(-12.0f, 0.0f);
            }

            public void Refresh(UiSettingsSnapshot snapshot)
            {
                float value = _getter(snapshot);
                _suppress = true;
                _slider.SetValueWithoutNotify(value);
                _suppress = false;
                _value.text = _formatter(value);
            }
        }

        private sealed class ToggleRow : IRefreshableRow
        {
            private readonly Toggle _toggle;
            private readonly Image _check;
            private readonly Func<UiSettingsSnapshot, bool> _getter;
            private bool _suppress;

            public ToggleRow(Transform parent, string label, Func<UiSettingsSnapshot, bool> getter, Action<UiSettingsSnapshot, bool> setter, Action<Action<UiSettingsSnapshot>> mutate)
            {
                _getter = getter;
                RectTransform root = CreateRowRoot(parent, "Toggle " + label, 42.0f);
                CreateRowLabel(root, label);
                RectTransform box = UiFactory.CreateRect("Box", root, new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(30.0f, 30.0f), new Vector2(-28.0f, 0.0f));
                Image boxImage = box.gameObject.AddComponent<Image>();
                boxImage.color = UiTheme.PanelRaised;
                _check = UiFactory.CreateImage("Check", box, UiTheme.Focus);
                _check.rectTransform.anchorMin = Vector2.zero;
                _check.rectTransform.anchorMax = Vector2.one;
                _check.rectTransform.offsetMin = new Vector2(5.0f, 5.0f);
                _check.rectTransform.offsetMax = new Vector2(-5.0f, -5.0f);
                _toggle = root.gameObject.AddComponent<Toggle>();
                _toggle.targetGraphic = boxImage;
                _toggle.graphic = _check;
                _toggle.onValueChanged.AddListener(value =>
                {
                    if (!_suppress)
                    {
                        mutate(snapshot => setter(snapshot, value));
                    }
                });
            }

            public void Refresh(UiSettingsSnapshot snapshot)
            {
                bool value = _getter(snapshot);
                _suppress = true;
                _toggle.SetIsOnWithoutNotify(value);
                _suppress = false;
                _check.enabled = value;
            }
        }

        private sealed class EnumCycleRow<TEnum> : IRefreshableRow where TEnum : struct
        {
            private readonly Text _value;
            private readonly Func<UiSettingsSnapshot, TEnum> _getter;
            private TEnum _currentValue;

            public EnumCycleRow(Transform parent, string label, Func<UiSettingsSnapshot, TEnum> getter, Action<UiSettingsSnapshot, TEnum> setter, Action<Action<UiSettingsSnapshot>> mutate)
            {
                _getter = getter;
                RectTransform root = CreateRowRoot(parent, "Cycle " + label, 42.0f);
                CreateRowLabel(root, label);
                Button button = UiFactory.CreateButton("Cycle", root, string.Empty, 14);
                RectTransform buttonRect = (RectTransform)button.transform;
                buttonRect.anchorMin = new Vector2(0.58f, 0.0f);
                buttonRect.anchorMax = new Vector2(1.0f, 1.0f);
                buttonRect.offsetMin = Vector2.zero;
                buttonRect.offsetMax = new Vector2(-12.0f, -5.0f);
                buttonRect.offsetMin = new Vector2(0.0f, 5.0f);
                Text labelText = button.GetComponentInChildren<Text>();
                _value = labelText;
                button.onClick.AddListener(() =>
                {
                    TEnum next = NextEnum(_currentValue);
                    mutate(snapshot => setter(snapshot, next));
                });
            }

            public void Refresh(UiSettingsSnapshot snapshot)
            {
                _currentValue = _getter(snapshot);
                _value.text = UiTextUtility.HumanizeIdentifier(_currentValue.ToString() ?? string.Empty, "Value").ToUpperInvariant();
            }

            private static TEnum NextEnum(TEnum current)
            {
                Array values = Enum.GetValues(typeof(TEnum));
                if (values.Length == 0)
                {
                    return current;
                }

                int index = Array.IndexOf(values, current);
                return (TEnum)values.GetValue((index + 1) % values.Length);
            }
        }
    }
}
