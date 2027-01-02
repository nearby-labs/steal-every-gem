#nullable enable

using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Cinematic
{
    /// <summary>
    /// Foundation composition-root extension for cinematic playback. Reflection discovery means the shared
    /// GameBootstrapper does not need to be edited when this package is added to the Unity project.
    /// </summary>
    [GameBootstrapModule]
    public sealed class CinematicBootstrapModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Presentation + 20;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services.IsRegistered<CinematicPlaybackService>())
            {
                return;
            }

            var playback = new CinematicPlaybackService();
            var cueAdapter = new CinematicCueAdapter(playback);
            services.RegisterSingleton<CinematicPlaybackService>(playback);
            services.RegisterSingleton<ICinematicPlaybackService>(playback);
            services.RegisterSingleton<CinematicCueAdapter>(cueAdapter);
            services.RegisterSingleton<ICinematicCueAdapter>(cueAdapter);
        }
    }
}
