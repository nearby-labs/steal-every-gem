#nullable enable

using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Data-backed FACETS board overlay. Nodes are selectable before purchase, always reveal current/next effect text
    /// when a presentation provider exists, and explicitly surface missing integration data instead of enabling blind cuts.
    /// </summary>
    public sealed class FacetBoardView : MonoBehaviour
    {
        private const int NodePoolSize = 12;

        private FacetBoardStateService? _board;
        private UiFormattingService? _formatting;
        private InputGlyphService? _glyphs;
        private IUiSettingsService? _settings;
        private int _lastBoardVersion = -1;
        private int _lastSettingsVersion = -1;
        private string _localFailure = string.Empty;
        private string _lastAppliedFailure = string.Empty;

        private RectTransform? _root;
        private Text? _caratText;
        private Text? _pageText;
        private Button? _previousButton;
        private Button? _nextButton;
        private Button? _filterButton;
        private Text? _filterText;
        private FacetNodeSlot[] _nodes = new FacetNodeSlot[0];
        private Text? _previewTitle;
        private Text? _previewCategory;
        private Text? _previewEffect;
        private Text? _previewCurrent;
        private Text? _previewNext;
        private Text? _previewCost;
        private Text? _statusText;
        private Button? _cutButton;
        private Text? _cutButtonText;
        private Text? _closeHintText;

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("FACETS Board", parent);
            Image dim = UiFactory.CreateImage("Dim", _root, new Color(0.0f, 0.0f, 0.0f, 0.76f));
            StretchFill(dim.rectTransform);
            dim.raycastTarget = true;

            RectTransform boardPanel = UiFactory.CreateRect("Board Panel", _root, new Vector2(0.0f, 0.5f), new Vector2(0.0f, 0.5f), new Vector2(0.0f, 0.5f), new Vector2(586.0f, 646.0f), new Vector2(18.0f, 0.0f));
            Image panelImage = UiFactory.CreateImage("Panel", boardPanel, UiTheme.PanelHighContrast);
            StretchFill(panelImage.rectTransform);

            Text title = UiFactory.CreateText("Title", boardPanel, "FACETS", 30, UiTheme.Brass, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            title.rectTransform.anchorMax = new Vector2(0.58f, 1.0f);
            title.rectTransform.pivot = new Vector2(0.0f, 1.0f);
            title.rectTransform.sizeDelta = new Vector2(0.0f, 54.0f);
            title.rectTransform.anchoredPosition = new Vector2(18.0f, -10.0f);

            _caratText = UiFactory.CreateText("Carats", boardPanel, string.Empty, 18, UiTheme.TextPrimary, TextAnchor.MiddleRight, FontStyle.Bold);
            _caratText.rectTransform.anchorMin = new Vector2(0.55f, 1.0f);
            _caratText.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            _caratText.rectTransform.pivot = new Vector2(1.0f, 1.0f);
            _caratText.rectTransform.sizeDelta = new Vector2(0.0f, 54.0f);
            _caratText.rectTransform.anchoredPosition = new Vector2(-18.0f, -10.0f);

            RectTransform controls = UiFactory.CreateRect("Controls", boardPanel, new Vector2(0.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(0.5f, 1.0f), new Vector2(-32.0f, 46.0f), new Vector2(0.0f, -66.0f));
            _previousButton = UiFactory.CreateButton("Previous", controls, "◀", 18);
            PlaceControl(_previousButton, 0.0f, 42.0f);
            _previousButton.onClick.AddListener(() => _board?.CycleBoard(-1));
            _pageText = UiFactory.CreateText("Page", controls, "BOARD 1 / 1", 16, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            _pageText.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            _pageText.rectTransform.anchorMax = new Vector2(0.42f, 1.0f);
            _pageText.rectTransform.offsetMin = new Vector2(48.0f, 0.0f);
            _pageText.rectTransform.offsetMax = Vector2.zero;
            _nextButton = UiFactory.CreateButton("Next", controls, "▶", 18);
            RectTransform nextRect = (RectTransform)_nextButton.transform;
            nextRect.anchorMin = new Vector2(0.42f, 0.0f);
            nextRect.anchorMax = new Vector2(0.42f, 1.0f);
            nextRect.pivot = new Vector2(0.0f, 0.5f);
            nextRect.sizeDelta = new Vector2(42.0f, 38.0f);
            nextRect.anchoredPosition = new Vector2(48.0f, 0.0f);
            _nextButton.onClick.AddListener(() => _board?.CycleBoard(1));
            _filterButton = UiFactory.CreateButton("Filter", controls, "FILTER: ALL", 14);
            RectTransform filterRect = (RectTransform)_filterButton.transform;
            filterRect.anchorMin = new Vector2(0.58f, 0.0f);
            filterRect.anchorMax = new Vector2(1.0f, 1.0f);
            filterRect.offsetMin = Vector2.zero;
            filterRect.offsetMax = new Vector2(0.0f, -4.0f);
            filterRect.offsetMin = new Vector2(0.0f, 4.0f);
            _filterText = _filterButton.GetComponentInChildren<Text>();
            _filterButton.onClick.AddListener(CycleFilter);

            RectTransform gridHost = UiFactory.CreateRect("Node Grid", boardPanel);
            gridHost.anchorMin = new Vector2(0.0f, 0.0f);
            gridHost.anchorMax = new Vector2(1.0f, 1.0f);
            gridHost.offsetMin = new Vector2(18.0f, 18.0f);
            gridHost.offsetMax = new Vector2(-18.0f, -122.0f);
            GridLayoutGroup grid = gridHost.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(266.0f, 88.0f);
            grid.spacing = new Vector2(8.0f, 8.0f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;

            _nodes = new FacetNodeSlot[NodePoolSize];
            for (int i = 0; i < NodePoolSize; i++)
            {
                _nodes[i] = CreateNodeSlot(gridHost, i);
            }

            BuildPreviewPanel(_root);
            gameObject.SetActive(false);
        }

        public void Bind(FacetBoardStateService board, UiFormattingService formatting, InputGlyphService glyphs, IUiSettingsService settings)
        {
            _board = board;
            _formatting = formatting;
            _glyphs = glyphs;
            _settings = settings;
            _lastBoardVersion = -1;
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
                _lastBoardVersion = -1;
            }
        }

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        private void Update()
        {
            if (_board == null || _settings == null || !IsOpen)
            {
                return;
            }

            HandleBoardInput();
            bool failureChanged = !string.Equals(_localFailure, _lastAppliedFailure, StringComparison.Ordinal);
            if (_board.StateVersion == _lastBoardVersion && _settings.Version == _lastSettingsVersion && !failureChanged)
            {
                return;
            }

            _lastBoardVersion = _board.StateVersion;
            _lastSettingsVersion = _settings.Version;
            _lastAppliedFailure = _localFailure;
            Apply(_board.CaptureSnapshot(), _settings.Current);
        }

        private void HandleBoardInput()
        {
            if (_board == null)
            {
                return;
            }

            bool previous = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
            bool next = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            if (Gamepad.current != null)
            {
                previous |= Gamepad.current.leftShoulder.wasPressedThisFrame;
                next |= Gamepad.current.rightShoulder.wasPressedThisFrame;
            }

            if (previous)
            {
                _board.CycleBoard(-1);
            }

            if (next)
            {
                _board.CycleBoard(1);
            }

            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                CycleFilter();
            }
        }

        private void Apply(FacetBoardSnapshot snapshot, UiSettingsSnapshot settings)
        {
            if (_formatting == null || _caratText == null || _pageText == null || _filterText == null || _statusText == null || _closeHintText == null)
            {
                return;
            }

            _caratText.text = _formatting.FormatCaratMilliUnits(snapshot.CaratMilliUnits, settings.NumberFormat);
            _pageText.text = "BOARD " + (snapshot.BoardIndex + 1) + " / " + Math.Max(1, snapshot.BoardCount);
            _filterText.text = "FILTER: " + UiTextUtility.HumanizeIdentifier(snapshot.Filter.ToString(), "All").ToUpperInvariant();
            _statusText.text = !string.IsNullOrWhiteSpace(_localFailure) ? _localFailure : snapshot.StatusMessage;
            _statusText.gameObject.SetActive(!string.IsNullOrWhiteSpace(_statusText.text));
            string cancel = _glyphs != null ? _glyphs.GetGlyph(PromptInputKind.Cancel, settings.ShowInputGlyphs ? settings.InputGlyphStyle : UiInputGlyphStyle.TextOnly) : "ESC";
            _closeHintText.text = cancel + " " + snapshot.CloseHint;

            if (_previousButton != null)
            {
                _previousButton.interactable = snapshot.BoardCount > 1;
            }

            if (_nextButton != null)
            {
                _nextButton.interactable = snapshot.BoardCount > 1;
            }

            for (int i = 0; i < _nodes.Length; i++)
            {
                bool visible = i < snapshot.Nodes.Length;
                _nodes[i].Root.gameObject.SetActive(visible);
                if (!visible)
                {
                    continue;
                }

                ApplyNode(_nodes[i], snapshot.Nodes[i], settings);
            }

            ApplyPreview(snapshot, settings);
            ConfigureNavigation(snapshot.Nodes.Length);
        }

        private void ApplyNode(FacetNodeSlot slot, FacetNodeViewModel node, UiSettingsSnapshot settings)
        {
            slot.Name.text = node.DisplayName;
            slot.Progress.text = node.CompletedCuts + "/" + Math.Max(1, node.RequiredCuts);
            slot.Category.text = node.Category.ToUpperInvariant();
            slot.State.text = StateLabel(node);
            slot.State.color = StateColor(node.VisualState);
            slot.Cost.text = CostLabel(node, settings);
            slot.Effect.text = string.IsNullOrWhiteSpace(node.EffectSummary) ? "Preview unavailable" : node.EffectSummary;
            slot.Border.color = node.Selected ? UiTheme.Focus : StateColor(node.VisualState);
            slot.Background.color = node.Selected
                ? new Color(0.07f, 0.24f, 0.28f, 0.97f)
                : node.VisualState == FacetNodeVisualState.Cut
                    ? new Color(0.05f, 0.18f, 0.11f, 0.95f)
                    : new Color(0.11f, 0.19f, 0.23f, 0.95f);
            slot.Button.interactable = true;
        }

        private void ApplyPreview(FacetBoardSnapshot snapshot, UiSettingsSnapshot settings)
        {
            if (_previewTitle == null || _previewCategory == null || _previewEffect == null || _previewCurrent == null || _previewNext == null || _previewCost == null || _cutButton == null || _cutButtonText == null || _formatting == null)
            {
                return;
            }

            if (snapshot.SelectedNodeIndex < 0 || snapshot.SelectedNodeIndex >= snapshot.Nodes.Length)
            {
                _previewTitle.text = "NO STONE";
                _previewCategory.text = string.Empty;
                _previewEffect.text = "No facet stone is visible in this filter.";
                _previewCurrent.text = string.Empty;
                _previewNext.text = string.Empty;
                _previewCost.text = string.Empty;
                _cutButton.interactable = false;
                _cutButtonText.text = "CUT";
                return;
            }

            FacetNodeViewModel node = snapshot.Nodes[snapshot.SelectedNodeIndex];
            _previewTitle.text = node.DisplayName;
            _previewCategory.text = node.Category.ToUpperInvariant() + " • CUTS " + node.CompletedCuts + "/" + Math.Max(1, node.RequiredCuts);
            _previewEffect.text = string.IsNullOrWhiteSpace(node.EffectSummary) ? "Preview data required from progression integration." : node.EffectSummary;
            _previewCurrent.text = "CURRENT: " + (string.IsNullOrWhiteSpace(node.CurrentValueText) ? "—" : node.CurrentValueText);
            _previewNext.text = "NEXT: " + (string.IsNullOrWhiteSpace(node.NextValueText) ? "—" : node.NextValueText);
            _previewCost.text = node.VisualState == FacetNodeVisualState.Cut
                ? "FULLY CUT"
                : node.NextCutCostMilliCarats > 0L
                    ? "COST " + _formatting.FormatCaratMilliUnits(node.NextCutCostMilliCarats, settings.NumberFormat)
                    : node.UnavailableReason;
            bool canCut = node.VisualState == FacetNodeVisualState.UncutAffordable;
            _cutButton.interactable = canCut;
            _cutButtonText.text = node.VisualState == FacetNodeVisualState.Cut ? "CUT COMPLETE" : canCut ? "CUT FACET" : StateLabel(node);
        }

        private string CostLabel(FacetNodeViewModel node, UiSettingsSnapshot settings)
        {
            if (_formatting == null)
            {
                return string.Empty;
            }

            if (node.VisualState == FacetNodeVisualState.Cut)
            {
                return "COMPLETE";
            }

            return node.NextCutCostMilliCarats > 0L ? _formatting.FormatCaratMilliUnits(node.NextCutCostMilliCarats, settings.NumberFormat) : node.UnavailableReason;
        }

        private static string StateLabel(FacetNodeViewModel node)
        {
            if (!string.IsNullOrWhiteSpace(node.UnavailableReason))
            {
                return node.UnavailableReason.ToUpperInvariant();
            }

            switch (node.VisualState)
            {
                case FacetNodeVisualState.Cut:
                    return "CUT";
                case FacetNodeVisualState.UncutAffordable:
                    return "READY";
                case FacetNodeVisualState.Locked:
                    return "LOCKED";
                default:
                    return "UNAVAILABLE";
            }
        }

        private static Color32 StateColor(FacetNodeVisualState state)
        {
            switch (state)
            {
                case FacetNodeVisualState.Cut:
                    return UiTheme.Success;
                case FacetNodeVisualState.UncutAffordable:
                    return UiTheme.Brass;
                case FacetNodeVisualState.Locked:
                    return UiTheme.Locked;
                case FacetNodeVisualState.UncutUnaffordable:
                    return UiTheme.Warning;
                default:
                    return UiTheme.TextMuted;
            }
        }

        private void ConfigureNavigation(int count)
        {
            var selectables = new Selectable[Math.Min(count, _nodes.Length)];
            for (int i = 0; i < selectables.Length; i++)
            {
                selectables[i] = _nodes[i].Button;
            }

            UiFactory.ConfigureGridNavigation(selectables, 2);
            if (selectables.Length > 0 && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            {
                EventSystem.current.SetSelectedGameObject(selectables[0].gameObject);
            }
        }

        private void CycleFilter()
        {
            if (_board == null)
            {
                return;
            }

            Array values = Enum.GetValues(typeof(FacetBoardFilter));
            int index = Array.IndexOf(values, _board.Filter);
            var next = (FacetBoardFilter)values.GetValue((index + 1) % values.Length);
            _board.SetFilter(next);
        }

        private FacetNodeSlot CreateNodeSlot(Transform parent, int index)
        {
            RectTransform root = UiFactory.CreateRect("Node " + index, parent);
            Image border = UiFactory.CreateImage("Border", root, UiTheme.Locked);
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
            button.onClick.AddListener(() => SelectVisualIndex(captured));

            Text category = UiFactory.CreateText("Category", inner, string.Empty, 10, UiTheme.TextMuted, TextAnchor.MiddleLeft, FontStyle.Bold);
            category.rectTransform.anchorMin = new Vector2(0.0f, 0.76f);
            category.rectTransform.anchorMax = new Vector2(0.64f, 1.0f);
            category.rectTransform.offsetMin = new Vector2(8.0f, 0.0f);
            category.rectTransform.offsetMax = Vector2.zero;
            Text progress = UiFactory.CreateText("Progress", inner, string.Empty, 11, UiTheme.Brass, TextAnchor.MiddleRight, FontStyle.Bold);
            progress.rectTransform.anchorMin = new Vector2(0.62f, 0.76f);
            progress.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            progress.rectTransform.offsetMin = Vector2.zero;
            progress.rectTransform.offsetMax = new Vector2(-8.0f, 0.0f);
            Text name = UiFactory.CreateText("Name", inner, string.Empty, 15, UiTheme.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            name.rectTransform.anchorMin = new Vector2(0.0f, 0.48f);
            name.rectTransform.anchorMax = new Vector2(1.0f, 0.80f);
            name.rectTransform.offsetMin = new Vector2(8.0f, 0.0f);
            name.rectTransform.offsetMax = new Vector2(-8.0f, 0.0f);
            Text effect = UiFactory.CreateText("Effect", inner, string.Empty, 11, UiTheme.TextMuted, TextAnchor.MiddleLeft);
            effect.rectTransform.anchorMin = new Vector2(0.0f, 0.22f);
            effect.rectTransform.anchorMax = new Vector2(1.0f, 0.52f);
            effect.rectTransform.offsetMin = new Vector2(8.0f, 0.0f);
            effect.rectTransform.offsetMax = new Vector2(-8.0f, 0.0f);
            Text cost = UiFactory.CreateText("Cost", inner, string.Empty, 11, UiTheme.Brass, TextAnchor.MiddleLeft, FontStyle.Bold);
            cost.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            cost.rectTransform.anchorMax = new Vector2(0.58f, 0.25f);
            cost.rectTransform.offsetMin = new Vector2(8.0f, 0.0f);
            cost.rectTransform.offsetMax = Vector2.zero;
            Text state = UiFactory.CreateText("State", inner, string.Empty, 10, UiTheme.TextMuted, TextAnchor.MiddleRight, FontStyle.Bold);
            state.rectTransform.anchorMin = new Vector2(0.55f, 0.0f);
            state.rectTransform.anchorMax = new Vector2(1.0f, 0.25f);
            state.rectTransform.offsetMin = Vector2.zero;
            state.rectTransform.offsetMax = new Vector2(-8.0f, 0.0f);
            root.gameObject.SetActive(false);
            return new FacetNodeSlot(root, border, background, button, category, progress, name, effect, cost, state);
        }

        private void SelectVisualIndex(int index)
        {
            if (_board == null)
            {
                return;
            }

            FacetBoardSnapshot snapshot = _board.CaptureSnapshot();
            if (index >= 0 && index < snapshot.Nodes.Length)
            {
                _board.SelectStone(snapshot.Nodes[index].StoneId);
                _localFailure = string.Empty;
            }
        }

        private void BuildPreviewPanel(RectTransform parent)
        {
            RectTransform panel = UiFactory.CreateRect("Preview Panel", parent, new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(356.0f, 646.0f), new Vector2(-18.0f, 0.0f));
            Image image = UiFactory.CreateImage("Panel", panel, UiTheme.PanelHighContrast);
            StretchFill(image.rectTransform);
            Text heading = UiFactory.CreateText("Heading", panel, "CUT PREVIEW", 22, UiTheme.Focus, TextAnchor.MiddleCenter, FontStyle.Bold);
            heading.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            heading.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            heading.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            heading.rectTransform.sizeDelta = new Vector2(0.0f, 54.0f);
            heading.rectTransform.anchoredPosition = new Vector2(0.0f, -10.0f);

            _previewTitle = UiFactory.CreateText("Title", panel, string.Empty, 23, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_previewTitle, 0.76f, 0.90f, 16.0f);
            _previewCategory = UiFactory.CreateText("Category", panel, string.Empty, 13, UiTheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_previewCategory, 0.69f, 0.78f, 16.0f);
            _previewEffect = UiFactory.CreateText("Effect", panel, string.Empty, 16, UiTheme.TextPrimary, TextAnchor.UpperCenter);
            _previewEffect.horizontalOverflow = HorizontalWrapMode.Wrap;
            AnchorText(_previewEffect, 0.43f, 0.70f, 20.0f);
            _previewCurrent = UiFactory.CreateText("Current", panel, string.Empty, 15, UiTheme.TextMuted, TextAnchor.MiddleCenter);
            AnchorText(_previewCurrent, 0.34f, 0.44f, 20.0f);
            _previewNext = UiFactory.CreateText("Next", panel, string.Empty, 16, UiTheme.Success, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_previewNext, 0.25f, 0.36f, 20.0f);
            _previewCost = UiFactory.CreateText("Cost", panel, string.Empty, 16, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_previewCost, 0.16f, 0.26f, 20.0f);

            _cutButton = UiFactory.CreateButton("Cut", panel, "CUT FACET", 18);
            RectTransform cutRect = (RectTransform)_cutButton.transform;
            cutRect.anchorMin = new Vector2(0.5f, 0.0f);
            cutRect.anchorMax = new Vector2(0.5f, 0.0f);
            cutRect.pivot = new Vector2(0.5f, 0.0f);
            cutRect.sizeDelta = new Vector2(260.0f, 48.0f);
            cutRect.anchoredPosition = new Vector2(0.0f, 72.0f);
            _cutButtonText = _cutButton.GetComponentInChildren<Text>();
            _cutButton.onClick.AddListener(TryCutSelected);

            _statusText = UiFactory.CreateText("Status", panel, string.Empty, 13, UiTheme.Warning, TextAnchor.MiddleCenter, FontStyle.Bold);
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            AnchorText(_statusText, 0.04f, 0.15f, 20.0f);
            _closeHintText = UiFactory.CreateText("Close Hint", panel, string.Empty, 12, UiTheme.TextMuted, TextAnchor.MiddleCenter);
            AnchorText(_closeHintText, 0.0f, 0.06f, 20.0f);
        }

        private void TryCutSelected()
        {
            if (_board == null)
            {
                return;
            }

            string failure;
            if (!_board.TryCutSelected(out failure))
            {
                _localFailure = failure;
            }
            else
            {
                _localFailure = string.Empty;
            }

            _lastBoardVersion = -1;
        }

        private static void AnchorText(Text text, float yMin, float yMax, float horizontalInset)
        {
            text.rectTransform.anchorMin = new Vector2(0.0f, yMin);
            text.rectTransform.anchorMax = new Vector2(1.0f, yMax);
            text.rectTransform.offsetMin = new Vector2(horizontalInset, 0.0f);
            text.rectTransform.offsetMax = new Vector2(-horizontalInset, 0.0f);
        }

        private static void PlaceControl(Button button, float x, float width)
        {
            RectTransform rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(0.0f, 0.0f);
            rect.anchorMax = new Vector2(0.0f, 1.0f);
            rect.pivot = new Vector2(0.0f, 0.5f);
            rect.sizeDelta = new Vector2(width, 38.0f);
            rect.anchoredPosition = new Vector2(x, 0.0f);
        }

        private static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private sealed class FacetNodeSlot
        {
            public FacetNodeSlot(RectTransform root, Image border, Image background, Button button, Text category, Text progress, Text name, Text effect, Text cost, Text state)
            {
                Root = root;
                Border = border;
                Background = background;
                Button = button;
                Category = category;
                Progress = progress;
                Name = name;
                Effect = effect;
                Cost = cost;
                State = state;
            }

            public RectTransform Root { get; }

            public Image Border { get; }

            public Image Background { get; }

            public Button Button { get; }

            public Text Category { get; }

            public Text Progress { get; }

            public Text Name { get; }

            public Text Effect { get; }

            public Text Cost { get; }

            public Text State { get; }
        }
    }
}
