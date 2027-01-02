#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;
using StealEveryGem.Machines.Automation;
using StealEveryGem.Machines.Interaction;
using StealEveryGem.Machines.Tooling;

namespace StealEveryGem.Machines
{
    /// <summary>
    /// Composition-root extension for the machines lane. Registration order keeps deterministic machine processing
    /// before player-driven tool automation within every fixed step.
    /// </summary>
    [GameBootstrapModule]
    public sealed class MachinesModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Simulation;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            GameCatalogSet catalogs = context.Services.Resolve<GameCatalogSet>();
            var machines = new MachineAutomationService(catalogs);
            services.RegisterSingleton<MachineAutomationService>(machines);
            services.RegisterSingleton<IMachineAutomationService>(machines);
            services.RegisterSingleton<IMachineUpgradeService>(machines);
            services.RegisterSingleton<ITubePortLogistics>(machines);
            services.RegisterSingleton<ITransportDroneFleet>(machines);
            services.RegisterSingleton<IPhantomCrewControl>(machines);
            services.RegisterSingleton<IIntakeBellSwitchboard>(machines);
            services.RegisterSingleton<IFloorChuteSluiceBoard>(machines);
            services.RegisterSingleton<IRepairLogisticsService>(machines);
            services.RegisterSingleton<ITeleportButtonService>(machines);
            services.RegisterSingleton<ISaveSectionSource>(machines);

            var toolAutomation = new MachineToolAutomationService(catalogs);
            services.RegisterSingleton<MachineToolAutomationService>(toolAutomation);
            services.RegisterSingleton<IMachineToolAutomationService>(toolAutomation);
            services.RegisterSingleton<ISaveSectionSource>(toolAutomation);

            var interactionCatalog = new MachineInteractionCatalog(
                machines,
                machines,
                machines,
                machines,
                machines,
                machines,
                machines);
            services.RegisterSingleton<MachineInteractionCatalog>(interactionCatalog);
            services.RegisterSingleton<IMachineInteractionCatalog>(interactionCatalog);
        }
    }
}
