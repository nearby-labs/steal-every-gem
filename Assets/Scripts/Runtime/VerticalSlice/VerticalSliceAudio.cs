#nullable enable

using System;
using StealEveryGem.Audio;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.PlayableCore;
using UnityEngine;
using DataChamberId = StealEveryGem.Data.ChamberId;
using DataGemId = StealEveryGem.Data.GemId;
using DataToolId = StealEveryGem.Data.ToolId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// Composition adapter between the self-contained playable slice and the presentation-only audio lane.
    /// It owns an isolated minimal runtime when the central bootstrapper is absent, forwards semantic slice
    /// events through the normal event bus, and keeps continuous tool/gem audio spatialized and bounded.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public sealed class VerticalSliceAudio : MonoBehaviour, IVerticalSliceAudioSink, IVerticalSliceAdaptiveAudioSink
    {
        private const ulong IsolatedRuntimeSeed = 902082309148230917UL;
        private const float QualityEvaluationIntervalSeconds = 2.0f;

        private static readonly string[] ToolUseCueIds = CreateToolCueIds(false);
        private static readonly string[] ToolLoopCueIds = CreateToolCueIds(true);

        private GameRuntime? _ownedRuntime;
        private IEventBus? _events;
        private IAudioPresentationService? _audio;
        private AudioLoopHandle _digLoopHandle;
        private PlayableToolId _digLoopTool = PlayableToolId.BareHands;
        private AdaptiveMusicContext _musicContext = AdaptiveMusicContext.CreateDefault();
        private AmbienceContext _ambienceContext = AmbienceContext.CreateDefault();
        private Transform? _listenerTransform;
        private readonly bool[] _hatchEventPublished = new bool[3];
        private bool _hasSliceContext;
        private bool _softwareRenderer;
        private bool _performanceDegraded;
        private bool _audioFaulted;
        private float _collectionRate01;
        private float _reward01;
        private float _frameTimeEwmaSeconds = 1.0f / 60.0f;
        private float _nextQualityEvaluationAt = 3.0f;

        public bool IsAvailable => _audio != null && !_audioFaulted;

        private static string[] CreateToolCueIds(bool loops)
        {
            var result = new string[EconomyCatalog.ToolCount];
            for (int i = 0; i < result.Length; i++)
            {
                DataToolId tool = VerticalSliceAudioLogic.MapTool((PlayableToolId)i);
                result[i] = loops ? AudioCueIds.GetToolLoopCue(tool) : AudioCueIds.GetToolUseCue(tool);
            }

            return result;
        }

        private void Awake()
        {
            _softwareRenderer = AudioRuntimeOptions.IsSoftwareRenderer();
            _performanceDegraded = _softwareRenderer;
            try
            {
                if (!TryAttachToCentralRuntime())
                {
                    CreateIsolatedRuntime();
                }

                if (_audio != null)
                {
                    _audio.SetPerformanceDegraded(_performanceDegraded);
                    if (_listenerTransform != null)
                    {
                        _audio.SetListenerTransform(_listenerTransform);
                    }
                }
            }
            catch (Exception ex)
            {
                HandleAudioFault("initialize", ex);
            }
        }

        private bool TryAttachToCentralRuntime()
        {
            GameRuntime? central = GameBootstrapper.Current;
            if (central == null)
            {
                return false;
            }

            if (!central.Services.TryResolve<IAudioPresentationService>(out IAudioPresentationService service))
            {
                return false;
            }

            _audio = service;
            _events = central.EventBus;
            return true;
        }

        private void CreateIsolatedRuntime()
        {
            AudioRuntimeOptions audioOptions = AudioRuntimeOptions.CreateForCurrentDevice();
            var audioService = new AudioRuntimeService(audioOptions);
            var runtime = new GameRuntime(new GameRuntimeOptions
            {
                RandomSeed = IsolatedRuntimeSeed,
                RegisterDefaultSaveServices = false,
                UseFileSaveStore = false
            });
            runtime.RegisterModule(new ConfiguredAudioModule(audioService));
            try
            {
                runtime.Initialize();
                runtime.Start();
            }
            catch
            {
                try
                {
                    runtime.Dispose();
                }
                catch
                {
                    // Preserve the initialization fault; disposal is best-effort presentation cleanup.
                }

                throw;
            }

            _ownedRuntime = runtime;
            _events = runtime.EventBus;
            _audio = audioService;
        }

        private void Update()
        {
            IAudioPresentationService? audio = _audio;
            if (audio == null || _audioFaulted)
            {
                return;
            }

            float deltaTime = Time.unscaledDeltaTime;
            UpdatePerformanceBudget(deltaTime);
            _collectionRate01 = AudioMath.MoveTowards(_collectionRate01, 0.0f, deltaTime * 0.55f);
            _reward01 = AudioMath.MoveTowards(_reward01, 0.0f, deltaTime * 0.45f);

            try
            {
                _musicContext.CollectionRate01 = _collectionRate01;
                _musicContext.RecentReward01 = _reward01;
                audio.SetMusicContext(_musicContext);
                audio.SetAmbienceContext(_ambienceContext);
                if (_ownedRuntime != null)
                {
                    _ownedRuntime.Tick(deltaTime);
                }
            }
            catch (Exception ex)
            {
                HandleAudioFault("tick", ex);
            }
        }

        private void UpdatePerformanceBudget(float deltaTime)
        {
            _frameTimeEwmaSeconds = Mathf.Lerp(_frameTimeEwmaSeconds, Mathf.Min(deltaTime, 0.12f), 0.06f);
            if (Time.unscaledTime < _nextQualityEvaluationAt)
            {
                return;
            }

            bool degraded = VerticalSliceAudioLogic.EvaluatePerformanceDegraded(_performanceDegraded, _frameTimeEwmaSeconds);
            if (degraded != _performanceDegraded)
            {
                _performanceDegraded = degraded;
                try
                {
                    _audio?.SetPerformanceDegraded(degraded);
                }
                catch (Exception ex)
                {
                    HandleAudioFault("quality update", ex);
                }
            }

            _nextQualityEvaluationAt = Time.unscaledTime + QualityEvaluationIntervalSeconds;
        }

        public void SetListenerTransform(Transform listener)
        {
            if (listener == null)
            {
                return;
            }

            _listenerTransform = listener;
            try
            {
                _audio?.SetListenerTransform(listener);
            }
            catch (Exception ex)
            {
                HandleAudioFault("listener attachment", ex);
            }
        }

        public void UpdateSliceContext(
            PlayableChamberId chamber,
            PlayableToolId equippedTool,
            ulong remainingGems,
            ulong totalGems,
            bool menuOpen,
            bool hatchOpen,
            bool heistComplete = false)
        {
            DataChamberId dataChamber = VerticalSliceAudioLogic.MapChamber(chamber);
            _musicContext.Chamber = dataChamber;
            _musicContext.ActiveToolTier = Mathf.Clamp((int)equippedTool, 0, EconomyCatalog.ToolCount - 1);
            _musicContext.Automation01 = 0.0f;
            _musicContext.RemainingGems01 = VerticalSliceAudioLogic.ComputeRemaining01(remainingGems, totalGems);
            _musicContext.IsMenu = menuOpen;
            _musicContext.IsPaused = false;
            _musicContext.CompletionHush = heistComplete;

            _ambienceContext.Chamber = dataChamber;
            _ambienceContext.DescendDepth01 = Mathf.Clamp01((int)chamber / 2.0f);
            _ambienceContext.IsMenu = menuOpen;
            _ambienceContext.IsPaused = false;
            _ambienceContext.HatchOpen = hatchOpen;

            int chamberIndex = Mathf.Clamp((int)chamber, 0, _hatchEventPublished.Length - 1);
            if (hatchOpen && !_hatchEventPublished[chamberIndex])
            {
                _hatchEventPublished[chamberIndex] = true;
                if (_hasSliceContext && chamber != PlayableChamberId.Hoard)
                {
                    DataChamberId nextChamber = VerticalSliceAudioLogic.MapChamber((PlayableChamberId)(chamberIndex + 1));
                    Publish(new HatchOpenedEvent(dataChamber, nextChamber, 0L));
                }
            }

            _hasSliceContext = true;
        }

        public void NotifyGemsCollected(
            PlayableChamberId chamber,
            PlayableToolId tool,
            ulong gemCount,
            Vector3 sourcePosition,
            Vector3 destinationPosition,
            float durationSeconds,
            int deterministicSeed)
        {
            if (gemCount == 0UL || !IsAvailable)
            {
                return;
            }

            _collectionRate01 = Mathf.Max(_collectionRate01, VerticalSliceAudioLogic.ComputeCollectionRate01(gemCount, durationSeconds));
            long count = gemCount > long.MaxValue ? long.MaxValue : (long)gemCount;
            Publish(new GemCollectionStreamRequestedEvent(
                VerticalSliceAudioLogic.MapChamber(chamber),
                VerticalSliceAudioLogic.MapTool(tool),
                sourcePosition,
                destinationPosition,
                count,
                Mathf.Max(0.05f, durationSeconds),
                deterministicSeed));
        }

        public void SetDigging(bool digging, Vector3 position, PlayableToolId tool, float toolPower01)
        {
            IAudioPresentationService? audio = _audio;
            if (audio == null || _audioFaulted)
            {
                return;
            }

            try
            {
                if (!digging)
                {
                    StopDigLoop();
                    return;
                }

                float volumeScale = 0.72f + Mathf.Clamp01(toolPower01) * 0.28f;
                float pitchScale = 0.92f + Mathf.Clamp01(toolPower01) * 0.16f;
                if (!_digLoopHandle.IsValid || _digLoopTool != tool)
                {
                    StopDigLoop();
                    int toolIndex = Mathf.Clamp((int)tool, 0, ToolLoopCueIds.Length - 1);
                    _digLoopHandle = audio.StartLoop(new AudioLoopRequest(
                        ToolLoopCueIds[toolIndex],
                        position,
                        true,
                        1.0f,
                        pitchScale,
                        0.08f));
                    _digLoopTool = tool;
                }

                if (_digLoopHandle.IsValid)
                {
                    audio.SetLoopPosition(_digLoopHandle, position);
                    audio.SetLoopParameters(_digLoopHandle, volumeScale, pitchScale);
                }
            }
            catch (Exception ex)
            {
                HandleAudioFault("dig loop", ex);
            }
        }

        public void PlayDig(float pitch)
        {
            PlayDig(Vector3.zero, pitch, PlayableToolId.BareHands, false);
        }

        public void PlayDig(Vector3 position, float pitch, PlayableToolId tool, bool spatial = true, float volumeScale = 1.0f)
        {
            int toolIndex = Mathf.Clamp((int)tool, 0, ToolUseCueIds.Length - 1);
            PublishCue(ToolUseCueIds[toolIndex], position, spatial, volumeScale, pitch, 2);
        }

        public void PlayFence()
        {
            PlayFence(0UL, 0L, Vector3.zero, false);
        }

        public void PlayFence(ulong gemCount)
        {
            PlayFence(gemCount, 0L, Vector3.zero, false);
        }

        public void PlayFence(ulong gemCount, long totalCents, Vector3 position, bool spatial)
        {
            long count = gemCount > long.MaxValue ? long.MaxValue : (long)gemCount;
            var line = new StealEveryGem.Core.Contracts.SaleLine(new GemStack(DataGemId.Sapphire, count), 0L, Math.Max(0L, totalCents));
            PlayFenceLines(new[] { line }, totalCents, position, spatial);
        }

        public void PlayFence(StealEveryGem.PlayableCore.SaleReceipt receipt, Vector3 position, bool spatial)
        {
            if (!IsAvailable)
            {
                return;
            }

            var lines = new StealEveryGem.Core.Contracts.SaleLine[receipt.Lines.Count];
            for (int i = 0; i < lines.Length; i++)
            {
                StealEveryGem.PlayableCore.SaleLine line = receipt.Lines[i];
                DataGemId gem = VerticalSliceAudioLogic.MapGem(line.Type);
                long count = line.Count > long.MaxValue ? long.MaxValue : (long)line.Count;
                lines[i] = new StealEveryGem.Core.Contracts.SaleLine(
                    new GemStack(gem, count),
                    Math.Max(0L, line.UnitPriceCents),
                    Math.Max(0L, line.SubtotalCents));
            }

            PlayFenceLines(lines, receipt.TotalCents, position, spatial);
        }

        private void PlayFenceLines(StealEveryGem.Core.Contracts.SaleLine[] lines, long totalCents, Vector3 position, bool spatial)
        {
            if (!IsAvailable)
            {
                return;
            }

            PublishCue(AudioCueIds.GetMachineOneShotCue(MachineKind.FloorFence), position, spatial, 0.88f, 1.0f, 5);
            var quote = new SaleQuote(lines, Math.Max(0L, totalCents));
            Publish(new GemsFencedEvent(new SaleResult(0, quote, true, string.Empty)));
            if (quote.TotalGemCount > 0L)
            {
                var removedContents = new GemStack[lines.Length];
                for (int i = 0; i < lines.Length; i++)
                {
                    removedContents[i] = lines[i].Gems;
                }

                Publish(new BagEmptiedEvent(0, removedContents, BagChangeReason.FenceWithdrawal));
            }

            _reward01 = Mathf.Max(_reward01, VerticalSliceAudioLogic.ComputeSaleReward01(totalCents));
        }

        public void PlayChamberEmptied(PlayableChamberId chamber)
        {
            Publish(new ChamberEmptiedEvent(VerticalSliceAudioLogic.MapChamber(chamber), 0L));
            if (chamber != PlayableChamberId.Hoard && IsAvailable)
            {
                DataChamberId nextChamber = VerticalSliceAudioLogic.MapChamber((PlayableChamberId)((int)chamber + 1));
                try
                {
                    _audio?.PrepareMusicChamber(nextChamber);
                }
                catch (Exception ex)
                {
                    HandleAudioFault("music chamber preparation", ex);
                }
            }

            _reward01 = Mathf.Max(_reward01, 0.82f);
        }

        public void PlayPurchase()
        {
            PlayPurchase("vertical_slice.purchase", 0L);
        }

        public void PlayPurchase(string offerId, long paidCents)
        {
            Publish(new PurchaseCompletedEvent(new PurchaseResult(offerId, true, Math.Max(0L, paidCents), string.Empty), 0));
            _reward01 = Mathf.Max(_reward01, 0.34f);
        }

        public void PlayFacetCut(bool stoneComplete)
        {
            PlayFacetCut("vertical_slice.facet", 1, stoneComplete);
        }

        public void PlayFacetCut(string facetId, int totalCutsInStone, bool stoneComplete)
        {
            Publish(new FacetCutCompletedEvent(facetId, Math.Max(0, totalCutsInStone), stoneComplete));
            _reward01 = Mathf.Max(_reward01, stoneComplete ? 0.5f : 0.24f);
        }

        public void PlayDenied()
        {
            PublishCue(AudioCueIds.PlayerDenied, Vector3.zero, false, 1.0f, 1.0f, 4);
        }

        public void PlayBagFull()
        {
            PlayBagFull(0L);
        }

        public void PlayBagFull(ulong capacity)
        {
            long boundedCapacity = capacity > long.MaxValue ? long.MaxValue : (long)capacity;
            Publish(new BagFilledEvent(0, boundedCapacity));
        }

        public void PlayDescend()
        {
            PlayDescend(Vector3.zero, _musicContext.Chamber, false);
        }

        public void PlayDescend(Vector3 ropePosition, PlayableChamberId destinationChamber, bool spatial = true)
        {
            PlayDescend(ropePosition, VerticalSliceAudioLogic.MapChamber(destinationChamber), spatial);
        }

        private void PlayDescend(Vector3 ropePosition, DataChamberId destinationChamber, bool spatial)
        {
            PublishCue(AudioCueIds.GetMachineOneShotCue(MachineKind.CargoLift), ropePosition, spatial, 0.92f, 0.86f, 8);
        }

        public void StopDigging()
        {
            StopDigLoop();
        }

        public void ResetSliceState()
        {
            StopDigLoop();
            Array.Clear(_hatchEventPublished, 0, _hatchEventPublished.Length);
            _hasSliceContext = false;
            _collectionRate01 = 0.0f;
            _reward01 = 0.0f;
            _musicContext = AdaptiveMusicContext.CreateDefault();
            _ambienceContext = AmbienceContext.CreateDefault();
        }

        private void StopDigLoop()
        {
            if (!_digLoopHandle.IsValid)
            {
                return;
            }

            try
            {
                _audio?.StopLoop(_digLoopHandle, 0.12f);
            }
            catch (Exception ex)
            {
                HandleAudioFault("dig loop stop", ex);
            }

            _digLoopHandle = AudioLoopHandle.Invalid;
        }

        private void PublishCue(string cueId, Vector3 position, bool spatial, float volume, float pitch, int priority)
        {
            Publish(new AudioCueRequestedEvent(cueId, AudioCueBus.Effects, position, spatial, volume, pitch, priority));
        }

        private void Publish<TEvent>(TEvent eventData) where TEvent : notnull
        {
            if (!IsAvailable || _events == null)
            {
                return;
            }

            try
            {
                _events.Publish(eventData);
            }
            catch (Exception ex)
            {
                HandleAudioFault("event publication", ex);
            }
        }

        private void OnDisable()
        {
            StopDigLoop();
        }

        private void OnDestroy()
        {
            StopDigLoop();
            if (_ownedRuntime == null)
            {
                return;
            }

            try
            {
                _ownedRuntime.Dispose();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Vertical-slice audio shutdown failed: {ex.Message}");
            }

            _ownedRuntime = null;
            _events = null;
            _audio = null;
        }

        private void HandleAudioFault(string operation, Exception ex)
        {
            if (!_audioFaulted)
            {
                Debug.LogWarning($"Vertical-slice audio disabled after failing to {operation}: {ex.Message}");
            }

            _audioFaulted = true;
        }

        private sealed class ConfiguredAudioModule : IGameBootstrapModule
        {
            private readonly AudioRuntimeService _audioService;

            public ConfiguredAudioModule(AudioRuntimeService audioService)
            {
                _audioService = audioService;
            }

            public int Order => BootstrapOrders.Presentation;

            public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
            {
                services.RegisterSingleton<AudioRuntimeService>(_audioService);
                services.RegisterSingleton<IAudioPresentationService>(_audioService);
                services.RegisterSingleton<ISaveSectionSource>(_audioService);
            }
        }
    }

    internal static class VerticalSliceAudioLogic
    {
        private const float DegradedEnterFrameSeconds = 0.045f;
        private const float DegradedExitFrameSeconds = 0.022f;

        public static DataChamberId MapChamber(PlayableChamberId chamber)
        {
            int index = Mathf.Clamp((int)chamber, 0, 2);
            return VerticalSliceIdMap.ToDataChamberId((PlayableChamberId)index);
        }

        public static DataToolId MapTool(PlayableToolId tool)
        {
            int index = Mathf.Clamp((int)tool, 0, EconomyCatalog.ToolCount - 1);
            return VerticalSliceIdMap.ToDataToolId((PlayableToolId)index);
        }

        public static DataGemId MapGem(GemTypeId gem)
        {
            int index = Mathf.Clamp((int)gem, 0, GemCatalog.GemTypeCount - 1);
            return VerticalSliceIdMap.ToDataGemId((GemTypeId)index);
        }

        public static float ComputeRemaining01(ulong remainingGems, ulong totalGems)
        {
            if (totalGems == 0UL)
            {
                return 1.0f;
            }

            return Mathf.Clamp01(remainingGems / (float)totalGems);
        }

        public static float ComputeCollectionRate01(ulong gemCount, float durationSeconds)
        {
            if (gemCount == 0UL)
            {
                return 0.0f;
            }

            float duration = Mathf.Max(0.05f, durationSeconds);
            double gemsPerSecond = gemCount / (double)duration;
            return Mathf.Clamp01((float)(gemsPerSecond / 80.0));
        }

        public static float ComputeSaleReward01(long totalCents)
        {
            if (totalCents <= 0L)
            {
                return 0.32f;
            }

            return Mathf.Clamp01((float)(Math.Log10(1.0 + totalCents) / 6.0));
        }

        public static bool EvaluatePerformanceDegraded(bool currentlyDegraded, float frameTimeEwmaSeconds)
        {
            if (!currentlyDegraded && frameTimeEwmaSeconds >= DegradedEnterFrameSeconds)
            {
                return true;
            }

            if (currentlyDegraded && frameTimeEwmaSeconds <= DegradedExitFrameSeconds)
            {
                return false;
            }

            return currentlyDegraded;
        }
    }
}
