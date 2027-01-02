#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Save;
using StealEveryGem.Progression.Services;

namespace StealEveryGem.Progression
{
    /// <summary>Auto-discovered progression lane composition root.</summary>
    [GameBootstrapModule]
    public sealed class ProgressionBootstrapModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Simulation + 100;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            ProgressionContentCatalog content = ProgressionContentCatalog.CreateDefault();
            var errors = new List<string>();
            if (!content.Validate(errors))
            {
                var message = new StringBuilder("Progression content catalog is invalid:");
                for (int i = 0; i < errors.Count; i++)
                {
                    message.Append(' ').Append(errors[i]);
                }

                throw new InvalidOperationException(message.ToString());
            }

            services.RegisterSingleton<ProgressionContentCatalog>(content);
            services.RegisterFactory<ProgressionRuntimeService>(resolver =>
            {
                resolver.TryResolve<IWallet>(out IWallet wallet);
                return new ProgressionRuntimeService(
                    resolver.Resolve<GameCatalogSet>(),
                    resolver.Resolve<ProgressionContentCatalog>(),
                    context.Events,
                    context.Clock,
                    context.Random,
                    wallet);
            });
            services.RegisterFactory<IProgressionService>(resolver => resolver.Resolve<ProgressionRuntimeService>());
            services.RegisterFactory<IObjectiveFeedService>(resolver => resolver.Resolve<ProgressionRuntimeService>());
            services.RegisterFactory<IFacetBoardService>(resolver => resolver.Resolve<ProgressionRuntimeService>());
            services.RegisterFactory<IRareGemCollectionService>(resolver => resolver.Resolve<ProgressionRuntimeService>());
            services.RegisterFactory<IGeodeService>(resolver => resolver.Resolve<ProgressionRuntimeService>());
            services.RegisterFactory<IHatchProgressionService>(resolver => resolver.Resolve<ProgressionRuntimeService>());

            services.RegisterFactory<AchievementBookService>(resolver =>
            {
                ProgressionContentCatalog catalog = resolver.Resolve<ProgressionContentCatalog>();
                return new AchievementBookService(catalog.Achievements, catalog.RareGems, context.Events, context.Clock);
            });
            services.RegisterFactory<IProgressionAchievementService>(resolver => resolver.Resolve<AchievementBookService>());
            services.RegisterFactory<IAchievementService>(resolver => resolver.Resolve<AchievementBookService>());

            services.RegisterFactory<HeistStatisticsService>(_ => new HeistStatisticsService(context.Events));
            services.RegisterFactory<IHeistStatisticsService>(resolver => resolver.Resolve<HeistStatisticsService>());

            services.RegisterFactory<ProgressionSaveSection>(resolver => new ProgressionSaveSection(
                resolver.Resolve<ProgressionRuntimeService>(),
                resolver.Resolve<AchievementBookService>(),
                resolver.Resolve<HeistStatisticsService>()));
            services.RegisterFactory<ISaveSectionSource>(resolver => resolver.Resolve<ProgressionSaveSection>());
        }
    }
}
