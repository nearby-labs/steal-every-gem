#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Core.Events
{
    /// <summary>
    /// Deterministic copy-on-write event bus. Handlers run synchronously in subscription order.
    /// Handler exceptions propagate to the publisher; systems should keep event handlers small and non-mutating
    /// unless they are authoritative simulation services.
    /// </summary>
    public sealed class EventBus : IEventBus
    {
        private readonly object _gate = new object();
        private readonly Dictionary<Type, HandlerTable> _handlers = new Dictionary<Type, HandlerTable>();
        private long _nextSubscriptionId;

        public EventSubscription Subscribe<TEvent>(Action<TEvent> handler) where TEvent : notnull
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            Type eventType = typeof(TEvent);
            lock (_gate)
            {
                if (!_handlers.TryGetValue(eventType, out HandlerTable? table))
                {
                    table = new HandlerTable();
                    _handlers.Add(eventType, table);
                }

                long id = ++_nextSubscriptionId;
                var record = new SubscriptionRecord(id, handler);
                var next = new SubscriptionRecord[table.Records.Length + 1];
                Array.Copy(table.Records, next, table.Records.Length);
                next[next.Length - 1] = record;
                table.Records = next;
                return new EventSubscription(this, id, eventType);
            }
        }

        public void Unsubscribe(EventSubscription subscription)
        {
            if (!subscription.IsValid || subscription.EventType == null)
            {
                return;
            }

            lock (_gate)
            {
                if (!_handlers.TryGetValue(subscription.EventType, out HandlerTable? table))
                {
                    return;
                }

                int index = -1;
                for (int i = 0; i < table.Records.Length; i++)
                {
                    if (table.Records[i].Id == subscription.Id)
                    {
                        index = i;
                        break;
                    }
                }

                if (index < 0)
                {
                    return;
                }

                if (table.Records.Length == 1)
                {
                    _handlers.Remove(subscription.EventType);
                    return;
                }

                var next = new SubscriptionRecord[table.Records.Length - 1];
                Array.Copy(table.Records, 0, next, 0, index);
                Array.Copy(table.Records, index + 1, next, index, table.Records.Length - index - 1);
                table.Records = next;
            }
        }

        public void Publish<TEvent>(TEvent eventData) where TEvent : notnull
        {
            SubscriptionRecord[] snapshot;
            lock (_gate)
            {
                if (!_handlers.TryGetValue(typeof(TEvent), out HandlerTable? table))
                {
                    return;
                }

                snapshot = table.Records;
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                ((Action<TEvent>)snapshot[i].Handler)(eventData);
            }
        }

        public int GetSubscriberCount<TEvent>() where TEvent : notnull
        {
            lock (_gate)
            {
                return _handlers.TryGetValue(typeof(TEvent), out HandlerTable? table) ? table.Records.Length : 0;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _handlers.Clear();
            }
        }

        private sealed class HandlerTable
        {
            public SubscriptionRecord[] Records = Array.Empty<SubscriptionRecord>();
        }

        private sealed class SubscriptionRecord
        {
            public SubscriptionRecord(long id, Delegate handler)
            {
                Id = id;
                Handler = handler;
            }

            public long Id { get; }

            public Delegate Handler { get; }
        }
    }
}
