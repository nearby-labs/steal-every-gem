#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Small deterministic pool of world-space extraction count popups. Spatial mapping is optional and supplied by
    /// world generation; without that adapter the service simply remains empty rather than guessing coordinates.
    /// </summary>
    public sealed class FloatingGemTextService : IInitializableService, ITickableService, IShutdownService
    {
        private const int PoolSize = 8;
        private const float DurationSeconds = 1.25f;

        private readonly Entry[] _entries = new Entry[PoolSize];
        private readonly UiSubscriptionBag _subscriptions = new UiSubscriptionBag();
        private IEventBus? _events;
        private IGemChunkWorldPositionProvider? _worldPositions;
        private int _nextId = 1;
        private int _nextSlot;
        private bool _dirty;

        public int LocalPlayerIndex { get; set; }

        public int StateVersion { get; private set; }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            context.Services.TryResolve(out _worldPositions);
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i] = new Entry();
            }

            _subscriptions.Add(context.Events.Subscribe<GemsExcavatedEvent>(OnGemsExcavated));
        }

        public void Tick(GameTick tick)
        {
            bool changed = false;
            float delta = (float)Math.Max(0.0, tick.DeltaTime);
            for (int i = 0; i < _entries.Length; i++)
            {
                Entry entry = _entries[i];
                if (!entry.Active)
                {
                    continue;
                }

                entry.AgeSeconds += delta;
                if (entry.AgeSeconds >= DurationSeconds)
                {
                    entry.Active = false;
                }

                changed = true;
            }

            if (changed)
            {
                _dirty = true;
            }

            FlushChanges();
        }

        public void Shutdown()
        {
            _subscriptions.Dispose();
        }

        public FloatingGemTextSnapshot CaptureSnapshot()
        {
            int count = 0;
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].Active)
                {
                    count++;
                }
            }

            if (count == 0)
            {
                return new FloatingGemTextSnapshot(Array.Empty<FloatingGemTextItem>(), StateVersion);
            }

            var items = new FloatingGemTextItem[count];
            int write = 0;
            for (int i = 0; i < _entries.Length; i++)
            {
                Entry entry = _entries[i];
                if (entry.Active)
                {
                    items[write++] = new FloatingGemTextItem(entry.Id, entry.Count, entry.WorldPosition, entry.AgeSeconds, DurationSeconds, entry.HorizontalJitter);
                }
            }

            return new FloatingGemTextSnapshot(items, StateVersion);
        }

        public void FlushChanges()
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            StateVersion++;
            _events?.Publish(new FloatingGemTextStateChangedEvent(StateVersion));
        }

        private void OnGemsExcavated(GemsExcavatedEvent eventData)
        {
            GemExcavationRequest request = eventData.Request;
            if (request == null || request.PlayerIndex != LocalPlayerIndex || request.SourceKind != ExcavationSourceKind.PlayerTool || eventData.Result.ExtractedTotal <= 0L)
            {
                return;
            }

            Vector3 position;
            if (_worldPositions == null || !_worldPositions.TryGetWorldPosition(request.Center, out position))
            {
                return;
            }

            Entry entry = _entries[_nextSlot];
            _nextSlot = (_nextSlot + 1) % _entries.Length;
            entry.Active = true;
            entry.Id = _nextId++;
            entry.Count = eventData.Result.ExtractedTotal;
            entry.WorldPosition = position;
            entry.AgeSeconds = 0.0f;
            entry.HorizontalJitter = DeterministicJitter(request.Center, entry.Id);
            _dirty = true;
        }

        private static float DeterministicJitter(GemChunkCoordinate coordinate, int id)
        {
            unchecked
            {
                int hash = coordinate.GetHashCode() ^ (id * 397);
                uint byteValue = (uint)(hash & 0xff);
                return (byteValue / 255.0f - 0.5f) * 0.65f;
            }
        }

        private sealed class Entry
        {
            public bool Active;
            public int Id;
            public long Count;
            public Vector3 WorldPosition;
            public float AgeSeconds;
            public float HorizontalJitter;
        }
    }
}
