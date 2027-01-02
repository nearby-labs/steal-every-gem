#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Composition-root module for the UI lane. It registers presentation state services only; simulation lanes keep
    /// authoritative rules and may register the documented adapters consumed by these services.
    /// </summary>
    [GameBootstrapModule]
    public sealed class UiBootstrapModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Presentation;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            var settings = new UiSettingsService();
            services.RegisterSingleton<UiSettingsService>(settings);
            services.RegisterSingleton<IUiSettingsService>(settings);
            services.RegisterSingleton<ISaveSectionSource>(settings);

            services.RegisterSingleton<UiFormattingService>(new UiFormattingService());
            services.RegisterSingleton<InputGlyphService>(new InputGlyphService(settings));
            services.RegisterSingleton<HudStateService>(new HudStateService());
            services.RegisterSingleton<ObjectiveFeedService>(new ObjectiveFeedService());
            services.RegisterSingleton<ToastNotificationService>(new ToastNotificationService());
            services.RegisterSingleton<ToolHotbarStateService>(new ToolHotbarStateService());
            services.RegisterSingleton<InteractionPromptStateService>(new InteractionPromptStateService());
            services.RegisterSingleton<MenuStateService>(new MenuStateService());
            services.RegisterSingleton<FacetBoardStateService>(new FacetBoardStateService());
            services.RegisterSingleton<RareGemCaseStateService>(new RareGemCaseStateService());
            services.RegisterSingleton<FloatingGemTextService>(new FloatingGemTextService());
            services.RegisterSingleton<UiSceneLifecycleService>(new UiSceneLifecycleService());
        }
    }
}
