#nullable enable

using System;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;

namespace StealEveryGem.Core.Bootstrap
{
    public sealed class GameRuntimeContext
    {
        public GameRuntimeContext(IServiceResolver services, IEventBus events, IGameClock clock, IRandomSource random)
        {
            Services = services ?? throw new ArgumentNullException(nameof(services));
            Events = events ?? throw new ArgumentNullException(nameof(events));
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public IServiceResolver Services { get; }

        public IEventBus Events { get; }

        public IGameClock Clock { get; }

        public IRandomSource Random { get; }
    }
}
