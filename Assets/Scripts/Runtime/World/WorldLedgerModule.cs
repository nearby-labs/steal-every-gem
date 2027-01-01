#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;

namespace StealEveryGem.World
{
    /// <summary>
    /// Reflection-discovered composition module. The world seed is derived without consuming the root random stream,
    /// preserving deterministic ordering of later simulation consumers.
    /// </summary>
    [GameBootstrapModule]
    public sealed class WorldLedgerModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Simulation;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.RegisterFactory<GemWorldLedger>(resolver =>
            {
                GameCatalogSet catalogs = resolver.Resolve<GameCatalogSet>();
                IRandomSource random = resolver.Resolve<IRandomSource>();
                ulong seed = DeterministicRandomUtility.DeriveSeed(random.State, "world-ledger.generation");
                return new GemWorldLedger(
                    catalogs.VaultComplex,
                    WorldGenerationSettings.CreateDefault(seed),
                    resolver.Resolve<IEventBus>(),
                    resolver.Resolve<IGameClock>());
            });
            services.RegisterFactory<IWorldLedger>(resolver => resolver.Resolve<GemWorldLedger>());
            services.RegisterFactory<IGemLedger>(resolver => resolver.Resolve<GemWorldLedger>());
            services.RegisterFactory<ISaveSectionSource>(resolver => resolver.Resolve<GemWorldLedger>());
        }
    }
}
