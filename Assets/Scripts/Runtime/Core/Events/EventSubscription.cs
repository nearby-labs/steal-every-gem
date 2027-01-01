#nullable enable

using System;

namespace StealEveryGem.Core.Events
{
    /// <summary>
    /// Disposable subscription handle. Disposing twice is safe.
    /// </summary>
    public readonly struct EventSubscription : IDisposable, IEquatable<EventSubscription>
    {
        private readonly IEventBus? _bus;
        private readonly long _id;
        private readonly Type? _eventType;

        internal EventSubscription(IEventBus bus, long id, Type eventType)
        {
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _id = id;
            _eventType = eventType ?? throw new ArgumentNullException(nameof(eventType));
        }

        public bool IsValid => _bus != null && _id > 0 && _eventType != null;

        internal long Id => _id;

        internal Type? EventType => _eventType;

        public void Dispose()
        {
            if (IsValid)
            {
                _bus!.Unsubscribe(this);
            }
        }

        public bool Equals(EventSubscription other)
        {
            return ReferenceEquals(_bus, other._bus) && _id == other._id && _eventType == other._eventType;
        }

        public override bool Equals(object? obj)
        {
            return obj is EventSubscription other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _id.GetHashCode();
                hash = (hash * 397) ^ (_eventType != null ? _eventType.GetHashCode() : 0);
                return hash;
            }
        }
    }
}
