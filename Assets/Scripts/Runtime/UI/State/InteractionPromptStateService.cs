#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Produces the center contextual prompt. A registered IInteractionPromptSource is preferred; without one the
    /// service makes a best-effort read from IPlayerInteractionService using the documented fallback context.
    /// </summary>
    public sealed class InteractionPromptStateService : IInitializableService, ITickableService, IShutdownService
    {
        private readonly UiSubscriptionBag _subscriptions = new UiSubscriptionBag();
        private IEventBus? _events;
        private IInteractionPromptSource? _promptSource;
        private IPlayerInteractionService? _interactionService;
        private IPlayerToolbelt? _toolbelt;
        private ToolCatalog? _toolCatalog;
        private InputGlyphService? _glyphs;
        private HudStateService? _hudState;
        private InteractionPromptSnapshot _current = InteractionPromptSnapshot.Hidden;
        private UiControlScheme _lastScheme = UiControlScheme.Unknown;
        private double _nextFallbackRefreshUnscaledTime;
        private bool _forceRefresh = true;

        public int LocalPlayerIndex { get; set; }

        public int StateVersion { get; private set; }

        public InteractionPromptSnapshot Current => _current;

        public InteractionPromptSnapshot CaptureSnapshot()
        {
            return _current;
        }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            context.Services.TryResolve(out _interactionService);
            context.Services.TryResolve(out _toolCatalog);
            context.Services.TryResolve(out _glyphs);
            context.Services.TryResolve(out _hudState);
            ResolvePromptSource(context.Services);
            ResolveToolbelt(context.Services);

            _subscriptions.Add(context.Events.Subscribe<InteractionTargetChangedEvent>(OnInteractionTargetChanged));
            _subscriptions.Add(context.Events.Subscribe<ActiveToolChangedEvent>(OnActiveToolChanged));
            _subscriptions.Add(context.Events.Subscribe<BagFilledEvent>(OnBagStateEvent));
            _subscriptions.Add(context.Events.Subscribe<BagEmptiedEvent>(OnBagStateEvent));
        }

        public void Tick(GameTick tick)
        {
            bool schemeChanged = _glyphs != null && _glyphs.ActiveScheme != _lastScheme;
            if (_promptSource == null && !_forceRefresh && !schemeChanged && tick.UnscaledTime < _nextFallbackRefreshUnscaledTime)
            {
                return;
            }

            if (_promptSource == null)
            {
                _nextFallbackRefreshUnscaledTime = tick.UnscaledTime + 0.1;
            }

            InteractionPromptSnapshot next = BuildSnapshot();
            next = next.WithVersion(StateVersion + 1);
            if (!next.Equals(_current) || schemeChanged)
            {
                _current = next;
                StateVersion++;
                _events?.Publish(new InteractionPromptChangedEvent(StateVersion));
            }

            _lastScheme = _glyphs != null ? _glyphs.ActiveScheme : UiControlScheme.Unknown;
            _forceRefresh = false;
        }

        public void Shutdown()
        {
            _subscriptions.Dispose();
        }

        public void ForceRefresh()
        {
            _forceRefresh = true;
        }

        private InteractionPromptSnapshot BuildSnapshot()
        {
            InteractionPromptFrame frame;
            if (_promptSource != null && _promptSource.TryGetPrompt(LocalPlayerIndex, out frame))
            {
                return BuildFromFrame(frame);
            }

            return BuildFallbackSnapshot();
        }

        private InteractionPromptSnapshot BuildFromFrame(InteractionPromptFrame frame)
        {
            if (string.IsNullOrEmpty(frame.TargetId) && string.IsNullOrEmpty(frame.ActionText))
            {
                return InteractionPromptSnapshot.Hidden;
            }

            string input = _glyphs != null ? _glyphs.GetInputLabel(frame.InputKind, frame.CustomInputText) : frame.CustomInputText;
            return new InteractionPromptSnapshot(
                true,
                input,
                frame.ActionText,
                frame.UnavailableReason,
                frame.HoldProgress,
                frame.IsHoldInteraction,
                frame.CanInteract,
                frame.IsUrgent,
                frame.TargetId,
                StateVersion,
                frame.InputKind);
        }

        private InteractionPromptSnapshot BuildFallbackSnapshot()
        {
            if (_interactionService == null)
            {
                return InteractionPromptSnapshot.Hidden;
            }

            IInteractionTarget? target;
            if (!_interactionService.TryGetCurrentTarget(LocalPlayerIndex, out target) || target == null)
            {
                return InteractionPromptSnapshot.Hidden;
            }

            ToolId activeTool = _toolbelt != null ? _toolbelt.ActiveTool : ToolId.BareHands;
            var context = new PlayerInteractionContext(LocalPlayerIndex, activeTool, Vector3.zero, Vector3.up, 0.0f);
            string action = target.GetPrompt(context);
            InteractionAvailability availability = target.Evaluate(context);
            PromptInputKind inputKind = target.Kind == InteractionKind.GemExcavation || target.Kind == InteractionKind.Shop
                ? PromptInputKind.Primary
                : PromptInputKind.Interact;
            bool isHold = false;

            if (target.Kind == InteractionKind.GemExcavation)
            {
                ToolDefinition definition;
                if (_toolCatalog != null && _toolCatalog.TryGet(activeTool, out definition) && definition != null)
                {
                    if (string.IsNullOrWhiteSpace(action))
                    {
                        action = InputGlyphService.GetToolVerbText(definition.InteractionVerb);
                    }

                    isHold = InputGlyphService.IsHoldVerb(definition.InteractionVerb);
                }

                if (_hudState != null && _hudState.BagFull)
                {
                    return new InteractionPromptSnapshot(
                        true,
                        string.Empty,
                        "BAG FULL — SELL AT FENCE",
                        string.Empty,
                        0.0f,
                        false,
                        false,
                        true,
                        target.InteractionId,
                        StateVersion,
                        inputKind);
                }
            }

            string input = _glyphs != null ? _glyphs.GetInputLabel(inputKind) : string.Empty;
            return new InteractionPromptSnapshot(
                true,
                input,
                action,
                availability.CanInteract ? string.Empty : availability.UnavailableReason,
                0.0f,
                isHold,
                availability.CanInteract,
                false,
                target.InteractionId,
                StateVersion,
                inputKind);
        }

        private void ResolvePromptSource(IServiceResolver services)
        {
            IReadOnlyList<IInteractionPromptSource> sources = services.ResolveAll<IInteractionPromptSource>();
            if (sources.Count > 0)
            {
                _promptSource = sources[0];
            }
        }

        private void ResolveToolbelt(IServiceResolver services)
        {
            IReadOnlyList<IPlayerToolbelt> toolbelts = services.ResolveAll<IPlayerToolbelt>();
            for (int i = 0; i < toolbelts.Count; i++)
            {
                if (toolbelts[i] != null && toolbelts[i].PlayerIndex == LocalPlayerIndex)
                {
                    _toolbelt = toolbelts[i];
                    return;
                }
            }

            if (toolbelts.Count > 0)
            {
                _toolbelt = toolbelts[0];
            }
        }

        private void OnInteractionTargetChanged(InteractionTargetChangedEvent eventData)
        {
            if (eventData.PlayerIndex == LocalPlayerIndex)
            {
                ForceRefresh();
            }
        }

        private void OnActiveToolChanged(ActiveToolChangedEvent eventData)
        {
            if (eventData.PlayerIndex == LocalPlayerIndex)
            {
                ForceRefresh();
            }
        }

        private void OnBagStateEvent(BagFilledEvent eventData)
        {
            if (eventData.PlayerIndex == LocalPlayerIndex)
            {
                ForceRefresh();
            }
        }

        private void OnBagStateEvent(BagEmptiedEvent eventData)
        {
            if (eventData.PlayerIndex == LocalPlayerIndex)
            {
                ForceRefresh();
            }
        }
    }
}
