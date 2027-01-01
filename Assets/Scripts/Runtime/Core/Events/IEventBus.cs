#nullable enable

using System;

namespace StealEveryGem.Core.Events
{
    /// <summary>
    /// Type-safe synchronous signal hub used to decouple simulation systems from presentation.
    /// Events are dispatched to handlers registered for their exact generic type.
    /// </summary>
    public interface IEventBus
    {
        EventSubscription Subscribe<TEvent>(Action<TEvent> handler) where TEvent : notnull;

        void Unsubscribe(EventSubscription subscription);

        void Publish<TEvent>(TEvent eventData) where TEvent : notnull;

        int GetSubscriberCount<TEvent>() where TEvent : notnull;

        void Clear();
    }
}
