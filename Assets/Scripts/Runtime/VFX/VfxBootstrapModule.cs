#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;

namespace StealEveryGem.VFX
{
    /// <summary>Auto-discovered composition hook for the complete presentation-feedback lane.</summary>
    [GameBootstrapModule]
    public sealed class VfxBootstrapModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Presentation + 20;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (!services.IsRegistered<VfxTuning>())
            {
                services.RegisterSingleton<VfxTuning>(VfxTuning.CreateDefault());
            }

            if (!services.IsRegistered<IVfxSpatialBinding>())
            {
                services.RegisterSingleton<IVfxSpatialBinding, FallbackVfxSpatialBinding>();
            }

            services.RegisterFactory<VfxEventDirector>(resolver =>
            {
                GemCatalog? gemCatalog = null;
                ToolCatalog? toolCatalog = null;
                if (resolver.TryResolve<GemCatalog>(out GemCatalog resolvedGemCatalog))
                {
                    gemCatalog = resolvedGemCatalog;
                }

                if (resolver.TryResolve<ToolCatalog>(out ToolCatalog resolvedToolCatalog))
                {
                    toolCatalog = resolvedToolCatalog;
                }
                return new VfxEventDirector(
                    resolver.Resolve<VfxTuning>(),
                    resolver.Resolve<IVfxSpatialBinding>(),
                    gemCatalog,
                    toolCatalog);
            });
            services.RegisterFactory<IVfxCommandSource>(resolver => resolver.Resolve<VfxEventDirector>());
            services.RegisterFactory<VfxRuntimeHostService>(resolver => new VfxRuntimeHostService(
                resolver.Resolve<VfxEventDirector>(),
                resolver.Resolve<VfxTuning>()));
        }
    }
}
