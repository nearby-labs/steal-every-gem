#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.PlayableCore;
using StealEveryGem.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StealEveryGem.VerticalSlice
{
    internal enum MarketOverlayCommand
    {
        None = 0,
        Close = 1,
        Purchase = 2,
    }

    /// <summary>
    /// IMGUI + Input System overlay for the Black Market station.
    /// Supports both keyboard navigation (Arrows/WASD, Tab/Q/Left/Right, Enter/Space, Esc)
    /// and direct mouse hover/click/wheel interaction across TOOLS and BAGS categories.
    /// </summary>
    internal sealed class VerticalSliceMarketView
    {
        private const float RefWidth = 1280f;
        private const float RefHeight = 720f;
        private const int VisibleRowCount = 7;

        private readonly VerticalSliceBlackMarketState _state = new VerticalSliceBlackMarketState();
        private readonly List<Rect> _rowRects = new List<Rect>();
        private Rect _toolsTabRect;
        private Rect _bagsTabRect;
        private Rect _buyButtonRect;
        private Rect _closeButtonRect;
        private int _scrollOffset;
        private GUIStyle? _labelStyle;
        private string _feedbackMessage = string.Empty;
        private float _feedbackExpiresAt;

        public bool IsOpen => _state.IsOpen;

        public BlackMarketCategory ActiveCategory => _state.ActiveCategory;

        public void Open(GameSimulation simulation)
        {
            _state.Open(simulation);
            _feedbackMessage = string.Empty;
            _feedbackExpiresAt = 0f;
            EnsureSelectionVisible(_state.SelectedIndex, GetItemCount());
        }

        public void Close()
        {
            _state.Close();
            _feedbackMessage = string.Empty;
        }

        public void ShowFeedback(string message, float durationSeconds = 3.2f)
        {
            _feedbackMessage = message ?? string.Empty;
            _feedbackExpiresAt = Time.unscaledTime + Mathf.Max(0.5f, durationSeconds);
        }

        public BlackMarketOfferViewModel? GetSelectedOffer(BlackMarketViewModel model)
        {
            IReadOnlyList<BlackMarketOfferViewModel> offers = model.GetOffers(_state.ActiveCategory);
            if (offers.Count == 0)
            {
                return null;
            }

            int index = Mathf.Clamp(_state.SelectedIndex, 0, offers.Count - 1);
            return offers[index];
        }

        public MarketOverlayCommand ReadInput(BlackMarketViewModel model)
        {
            if (!_state.IsOpen)
            {
                return MarketOverlayCommand.None;
            }

            IReadOnlyList<BlackMarketOfferViewModel> offers = model.GetOffers(_state.ActiveCategory);
            int count = offers.Count;
            Keyboard? keyboard = Keyboard.current;
            Mouse? mouse = Mouse.current;

            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    return MarketOverlayCommand.Close;
                }

                if (keyboard.tabKey.wasPressedThisFrame || keyboard.qKey.wasPressedThisFrame)
                {
                    _state.ToggleCategory();
                    EnsureSelectionVisible(_state.SelectedIndex, GetItemCount());
                    return MarketOverlayCommand.None;
                }

                if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                {
                    _state.SetCategory(BlackMarketCategory.Tools);
                    EnsureSelectionVisible(_state.SelectedIndex, GetItemCount());
                    return MarketOverlayCommand.None;
                }

                if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                {
                    _state.SetCategory(BlackMarketCategory.Bags);
                    EnsureSelectionVisible(_state.SelectedIndex, GetItemCount());
                    return MarketOverlayCommand.None;
                }

                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                {
                    _state.MoveSelection(-1, count);
                    EnsureSelectionVisible(_state.SelectedIndex, count);
                    return MarketOverlayCommand.None;
                }

                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                {
                    _state.MoveSelection(1, count);
                    EnsureSelectionVisible(_state.SelectedIndex, count);
                    return MarketOverlayCommand.None;
                }

                if (keyboard.pageUpKey.wasPressedThisFrame)
                {
                    _state.MoveSelection(-VisibleRowCount, count);
                    EnsureSelectionVisible(_state.SelectedIndex, count);
                    return MarketOverlayCommand.None;
                }

                if (keyboard.pageDownKey.wasPressedThisFrame)
                {
                    _state.MoveSelection(VisibleRowCount, count);
                    EnsureSelectionVisible(_state.SelectedIndex, count);
                    return MarketOverlayCommand.None;
                }

                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                {
                    return MarketOverlayCommand.Purchase;
                }
            }

            if (mouse != null)
            {
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    return MarketOverlayCommand.Close;
                }

                float wheelY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheelY) > 0.01f && count > VisibleRowCount)
                {
                    int delta = wheelY > 0f ? -1 : 1;
                    _scrollOffset = Mathf.Clamp(_scrollOffset + delta, 0, Math.Max(0, count - VisibleRowCount));
                }

                Vector2 guiMouse = GetGuiMousePosition(mouse);
                bool leftClicked = mouse.leftButton.wasPressedThisFrame;

                if (leftClicked && _toolsTabRect.Contains(guiMouse))
                {
                    _state.SetCategory(BlackMarketCategory.Tools);
                    EnsureSelectionVisible(_state.SelectedIndex, GetItemCount());
                    return MarketOverlayCommand.None;
                }

                if (leftClicked && _bagsTabRect.Contains(guiMouse))
                {
                    _state.SetCategory(BlackMarketCategory.Bags);
                    EnsureSelectionVisible(_state.SelectedIndex, GetItemCount());
                    return MarketOverlayCommand.None;
                }

                if (leftClicked && _closeButtonRect.Contains(guiMouse))
                {
                    return MarketOverlayCommand.Close;
                }

                if (leftClicked && _buyButtonRect.Contains(guiMouse))
                {
                    return MarketOverlayCommand.Purchase;
                }

                for (int i = 0; i < _rowRects.Count; i++)
                {
                    if (!_rowRects[i].Contains(guiMouse))
                    {
                        continue;
                    }

                    int itemIndex = _scrollOffset + i;
                    if (itemIndex >= 0 && itemIndex < count)
                    {
                        bool alreadySelected = itemIndex == _state.SelectedIndex;
                        _state.SetSelectedIndex(itemIndex, count);
                        if (leftClicked && alreadySelected)
                        {
                            return MarketOverlayCommand.Purchase;
                        }
                    }

                    break;
                }
            }

            return MarketOverlayCommand.None;
        }

        public void Draw(BlackMarketViewModel model, bool highContrast)
        {
            if (!_state.IsOpen)
            {
                return;
            }

            EnsureStyle();
            IReadOnlyList<BlackMarketOfferViewModel> offers = model.GetOffers(_state.ActiveCategory);
            EnsureSelectionVisible(_state.SelectedIndex, offers.Count);

            Color backdrop = highContrast
                ? new Color(0.01f, 0.012f, 0.018f, 0.94f)
                : new Color(0.018f, 0.024f, 0.038f, 0.88f);
            Color panelBg = highContrast ? new Color(0.02f, 0.025f, 0.035f, 0.99f) : UiTheme.Panel;
            Color panelSoft = highContrast ? new Color(0.06f, 0.075f, 0.10f, 0.99f) : (Color)UiTheme.PanelRaised;
            Color textPrimary = highContrast ? Color.white : UiTheme.TextPrimary;
            Color textMuted = highContrast ? new Color(0.84f, 0.88f, 0.94f, 1f) : UiTheme.TextMuted;

            VerticalSliceGameController.DrawSolid(new Rect(0f, 0f, Screen.width, Screen.height), backdrop);

            Rect card = ToScreen(new Rect(96f, 44f, 1088f, 632f));
            VerticalSliceGameController.DrawPanel(card, panelBg);
            VerticalSliceGameController.DrawSolid(new Rect(card.x, card.y, card.width, Mathf.Max(3f, 4f * Scale)), UiTheme.Brass);

            // Header bar
            DrawLabel(ToScreen(new Rect(124f, 60f, 460f, 34f)), "BLACK MARKET", 26, UiTheme.Brass, TextAnchor.MiddleLeft);
            DrawLabel(
                ToScreen(new Rect(124f, 94f, 620f, 22f)),
                $"{model.CurrentChamberName.ToUpperInvariant()}  ·  TOOL: {model.ActiveToolName}  ·  BAG: {model.CurrentBagName} ({model.CurrentBagCapacityText})",
                14,
                textMuted,
                TextAnchor.MiddleLeft);
            DrawLabel(ToScreen(new Rect(760f, 62f, 396f, 34f)), $"WALLET  {model.WalletText}", 24, UiTheme.Success, TextAnchor.MiddleRight);

            // Category tabs
            _toolsTabRect = ToScreen(new Rect(124f, 128f, 210f, 38f));
            _bagsTabRect = ToScreen(new Rect(346f, 128f, 210f, 38f));
            DrawTab(_toolsTabRect, $"TOOLS ({model.Tools.Count})", _state.ActiveCategory == BlackMarketCategory.Tools, panelSoft, textPrimary, textMuted);
            DrawTab(_bagsTabRect, $"BAGS ({model.Bags.Count})", _state.ActiveCategory == BlackMarketCategory.Bags, panelSoft, textPrimary, textMuted);

            string navHint = offers.Count > VisibleRowCount
                ? $"Showing {_scrollOffset + 1}–{Math.Min(offers.Count, _scrollOffset + VisibleRowCount)} of {offers.Count}  (Scroll / PgUp / PgDn)"
                : $"{offers.Count} sequential offers";
            DrawLabel(ToScreen(new Rect(580f, 134f, 576f, 26f)), navHint, 14, textMuted, TextAnchor.MiddleRight);

            // Offer list rows
            _rowRects.Clear();
            float listTop = 178f;
            float rowHeight = 48f;
            float rowGap = 6f;

            int visible = Math.Min(VisibleRowCount, Math.Max(0, offers.Count - _scrollOffset));
            for (int i = 0; i < visible; i++)
            {
                int itemIndex = _scrollOffset + i;
                BlackMarketOfferViewModel offer = offers[itemIndex];
                bool selected = itemIndex == _state.SelectedIndex;

                Rect row = ToScreen(new Rect(124f, listTop + i * (rowHeight + rowGap), 1032f, rowHeight));
                _rowRects.Add(row);

                Color rowBg = selected
                    ? new Color(0.16f, 0.24f, 0.34f, 0.98f)
                    : (offer.CanPurchase ? new Color(0.08f, 0.14f, 0.12f, 0.94f) : panelSoft);
                VerticalSliceGameController.DrawPanel(row, rowBg);

                Color stripe = GetOfferAccent(offer.State);
                VerticalSliceGameController.DrawSolid(new Rect(row.x, row.y, Mathf.Max(4f, 5f * Scale), row.height), stripe);

                DrawLabel(ToScreen(new Rect(140f, listTop + i * (rowHeight + rowGap) + 4f, 250f, 22f)), offer.DisplayName, 16, textPrimary, TextAnchor.MiddleLeft);
                DrawLabel(ToScreen(new Rect(140f, listTop + i * (rowHeight + rowGap) + 25f, 520f, 19f)), offer.EffectSummary, 13, textMuted, TextAnchor.MiddleLeft);
                DrawLabel(ToScreen(new Rect(690f, listTop + i * (rowHeight + rowGap) + 8f, 190f, 32f)), offer.PriceText, 16, offer.CanPurchase ? (Color)UiTheme.Brass : textPrimary, TextAnchor.MiddleRight);
                DrawLabel(ToScreen(new Rect(896f, listTop + i * (rowHeight + rowGap) + 8f, 244f, 32f)), offer.StateLabel, 14, stripe, TextAnchor.MiddleRight);
            }

            // Selected offer action footer
            BlackMarketOfferViewModel? selectedOffer = GetSelectedOffer(model);
            Rect footer = ToScreen(new Rect(124f, 562f, 1032f, 64f));
            VerticalSliceGameController.DrawPanel(footer, panelSoft);

            if (selectedOffer != null)
            {
                DrawLabel(
                    ToScreen(new Rect(140f, 568f, 540f, 24f)),
                    $"{selectedOffer.DisplayName}  —  {selectedOffer.PriceText}",
                    17,
                    textPrimary,
                    TextAnchor.MiddleLeft);
                DrawLabel(
                    ToScreen(new Rect(140f, 594f, 540f, 22f)),
                    selectedOffer.EffectSummary,
                    13,
                    textMuted,
                    TextAnchor.MiddleLeft);
            }

            bool canBuy = selectedOffer != null && selectedOffer.CanPurchase;
            _buyButtonRect = ToScreen(new Rect(706f, 574f, 234f, 40f));
            VerticalSliceGameController.DrawPanel(
                _buyButtonRect,
                canBuy ? new Color(0.14f, 0.36f, 0.22f, 0.98f) : new Color(0.12f, 0.14f, 0.18f, 0.95f));
            DrawLabel(
                _buyButtonRect,
                canBuy ? "PURCHASE [ENTER]" : (selectedOffer?.StateLabel ?? "UNAVAILABLE"),
                15,
                canBuy ? Color.white : textMuted,
                TextAnchor.MiddleCenter);

            _closeButtonRect = ToScreen(new Rect(952f, 574f, 188f, 40f));
            VerticalSliceGameController.DrawPanel(_closeButtonRect, new Color(0.18f, 0.14f, 0.16f, 0.96f));
            DrawLabel(_closeButtonRect, "CLOSE [ESC]", 15, textPrimary, TextAnchor.MiddleCenter);

            // Feedback or controls footer line
            if (!string.IsNullOrEmpty(_feedbackMessage) && Time.unscaledTime <= _feedbackExpiresAt)
            {
                DrawLabel(ToScreen(new Rect(124f, 636f, 1032f, 26f)), _feedbackMessage, 15, UiTheme.Brass, TextAnchor.MiddleCenter);
            }
            else
            {
                DrawLabel(
                    ToScreen(new Rect(124f, 636f, 1032f, 26f)),
                    "W/S or UP/DOWN select  ·  A/D or TAB switch TOOLS/BAGS  ·  ENTER or CLICK purchase  ·  ESC close",
                    13,
                    textMuted,
                    TextAnchor.MiddleCenter);
            }
        }

        private int GetItemCount()
        {
            return _state.ActiveCategory == BlackMarketCategory.Tools
                ? EconomyCatalog.ToolCount
                : EconomyCatalog.BagCount;
        }

        private void EnsureSelectionVisible(int selectedIndex, int itemCount)
        {
            if (itemCount <= VisibleRowCount)
            {
                _scrollOffset = 0;
                return;
            }

            if (selectedIndex < _scrollOffset)
            {
                _scrollOffset = selectedIndex;
            }
            else if (selectedIndex >= _scrollOffset + VisibleRowCount)
            {
                _scrollOffset = selectedIndex - VisibleRowCount + 1;
            }

            _scrollOffset = Mathf.Clamp(_scrollOffset, 0, Math.Max(0, itemCount - VisibleRowCount));
        }

        private void DrawTab(Rect rect, string text, bool active, Color inactiveBg, Color textPrimary, Color textMuted)
        {
            Color bg = active ? new Color(0.18f, 0.28f, 0.40f, 0.98f) : inactiveBg;
            VerticalSliceGameController.DrawPanel(rect, bg);
            if (active)
            {
                VerticalSliceGameController.DrawSolid(new Rect(rect.x, rect.yMax - Mathf.Max(3f, 3f * Scale), rect.width, Mathf.Max(3f, 3f * Scale)), UiTheme.Brass);
            }

            DrawLabel(rect, text, 16, active ? (Color)UiTheme.Brass : textMuted, TextAnchor.MiddleCenter);
        }

        private static Color GetOfferAccent(BlackMarketOfferState state)
        {
            return state switch
            {
                BlackMarketOfferState.Affordable => UiTheme.Success,
                BlackMarketOfferState.Owned => UiTheme.Focus,
                BlackMarketOfferState.TooExpensive => UiTheme.Brass,
                BlackMarketOfferState.LockedChamber => UiTheme.Warning,
                _ => UiTheme.TextMuted,
            };
        }

        private float Scale => Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight);

        private Rect ToScreen(Rect reference)
        {
            float s = Scale;
            float ox = (Screen.width - RefWidth * s) * 0.5f;
            float oy = (Screen.height - RefHeight * s) * 0.5f;
            return new Rect(ox + reference.x * s, oy + reference.y * s, reference.width * s, reference.height * s);
        }

        private static Vector2 GetGuiMousePosition(Mouse mouse)
        {
            Vector2 pos = mouse.position.ReadValue();
            return new Vector2(pos.x, Screen.height - pos.y);
        }

        private void EnsureStyle()
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold,
                    wordWrap = false,
                    clipping = TextClipping.Clip,
                };
            }
        }

        private void DrawLabel(Rect rect, string text, int refFontSize, Color color, TextAnchor anchor)
        {
            _labelStyle!.fontSize = Mathf.Max(10, Mathf.RoundToInt(refFontSize * Scale));
            _labelStyle.alignment = anchor;
            _labelStyle.normal.textColor = color;
            GUI.Label(rect, text, _labelStyle);
        }
    }

    /// <summary>
    /// Compact temporary receipt panel shown after fencing a bag of gems.
    /// Positioned below the top-right controls pill and well clear of hands/watermark at 480p/640p–1080p.
    /// </summary>
    internal sealed class VerticalSliceFenceLedgerView
    {
        private FenceLedgerReceiptViewModel? _activeReceipt;
        private GUIStyle? _labelStyle;

        public FenceLedgerReceiptViewModel? ActiveReceipt => _activeReceipt;

        public void Show(FenceLedgerReceiptViewModel receipt)
        {
            _activeReceipt = receipt ?? throw new ArgumentNullException(nameof(receipt));
        }

        public void Clear()
        {
            _activeReceipt = null;
        }

        public void Draw(float uiScale, bool highContrast)
        {
            if (_activeReceipt == null || !_activeReceipt.HasLines)
            {
                return;
            }

            if (Time.unscaledTime > _activeReceipt.ExpiresAtTime)
            {
                _activeReceipt = null;
                return;
            }

            EnsureStyle();

            int visibleLines = Math.Min(_activeReceipt.Lines.Count, 8);
            float pad = 10f * uiScale;
            float lineH = 18f * uiScale;
            float width = Mathf.Min(Screen.width * 0.44f, 360f * uiScale);
            float headerH = 26f * uiScale;
            float colHeaderH = 16f * uiScale;
            float footerH = 38f * uiScale;
            float height = pad * 2f + headerH + colHeaderH + visibleLines * lineH + footerH + 6f * uiScale;

            float x = Screen.width - width - 10f * uiScale;
            float y = 46f * uiScale;
            Rect panel = new Rect(x, y, width, height);

            Color bg = highContrast
                ? new Color(0.012f, 0.018f, 0.024f, 0.96f)
                : new Color(0.022f, 0.036f, 0.048f, 0.90f);
            Color primary = highContrast ? Color.white : new Color(0.94f, 0.97f, 1f, 1f);
            Color muted = highContrast ? new Color(0.84f, 0.90f, 0.96f, 1f) : new Color(0.72f, 0.80f, 0.88f, 1f);

            VerticalSliceGameController.DrawPanel(panel, bg);
            VerticalSliceGameController.DrawSolid(new Rect(panel.x, panel.y, panel.width, Mathf.Max(2f, 3f * uiScale)), UiTheme.Success);

            float innerX = panel.x + pad;
            float innerW = panel.width - pad * 2f;
            float cursorY = panel.y + pad;

            DrawText(new Rect(innerX, cursorY, innerW * 0.62f, headerH), "FENCING LEDGER", Mathf.Max(11, Mathf.RoundToInt(13f * uiScale)), UiTheme.Success, TextAnchor.MiddleLeft);
            DrawText(new Rect(innerX + innerW * 0.62f, cursorY, innerW * 0.38f, headerH), $"{_activeReceipt.TotalGemsText} GEMS", Mathf.Max(10, Mathf.RoundToInt(11f * uiScale)), muted, TextAnchor.MiddleRight);
            cursorY += headerH;

            int colFont = Mathf.Max(9, Mathf.RoundToInt(10f * uiScale));
            DrawText(new Rect(innerX, cursorY, innerW * 0.36f, colHeaderH), "GEM", colFont, muted, TextAnchor.MiddleLeft);
            DrawText(new Rect(innerX + innerW * 0.36f, cursorY, innerW * 0.20f, colHeaderH), "QTY", colFont, muted, TextAnchor.MiddleRight);
            DrawText(new Rect(innerX + innerW * 0.56f, cursorY, innerW * 0.18f, colHeaderH), "UNIT", colFont, muted, TextAnchor.MiddleRight);
            DrawText(new Rect(innerX + innerW * 0.74f, cursorY, innerW * 0.26f, colHeaderH), "SUBTOTAL", colFont, muted, TextAnchor.MiddleRight);
            cursorY += colHeaderH;

            int rowFont = Mathf.Max(10, Mathf.RoundToInt(11f * uiScale));
            for (int i = 0; i < visibleLines; i++)
            {
                FenceLedgerLineViewModel line = _activeReceipt.Lines[i];
                DrawText(new Rect(innerX, cursorY, innerW * 0.36f, lineH), line.GemName, rowFont, primary, TextAnchor.MiddleLeft);
                DrawText(new Rect(innerX + innerW * 0.36f, cursorY, innerW * 0.20f, lineH), line.CountText, rowFont, primary, TextAnchor.MiddleRight);
                DrawText(new Rect(innerX + innerW * 0.56f, cursorY, innerW * 0.18f, lineH), line.UnitPriceText, rowFont, muted, TextAnchor.MiddleRight);
                DrawText(new Rect(innerX + innerW * 0.74f, cursorY, innerW * 0.26f, lineH), line.SubtotalText, rowFont, UiTheme.Brass, TextAnchor.MiddleRight);
                cursorY += lineH;
            }

            cursorY += 4f * uiScale;
            VerticalSliceGameController.DrawSolid(new Rect(innerX, cursorY, innerW, 1f), new Color(1f, 1f, 1f, 0.22f));
            cursorY += 4f * uiScale;

            int totalFont = Mathf.Max(11, Mathf.RoundToInt(12f * uiScale));
            DrawText(new Rect(innerX, cursorY, innerW * 0.45f, 18f * uiScale), "TOTAL FENCED", totalFont, primary, TextAnchor.MiddleLeft);
            DrawText(new Rect(innerX + innerW * 0.45f, cursorY, innerW * 0.55f, 18f * uiScale), _activeReceipt.TotalMoneyText, totalFont, UiTheme.Success, TextAnchor.MiddleRight);
            cursorY += 18f * uiScale;

            DrawText(new Rect(innerX, cursorY, innerW, 16f * uiScale), $"WALLET  {_activeReceipt.WalletAfterText}", Mathf.Max(10, Mathf.RoundToInt(11f * uiScale)), muted, TextAnchor.MiddleRight);
        }

        private void EnsureStyle()
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold,
                    wordWrap = false,
                    clipping = TextClipping.Clip,
                };
            }
        }

        private void DrawText(Rect rect, string text, int fontSize, Color color, TextAnchor anchor)
        {
            _labelStyle!.fontSize = fontSize;
            _labelStyle.alignment = anchor;
            _labelStyle.normal.textColor = color;
            GUI.Label(rect, text, _labelStyle);
        }
    }
}
