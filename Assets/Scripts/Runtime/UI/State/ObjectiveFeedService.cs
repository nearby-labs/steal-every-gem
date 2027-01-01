#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Keeps a deterministic two-row objective feed with completion dwell and overflow counting. Objective mutation
    /// remains owned by progression; this service only snapshots and presents it.
    /// </summary>
    public sealed class ObjectiveFeedService : IInitializableService, IStartableService, ITickableService, IShutdownService
    {
        public const int MaxVisibleRows = 2;
        private const double CompletionVisibleSeconds = 1.2;

        private readonly UiSubscriptionBag _subscriptions = new UiSubscriptionBag();
        private readonly Dictionary<string, ObjectiveRecord> _objectives = new Dictionary<string, ObjectiveRecord>(StringComparer.Ordinal);
        private readonly DefaultObjectivePresentationProvider _fallbackProvider = new DefaultObjectivePresentationProvider();
        private readonly List<ObjectiveRecord> _orderingScratch = new List<ObjectiveRecord>(16);
        private readonly List<string> _completedKeysScratch = new List<string>(8);

        private IEventBus? _events;
        private IGameClock? _clock;
        private IProgressionService? _progression;
        private IObjectivePresentationProvider? _provider;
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
            context.Services.TryResolve(out _progression);
            if (!context.Services.TryResolve(out _provider))
            {
                _provider = _fallbackProvider;
            }

            _subscriptions.Add(context.Events.Subscribe<ObjectiveStatusChangedEvent>(OnObjectiveStatusChanged));
        }

        public void Start()
        {
            SyncFromProgression();
            FlushChanges();
        }

        public void Tick(GameTick tick)
        {
            double now = _clock != null ? _clock.UnscaledTime : tick.UnscaledTime;
            bool removed = false;
            _completedKeysScratch.Clear();
            foreach (KeyValuePair<string, ObjectiveRecord> pair in _objectives)
            {
                if (pair.Value.Snapshot.Status == ObjectiveStatus.Completed && now - pair.Value.CompletedAtUnscaledTime >= CompletionVisibleSeconds)
                {
                    _completedKeysScratch.Add(pair.Key);
                }
            }

            for (int i = 0; i < _completedKeysScratch.Count; i++)
            {
                _objectives.Remove(_completedKeysScratch[i]);
                removed = true;
            }

            if (removed)
            {
                MarkDirty();
            }

            FlushChanges();
        }

        public void Shutdown()
        {
            _subscriptions.Dispose();
        }

        public void SyncFromProgression()
        {
            if (_progression == null)
            {
                return;
            }

            _objectives.Clear();
            ProgressionSnapshot snapshot = _progression.CaptureState();
            ObjectiveSnapshot[] objectives = snapshot.Objectives ?? Array.Empty<ObjectiveSnapshot>();
            for (int i = 0; i < objectives.Length; i++)
            {
                if (objectives[i] != null && objectives[i].Status != ObjectiveStatus.Hidden)
                {
                    Upsert(objectives[i]);
                }
            }

            MarkDirty();
        }

        public ObjectiveFeedSnapshot CaptureSnapshot()
        {
            _orderingScratch.Clear();
            foreach (KeyValuePair<string, ObjectiveRecord> pair in _objectives)
            {
                if (pair.Value.Snapshot.Status != ObjectiveStatus.Hidden)
                {
                    _orderingScratch.Add(pair.Value);
                }
            }

            _orderingScratch.Sort(CompareRecords);
            int visible = Math.Min(MaxVisibleRows, _orderingScratch.Count);
            var rows = new ObjectiveFeedRow[visible];
            for (int i = 0; i < visible; i++)
            {
                rows[i] = BuildRow(_orderingScratch[i]);
            }

            int overflow = Math.Max(0, _orderingScratch.Count - visible);
            return new ObjectiveFeedSnapshot(rows, overflow, StateVersion);
        }

        public void FlushChanges()
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            StateVersion++;
            _events?.Publish(new ObjectiveFeedChangedEvent(StateVersion));
        }

        private void OnObjectiveStatusChanged(ObjectiveStatusChangedEvent eventData)
        {
            if (eventData.Snapshot != null)
            {
                Upsert(eventData.Snapshot);
                MarkDirty();
            }
        }

        private void Upsert(ObjectiveSnapshot snapshot)
        {
            if (string.IsNullOrWhiteSpace(snapshot.ObjectiveId))
            {
                return;
            }

            ObjectiveRecord existing;
            bool hadExisting = _objectives.TryGetValue(snapshot.ObjectiveId, out existing);
            double completionTime = -1.0;
            if (snapshot.Status == ObjectiveStatus.Completed)
            {
                completionTime = hadExisting && existing.Snapshot.Status == ObjectiveStatus.Completed
                    ? existing.CompletedAtUnscaledTime
                    : CurrentUnscaledTime();
            }

            _objectives[snapshot.ObjectiveId] = new ObjectiveRecord(Clone(snapshot), completionTime);
        }

        private ObjectiveFeedRow BuildRow(ObjectiveRecord record)
        {
            ObjectivePresentation presentation;
            if (_provider == null || !_provider.TryGetPresentation(record.Snapshot.ObjectiveId, out presentation))
            {
                presentation = _fallbackProvider.GetOrFallback(record.Snapshot.ObjectiveId);
            }

            return new ObjectiveFeedRow(
                record.Snapshot.ObjectiveId,
                presentation.Title,
                record.Snapshot.Status,
                record.Snapshot.Progress,
                record.Snapshot.TargetProgress,
                presentation.WaypointId,
                record.Snapshot.Status == ObjectiveStatus.Completed,
                Describe(record.Snapshot.Status, presentation.IsTutorialHint));
        }

        private static string Describe(ObjectiveStatus status, bool tutorialHint)
        {
            if (status == ObjectiveStatus.Completed)
            {
                return "Complete";
            }

            if (tutorialHint)
            {
                return "Training step";
            }

            return status == ObjectiveStatus.Active ? "Current objective" : "Next objective";
        }

        private static int CompareRecords(ObjectiveRecord left, ObjectiveRecord right)
        {
            int status = StatusRank(left.Snapshot.Status).CompareTo(StatusRank(right.Snapshot.Status));
            if (status != 0)
            {
                return status;
            }

            return string.CompareOrdinal(left.Snapshot.ObjectiveId, right.Snapshot.ObjectiveId);
        }

        private static int StatusRank(ObjectiveStatus status)
        {
            switch (status)
            {
                case ObjectiveStatus.Active:
                    return 0;
                case ObjectiveStatus.Available:
                    return 1;
                case ObjectiveStatus.Completed:
                    return 2;
                default:
                    return 3;
            }
        }

        private double CurrentUnscaledTime()
        {
            return _clock != null ? _clock.UnscaledTime : 0.0;
        }

        private static ObjectiveSnapshot Clone(ObjectiveSnapshot source)
        {
            return new ObjectiveSnapshot
            {
                ObjectiveId = source.ObjectiveId,
                Status = source.Status,
                Progress = source.Progress,
                TargetProgress = source.TargetProgress
            };
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private sealed class ObjectiveRecord
        {
            public ObjectiveRecord(ObjectiveSnapshot snapshot, double completedAtUnscaledTime)
            {
                Snapshot = snapshot;
                CompletedAtUnscaledTime = completedAtUnscaledTime;
            }

            public ObjectiveSnapshot Snapshot { get; }

            public double CompletedAtUnscaledTime { get; }
        }
    }
}
