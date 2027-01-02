#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;
using StealEveryGem.PlayableCore;
using StealEveryGem.UI;
using UnityEngine;
using CoreSaleLine = StealEveryGem.Core.Contracts.SaleLine;
using DataChamberId = StealEveryGem.Data.ChamberId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableSaleLine = StealEveryGem.PlayableCore.SaleLine;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.VerticalSlice
{
    public sealed class VerticalSliceServicesModule : IGameBootstrapModule
    {
        private readonly GameSimulation _simulation;
        private readonly IVerticalSliceShellHost? _shellHost;
        private readonly VerticalSliceUserSettingsStore? _settingsStore;

        public VerticalSliceServicesModule(
            GameSimulation simulation,
            IVerticalSliceShellHost? shellHost = null,
            VerticalSliceUserSettingsStore? settingsStore = null)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _shellHost = shellHost;
            _settingsStore = settingsStore;
        }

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

            var toolbelt = new VerticalSliceToolbeltAdapter(_simulation, context.Events);
            services.RegisterSingleton<VerticalSliceToolbeltAdapter>(toolbelt);
            services.RegisterSingleton<IPlayerToolbelt>(toolbelt);

            var audioAdapter = new VerticalSliceAudioEventAdapter();
            services.RegisterSingleton<VerticalSliceAudioEventAdapter>(audioAdapter);

            var cameraAdapter = new VerticalSliceCameraFeelAdapter();
            services.RegisterSingleton<VerticalSliceCameraFeelAdapter>(cameraAdapter);

            var hudPresenter = new VerticalSliceHudPresenter();
            services.RegisterSingleton<VerticalSliceHudPresenter>(hudPresenter);

            var uiSettings = new UiSettingsService();
            services.RegisterSingleton<UiSettingsService>(uiSettings);
            services.RegisterSingleton<IUiSettingsService>(uiSettings);

            var menuState = new MenuStateService();
            if (_shellHost != null)
            {
                var shell = new VerticalSliceGameShellController(_shellHost, menuState, uiSettings, _settingsStore);
                services.RegisterSingleton<VerticalSliceGameShellController>(shell);
                services.RegisterSingleton<IGameFlowUiGateway>(shell);
            }

            services.RegisterSingleton<MenuStateService>(menuState);
        }
    }

    /// <summary>
    /// Composes GameRuntime, FoundationDataModule, and VerticalSlice service adapters behind a single
    /// deterministic entry point without replacing PlayableCore.GameSimulation's exact economy.
    /// </summary>
    public sealed class VerticalSliceRuntimeComposition : IDisposable
    {
        private GameSimulation _simulation;
        private bool _disposed;

        public VerticalSliceRuntimeComposition(
            GameSimulation simulation,
            ulong randomSeed = 0x51C3_0001UL,
            bool includeFoundationCatalogs = true,
            IVerticalSliceShellHost? shellHost = null,
            VerticalSliceUserSettingsStore? settingsStore = null)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            Runtime = new GameRuntime(new GameRuntimeOptions
            {
                RandomSeed = randomSeed == 0UL ? 1UL : randomSeed,
                FixedDeltaTime = 1.0 / GameSimulation.FixedTicksPerSecond,
                UseFileSaveStore = false,
                RegisterDefaultSaveServices = false
            });

            if (includeFoundationCatalogs)
            {
                Runtime.RegisterModule(new FoundationDataModule());
            }

            Runtime.RegisterModule(new VerticalSliceServicesModule(_simulation, shellHost, settingsStore));
            Runtime.Initialize();
            Runtime.Start();

            Catalogs = includeFoundationCatalogs ? Runtime.Services.Resolve<GameCatalogSet>() : null;
            Toolbelt = Runtime.Services.Resolve<VerticalSliceToolbeltAdapter>();
            AudioAdapter = Runtime.Services.Resolve<VerticalSliceAudioEventAdapter>();
            CameraAdapter = Runtime.Services.Resolve<VerticalSliceCameraFeelAdapter>();
            HudPresenter = Runtime.Services.Resolve<VerticalSliceHudPresenter>();
            Settings = Runtime.Services.Resolve<UiSettingsService>();
            Menus = Runtime.Services.Resolve<MenuStateService>();
            Shell = Runtime.Services.TryResolve(out VerticalSliceGameShellController? resolvedShell) ? resolvedShell : null;
        }

        public GameRuntime Runtime { get; }

        public IEventBus Events => Runtime.EventBus;

        public GameCatalogSet? Catalogs { get; }

        public VerticalSliceToolbeltAdapter Toolbelt { get; }

        public VerticalSliceAudioEventAdapter AudioAdapter { get; }

        public VerticalSliceCameraFeelAdapter CameraAdapter { get; }

        public VerticalSliceHudPresenter HudPresenter { get; }

        public UiSettingsService Settings { get; }

        public MenuStateService Menus { get; }

        public VerticalSliceGameShellController? Shell { get; }

        public void AttachSimulation(GameSimulation simulation)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            Toolbelt.AttachSimulation(_simulation);
        }

        public void Tick(double unscaledDeltaTime)
        {
            if (!_disposed && unscaledDeltaTime >= 0.0 && double.IsFinite(unscaledDeltaTime))
            {
                Runtime.Tick(unscaledDeltaTime);
            }
        }

        public void NotifyClickExtraction(int toolPower, ulong extractedCount, Vector3 hitPosition)
        {
            if (_disposed || extractedCount == 0UL)
            {
                return;
            }

            float pitch = 0.82f + toolPower * 0.045f;
            Events.Publish(AudioCueRequestedEvent.NonSpatial(VerticalSliceAudioCues.Dig, AudioCueBus.Effects, 0.34f, pitch));
            Events.Publish(new CameraImpulseRequestedEvent(VerticalSliceCameraImpulses.DigClick, 1f, 0.14f));
            PublishDigVfx(hitPosition, extractedCount);
        }

        public void NotifyHoldExtractionVisual(ulong extractedCount, Vector3 hitPosition)
        {
            if (_disposed || extractedCount == 0UL)
            {
                return;
            }

            Events.Publish(new CameraImpulseRequestedEvent(VerticalSliceCameraImpulses.DigHold, 0.75f, 0.08f));
            PublishDigVfx(hitPosition, extractedCount);
        }

        public void NotifyHoldDigAudio(int toolPower)
        {
            if (_disposed)
            {
                return;
            }

            float pitch = 0.82f + toolPower * 0.045f;
            Events.Publish(AudioCueRequestedEvent.NonSpatial(VerticalSliceAudioCues.Dig, AudioCueBus.Effects, 0.34f, pitch));
        }

        public void NotifyBagFull(ulong capacity)
        {
            if (_disposed)
            {
                return;
            }

            long clampedCapacity = capacity > long.MaxValue ? long.MaxValue : (long)capacity;
            Events.Publish(new BagFilledEvent(0, clampedCapacity));
            Events.Publish(AudioCueRequestedEvent.NonSpatial(VerticalSliceAudioCues.BagFull, AudioCueBus.Effects, 0.62f, 1f));
        }

        public void NotifyFenced(SaleReceipt receipt, ulong fencedGemCount, bool hatchOpened, PlayableChamberId chamber)
        {
            if (receipt == null)
            {
                throw new ArgumentNullException(nameof(receipt));
            }

            if (_disposed)
            {
                return;
            }

            var lines = new CoreSaleLine[receipt.Lines.Count];
            for (int i = 0; i < receipt.Lines.Count; i++)
            {
                PlayableSaleLine line = receipt.Lines[i];
                long clampedCount = line.Count > long.MaxValue ? long.MaxValue : (long)line.Count;
                lines[i] = new CoreSaleLine(
                    new GemStack(VerticalSliceIdMap.ToDataGemId(line.Type), clampedCount),
                    line.UnitPriceCents,
                    line.SubtotalCents);
            }

            var quote = new SaleQuote(lines, receipt.TotalCents);
            var result = new SaleResult(0, quote, true, string.Empty);

            Events.Publish(new GemsFencedEvent(result));
            Events.Publish(new WalletBalanceChangedEvent(
                CurrencyKind.Dollars,
                receipt.TotalCents,
                _simulation.Economy.WalletCents,
                CurrencyTransactionReason.GemSale));
            Events.Publish(AudioCueRequestedEvent.NonSpatial(
                VerticalSliceAudioCues.GetFenceCueId(fencedGemCount),
                AudioCueBus.Effects,
                0.74f,
                1f));
            Events.Publish(new CameraImpulseRequestedEvent(VerticalSliceCameraImpulses.Fence, 1f, 0.22f));

            if (hatchOpened)
            {
                DataChamberId dataChamber = VerticalSliceIdMap.ToDataChamberId(chamber);
                DataChamberId destination = chamber switch
                {
                    PlayableChamberId.Vault => DataChamberId.Strongroom,
                    PlayableChamberId.Strongroom => DataChamberId.Hoard,
                    _ => DataChamberId.None,
                };
                Events.Publish(new HatchOpenedEvent(dataChamber, destination, Runtime.Clock.TickIndex));
            }
        }

        public void NotifyPurchase(string offerId, long priceCents)
        {
            if (_disposed)
            {
                return;
            }

            var result = new PurchaseResult(offerId, true, priceCents, string.Empty);
            Events.Publish(new PurchaseCompletedEvent(result, 0));
            Events.Publish(new WalletBalanceChangedEvent(
                CurrencyKind.Dollars,
                -priceCents,
                _simulation.Economy.WalletCents,
                CurrencyTransactionReason.Purchase));
            Events.Publish(AudioCueRequestedEvent.NonSpatial(VerticalSliceAudioCues.Purchase, AudioCueBus.Ui, 0.58f, 1f));
            Events.Publish(new CameraImpulseRequestedEvent(VerticalSliceCameraImpulses.Purchase, 1f, 0.14f));
        }

        public void NotifyFacetCut(string facetId, ulong caratCost)
        {
            if (_disposed)
            {
                return;
            }

            long clampedCost = caratCost > long.MaxValue ? long.MaxValue : (long)caratCost;
            var result = new PurchaseResult("facet:" + facetId, true, clampedCost, string.Empty);
            Events.Publish(new PurchaseCompletedEvent(result, 0));
            Events.Publish(AudioCueRequestedEvent.NonSpatial(VerticalSliceAudioCues.Purchase, AudioCueBus.Ui, 0.58f, 1f));
            Events.Publish(new CameraImpulseRequestedEvent(VerticalSliceCameraImpulses.Purchase, 0.9f, 0.14f));
        }

        public void NotifyDescend(PlayableChamberId destination)
        {
            if (_disposed)
            {
                return;
            }

            Events.Publish(AudioCueRequestedEvent.NonSpatial(VerticalSliceAudioCues.Descend, AudioCueBus.Effects, 0.66f, 1f));
            Events.Publish(new CameraImpulseRequestedEvent(VerticalSliceCameraImpulses.Descend, 1f, 0.35f));
        }

        public void NotifyDenied()
        {
            if (_disposed)
            {
                return;
            }

            Events.Publish(AudioCueRequestedEvent.NonSpatial(VerticalSliceAudioCues.Denied, AudioCueBus.Ui, 0.52f, 1f));
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Runtime.Dispose();
        }

        private void PublishDigVfx(Vector3 hitPosition, ulong extractedCount)
        {
            if (!float.IsFinite(hitPosition.x) || !float.IsFinite(hitPosition.y) || !float.IsFinite(hitPosition.z))
            {
                return;
            }

            float intensity = extractedCount > 34UL ? 34f : extractedCount;
            Events.Publish(new VisualEffectRequestedEvent(
                "vertical_slice.dig_burst",
                hitPosition,
                Vector3.up,
                1f,
                intensity,
                new Color32(255, 184, 20, 255),
                Runtime.Random.NextInt32(0, int.MaxValue)));
        }
    }
}
