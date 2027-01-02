#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using StealEveryGem.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// Commercial-shell overlay renderer for Title, Destructive New Heist Confirmation, Pause,
    /// Controls, and Settings. Uses Input System hit-testing and keyboard navigation (matching
    /// FacetsBoardView) and StealEveryGem.UI.UiTheme tokens so every control works reliably
    /// under Input System-only and software-rendered builds.
    /// </summary>
    internal sealed class VerticalSliceShellView
    {
        private const float ReferenceWidth = 1600f;
        private const float ReferenceHeight = 900f;

        private readonly List<MenuEntry> _entries = new List<MenuEntry>(12);
        private int _selectedIndex;
        private string _lastScreenKey = string.Empty;

        private GUIStyle? _titleStyle;
        private GUIStyle? _subtitleStyle;
        private GUIStyle? _buttonStyle;
        private GUIStyle? _bodyStyle;
        private GUIStyle? _labelLeftStyle;
        private GUIStyle? _valueRightStyle;
        private GUIStyle? _statusStyle;
        private int _styleScreenWidth;
        private int _styleScreenHeight;

        private readonly struct MenuEntry
        {
            public MenuEntry(
                string label,
                string valueText,
                Rect rect,
                Action activate,
                Action<int>? adjust = null,
                bool isDanger = false,
                bool isPrimary = false)
            {
                Label = label;
                ValueText = valueText;
                Rect = rect;
                Activate = activate;
                Adjust = adjust;
                IsDanger = isDanger;
                IsPrimary = isPrimary;
            }

            public string Label { get; }
            public string ValueText { get; }
            public Rect Rect { get; }
            public Action Activate { get; }
            public Action<int>? Adjust { get; }
            public bool IsDanger { get; }
            public bool IsPrimary { get; }
        }

        public void HandleInput(VerticalSliceGameShellController shell, bool softwareRenderer)
        {
            if (shell == null || shell.IsGameplayActive)
            {
                return;
            }

            RebuildEntries(shell, softwareRenderer);

            if (WasKeyPressed(Key.Escape))
            {
                shell.HandleEscape();
                return;
            }

            if (_entries.Count == 0)
            {
                return;
            }

            int moveY = (WasKeyPressed(Key.DownArrow) || WasKeyPressed(Key.S) ? 1 : 0)
                - (WasKeyPressed(Key.UpArrow) || WasKeyPressed(Key.W) ? 1 : 0);
            if (moveY != 0)
            {
                _selectedIndex = (_selectedIndex + moveY + _entries.Count) % _entries.Count;
            }

            int moveX = (WasKeyPressed(Key.RightArrow) || WasKeyPressed(Key.D) ? 1 : 0)
                - (WasKeyPressed(Key.LeftArrow) || WasKeyPressed(Key.A) ? 1 : 0);
            if (moveX != 0 && _selectedIndex >= 0 && _selectedIndex < _entries.Count)
            {
                _entries[_selectedIndex].Adjust?.Invoke(moveX);
                return;
            }

            if (WasKeyPressed(Key.Enter) || WasKeyPressed(Key.NumpadEnter) || WasKeyPressed(Key.Space))
            {
                if (_selectedIndex >= 0 && _selectedIndex < _entries.Count)
                {
                    _entries[_selectedIndex].Activate();
                }

                return;
            }

            Mouse? mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            bool clicked = mouse.leftButton.wasPressedThisFrame;
            if (!clicked && mouse.delta.ReadValue().sqrMagnitude <= 0f)
            {
                return;
            }

            Vector2 point = mouse.position.ReadValue();
            point.y = Screen.height - point.y;

            for (int i = 0; i < _entries.Count; i++)
            {
                MenuEntry entry = _entries[i];
                Rect screenRect = ToScreen(entry.Rect);
                if (!screenRect.Contains(point))
                {
                    continue;
                }

                _selectedIndex = i;
                if (!clicked)
                {
                    return;
                }

                if (entry.Adjust != null)
                {
                    Rect minusRect = ToScreen(GetStepMinusRect(entry.Rect));
                    Rect plusRect = ToScreen(GetStepPlusRect(entry.Rect));
                    if (minusRect.Contains(point))
                    {
                        entry.Adjust(-1);
                        return;
                    }

                    if (plusRect.Contains(point))
                    {
                        entry.Adjust(1);
                        return;
                    }
                }

                entry.Activate();
                return;
            }
        }

        public void Draw(VerticalSliceGameShellController shell, bool softwareRenderer)
        {
            if (shell == null || shell.IsGameplayActive)
            {
                return;
            }

            EnsureStyles();
            RebuildEntries(shell, softwareRenderer);

            // Full-screen dark vault glass backdrop
            Color backdrop = ToColor(UiTheme.Backdrop);
            backdrop.a = shell.CurrentState == UiMenuState.Title ? 0.80f : 0.72f;
            VerticalSliceGameController.DrawSolid(new Rect(0f, 0f, Screen.width, Screen.height), backdrop);

            if (shell.IsConfirmingNewHeist)
            {
                DrawNewHeistConfirmPanel(shell);
            }
            else if (shell.IsControlsOpen)
            {
                DrawControlsPanel();
            }
            else if (shell.CurrentState == UiMenuState.Settings)
            {
                DrawSettingsPanel(shell, softwareRenderer);
            }
            else if (shell.CurrentState == UiMenuState.Pause)
            {
                DrawPausePanel();
            }
            else
            {
                DrawTitlePanel(shell);
            }

            DrawEntries();
            DrawFeedbackBanner(shell);
        }

        private void RebuildEntries(VerticalSliceGameShellController shell, bool softwareRenderer)
        {
            string screenKey = shell.IsConfirmingNewHeist
                ? "confirm_new"
                : shell.IsControlsOpen
                    ? "controls"
                    : shell.CurrentState.ToString();

            if (!string.Equals(screenKey, _lastScreenKey, StringComparison.Ordinal))
            {
                _lastScreenKey = screenKey;
                _selectedIndex = 0;
            }

            _entries.Clear();

            if (shell.IsConfirmingNewHeist)
            {
                _entries.Add(new MenuEntry(
                    "CONFIRM NEW HEIST",
                    string.Empty,
                    new Rect(560f, 515f, 480f, 54f),
                    shell.ConfirmNewHeist,
                    isDanger: true));
                _entries.Add(new MenuEntry(
                    "CANCEL",
                    string.Empty,
                    new Rect(560f, 583f, 480f, 54f),
                    shell.CancelNewHeistConfirmation));
            }
            else if (shell.IsControlsOpen)
            {
                _entries.Add(new MenuEntry(
                    "BACK",
                    string.Empty,
                    new Rect(620f, 705f, 360f, 52f),
                    shell.CloseControls,
                    isPrimary: true));
            }
            else if (shell.CurrentState == UiMenuState.Settings)
            {
                VerticalSliceUserSettingsData settings = shell.CaptureCurrentUserSettings();
                float y = 212f;
                const float rowHeight = 52f;
                const float gap = 10f;
                const float x = 380f;
                const float w = 840f;

                _entries.Add(new MenuEntry(
                    "MOUSE SENSITIVITY",
                    settings.MouseSensitivity.ToString("0.00", CultureInfo.InvariantCulture) + "x",
                    new Rect(x, y, w, rowHeight),
                    () => shell.SetMouseSensitivity(settings.MouseSensitivity + 0.10f),
                    delta => shell.SetMouseSensitivity(Mathf.Round((settings.MouseSensitivity + delta * 0.10f) * 100f) / 100f)));
                y += rowHeight + gap;

                _entries.Add(new MenuEntry(
                    "INVERT Y AXIS",
                    settings.InvertLookY ? "ON" : "OFF",
                    new Rect(x, y, w, rowHeight),
                    () => shell.SetInvertLookY(!settings.InvertLookY),
                    _ => shell.SetInvertLookY(!settings.InvertLookY)));
                y += rowHeight + gap;

                string qualityLabel = settings.QualityPreset switch
                {
                    VerticalSliceQualityPreset.Low => "LOW",
                    VerticalSliceQualityPreset.High => softwareRenderer ? "HIGH (SW SAFE)" : "HIGH",
                    _ => softwareRenderer ? "AUTO (SOFTWARE)" : "AUTO"
                };
                _entries.Add(new MenuEntry(
                    "QUALITY PRESET",
                    qualityLabel,
                    new Rect(x, y, w, rowHeight),
                    () => shell.CycleQualityPreset(1),
                    delta => shell.CycleQualityPreset(delta)));
                y += rowHeight + gap;

                _entries.Add(new MenuEntry(
                    "HUD SCALE",
                    $"{Mathf.RoundToInt(settings.HudScale * 100f)}%",
                    new Rect(x, y, w, rowHeight),
                    () => shell.SetHudScale(settings.HudScale + 0.05f),
                    delta => shell.SetHudScale(Mathf.Round((settings.HudScale + delta * 0.05f) * 100f) / 100f)));
                y += rowHeight + gap;

                _entries.Add(new MenuEntry(
                    "HIGH-CONTRAST HUD",
                    settings.HighContrastHud ? "ON" : "OFF",
                    new Rect(x, y, w, rowHeight),
                    () => shell.SetHighContrastHud(!settings.HighContrastHud),
                    _ => shell.SetHighContrastHud(!settings.HighContrastHud)));
                y += rowHeight + gap;

                _entries.Add(new MenuEntry(
                    "REDUCED MOTION",
                    settings.ReducedMotion ? "ON" : "OFF",
                    new Rect(x, y, w, rowHeight),
                    () => shell.SetReducedMotion(!settings.ReducedMotion),
                    _ => shell.SetReducedMotion(!settings.ReducedMotion)));
                y += rowHeight + gap;

                _entries.Add(new MenuEntry(
                    "AUTO-PAUSE ON FOCUS LOSS",
                    settings.AutoPauseOnFocusLoss ? "ON" : "OFF",
                    new Rect(x, y, w, rowHeight),
                    () => shell.SetAutoPauseOnFocusLoss(!settings.AutoPauseOnFocusLoss),
                    _ => shell.SetAutoPauseOnFocusLoss(!settings.AutoPauseOnFocusLoss)));
                y += rowHeight + 22f;

                _entries.Add(new MenuEntry(
                    "RESET DEFAULTS",
                    string.Empty,
                    new Rect(380f, y, 405f, 52f),
                    shell.ResetSettingsToDefaults));
                _entries.Add(new MenuEntry(
                    "BACK",
                    string.Empty,
                    new Rect(815f, y, 405f, 52f),
                    shell.CloseSettings,
                    isPrimary: true));
            }
            else if (shell.CurrentState == UiMenuState.Pause)
            {
                float y = 266f;
                const float h = 54f;
                const float step = 68f;
                const float x = 560f;
                const float w = 480f;

                _entries.Add(new MenuEntry("RESUME", string.Empty, new Rect(x, y, w, h), shell.Resume, isPrimary: true));
                y += step;
                _entries.Add(new MenuEntry("SAVE HEIST", string.Empty, new Rect(x, y, w, h), shell.SaveFromPause));
                y += step;
                _entries.Add(new MenuEntry("CONTROLS", string.Empty, new Rect(x, y, w, h), shell.OpenControls));
                y += step;
                _entries.Add(new MenuEntry("SETTINGS", string.Empty, new Rect(x, y, w, h), shell.OpenSettings));
                y += step;
                _entries.Add(new MenuEntry("RETURN TO TITLE", string.Empty, new Rect(x, y, w, h), shell.ReturnToTitle));
                y += step;
                _entries.Add(new MenuEntry("QUIT", string.Empty, new Rect(x, y, w, h), shell.Quit));
            }
            else
            {
                float y = shell.HasValidSave ? 330f : 350f;
                const float h = 56f;
                const float step = 70f;
                const float x = 560f;
                const float w = 480f;

                if (shell.HasValidSave)
                {
                    _entries.Add(new MenuEntry("CONTINUE HEIST", string.Empty, new Rect(x, y, w, h), shell.RequestContinue, isPrimary: true));
                    y += step;
                }

                _entries.Add(new MenuEntry(
                    "NEW HEIST",
                    string.Empty,
                    new Rect(x, y, w, h),
                    shell.RequestNewHeist,
                    isPrimary: !shell.HasValidSave));
                y += step;
                _entries.Add(new MenuEntry("CONTROLS", string.Empty, new Rect(x, y, w, h), shell.OpenControls));
                y += step;
                _entries.Add(new MenuEntry("SETTINGS", string.Empty, new Rect(x, y, w, h), shell.OpenSettings));
                y += step;
                _entries.Add(new MenuEntry("QUIT", string.Empty, new Rect(x, y, w, h), shell.Quit));
            }

            if (_selectedIndex >= _entries.Count)
            {
                _selectedIndex = Math.Max(0, _entries.Count - 1);
            }
        }

        private void DrawTitlePanel(VerticalSliceGameShellController shell)
        {
            VerticalSliceGameController.DrawPanel(ToScreen(new Rect(440f, 118f, 720f, 650f)), ToColor(UiTheme.PanelHighContrast));
            GUI.Label(ToScreen(new Rect(470f, 148f, 660f, 76f)), "STEAL EVERY GEM", _titleStyle);
            GUI.Label(ToScreen(new Rect(470f, 218f, 660f, 34f)), "THE VAULT HEIST", _subtitleStyle);

            if (shell.HasValidSave)
            {
                VerticalSliceSaveSummary summary = shell.SaveSummary;
                string summaryLine =
                    $"SAVED HEIST: {summary.ChamberName.ToUpperInvariant()}  ·  " +
                    $"{VerticalSliceHudPresenter.FormatMoney(summary.WalletCents)}  ·  " +
                    $"{VerticalSliceHudPresenter.FormatCount(summary.LifetimeExtractedGems)} GEMS  ·  {summary.CutFacetCount} FACETS";
                GUI.Label(ToScreen(new Rect(470f, 266f, 660f, 44f)), summaryLine, _bodyStyle);
            }
            else
            {
                GUI.Label(ToScreen(new Rect(470f, 274f, 660f, 44f)), "NO SAVED HEIST FOUND — START A NEW HEIST", _bodyStyle);
            }
        }

        private void DrawNewHeistConfirmPanel(VerticalSliceGameShellController shell)
        {
            VerticalSliceGameController.DrawPanel(ToScreen(new Rect(430f, 220f, 740f, 455f)), ToColor(UiTheme.PanelHighContrast));
            GUI.Label(ToScreen(new Rect(470f, 252f, 660f, 58f)), "ABANDON SAVED HEIST?", _titleStyle);
            VerticalSliceSaveSummary summary = shell.SaveSummary;
            string detail =
                "Starting a new heist permanently deletes your current save.\n\n" +
                $"Current save: {summary.ChamberName}  ·  {VerticalSliceHudPresenter.FormatMoney(summary.WalletCents)}  ·  {VerticalSliceHudPresenter.FormatCount(summary.LifetimeExtractedGems)} gems stolen";
            GUI.Label(ToScreen(new Rect(475f, 336f, 650f, 145f)), detail, _bodyStyle);
        }

        private void DrawPausePanel()
        {
            VerticalSliceGameController.DrawPanel(ToScreen(new Rect(460f, 146f, 680f, 578f)), ToColor(UiTheme.PanelHighContrast));
            GUI.Label(ToScreen(new Rect(490f, 174f, 620f, 64f)), "PAUSED", _titleStyle);
            GUI.Label(ToScreen(new Rect(490f, 228f, 620f, 26f)), "SIMULATION PAUSED · PRESS ESC TO RESUME", _subtitleStyle);
        }

        private void DrawControlsPanel()
        {
            VerticalSliceGameController.DrawPanel(ToScreen(new Rect(360f, 118f, 880f, 664f)), ToColor(UiTheme.PanelHighContrast));
            GUI.Label(ToScreen(new Rect(390f, 144f, 820f, 58f)), "CONTROLS", _titleStyle);

            (string key, string action)[] bindings =
            {
                ("W / A / S / D", "Move across the vault floor"),
                ("SHIFT / SPACE", "Sprint / Jump"),
                ("MOUSE", "Look around (adjust sensitivity & invert Y in Settings)"),
                ("LEFT CLICK", "Use equipped tool (click-burst or hold-extract)"),
                ("E", "Fence gems · Buy tool · Open FACETS · Descend rope"),
                ("R", "Buy next bag upgrade at the Black Market"),
                ("Q / ] / WHEEL / 1-9", "Switch owned tools"),
                ("F5 / F9", "Quick Save / Quick Load"),
                ("ESC", "Pause menu · Close FACETS / Back")
            };

            float y = 220f;
            for (int i = 0; i < bindings.Length; i++)
            {
                Rect row = new Rect(410f, y, 780f, 44f);
                Color rowColor = i % 2 == 0
                    ? new Color(0.05f, 0.10f, 0.14f, 0.72f)
                    : new Color(0.03f, 0.06f, 0.09f, 0.52f);
                VerticalSliceGameController.DrawSolid(ToScreen(row), rowColor);
                GUI.Label(ToScreen(new Rect(row.x + 18f, row.y, 260f, row.height)), bindings[i].key, _labelLeftStyle);
                GUI.Label(ToScreen(new Rect(row.x + 286f, row.y, row.width - 304f, row.height)), bindings[i].action, _valueRightStyle);
                y += 50f;
            }
        }

        private void DrawSettingsPanel(VerticalSliceGameShellController shell, bool softwareRenderer)
        {
            VerticalSliceGameController.DrawPanel(ToScreen(new Rect(330f, 96f, 940f, 686f)), ToColor(UiTheme.PanelHighContrast));
            GUI.Label(ToScreen(new Rect(360f, 120f, 880f, 54f)), "SETTINGS & ACCESSIBILITY", _titleStyle);
            string sub = softwareRenderer
                ? "SAVED AUTOMATICALLY TO LOCAL SETTINGS · SOFTWARE RENDERER ACTIVE"
                : "SAVED AUTOMATICALLY TO LOCAL SETTINGS · LEFT/RIGHT OR CLICK +/- TO ADJUST";
            GUI.Label(ToScreen(new Rect(360f, 172f, 880f, 28f)), sub, _subtitleStyle);
        }

        private void DrawEntries()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                MenuEntry entry = _entries[i];
                bool selected = i == _selectedIndex;
                Rect screenRect = ToScreen(entry.Rect);

                Color fill;
                if (entry.IsDanger)
                {
                    fill = selected
                        ? new Color(0.72f, 0.18f, 0.14f, 0.96f)
                        : new Color(0.45f, 0.12f, 0.10f, 0.90f);
                }
                else if (entry.IsPrimary)
                {
                    fill = selected
                        ? new Color(0.20f, 0.44f, 0.50f, 0.96f)
                        : new Color(0.11f, 0.25f, 0.30f, 0.92f);
                }
                else
                {
                    fill = selected
                        ? ToColor(UiTheme.PanelRaised)
                        : ToColor(UiTheme.Panel);
                }

                VerticalSliceGameController.DrawSolid(screenRect, fill);

                Color border = selected
                    ? ToColor(UiTheme.Focus)
                    : (entry.IsDanger ? ToColor(UiTheme.Warning) : ToColor(UiTheme.BrassDark));
                DrawBorder(screenRect, border, selected ? 2f : 1f);

                if (string.IsNullOrEmpty(entry.ValueText))
                {
                    GUI.Label(screenRect, entry.Label, _buttonStyle);
                }
                else
                {
                    GUI.Label(ToScreen(new Rect(entry.Rect.x + 20f, entry.Rect.y, entry.Rect.width * 0.54f, entry.Rect.height)), entry.Label, _labelLeftStyle);

                    if (entry.Adjust != null)
                    {
                        Rect minusRect = ToScreen(GetStepMinusRect(entry.Rect));
                        Rect plusRect = ToScreen(GetStepPlusRect(entry.Rect));
                        VerticalSliceGameController.DrawSolid(minusRect, new Color(0.08f, 0.15f, 0.20f, 0.95f));
                        VerticalSliceGameController.DrawSolid(plusRect, new Color(0.08f, 0.15f, 0.20f, 0.95f));
                        GUI.Label(minusRect, "-", _buttonStyle);
                        GUI.Label(plusRect, "+", _buttonStyle);
                        GUI.Label(
                            ToScreen(new Rect(entry.Rect.x + entry.Rect.width - 255f, entry.Rect.y, 160f, entry.Rect.height)),
                            entry.ValueText,
                            _buttonStyle);
                    }
                    else
                    {
                        GUI.Label(
                            ToScreen(new Rect(entry.Rect.x + entry.Rect.width * 0.55f, entry.Rect.y, entry.Rect.width * 0.42f, entry.Rect.height)),
                            entry.ValueText,
                            _valueRightStyle);
                    }
                }
            }
        }

        private void DrawFeedbackBanner(VerticalSliceGameShellController shell)
        {
            string message = !string.IsNullOrWhiteSpace(shell.FeedbackMessage)
                ? shell.FeedbackMessage
                : shell.Menus.StatusMessage;
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            Rect banner = ToScreen(new Rect(420f, 804f, 760f, 44f));
            VerticalSliceGameController.DrawPanel(banner, new Color(0.06f, 0.03f, 0.01f, 0.92f));
            GUI.Label(banner, message, _statusStyle);
        }

        private static Rect GetStepMinusRect(Rect rowRect)
        {
            return new Rect(rowRect.x + rowRect.width - 305f, rowRect.y + 7f, 42f, rowRect.height - 14f);
        }

        private static Rect GetStepPlusRect(Rect rowRect)
        {
            return new Rect(rowRect.x + rowRect.width - 88f, rowRect.y + 7f, 42f, rowRect.height - 14f);
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null && _styleScreenWidth == Screen.width && _styleScreenHeight == Screen.height)
            {
                return;
            }

            _styleScreenWidth = Screen.width;
            _styleScreenHeight = Screen.height;
            float scale = Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight);
            scale = Mathf.Clamp(scale, 0.55f, 1.35f);

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(22, Mathf.RoundToInt(42f * scale)),
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ToColor(UiTheme.Brass) }
            };
            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(12, Mathf.RoundToInt(15f * scale)),
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ToColor(UiTheme.TextMuted) }
            };
            _buttonStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(14, Mathf.RoundToInt(20f * scale)),
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ToColor(UiTheme.TextPrimary) }
            };
            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(12, Mathf.RoundToInt(17f * scale)),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { textColor = ToColor(UiTheme.TextMuted) }
            };
            _labelLeftStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(13, Mathf.RoundToInt(18f * scale)),
                alignment = TextAnchor.MiddleLeft,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ToColor(UiTheme.TextPrimary) }
            };
            _valueRightStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale)),
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = ToColor(UiTheme.TextMuted) }
            };
            _statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(13, Mathf.RoundToInt(17f * scale)),
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ToColor(UiTheme.Brass) }
            };
        }

        private static Rect ToScreen(Rect reference)
        {
            float sx = Screen.width / ReferenceWidth;
            float sy = Screen.height / ReferenceHeight;
            return new Rect(reference.x * sx, reference.y * sy, reference.width * sx, reference.height * sy);
        }

        private static Color ToColor(Color32 color)
        {
            return color;
        }

        private static void DrawBorder(Rect rect, Color color, float thickness)
        {
            VerticalSliceGameController.DrawSolid(new Rect(rect.x, rect.y, rect.width, thickness), color);
            VerticalSliceGameController.DrawSolid(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            VerticalSliceGameController.DrawSolid(new Rect(rect.x, rect.y, thickness, rect.height), color);
            VerticalSliceGameController.DrawSolid(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private static bool WasKeyPressed(Key key)
        {
            return Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
        }
    }
}
