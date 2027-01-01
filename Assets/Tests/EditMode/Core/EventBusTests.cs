#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Core.Events;

namespace StealEveryGem.Tests.Core
{
    public sealed class EventBusTests
    {
        [Test]
        public void Publish_DeliversInSubscriptionOrder()
        {
            var bus = new EventBus();
            var calls = new List<string>();
            bus.Subscribe<TestEvent>(_ => calls.Add("first"));
            bus.Subscribe<TestEvent>(_ => calls.Add("second"));

            bus.Publish(new TestEvent(7));

            Assert.AreEqual(2, calls.Count);
            Assert.AreEqual("first", calls[0]);
            Assert.AreEqual("second", calls[1]);
        }

        [Test]
        public void Publish_DeliversEventPayload()
        {
            var bus = new EventBus();
            int observed = 0;
            bus.Subscribe<TestEvent>(e => observed = e.Value);
            bus.Publish(new TestEvent(42));
            Assert.AreEqual(42, observed);
        }

        [Test]
        public void Unsubscribe_IsIdempotentAndStopsDelivery()
        {
            var bus = new EventBus();
            int count = 0;
            EventSubscription subscription = bus.Subscribe<TestEvent>(_ => count++);
            bus.Publish(new TestEvent(1));
            subscription.Dispose();
            subscription.Dispose();
            bus.Publish(new TestEvent(2));

            Assert.AreEqual(1, count);
            Assert.AreEqual(0, bus.GetSubscriberCount<TestEvent>());
        }

        [Test]
        public void Publish_UsesExactEventType()
        {
            var bus = new EventBus();
            int baseCount = 0;
            int derivedCount = 0;
            bus.Subscribe<BaseEvent>(_ => baseCount++);
            bus.Subscribe<DerivedEvent>(_ => derivedCount++);

            bus.Publish(new DerivedEvent());

            Assert.AreEqual(0, baseCount);
            Assert.AreEqual(1, derivedCount);
        }

        private readonly struct TestEvent
        {
            public TestEvent(int value)
            {
                Value = value;
            }

            public int Value { get; }
        }

        private class BaseEvent
        {
        }

        private sealed class DerivedEvent : BaseEvent
        {
        }
    }
}
