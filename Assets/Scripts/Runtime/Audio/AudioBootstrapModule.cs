#nullable enable

using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Audio
{
    /// <summary>Composition-root registration for the presentation audio lane.</summary>
    [GameBootstrapModule]
    public sealed class AudioBootstrapModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Presentation;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services.IsRegistered<AudioRuntimeService>())
            {
                return;
            }

            var audio = new AudioRuntimeService(AudioRuntimeOptions.CreateForCurrentDevice());
            services.RegisterSingleton<AudioRuntimeService>(audio);
            services.RegisterSingleton<IAudioPresentationService>(audio);
            services.RegisterSingleton<ISaveSectionSource>(audio);
        }
    }
}
