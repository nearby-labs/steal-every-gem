#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Data
{
    /// <summary>
    /// Auto-discovered foundation module. It demonstrates the intended lane extension pattern: no edits to
    /// GameBootstrapper are required when a new module is added.
    /// </summary>
    [GameBootstrapModule]
    public sealed class FoundationDataModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.FoundationData;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            GameCatalogSet catalogs = GameCatalogSet.CreateDefault();
            var errors = new List<string>();
            if (!catalogs.Validate(errors))
            {
                var message = new StringBuilder("Default game catalogs are invalid:");
                for (int i = 0; i < errors.Count; i++)
                {
                    message.Append(' ').Append(errors[i]);
                }

                throw new InvalidOperationException(message.ToString());
            }

            services.RegisterSingleton<GameCatalogSet>(catalogs);
            services.RegisterSingleton<GemCatalog>(catalogs.Gems);
            services.RegisterSingleton<ToolCatalog>(catalogs.Tools);
            services.RegisterSingleton<VaultComplexDefinition>(catalogs.VaultComplex);
        }
    }
}
