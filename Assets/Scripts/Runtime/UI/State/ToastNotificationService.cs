#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Deterministic toast queue. Routine achievement/objective feedback stays bottom-right with at most two visible;
    /// critical progression feedback uses top-center and never preempts the interaction prompt.
    /// </summary>
    public sealed class ToastNotificationService : IInitializableService, ITickableService, IShutdownService
    {
        public const int MaxBottomRightVisible = 2;
        public const int MaxTopCenterVisible = 1;
        public const float RareGemMinimumSeconds = 6.0f;

        private readonly UiSubscriptionBag _subscriptions = new UiSubscriptionBag();
        private readonly List<ToastEntry> _active = new List<ToastEntry>(4);
        private readonly List<ToastEntry> _queued = new List<ToastEntry>(8);
        private readonly List<int> _expiredScratch = new List<int>(4);
        private readonly DefaultRareGemPresentationProvider _fallbackRareProvider = new DefaultRareGemPresentationProvider();

        private IEventBus? _events;
        private IGameClock? _clock;
        private IEconomyService? _economy;
        private IRareGemPresentationProvider? _rareProvider;
        private IObjectivePresentationProvider? _objectiveProvider;
        private readonly DefaultObjectivePresentationProvider _fallbackObjectiveProvider = new DefaultObjectivePresentationProvider();
        private int _nextInstanceId;
        private bool _dirty = true;

        public int StateVersion { get; private set; }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            _clock = context.Clock;
            context.Services.TryResolve(out _economy);
            if (!context.Services.TryResolve(out _rareProvider))
            {
                _rareProvider = _fallbackRareProvider;
            }

            if (!context.Services.TryResolve(out _objectiveProvider))
            {
                _objectiveProvider = _fallbackObjectiveProvider;
            }

            _subscriptions.Add(context.Events.Subscribe<AchievementUnlockedEvent>(OnAchievementUnlocked));
            _subscriptions.Add(context.Events.Subscribe<ObjectiveStatusChangedEvent>(OnObjectiveStatusChanged));
            _subscriptions.Add(context.Events.Subscribe<RareGemCollectedEvent>(OnRareGemCollected));
            _subscriptions.Add(context.Events.Subscribe<PurchaseCompletedEvent>(OnPurchaseCompleted));
            _subscriptions.Add(context.Events.Subscribe<FacetCutCompletedEvent>(OnFacetCutCompleted));
            _subscriptions.Add(context.Events.Subscribe<ChamberEmptiedEvent>(OnChamberEmptied));
            _subscriptions.Add(context.Events.Subscribe<HatchOpenedEvent>(OnHatchOpened));
        }

        public void Tick(GameTick tick)
        {
            double now = _clock != null ? _clock.UnscaledTime : tick.UnscaledTime;
            bool changed = false;

            _expiredScratch.Clear();
            for (int i = 0; i < _active.Count; i++)
            {
                if (now >= _active[i].ExpiresAtUnscaledTime)
                {
                    _expiredScratch.Add(_active[i].InstanceId);
                }
            }

            for (int i = 0; i < _expiredScratch.Count; i++)
            {
                int id = _expiredScratch[i];
                for (int j = _active.Count - 1; j >= 0; j--)
                {
                    if (_active[j].InstanceId == id)
                    {
                        _active.RemoveAt(j);
                        changed = true;
                        break;
                    }
                }
            }

            while (TryActivateNext(UiToastPlacement.BottomRight, MaxBottomRightVisible) || TryActivateNext(UiToastPlacement.TopCenter, MaxTopCenterVisible))
            {
                changed = true;
            }

            if (changed)
            {
                MarkDirty();
            }

            FlushChanges();
        }

        public void Shutdown()
        {
            _subscriptions.Dispose();
        }

        public int Enqueue(UiToastRequest request)
        {
            if (!string.IsNullOrEmpty(request.DedupeKey) && ContainsDedupeKey(request.DedupeKey))
            {
                return -1;
            }

            double now = CurrentUnscaledTime();
            var entry = new ToastEntry(++_nextInstanceId, request, now);
            _queued.Add(entry);
            MarkDirty();
            return entry.InstanceId;
        }

        public ToastNotificationSnapshot CaptureSnapshot()
        {
            double now = CurrentUnscaledTime();
            int bottomCount = 0;
            int topCount = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Request.Placement == UiToastPlacement.BottomRight)
                {
                    bottomCount++;
                }
                else
                {
                    topCount++;
                }
            }

            var bottom = new UiToastViewModel[bottomCount];
            var top = new UiToastViewModel[topCount];
            int bottomIndex = 0;
            int topIndex = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                ToastEntry entry = _active[i];
                var model = new UiToastViewModel(
                    entry.InstanceId,
                    entry.Request.Kind,
                    entry.Request.Placement,
                    entry.Request.Title,
                    entry.Request.Body,
                    (float)(entry.ExpiresAtUnscaledTime - now),
                    entry.Request.DurationSeconds);
                if (entry.Request.Placement == UiToastPlacement.BottomRight)
                {
                    bottom[bottomIndex++] = model;
                }
                else
                {
                    top[topIndex++] = model;
                }
            }

            return new ToastNotificationSnapshot(bottom, top, _queued.Count, StateVersion);
        }

        public void FlushChanges()
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            StateVersion++;
            _events?.Publish(new ToastQueueChangedEvent(StateVersion));
        }

        private void OnAchievementUnlocked(AchievementUnlockedEvent eventData)
        {
            AchievementSnapshot snapshot = eventData.Snapshot;
            if (snapshot == null || !snapshot.IsUnlocked)
            {
                return;
            }

            string title = UiTextUtility.HumanizeIdentifier(snapshot.AchievementId, "Achievement").ToUpperInvariant();
            string body = snapshot.TargetProgress > 1L
                ? "Achievement unlocked — " + snapshot.Progress + "/" + snapshot.TargetProgress
                : "Achievement unlocked";
            Enqueue(new UiToastRequest(
                "achievement:" + snapshot.AchievementId,
                UiToastKind.Achievement,
                UiToastPlacement.BottomRight,
                title,
                body,
                4.5f,
                false));
        }

        private void OnObjectiveStatusChanged(ObjectiveStatusChangedEvent eventData)
        {
            ObjectiveSnapshot snapshot = eventData.Snapshot;
            if (snapshot == null || snapshot.Status != ObjectiveStatus.Completed)
            {
                return;
            }

            ObjectivePresentation presentation;
            if (_objectiveProvider == null || !_objectiveProvider.TryGetPresentation(snapshot.ObjectiveId, out presentation))
            {
                presentation = _fallbackObjectiveProvider.GetOrFallback(snapshot.ObjectiveId);
            }

            Enqueue(new UiToastRequest(
                "objective-complete:" + snapshot.ObjectiveId,
                UiToastKind.Objective,
                UiToastPlacement.BottomRight,
                "OBJECTIVE COMPLETE",
                presentation.Title,
                3.5f,
                false));
        }

        private void OnRareGemCollected(RareGemCollectedEvent eventData)
        {
            RareGemPresentation presentation = GetRarePresentation(eventData.RareGemId);
            string benefit = string.IsNullOrWhiteSpace(presentation.BenefitText)
                ? "Added to the rare case"
                : presentation.BenefitText + " — added to the rare case";
            Enqueue(new UiToastRequest(
                "rare:" + eventData.RareGemId,
                UiToastKind.RareGem,
                UiToastPlacement.TopCenter,
                presentation.DisplayName.ToUpperInvariant(),
                benefit,
                RareGemMinimumSeconds,
                true));
        }

        private void OnPurchaseCompleted(PurchaseCompletedEvent eventData)
        {
            if (!eventData.Result.Completed)
            {
                return;
            }

            string title = "PURCHASE COMPLETE";
            string body = eventData.Result.OfferId;
            ShopOffer offer;
            if (_economy != null && _economy.TryGetOffer(eventData.Result.OfferId, out offer))
            {
                body = offer.DisplayName;
                ToolId tool;
                if (offer.Kind == ShopOfferKind.Tool && UiTextUtility.TryParseEnumTarget(offer.TargetId, out tool) && tool != ToolId.None)
                {
                    int slot = Math.Max(1, (int)tool);
                    title = "NEW TOOL — " + offer.DisplayName.ToUpperInvariant();
                    body = "Added to hotbar slot " + slot;
                    Enqueue(new UiToastRequest(
                        "new-tool:" + tool,
                        UiToastKind.Purchase,
                        UiToastPlacement.TopCenter,
                        title,
                        body,
                        4.5f,
                        true));
                    return;
                }
            }

            Enqueue(new UiToastRequest(
                "purchase:" + eventData.Result.OfferId,
                UiToastKind.Purchase,
                UiToastPlacement.BottomRight,
                title,
                body,
                3.5f,
                false));
        }

        private void OnFacetCutCompleted(FacetCutCompletedEvent eventData)
        {
            string title = eventData.StoneComplete ? "STONE COMPLETE" : "FACET CUT";
            string body = UiTextUtility.HumanizeIdentifier(eventData.StoneId, "Facet stone") + " — " + eventData.CompletedCuts + " cuts";
            Enqueue(new UiToastRequest(
                "facet:" + eventData.StoneId + ":" + eventData.CompletedCuts,
                UiToastKind.Information,
                UiToastPlacement.BottomRight,
                title,
                body,
                3.5f,
                false));
        }

        private void OnChamberEmptied(ChamberEmptiedEvent eventData)
        {
            Enqueue(new UiToastRequest(
                "chamber-empty:" + eventData.Chamber,
                UiToastKind.Information,
                UiToastPlacement.TopCenter,
                UiTextUtility.HumanizeIdentifier(eventData.Chamber.ToString()).ToUpperInvariant() + " EMPTY",
                "Every gem in this chamber has been claimed",
                6.0f,
                true));
        }

        private void OnHatchOpened(HatchOpenedEvent eventData)
        {
            Enqueue(new UiToastRequest(
                "hatch:" + eventData.Chamber,
                UiToastKind.Information,
                UiToastPlacement.TopCenter,
                "DESCENT OPEN",
                "A route to " + UiTextUtility.HumanizeIdentifier(eventData.DestinationChamber.ToString(), "the next chamber") + " is ready",
                6.0f,
                true));
        }

        private RareGemPresentation GetRarePresentation(string rareGemId)
        {
            RareGemPresentation presentation;
            if (_rareProvider != null && _rareProvider.TryGetPresentation(rareGemId, out presentation))
            {
                return presentation;
            }

            return _fallbackRareProvider.GetOrFallback(rareGemId);
        }

        private bool ContainsDedupeKey(string key)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (string.Equals(_active[i].Request.DedupeKey, key, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            for (int i = 0; i < _queued.Count; i++)
            {
                if (string.Equals(_queued[i].Request.DedupeKey, key, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryActivateNext(UiToastPlacement placement, int maxVisible)
        {
            int visibleCount = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Request.Placement == placement)
                {
                    visibleCount++;
                }
            }

            if (visibleCount >= maxVisible)
            {
                return false;
            }

            int queueIndex = -1;
            for (int i = 0; i < _queued.Count; i++)
            {
                if (_queued[i].Request.Placement == placement)
                {
                    queueIndex = i;
                    break;
                }
            }

            if (queueIndex < 0)
            {
                return false;
            }

            ToastEntry entry = _queued[queueIndex];
            _queued.RemoveAt(queueIndex);
            double now = CurrentUnscaledTime();
            entry.StartedAtUnscaledTime = now;
            entry.ExpiresAtUnscaledTime = now + entry.Request.DurationSeconds;
            _active.Add(entry);
            return true;
        }

        private double CurrentUnscaledTime()
        {
            return _clock != null ? _clock.UnscaledTime : 0.0;
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private sealed class ToastEntry
        {
            public ToastEntry(int instanceId, UiToastRequest request, double enqueuedAtUnscaledTime)
            {
                InstanceId = instanceId;
                Request = request;
                EnqueuedAtUnscaledTime = enqueuedAtUnscaledTime;
            }

            public int InstanceId { get; }

            public UiToastRequest Request { get; }

            public double EnqueuedAtUnscaledTime { get; }

            public double StartedAtUnscaledTime { get; set; }

            public double ExpiresAtUnscaledTime { get; set; }
        }
    }
}
