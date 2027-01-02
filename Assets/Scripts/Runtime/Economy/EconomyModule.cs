#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    /// <summary>Auto-discovered composition module for the economy/black-market lane.</summary>
    [GameBootstrapModule]
    public sealed class EconomyModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Simulation;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            EconomyCatalog economyCatalog = EconomyCatalog.CreateDefault();
            var errors = new List<string>();
            if (!economyCatalog.Validate(errors))
            {
                var message = new StringBuilder("Default economy catalog is invalid:");
                for (int i = 0; i < errors.Count; i++)
                {
                    message.Append(' ').Append(errors[i]);
                }

                throw new InvalidOperationException(message.ToString());
            }

            services.RegisterSingleton<EconomyCatalog>(economyCatalog);

            services.RegisterFactory<EconomyInventoryService>(resolver => new EconomyInventoryService(
                resolver.Resolve<VaultComplexDefinition>().MaxPlayers,
                resolver.Resolve<IEventBus>()));
            services.RegisterFactory<IInventoryService>(resolver => resolver.Resolve<EconomyInventoryService>());
            services.RegisterFactory<ISaveSectionSource>(resolver => resolver.Resolve<EconomyInventoryService>());

            services.RegisterFactory<EconomyToolbeltService>(resolver => new EconomyToolbeltService(
                resolver.Resolve<VaultComplexDefinition>().MaxPlayers,
                resolver.Resolve<IEventBus>()));
            services.RegisterFactory<ISaveSectionSource>(resolver => resolver.Resolve<EconomyToolbeltService>());

            services.RegisterFactory<EconomyWallet>(resolver => new EconomyWallet(resolver.Resolve<IEventBus>()));
            services.RegisterFactory<IWallet>(resolver => resolver.Resolve<EconomyWallet>());
            services.RegisterFactory<ISaveSectionSource>(resolver => resolver.Resolve<EconomyWallet>());

            services.RegisterFactory<EconomyService>(resolver => new EconomyService(
                resolver.Resolve<EconomyCatalog>(),
                resolver.Resolve<GemCatalog>(),
                resolver.Resolve<ToolCatalog>(),
                resolver.Resolve<VaultComplexDefinition>(),
                resolver.Resolve<EconomyInventoryService>(),
                resolver.Resolve<EconomyToolbeltService>(),
                resolver.Resolve<EconomyWallet>(),
                resolver.Resolve<IEventBus>()));
            services.RegisterFactory<IEconomyService>(resolver => resolver.Resolve<EconomyService>());
            services.RegisterFactory<IEconomyRuntimeService>(resolver => resolver.Resolve<EconomyService>());
            services.RegisterFactory<ISaveSectionSource>(resolver => resolver.Resolve<EconomyService>());

            services.RegisterFactory<EconomyTubePortShippingService>(resolver => new EconomyTubePortShippingService(
                resolver.Resolve<IEconomyRuntimeService>(),
                resolver.Resolve<EconomyInventoryService>(),
                resolver.Resolve<IEventBus>(),
                resolver));
            services.RegisterFactory<ITubePortBagShippingService>(resolver => resolver.Resolve<EconomyTubePortShippingService>());
        }
    }
}
