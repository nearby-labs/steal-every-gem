#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Auto-discovered presentation composition module. It registers services only; scene/world lanes decide when to
    /// generate architecture and when to push ledger snapshots into the density renderer.
    /// </summary>
    [GameBootstrapModule]
    public sealed class ArtRenderingModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Presentation;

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

            if (!services.IsRegistered<GemVisualQualitySettings>())
            {
                services.RegisterSingleton<GemVisualQualitySettings>(GemVisualQualitySettings.CreateDefault());
            }

            GemVisualQualitySettings quality = context.Services.Resolve<GemVisualQualitySettings>();
            GemCatalog gems = context.Services.Resolve<GemCatalog>();

            var densityRenderer = new GemDensityRenderService(gems, quality);
            services.RegisterSingleton<GemDensityRenderService>(densityRenderer);
            services.RegisterSingleton<IGemDensityRenderService>(densityRenderer);

            var architecture = new VaultArchitectureGenerator();
            services.RegisterSingleton<VaultArchitectureGenerator>(architecture);
            services.RegisterSingleton<IVaultArchitecturePresentation>(architecture);

            var lighting = new VaultLightingRig(gems);
            services.RegisterSingleton<VaultLightingRig>(lighting);
            services.RegisterSingleton<IVaultLightingPresentation>(lighting);

            var ledgerVisualBridge = new GemLedgerVisualBridge(densityRenderer);
            services.RegisterSingleton<GemLedgerVisualBridge>(ledgerVisualBridge);
            services.RegisterSingleton<IGemLedgerVisualBridge>(ledgerVisualBridge);

            var collectionStreams = new GemCollectionStreamVisualService(gems, quality);
            services.RegisterSingleton<GemCollectionStreamVisualService>(collectionStreams);
            services.RegisterSingleton<IGemCollectionStreamVisualService>(collectionStreams);
        }
    }
}
