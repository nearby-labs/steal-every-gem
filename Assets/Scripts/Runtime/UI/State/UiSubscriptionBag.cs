#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Events;

namespace StealEveryGem.UI
{
    internal sealed class UiSubscriptionBag : IDisposable
    {
        private readonly List<EventSubscription> _subscriptions = new List<EventSubscription>(8);
        private bool _disposed;

        public void Add(EventSubscription subscription)
        {
            if (_disposed)
            {
                subscription.Dispose();
                return;
            }

            _subscriptions.Add(subscription);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions.Clear();
        }
    }
}
