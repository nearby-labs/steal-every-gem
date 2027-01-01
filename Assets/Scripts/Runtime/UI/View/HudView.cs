#nullable enable

using StealEveryGem.Data;
using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Persistent first-person HUD counters, chamber chip, batch gem ticker, and high-priority bag meter.
    /// Updates only when the underlying HUD or settings state version changes.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        private HudStateService? _hud;
        private UiFormattingService? _formatting;
        private IUiSettingsService? _settings;
        private int _lastHudVersion = -1;
        private int _lastSettingsVersion = -1;

        private RectTransform? _root;
        private Text? _moneyText;
        private Text? _caratText;
        private Text? _tickerText;
        private Text? _chamberTitleText;
        private Text? _chamberDetailText;
        private Image? _bagPanelImage;
        private Text? _bagCountText;
        private Text? _bagValueText;
        private Text? _automationText;
        private SegmentedBarView? _compositionBar;

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("HUD", parent);
            BuildCurrencyCluster(_root);
            BuildChamberChip(_root);
            BuildBagPanel(_root);
            gameObject.SetActive(false);
        }

        public void Bind(HudStateService hud, UiFormattingService formatting, IUiSettingsService settings)
        {
            _hud = hud;
            _formatting = formatting;
            _settings = settings;
            _lastHudVersion = -1;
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
            if (_hud == null || _formatting == null || _settings == null)
            {
                return;
            }

            int hudVersion = _hud.StateVersion;
            int settingsVersion = _settings.Version;
            if (hudVersion == _lastHudVersion && settingsVersion == _lastSettingsVersion)
            {
                return;
            }

            _lastHudVersion = hudVersion;
            _lastSettingsVersion = settingsVersion;
            Apply(_hud.CaptureSnapshot(), _settings.Current);
        }

        private void Apply(HudStateSnapshot snapshot, UiSettingsSnapshot settings)
        {
            if (_moneyText == null || _caratText == null || _tickerText == null || _chamberTitleText == null || _chamberDetailText == null ||
                _bagCountText == null || _bagValueText == null || _automationText == null || _compositionBar == null || _bagPanelImage == null ||
                _formatting == null)
            {
                return;
            }

            _moneyText.text = _formatting.FormatDollarCents(snapshot.DollarCents, settings.NumberFormat);
            _caratText.text = _formatting.FormatCaratMilliUnits(snapshot.CaratMilliUnits, settings.NumberFormat);

            bool tickerVisible = snapshot.TickerGemCount != 0L;
            _tickerText.gameObject.SetActive(tickerVisible);
            if (tickerVisible)
            {
                _tickerText.text = _formatting.FormatSignedGemCount(snapshot.TickerGemCount, settings.NumberFormat);
            }

            string chamberName = UiTextUtility.HumanizeIdentifier(snapshot.CurrentChamber.ToString(), "Chamber").ToUpperInvariant();
            _chamberTitleText.text = chamberName + " " + _formatting.FormatPercent01(snapshot.ChamberCompletion01);
            _chamberDetailText.text = _formatting.FormatGemCount(snapshot.ChamberRemaining, settings.NumberFormat) + " / " +
                                      _formatting.FormatGemCount(snapshot.ChamberOriginal, settings.NumberFormat) + " LEFT";

            _bagCountText.text = "BAG " + _formatting.FormatGemCount(snapshot.BagUsed, settings.NumberFormat) + " / " +
                                 _formatting.FormatGemCount(snapshot.BagCapacity, settings.NumberFormat);
            _bagCountText.color = snapshot.BagFull ? UiTheme.Warning : UiTheme.TextPrimary;
            _bagPanelImage.color = snapshot.BagFull
                ? new Color(0.34f, 0.08f, 0.06f, settings.HighContrastHud ? 0.96f : 0.90f)
                : UiTheme.PanelColor(settings.HighContrastHud);

            if (snapshot.EstimatedSaleCents > 0L)
            {
                _bagValueText.text = "EST " + _formatting.FormatDollarCents(snapshot.EstimatedSaleCents, settings.NumberFormat);
                _bagValueText.gameObject.SetActive(true);
            }
            else
            {
                _bagValueText.gameObject.SetActive(false);
            }

            string automation = snapshot.AutomationStatus;
            if (snapshot.AutomationGemsPerSecond > 0.0f)
            {
                automation += " • AUTO " + _formatting.FormatGemRate(snapshot.AutomationGemsPerSecond, settings.NumberFormat);
            }

            _automationText.text = automation;
            _automationText.gameObject.SetActive(!string.IsNullOrWhiteSpace(automation));
            _compositionBar.SetSlices(snapshot.Composition, settings.HighContrastHud || settings.ColorblindSafePalette);
        }

        private void BuildCurrencyCluster(RectTransform parent)
        {
            RectTransform cluster = UiFactory.CreateRect(
                "Currency Cluster",
                parent,
                new Vector2(0.0f, 1.0f),
                new Vector2(0.0f, 1.0f),
                new Vector2(0.0f, 1.0f),
                new Vector2(430.0f, 112.0f),
                new Vector2(18.0f, -18.0f));
            Image panel = UiFactory.CreateImage("Panel", cluster, UiTheme.Panel);
            panel.rectTransform.anchorMin = Vector2.zero;
            panel.rectTransform.anchorMax = Vector2.one;
            panel.rectTransform.offsetMin = Vector2.zero;
            panel.rectTransform.offsetMax = Vector2.zero;

            RectTransform pills = UiFactory.CreateRect("Pills", cluster, new Vector2(0.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(0.5f, 1.0f), new Vector2(-24.0f, 44.0f), Vector2.zero);
            UiFactory.AddHorizontalLayout(pills.gameObject, 8.0f, TextAnchor.MiddleLeft);
            RectTransform moneyPill = UiFactory.CreatePill("Money Pill", pills, new Color32(21, 54, 41, 255), out _);
            UiFactory.AddLayoutElement(moneyPill.gameObject, 188.0f, 40.0f);
            _moneyText = UiFactory.CreateText("Money", moneyPill, "$0.00", 24, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            StretchFill(_moneyText.rectTransform);

            RectTransform caratPill = UiFactory.CreatePill("Carat Pill", pills, new Color32(47, 39, 74, 255), out _);
            UiFactory.AddLayoutElement(caratPill.gameObject, 188.0f, 40.0f);
            _caratText = UiFactory.CreateText("Carats", caratPill, "◆ 0.00 ct", 22, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            StretchFill(_caratText.rectTransform);

            _tickerText = UiFactory.CreateText("Gem Ticker", cluster, string.Empty, 22, UiTheme.Success, TextAnchor.MiddleLeft, FontStyle.Bold);
            _tickerText.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            _tickerText.rectTransform.anchorMax = new Vector2(1.0f, 0.0f);
            _tickerText.rectTransform.pivot = new Vector2(0.0f, 0.0f);
            _tickerText.rectTransform.anchoredPosition = new Vector2(16.0f, 12.0f);
            _tickerText.rectTransform.sizeDelta = new Vector2(-32.0f, 34.0f);
            _tickerText.gameObject.SetActive(false);
        }

        private void BuildChamberChip(RectTransform parent)
        {
            RectTransform chip = UiFactory.CreateRect(
                "Chamber Chip",
                parent,
                new Vector2(1.0f, 1.0f),
                new Vector2(1.0f, 1.0f),
                new Vector2(1.0f, 1.0f),
                new Vector2(270.0f, 68.0f),
                new Vector2(-18.0f, -18.0f));
            Image panel = UiFactory.CreateImage("Panel", chip, UiTheme.Panel);
            StretchFill(panel.rectTransform);
            _chamberTitleText = UiFactory.CreateText("Title", chip, "VAULT 0%", 20, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            _chamberTitleText.rectTransform.anchorMin = new Vector2(0.0f, 0.48f);
            _chamberTitleText.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            _chamberTitleText.rectTransform.offsetMin = new Vector2(8.0f, 0.0f);
            _chamberTitleText.rectTransform.offsetMax = new Vector2(-8.0f, -2.0f);
            _chamberDetailText = UiFactory.CreateText("Detail", chip, string.Empty, 14, UiTheme.TextMuted, TextAnchor.MiddleCenter);
            _chamberDetailText.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            _chamberDetailText.rectTransform.anchorMax = new Vector2(1.0f, 0.52f);
            _chamberDetailText.rectTransform.offsetMin = new Vector2(8.0f, 2.0f);
            _chamberDetailText.rectTransform.offsetMax = new Vector2(-8.0f, 0.0f);
        }

        private void BuildBagPanel(RectTransform parent)
        {
            RectTransform panelRect = UiFactory.CreateRect(
                "Bag Panel",
                parent,
                new Vector2(0.5f, 0.0f),
                new Vector2(0.5f, 0.0f),
                new Vector2(0.5f, 0.0f),
                new Vector2(570.0f, 112.0f),
                new Vector2(0.0f, 18.0f));
            _bagPanelImage = UiFactory.CreateImage("Panel", panelRect, UiTheme.Panel);
            StretchFill(_bagPanelImage.rectTransform);

            _bagCountText = UiFactory.CreateText("Count", panelRect, "BAG 0 / 0", 22, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            _bagCountText.rectTransform.anchorMin = new Vector2(0.0f, 0.66f);
            _bagCountText.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            _bagCountText.rectTransform.offsetMin = new Vector2(14.0f, 0.0f);
            _bagCountText.rectTransform.offsetMax = new Vector2(-14.0f, -4.0f);

            _bagValueText = UiFactory.CreateText("Estimated Value", panelRect, string.Empty, 14, UiTheme.Brass, TextAnchor.MiddleRight, FontStyle.Bold);
            _bagValueText.rectTransform.anchorMin = new Vector2(0.55f, 0.64f);
            _bagValueText.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            _bagValueText.rectTransform.offsetMin = new Vector2(0.0f, 0.0f);
            _bagValueText.rectTransform.offsetMax = new Vector2(-16.0f, -2.0f);

            RectTransform barHost = UiFactory.CreateRect("Composition", panelRect);
            barHost.anchorMin = new Vector2(0.0f, 0.28f);
            barHost.anchorMax = new Vector2(1.0f, 0.61f);
            barHost.offsetMin = new Vector2(16.0f, 0.0f);
            barHost.offsetMax = new Vector2(-16.0f, 0.0f);
            _compositionBar = barHost.gameObject.AddComponent<SegmentedBarView>();

            _automationText = UiFactory.CreateText("Automation", panelRect, string.Empty, 14, UiTheme.TextMuted, TextAnchor.MiddleCenter);
            _automationText.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            _automationText.rectTransform.anchorMax = new Vector2(1.0f, 0.30f);
            _automationText.rectTransform.offsetMin = new Vector2(14.0f, 0.0f);
            _automationText.rectTransform.offsetMax = new Vector2(-14.0f, -2.0f);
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
