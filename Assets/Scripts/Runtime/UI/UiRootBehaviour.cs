#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Services;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Runtime-generated uGUI root. It creates the complete original interface in code so scenes/shared prefabs do not
    /// become cross-lane merge bottlenecks, and it binds views only to contracts/state services.
    /// </summary>
    public sealed class UiRootBehaviour : MonoBehaviour
    {
        private Canvas? _canvas;
        private CanvasScaler? _scaler;
        private RectTransform? _safeArea;
        private UiSafeAreaBehaviour? _safeAreaBehaviour;
        private GameRuntime? _runtime;
        private IUiSettingsService? _settings;
        private MenuStateService? _menus;
        private int _lastMenuVersion = -1;
        private int _lastSettingsVersion = -1;

        private HudView? _hudView;
        private InteractionPromptView? _promptView;
        private ObjectiveFeedView? _objectiveView;
        private ToolHotbarView? _hotbarView;
        private ToastNotificationView? _toastView;
        private MenuRootView? _menuView;
        private FacetBoardView? _facetView;
        private RareGemCaseView? _rareCaseView;
        private FloatingGemTextView? _floatingTextView;
        private ObjectiveWaypointView? _waypointView;
        private ShopOfferDetailsView? _shopDetailsView;
        private bool _bound;

        public void Initialize(GameRuntime runtime)
        {
            if (runtime == null)
            {
                throw new ArgumentNullException(nameof(runtime));
            }

            if (_bound)
            {
                return;
            }

            _runtime = runtime;
            EnsureCanvas();
            BuildViews();
            BindViews(runtime);
            _bound = true;
        }

        private void Update()
        {
            if (!_bound || _menus == null || _settings == null)
            {
                return;
            }

            if (_settings.Version != _lastSettingsVersion)
            {
                _lastSettingsVersion = _settings.Version;
                UiSettingsSnapshot settings = _settings.Current;
                if (_safeArea != null)
                {
                    float scale = Mathf.Clamp(settings.UiScale, 0.8f, 1.3f);
                    _safeArea.localScale = new Vector3(scale, scale, 1.0f);
                }
            }

            if (_menus.StateVersion != _lastMenuVersion)
            {
                _lastMenuVersion = _menus.StateVersion;
                ApplyMenuVisibility(_menus.CurrentState);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _settings != null && _menus != null && _settings.Current.AutoPauseOnFocusLoss && _menus.CurrentState == UiMenuState.Gameplay)
            {
                _menus.Pause();
            }
        }

        private void EnsureCanvas()
        {
            EnsureEventSystem();
            _canvas = GetComponent<Canvas>();
            if (_canvas == null)
            {
                _canvas = gameObject.AddComponent<Canvas>();
            }

            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.pixelPerfect = false;
            _canvas.sortingOrder = 100;
            _scaler = GetComponent<CanvasScaler>();
            if (_scaler == null)
            {
                _scaler = gameObject.AddComponent<CanvasScaler>();
            }

            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1280.0f, 720.0f);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = 0.5f;

            if (GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            RectTransform rootRect = (RectTransform)transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            RectTransform safeHost = UiFactory.Stretch("Safe Area", transform);
            _safeArea = safeHost;
            _safeAreaBehaviour = safeHost.gameObject.AddComponent<UiSafeAreaBehaviour>();
            _safeAreaBehaviour.ApplyNow();
        }

        private void BuildViews()
        {
            if (_safeArea == null)
            {
                return;
            }

            _hudView = CreateView<HudView>("HUD View");
            _hudView.Build(_safeArea);
            _promptView = CreateView<InteractionPromptView>("Prompt View");
            _promptView.Build(_safeArea);
            _objectiveView = CreateView<ObjectiveFeedView>("Objective Feed View");
            _objectiveView.Build(_safeArea);
            _waypointView = CreateView<ObjectiveWaypointView>("Objective Waypoint View");
            _waypointView.Build(_safeArea);
            _hotbarView = CreateView<ToolHotbarView>("Tool Hotbar View");
            _hotbarView.Build(_safeArea);
            _floatingTextView = CreateView<FloatingGemTextView>("Floating Gem Text View");
            _floatingTextView.Build(_safeArea);
            _shopDetailsView = CreateView<ShopOfferDetailsView>("Shop Details View");
            _shopDetailsView.Build(_safeArea);
            _toastView = CreateView<ToastNotificationView>("Toast View");
            _toastView.Build(_safeArea);
            _facetView = CreateView<FacetBoardView>("Facet Board View");
            _facetView.Build(_safeArea);
            _rareCaseView = CreateView<RareGemCaseView>("Rare Gem Case View");
            _rareCaseView.Build(_safeArea);
            _menuView = CreateView<MenuRootView>("Menu View");
            _menuView.Build(_safeArea);
        }

        private T CreateView<T>(string name) where T : Component
        {
            if (_safeArea == null)
            {
                throw new InvalidOperationException("The safe area must exist before views are created.");
            }

            var go = new GameObject(name, typeof(RectTransform), typeof(T));
            go.transform.SetParent(_safeArea, false);
            return go.GetComponent<T>();
        }

        private void BindViews(GameRuntime runtime)
        {
            IServiceResolver services = runtime.Services;
            UiSettingsService settings = services.Resolve<UiSettingsService>();
            UiFormattingService formatting = services.Resolve<UiFormattingService>();
            InputGlyphService glyphs = services.Resolve<InputGlyphService>();
            HudStateService hud = services.Resolve<HudStateService>();
            ObjectiveFeedService objectives = services.Resolve<ObjectiveFeedService>();
            ToastNotificationService toasts = services.Resolve<ToastNotificationService>();
            ToolHotbarStateService hotbar = services.Resolve<ToolHotbarStateService>();
            InteractionPromptStateService prompts = services.Resolve<InteractionPromptStateService>();
            MenuStateService menus = services.Resolve<MenuStateService>();
            FacetBoardStateService facets = services.Resolve<FacetBoardStateService>();
            RareGemCaseStateService rareCase = services.Resolve<RareGemCaseStateService>();
            FloatingGemTextService floatingText = services.Resolve<FloatingGemTextService>();

            _settings = settings;
            _menus = menus;
            _hudView?.Bind(hud, formatting, settings);
            _promptView?.Bind(prompts, glyphs, settings);
            _objectiveView?.Bind(objectives);
            IWaypointPresentationSource? waypointSource = null;
            IReadOnlyList<IWaypointPresentationSource> waypointSources = services.ResolveAll<IWaypointPresentationSource>();
            if (waypointSources.Count > 0)
            {
                waypointSource = waypointSources[0];
            }

            _waypointView?.Bind(objectives, waypointSource);
            _hotbarView?.Bind(hotbar, glyphs, formatting, settings);
            _floatingTextView?.Bind(floatingText, settings);
            IEconomyService? economy = null;
            services.TryResolve(out economy);
            _shopDetailsView?.Bind(prompts, economy, services, formatting, settings);
            _toastView?.Bind(toasts);
            _facetView?.Bind(facets, formatting, glyphs, settings);
            _rareCaseView?.Bind(rareCase, glyphs, settings);
            _menuView?.Bind(menus, settings);
            ApplyMenuVisibility(menus.CurrentState);
        }

        private void ApplyMenuVisibility(UiMenuState state)
        {
            bool worldHud = state == UiMenuState.Gameplay || state == UiMenuState.Pause;
            bool activeGameplay = state == UiMenuState.Gameplay;
            _hudView?.SetGameplayVisible(worldHud);
            _promptView?.SetGameplayVisible(activeGameplay);
            _objectiveView?.SetGameplayVisible(worldHud);
            _waypointView?.SetGameplayVisible(activeGameplay);
            _hotbarView?.SetGameplayVisible(worldHud);
            _floatingTextView?.SetGameplayVisible(activeGameplay);
            _shopDetailsView?.SetGameplayVisible(activeGameplay);
            _toastView?.SetGameplayVisible(worldHud || state == UiMenuState.FacetBoard || state == UiMenuState.RareGemCase);
            _facetView?.SetOpen(state == UiMenuState.FacetBoard);
            _rareCaseView?.SetOpen(state == UiMenuState.RareGemCase);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var inputModule = eventSystemObject.GetComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
        }
    }
}
