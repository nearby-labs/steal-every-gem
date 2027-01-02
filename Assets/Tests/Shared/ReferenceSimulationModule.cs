#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;
using StealEveryGem.Testing.SaveValidation;

namespace StealEveryGem.TestSupport
{
    /// <summary>
    /// Complete contract-conforming reference simulation used by QA tests until gameplay lanes replace individual
    /// services with production implementations. Tests can then remove one reference registration at a time without
    /// rewriting the harness.
    /// </summary>
    public sealed class ReferenceSimulationModule : IGameBootstrapModule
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
            var ledger = new ReferenceGemLedger(catalogs, context.Events, context.Clock);
            services.RegisterSingleton<ReferenceGemLedger>(ledger);
            services.RegisterSingleton<IGemLedger>(ledger);

            var inventory = new ReferenceInventoryService(context.Events);
            services.RegisterSingleton<ReferenceInventoryService>(inventory);
            services.RegisterSingleton<IInventoryService>(inventory);

            var economy = new ReferenceEconomyService(catalogs, context.Events);
            services.RegisterSingleton<ReferenceEconomyService>(economy);
            services.RegisterSingleton<IEconomyService>(economy);
            services.RegisterSingleton<IWallet>(economy.SharedWallet);

            var progression = new ReferenceProgressionService(catalogs, context.Events);
            services.RegisterSingleton<ReferenceProgressionService>(progression);
            services.RegisterSingleton<IProgressionService>(progression);

            var achievements = new ReferenceAchievementService(context.Events, progression);
            services.RegisterSingleton<ReferenceAchievementService>(achievements);
            services.RegisterSingleton<IAchievementService>(achievements);

            var machines = new ReferenceMachineAutomationService(context.Events);
            services.RegisterSingleton<ReferenceMachineAutomationService>(machines);
            services.RegisterSingleton<IMachineAutomationService>(machines);

            for (int player = 0; player < catalogs.VaultComplex.MaxPlayers; player++)
            {
                var toolbelt = new ReferencePlayerToolbelt(player, context.Events);
                services.RegisterSingleton<IPlayerToolbelt>(toolbelt);
                services.RegisterSingleton<ISaveSectionSource>(new StatefulSimulationSaveSection<IPlayerToolbelt, PlayerToolbeltSnapshot>(
                    context.Services,
                    "state.player-toolbelt-" + player,
                    1,
                    player));
            }

            services.RegisterSingleton<ISaveSectionSource>(new StatefulSimulationSaveSection<IGemLedger, GemLedgerSnapshot>(context.Services, "state.gem-ledger", 1));
            services.RegisterSingleton<ISaveSectionSource>(new StatefulSimulationSaveSection<IInventoryService, InventoryServiceSnapshot>(context.Services, "state.inventory", 1));
            services.RegisterSingleton<ISaveSectionSource>(new StatefulSimulationSaveSection<IEconomyService, EconomySnapshot>(context.Services, "state.economy", 1));
            services.RegisterSingleton<ISaveSectionSource>(new StatefulSimulationSaveSection<IProgressionService, ProgressionSnapshot>(context.Services, "state.progression", 1));
            services.RegisterSingleton<ISaveSectionSource>(new StatefulSimulationSaveSection<IAchievementService, AchievementBookSnapshot>(context.Services, "state.achievements", 1));
            services.RegisterSingleton<ISaveSectionSource>(new StatefulSimulationSaveSection<IMachineAutomationService, MachineAutomationSnapshot>(context.Services, "state.machines", 1));
        }
    }
}
