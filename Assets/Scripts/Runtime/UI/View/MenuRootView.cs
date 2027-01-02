#nullable enable

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Main/pause/settings/credits menu shell. Buttons call MenuStateService, which either delegates to the registered
    /// game-flow gateway or returns an explicit integration error. No unavailable flow is presented as functional.
    /// </summary>
    public sealed class MenuRootView : MonoBehaviour
    {
        private MenuStateService? _menus;
        private int _lastVersion = -1;

        private RectTransform? _root;
        private Image? _dim;
        private RectTransform? _titlePanel;
        private RectTransform? _pausePanel;
        private RectTransform? _creditsPanel;
        private RectTransform? _externalPanel;
        private Text? _externalTitle;
        private UiSettingsPanelView? _settingsPanel;
        private Text? _statusText;
        private readonly Dictionary<RectTransform, Selectable[]> _panelSelectables = new Dictionary<RectTransform, Selectable[]>();

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("Menu Root", parent);
            _dim = UiFactory.CreateImage("Dim", _root, new Color(0.0f, 0.0f, 0.0f, 0.68f));
            StretchFill(_dim.rectTransform);
            _dim.raycastTarget = true;

            _titlePanel = BuildTitlePanel(_root);
            _pausePanel = BuildPausePanel(_root);
            _creditsPanel = BuildCreditsPanel(_root);
            _externalPanel = BuildExternalPanel(_root);

            RectTransform settingsHost = UiFactory.Stretch("Settings Host", _root);
            _settingsPanel = settingsHost.gameObject.AddComponent<UiSettingsPanelView>();
            _settingsPanel.Build(settingsHost);
            _settingsPanel.BackRequested += OnSettingsBackRequested;

            _statusText = UiFactory.CreateText("Status", _root, string.Empty, 15, UiTheme.Warning, TextAnchor.MiddleCenter, FontStyle.Bold);
            _statusText.rectTransform.anchorMin = new Vector2(0.5f, 0.0f);
            _statusText.rectTransform.anchorMax = new Vector2(0.5f, 0.0f);
            _statusText.rectTransform.pivot = new Vector2(0.5f, 0.0f);
            _statusText.rectTransform.sizeDelta = new Vector2(700.0f, 36.0f);
            _statusText.rectTransform.anchoredPosition = new Vector2(0.0f, 12.0f);
            _root.gameObject.SetActive(false);
        }

        public void Bind(MenuStateService menus, IUiSettingsService settings)
        {
            _menus = menus;
            if (_settingsPanel != null)
            {
                _settingsPanel.Bind(settings);
            }

            _lastVersion = -1;
        }

        private void OnDestroy()
        {
            if (_settingsPanel != null)
            {
                _settingsPanel.BackRequested -= OnSettingsBackRequested;
            }
        }

        private void Update()
        {
            if (_menus == null)
            {
                return;
            }

            HandleMenuInput();
            if (_menus.StateVersion == _lastVersion)
            {
                return;
            }

            _lastVersion = _menus.StateVersion;
            Apply(_menus.CurrentState);
        }

        private void HandleMenuInput()
        {
            if (_menus == null)
            {
                return;
            }

            bool cancelPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool pausePressed = cancelPressed || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            bool backPressed = cancelPressed || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);

            if (!pausePressed && !backPressed)
            {
                return;
            }

            switch (_menus.CurrentState)
            {
                case UiMenuState.Gameplay:
                case UiMenuState.Hidden:
                    if (pausePressed)
                    {
                        _menus.TogglePause();
                    }
                    break;
                case UiMenuState.Pause:
                    if (pausePressed)
                    {
                        _menus.Resume();
                    }
                    break;
                case UiMenuState.Settings:
                case UiMenuState.Credits:
                case UiMenuState.FacetBoard:
                case UiMenuState.RareGemCase:
                    if (backPressed)
                    {
                        _menus.CloseOverlay();
                    }
                    break;
            }
        }

        private void Apply(UiMenuState state)
        {
            if (_root == null || _menus == null || _titlePanel == null || _pausePanel == null || _creditsPanel == null || _externalPanel == null || _settingsPanel == null || _statusText == null)
            {
                return;
            }

            bool show = state != UiMenuState.Gameplay && state != UiMenuState.Hidden;
            _root.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            _titlePanel.gameObject.SetActive(state == UiMenuState.Title);
            _pausePanel.gameObject.SetActive(state == UiMenuState.Pause);
            _settingsPanel.gameObject.SetActive(state == UiMenuState.Settings);
            _creditsPanel.gameObject.SetActive(state == UiMenuState.Credits);
            bool external = state == UiMenuState.CoopLobby || state == UiMenuState.Leaderboard;
            _externalPanel.gameObject.SetActive(external);
            if (external && _externalTitle != null)
            {
                _externalTitle.text = state == UiMenuState.CoopLobby ? "CO-OP LOBBY" : "LEADERBOARDS";
            }

            _statusText.text = _menus.StatusMessage;
            _statusText.gameObject.SetActive(!string.IsNullOrWhiteSpace(_menus.StatusMessage));
            RefreshFlowButtons();
            SelectFirstForState(state);
        }

        private void RefreshFlowButtons()
        {
            if (_menus == null)
            {
                return;
            }

            SetCapability("New Vault Button", GameFlowCapabilities.NewVault);
            SetCapability("Continue Button", GameFlowCapabilities.Continue);
            SetCapability("Coop Button", GameFlowCapabilities.Coop);
            SetCapability("Leaderboards Button", GameFlowCapabilities.Leaderboards);
            SetCapability("Return Title Button", GameFlowCapabilities.ReturnToTitle);
        }

        private void SetCapability(string objectName, GameFlowCapabilities capability)
        {
            if (_menus == null)
            {
                return;
            }

            Transform? transform = null;
            if (_titlePanel != null)
            {
                transform = _titlePanel.Find(objectName);
            }

            if (transform == null && _pausePanel != null)
            {
                transform = _pausePanel.Find(objectName);
            }

            if (transform == null)
            {
                return;
            }

            Button? button = transform.GetComponent<Button>();
            if (button != null)
            {
                bool supported = _menus.HasCapability(capability);
                button.interactable = supported;
                Text? label = button.GetComponentInChildren<Text>();
                if (label != null)
                {
                    label.color = supported ? UiTheme.TextPrimary : UiTheme.TextMuted;
                }
            }
        }

        private void SelectFirstForState(UiMenuState state)
        {
            RectTransform? panel = null;
            switch (state)
            {
                case UiMenuState.Title:
                    panel = _titlePanel;
                    break;
                case UiMenuState.Pause:
                    panel = _pausePanel;
                    break;
                case UiMenuState.Credits:
                    panel = _creditsPanel;
                    break;
                case UiMenuState.Settings:
                    if (_settingsPanel != null && _settingsPanel.FirstSelectable != null && EventSystem.current != null)
                    {
                        EventSystem.current.SetSelectedGameObject(_settingsPanel.FirstSelectable.gameObject);
                    }
                    return;
                case UiMenuState.CoopLobby:
                case UiMenuState.Leaderboard:
                    panel = _externalPanel;
                    break;
            }

            if (panel == null || EventSystem.current == null)
            {
                return;
            }

            Selectable[] selectables;
            if (_panelSelectables.TryGetValue(panel, out selectables))
            {
                for (int i = 0; i < selectables.Length; i++)
                {
                    if (selectables[i] != null && selectables[i].interactable)
                    {
                        EventSystem.current.SetSelectedGameObject(selectables[i].gameObject);
                        return;
                    }
                }
            }
        }

        private RectTransform BuildTitlePanel(Transform parent)
        {
            RectTransform panel = CenterPanel(parent, "Title Panel", 460.0f, 560.0f);
            Text title = UiFactory.CreateText("Game Title", panel, "STEAL EVERY GEM", 40, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            title.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            title.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            title.rectTransform.sizeDelta = new Vector2(0.0f, 94.0f);
            title.rectTransform.anchoredPosition = new Vector2(0.0f, -18.0f);
            Text subtitle = UiFactory.CreateText("Subtitle", panel, "FIRST LIGHT VAULT WORKS", 15, UiTheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
            subtitle.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            subtitle.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            subtitle.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            subtitle.rectTransform.sizeDelta = new Vector2(0.0f, 28.0f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0.0f, -112.0f);

            var buttons = new List<Button>();
            float y = -158.0f;
            buttons.Add(MenuButton(panel, "New Vault Button", "NEW VAULT", y, () => _menus?.StartNewVault())); y -= 52.0f;
            buttons.Add(MenuButton(panel, "Continue Button", "CONTINUE", y, () => _menus?.ContinueRun())); y -= 52.0f;
            buttons.Add(MenuButton(panel, "Coop Button", "CO-OP", y, () => _menus?.OpenCoopLobby())); y -= 52.0f;
            buttons.Add(MenuButton(panel, "Leaderboards Button", "LEADERBOARDS", y, () => _menus?.OpenLeaderboards())); y -= 52.0f;
            buttons.Add(MenuButton(panel, "Settings Button", "SETTINGS", y, () => _menus?.OpenSettings())); y -= 52.0f;
            buttons.Add(MenuButton(panel, "Credits Button", "CREDITS", y, () => _menus?.OpenCredits())); y -= 52.0f;
            buttons.Add(MenuButton(panel, "Quit Button", "QUIT", y, () => _menus?.QuitGame()));
            UiFactory.ConfigureVerticalNavigation(buttons.ToArray());
            _panelSelectables[panel] = buttons.ToArray();
            panel.gameObject.SetActive(false);
            return panel;
        }

        private RectTransform BuildPausePanel(Transform parent)
        {
            RectTransform panel = CenterPanel(parent, "Pause Panel", 420.0f, 380.0f);
            Text title = UiFactory.CreateText("Title", panel, "PAUSED", 34, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            title.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            title.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            title.rectTransform.sizeDelta = new Vector2(0.0f, 70.0f);
            title.rectTransform.anchoredPosition = new Vector2(0.0f, -18.0f);
            var buttons = new List<Button>();
            float y = -100.0f;
            buttons.Add(MenuButton(panel, "Resume Button", "RESUME", y, () => _menus?.Resume())); y -= 54.0f;
            buttons.Add(MenuButton(panel, "Settings Button", "SETTINGS", y, () => _menus?.OpenSettings())); y -= 54.0f;
            buttons.Add(MenuButton(panel, "Return Title Button", "RETURN TO TITLE", y, () => _menus?.ReturnToTitle())); y -= 54.0f;
            buttons.Add(MenuButton(panel, "Quit Button", "QUIT", y, () => _menus?.QuitGame()));
            UiFactory.ConfigureVerticalNavigation(buttons.ToArray());
            _panelSelectables[panel] = buttons.ToArray();
            panel.gameObject.SetActive(false);
            return panel;
        }

        private RectTransform BuildCreditsPanel(Transform parent)
        {
            RectTransform panel = CenterPanel(parent, "Credits Panel", 620.0f, 480.0f);
            Text title = UiFactory.CreateText("Title", panel, "CREDITS", 30, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            title.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            title.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            title.rectTransform.sizeDelta = new Vector2(0.0f, 58.0f);
            title.rectTransform.anchoredPosition = new Vector2(0.0f, -16.0f);
            Text body = UiFactory.CreateText("Body", panel, "An original Unity recreation study.\n\nDesign, code, text, shaders, and interface art are original to this project. Generated cinematic media is produced locally through the Bloodshot pipeline and contains no copied footage, logos, audio, or reference bitmaps.", 18, UiTheme.TextPrimary, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.rectTransform.anchorMin = new Vector2(0.0f, 0.24f);
            body.rectTransform.anchorMax = new Vector2(1.0f, 0.82f);
            body.rectTransform.offsetMin = new Vector2(34.0f, 0.0f);
            body.rectTransform.offsetMax = new Vector2(-34.0f, 0.0f);
            Button back = MenuButton(panel, "Back Button", "BACK", -410.0f, () => _menus?.CloseOverlay());
            _panelSelectables[panel] = new Selectable[] { back };
            panel.gameObject.SetActive(false);
            return panel;
        }

        private RectTransform BuildExternalPanel(Transform parent)
        {
            RectTransform panel = CenterPanel(parent, "External Service Panel", 560.0f, 330.0f);
            _externalTitle = UiFactory.CreateText("Title", panel, "EXTERNAL", 30, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            _externalTitle.rectTransform.anchorMin = new Vector2(0.0f, 1.0f);
            _externalTitle.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            _externalTitle.rectTransform.pivot = new Vector2(0.5f, 1.0f);
            _externalTitle.rectTransform.sizeDelta = new Vector2(0.0f, 70.0f);
            _externalTitle.rectTransform.anchoredPosition = new Vector2(0.0f, -18.0f);
            Text body = UiFactory.CreateText("Body", panel, "This surface is controlled by the registered online or netcode integration service.", 17, UiTheme.TextPrimary, TextAnchor.MiddleCenter);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.rectTransform.anchorMin = new Vector2(0.0f, 0.34f);
            body.rectTransform.anchorMax = new Vector2(1.0f, 0.76f);
            body.rectTransform.offsetMin = new Vector2(34.0f, 0.0f);
            body.rectTransform.offsetMax = new Vector2(-34.0f, 0.0f);
            Button back = MenuButton(panel, "Back Button", "BACK", -280.0f, () => _menus?.CloseOverlay());
            _panelSelectables[panel] = new Selectable[] { back };
            panel.gameObject.SetActive(false);
            return panel;
        }

        private RectTransform CenterPanel(Transform parent, string name, float width, float height)
        {
            RectTransform panel = UiFactory.CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), Vector2.zero);
            Image image = UiFactory.CreateImage("Panel", panel, UiTheme.PanelHighContrast);
            StretchFill(image.rectTransform);
            return panel;
        }

        private static Button MenuButton(RectTransform panel, string objectName, string label, float y, UnityEngine.Events.UnityAction action)
        {
            Button button = UiFactory.CreateButton(objectName, panel, label, 18);
            RectTransform buttonRect = (RectTransform)button.transform;
            buttonRect.anchorMin = new Vector2(0.5f, 1.0f);
            buttonRect.anchorMax = new Vector2(0.5f, 1.0f);
            buttonRect.pivot = new Vector2(0.5f, 1.0f);
            buttonRect.sizeDelta = new Vector2(300.0f, 42.0f);
            buttonRect.anchoredPosition = new Vector2(0.0f, y);
            button.onClick.AddListener(action);
            return button;
        }

        private void OnSettingsBackRequested()
        {
            _menus?.CloseSettings();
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
