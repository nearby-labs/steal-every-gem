#nullable enable

using System;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;

namespace StealEveryGem.Testing.Commands
{
    public sealed class SimulationCommandContext
    {
        public SimulationCommandContext(
            IServiceResolver services,
            IEventBus events,
            IGameClock clock,
            IRandomSource random,
            ISaveJsonSerializer serializer,
            ulong seed,
            double simulationTime)
        {
            Services = services ?? throw new ArgumentNullException(nameof(services));
            Events = events ?? throw new ArgumentNullException(nameof(events));
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Random = random ?? throw new ArgumentNullException(nameof(random));
            Serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            Seed = seed;
            SimulationTime = simulationTime;
        }

        public IServiceResolver Services { get; }

        public IEventBus Events { get; }

        public IGameClock Clock { get; }

        public IRandomSource Random { get; }

        public ISaveJsonSerializer Serializer { get; }

        public ulong Seed { get; }

        public double SimulationTime { get; }
    }
}
