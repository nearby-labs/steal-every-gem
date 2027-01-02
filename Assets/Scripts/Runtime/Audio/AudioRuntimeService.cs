#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Presentation-owned adaptive audio runtime. It consumes one-way simulation events, owns all audio voices,
    /// persists user audio preferences, and never mutates gameplay state.
    /// </summary>
    public sealed class AudioRuntimeService :
        IAudioPresentationService,
        IInitializableService,
        IStartableService,
        ITickableService,
        IShutdownService,
        ISaveSectionSource,
        IDisposable
    {
        public const string AudioSaveSectionKey = "presentation.audio";
        public const int AudioSaveSectionVersion = 1;

        private static readonly string[] GemPickupCueIds = CreateGemCueIds(0);
        private static readonly string[] GemCascadeCueIds = CreateGemCueIds(1);
        private static readonly string[] GemStreamCueIds = CreateGemCueIds(2);

        private readonly AudioRuntimeOptions _options;
        private readonly AudioSettingsSaveData _settingsData = new AudioSettingsSaveData();
        private readonly DynamicMixController _dynamicMix = new DynamicMixController();
        private readonly GemAudioAggregator _gemAggregator = new GemAudioAggregator();
        private readonly Dictionary<MachineInstanceId, Transform> _machineAnchors = new Dictionary<MachineInstanceId, Transform>();
        private readonly Dictionary<MachineInstanceId, AudioLoopHandle> _machineLoops = new Dictionary<MachineInstanceId, AudioLoopHandle>();
        private EventSubscription[] _subscriptions = Array.Empty<EventSubscription>();
        private GameRuntimeContext? _context;
        private GameObject? _root;
        private ProceduralAudioClipCache? _clipCache;
        private AudioBusMatrix? _busMatrix;
        private AudioPlaybackEngine? _playback;
        private AudioLoopController? _loops;
        private AdaptiveMusicPlayer? _music;
        private AmbiencePlayer? _ambience;
        private XorShift64Random? _presentationRandom;
        private IGemLedger? _gemLedger;
        private Transform? _listenerTransform;
        private AudioMonoDownmixFilter? _monoFilter;
        private AdaptiveMusicContext _musicContext = AdaptiveMusicContext.CreateDefault();
        private AdaptiveMusicContext _externalMusicContext = AdaptiveMusicContext.CreateDefault();
        private AmbienceContext _ambienceContext = AmbienceContext.CreateDefault();
        private AmbienceContext _externalAmbienceContext = AmbienceContext.CreateDefault();
        private AudioLoopHandle _gemStreamHandle;
        private string _gemStreamCueId = string.Empty;
        private double _gemStreamStopAt = -1.0;
        private double _elapsedUnscaled;
        private double _completionHushUntil = -1.0;
        private double _hatchOpenUntil = -1.0;
        private bool _initialized;
        private bool _started;
        private bool _shutdown;
        private bool _paused;
        private bool _firstSaleCompleted;
        private bool _hasExternalMusicContext;
        private bool _hasExternalAmbienceContext;
        private bool _performanceDegraded;
        private int _activeMachineLoops;
        private float _externalReward01;

        public AudioRuntimeService()
            : this(AudioRuntimeOptions.CreateDefault())
        {
        }

        public AudioRuntimeService(AudioRuntimeOptions options)
        {
            _options = options ?? AudioRuntimeOptions.CreateDefault();
        }

        public bool PerformanceDegraded => _performanceDegraded;

        public AudioRuntimeOptions Options => _options;

        public string SaveSectionKey => AudioSaveSectionKey;

        public int SaveSectionVersion => AudioSaveSectionVersion;

        public void Initialize(GameRuntimeContext context)
        {
            if (_initialized)
            {
                return;
            }

            _context = context ?? throw new ArgumentNullException(nameof(context));
            ulong rootState = context.Random.CaptureState().ToUInt64();
            ulong presentationSeed = DeterministicRandomUtility.DeriveSeed(rootState, "audio.presentation.playback");
            _presentationRandom = new XorShift64Random(presentationSeed);
            _busMatrix = new AudioBusMatrix();
            _clipCache = new ProceduralAudioClipCache();
            _root = new GameObject("AudioRuntime");
            if (Application.isPlaying)
            {
                UnityEngine.Object.DontDestroyOnLoad(_root);
            }

            _playback = new AudioPlaybackEngine(_root.transform, _clipCache, _busMatrix, _presentationRandom, _options.VoiceCount);
            _loops = new AudioLoopController(_playback, _options.LoopCount);
            _music = new AdaptiveMusicPlayer(_playback, _root.transform);
            _ambience = new AmbiencePlayer(_playback, _root.transform, DeterministicRandomUtility.DeriveSeed(presentationSeed, "ambience.oneshots"), _options.EnableAmbientOneShots);
            ApplyPerformanceBudgets();
            if (context.Services.TryResolve<IGemLedger>(out IGemLedger gemLedger))
            {
                _gemLedger = gemLedger;
            }

            ApplySettings(AudioSettingsSnapshot.FromSaveData(_settingsData));
            EnsureListenerIntegration();
            SubscribeEvents();
            _initialized = true;
        }

        public void Start()
        {
            if (!_initialized || _started || _shutdown)
            {
                return;
            }

            PrewarmOneShotCatalog();
            _music?.PrepareChamber(_musicContext.Chamber);
            _started = true;
        }

        public void Tick(GameTick tick)
        {
            if (!_started || _shutdown)
            {
                return;
            }

            float dt = (float)Math.Max(0.0, tick.UnscaledDeltaTime);
            _elapsedUnscaled += tick.UnscaledDeltaTime;

            _dynamicMix.Tick(dt);
            _gemAggregator.Tick(dt);
            if (_busMatrix != null)
            {
                _busMatrix.SetDynamicGain(AudioBusId.Music, _dynamicMix.MusicGain);
                _busMatrix.SetDynamicGain(AudioBusId.Ambience, _dynamicMix.AmbienceGain);
                _busMatrix.SetDynamicGain(AudioBusId.Stingers, _dynamicMix.StingerGain);
            }

            UpdateDerivedContexts(dt);
            _playback?.Tick();
            UpdateMachineLoopPositions();
            _loops?.Tick(dt);
            if (_music != null)
            {
                _music.SetContext(_musicContext);
                _music.Tick(dt);
            }

            if (_ambience != null)
            {
                _ambience.SetContext(_ambienceContext);
                _ambience.Tick(dt);
            }

            if (_gemStreamHandle.IsValid && _gemStreamStopAt >= 0.0 && _elapsedUnscaled >= _gemStreamStopAt)
            {
                _loops?.StopLoop(_gemStreamHandle, 0.25f);
                _gemStreamHandle = AudioLoopHandle.Invalid;
                _gemStreamCueId = string.Empty;
                _gemStreamStopAt = -1.0;
            }
        }

        public bool TryPlayCue(string cueId, Vector3 position, bool spatial, float volumeScale = 1.0f, float pitchScale = 1.0f, int priorityOffset = 0, float delaySeconds = 0.0f)
        {
            return TryPlayCueInternal(cueId, null, position, spatial, volumeScale, pitchScale, priorityOffset, delaySeconds);
        }

        public bool TryPlayCueOnBus(string cueId, AudioBusId busOverride, Vector3 position, bool spatial, float volumeScale = 1.0f, float pitchScale = 1.0f, int priorityOffset = 0, float delaySeconds = 0.0f)
        {
            return TryPlayCueInternal(cueId, busOverride, position, spatial, volumeScale, pitchScale, priorityOffset, delaySeconds);
        }

        private bool TryPlayCueInternal(string cueId, AudioBusId? busOverride, Vector3 position, bool spatial, float volumeScale, float pitchScale, int priorityOffset, float delaySeconds)
        {
            if (_playback == null || string.IsNullOrEmpty(cueId))
            {
                return false;
            }

            if (float.IsNaN(volumeScale) || float.IsInfinity(volumeScale) || volumeScale < 0.0f)
            {
                volumeScale = 1.0f;
            }

            if (float.IsNaN(pitchScale) || float.IsInfinity(pitchScale) || pitchScale <= 0.0f)
            {
                pitchScale = 1.0f;
            }

            bool played = _playback.Play(cueId, position, spatial, volumeScale, pitchScale, priorityOffset, delaySeconds, busOverride);
            if (played)
            {
                AudioCueLibrary.TryGet(cueId, out AudioCueDefinition definition);
                EmitCaption(definition, position, spatial);
            }

            return played;
        }

        public AudioLoopHandle StartLoop(in AudioLoopRequest request)
        {
            if (_loops == null)
            {
                return AudioLoopHandle.Invalid;
            }

            return _loops.StartLoop(request);
        }

        public void StopLoop(AudioLoopHandle handle, float fadeOutSeconds = 0.2f)
        {
            _loops?.StopLoop(handle, fadeOutSeconds);
        }

        public void SetLoopParameters(AudioLoopHandle handle, float volumeScale, float pitchScale)
        {
            _loops?.SetLoopParameters(handle, volumeScale, pitchScale);
        }

        public void SetLoopPosition(AudioLoopHandle handle, Vector3 position)
        {
            _loops?.SetLoopPosition(handle, position);
        }

        public void RegisterMachineAnchor(MachineInstanceId machine, Transform anchor)
        {
            if (anchor == null)
            {
                return;
            }

            _machineAnchors[machine] = anchor;
        }

        public void UnregisterMachineAnchor(MachineInstanceId machine)
        {
            _machineAnchors.Remove(machine);
            if (_machineLoops.TryGetValue(machine, out AudioLoopHandle handle))
            {
                StopLoop(handle, 0.18f);
                _machineLoops.Remove(machine);
                _activeMachineLoops = Math.Max(0, _activeMachineLoops - 1);
            }
        }

        public void SetMusicContext(in AdaptiveMusicContext context)
        {
            _externalReward01 = Math.Max(_externalReward01, AudioMath.Clamp01(context.RecentReward01));
            _externalMusicContext = context;
            _hasExternalMusicContext = true;
            _musicContext = context;
        }

        public void SetAmbienceContext(in AmbienceContext context)
        {
            _externalAmbienceContext = context;
            _hasExternalAmbienceContext = true;
            _ambienceContext = context;
        }

        public void PrepareMusicChamber(ChamberId chamber)
        {
            _music?.PrepareChamber(chamber);
        }

        public void SetListenerTransform(Transform listener)
        {
            if (listener == null)
            {
                return;
            }

            _listenerTransform = listener;
            _loops?.SetListener(listener);
            AttachMonoFilter(listener);
        }

        public void SetPaused(bool paused)
        {
            if (_paused == paused)
            {
                return;
            }

            _paused = paused;
            _musicContext.IsPaused = paused;
            _ambienceContext.IsPaused = paused;
            _playback?.SetPaused(paused);
            _loops?.SetPaused(paused);
        }

        public void SetVolume(AudioVolumeChannel channel, float linearVolume)
        {
            linearVolume = AudioMath.Clamp01(linearVolume);
            switch (channel)
            {
                case AudioVolumeChannel.Master: _settingsData.MasterVolume = linearVolume; break;
                case AudioVolumeChannel.Music: _settingsData.MusicVolume = linearVolume; break;
                case AudioVolumeChannel.Ambience: _settingsData.AmbienceVolume = linearVolume; break;
                case AudioVolumeChannel.Effects: _settingsData.EffectsVolume = linearVolume; break;
                case AudioVolumeChannel.Ui: _settingsData.UiVolume = linearVolume; break;
                case AudioVolumeChannel.Machinery: _settingsData.MachineryVolume = linearVolume; break;
                case AudioVolumeChannel.Drones: _settingsData.DroneVolume = linearVolume; break;
            }

            _playback?.SetChannel(channel, linearVolume);
        }

        public void SetMonoDownmixEnabled(bool enabled)
        {
            _settingsData.MonoDownmix = enabled;
            if (_monoFilter != null)
            {
                _monoFilter.MonoEnabled = enabled;
            }
        }

        public void SetPerformanceDegraded(bool degraded)
        {
            if (_performanceDegraded == degraded)
            {
                return;
            }

            _performanceDegraded = degraded;
            ApplyPerformanceBudgets();
            ApplyReducedIntensityState();
        }

        private void ApplyPerformanceBudgets()
        {
            _playback?.SetActiveVoiceBudget(_performanceDegraded ? _options.DegradedVoiceBudget : _options.VoiceCount);
            _loops?.SetActiveLoopBudget(_performanceDegraded ? _options.DegradedLoopBudget : _options.LoopCount);
            _ambience?.SetDetailOneShotsEnabled(!_performanceDegraded && _options.EnableAmbientOneShots);
        }

        public void SetReducedAudioIntensity(bool enabled)
        {
            _settingsData.ReducedAudioIntensity = enabled;
            ApplyReducedIntensityState();
        }

        private void ApplyReducedIntensityState()
        {
            bool reduced = _settingsData.ReducedAudioIntensity || _performanceDegraded;
            _gemAggregator.SetReducedIntensity(reduced);
            _playback?.SetReducedIntensity(reduced);
        }

        public void SetCaptionsEnabled(bool enabled)
        {
            _settingsData.CaptionsEnabled = enabled;
        }

        public AudioSettingsSnapshot CaptureSettings()
        {
            return AudioSettingsSnapshot.FromSaveData(_settingsData);
        }

        public void ApplySettings(in AudioSettingsSnapshot settings)
        {
            settings.ToSaveData().CopyTo(_settingsData);
            _playback?.ApplySettings(settings);
            ApplyReducedIntensityState();
            if (_monoFilter != null)
            {
                _monoFilter.MonoEnabled = settings.MonoDownmix;
            }
        }

        public AudioDebugSnapshot CaptureDebugSnapshot()
        {
            return new AudioDebugSnapshot(
                _playback?.ActiveVoiceCount ?? 0,
                _loops?.ActiveLoopCount ?? 0,
                _playback?.PooledVoiceCount ?? 0,
                _loops?.PooledLoopCount ?? 0,
                _clipCache?.EstimatedMemoryBytes ?? 0L,
                _playback?.MissingCueCount ?? 0,
                _dynamicMix.MusicGain,
                _dynamicMix.AmbienceGain,
                _gemAggregator.SmoothedGemsPerSecond,
                _gemAggregator.SmoothedGemsPerSecond > 40.0f ? GemAudioAggregationMode.Stream : _gemAggregator.SmoothedGemsPerSecond > 12.0f ? GemAudioAggregationMode.Cluster : _gemAggregator.SmoothedGemsPerSecond > 0.0f ? GemAudioAggregationMode.Individual : GemAudioAggregationMode.Silent,
                _playback?.ActiveVoiceBudget ?? 0,
                _loops?.ActiveLoopBudget ?? 0,
                _performanceDegraded);
        }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            var data = new AudioPresentationSaveData
            {
                Settings = _settingsData,
                PresentationRandomState = _presentationRandom != null ? _presentationRandom.CaptureState().State : 0L,
                FirstSaleCompleted = _firstSaleCompleted
            };
            return serializer.Serialize(data);
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (version != AudioSaveSectionVersion || string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            AudioPresentationSaveData data = serializer.Deserialize<AudioPresentationSaveData>(json);
            if (data.Settings != null)
            {
                ApplySettings(AudioSettingsSnapshot.FromSaveData(data.Settings));
            }

            _firstSaleCompleted = data.FirstSaleCompleted;
            if (_presentationRandom != null && data.PresentationRandomState != 0L)
            {
                _presentationRandom.RestoreState(new RandomSourceState { State = data.PresentationRandomState });
            }
        }

        public void Shutdown()
        {
            if (_shutdown)
            {
                return;
            }

            _shutdown = true;
            for (int i = 0; i < _subscriptions.Length; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions = Array.Empty<EventSubscription>();
            _playback?.Dispose();
            _loops?.Dispose();
            _music?.Dispose();
            _ambience?.Dispose();
            _clipCache?.Dispose();
            if (_root != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_root);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_root);
                }

                _root = null;
            }

            _machineAnchors.Clear();
            _machineLoops.Clear();
        }

        public void Dispose()
        {
            Shutdown();
        }

        private void SubscribeEvents()
        {
            if (_context == null)
            {
                return;
            }

            IEventBus events = _context.Events;
            _subscriptions = new[]
            {
                events.Subscribe<AudioCueRequestedEvent>(OnAudioCueRequested),
                events.Subscribe<GemCollectionStreamRequestedEvent>(OnGemCollectionStreamRequested),
                events.Subscribe<GemsExcavatedEvent>(OnGemsExcavated),
                events.Subscribe<ChamberEmptiedEvent>(OnChamberEmptied),
                events.Subscribe<GemLayerExposedEvent>(OnGemLayerExposed),
                events.Subscribe<BagFilledEvent>(OnBagFilled),
                events.Subscribe<BagEmptiedEvent>(OnBagEmptied),
                events.Subscribe<GemsFencedEvent>(OnGemsFenced),
                events.Subscribe<PurchaseCompletedEvent>(OnPurchaseCompleted),
                events.Subscribe<MachineStateChangedEvent>(OnMachineStateChanged),
                events.Subscribe<MachineProcessedGemsEvent>(OnMachineProcessedGems),
                events.Subscribe<ActiveToolChangedEvent>(OnActiveToolChanged),
                events.Subscribe<ChamberUnlockedEvent>(OnChamberUnlocked),
                events.Subscribe<HatchOpenedEvent>(OnHatchOpened),
                events.Subscribe<ObjectiveStatusChangedEvent>(OnObjectiveStatusChanged),
                events.Subscribe<AchievementUnlockedEvent>(OnAchievementUnlocked),
                events.Subscribe<FacetCutCompletedEvent>(OnFacetCutCompleted),
                events.Subscribe<RareGemCollectedEvent>(OnRareGemCollected),
                events.Subscribe<GeodeCrackedEvent>(OnGeodeCracked)
            };
        }

        private void OnAudioCueRequested(AudioCueRequestedEvent evt)
        {
            AudioBusId? missingCueBus = null;
            if (!AudioCueLibrary.TryGet(evt.CueId, out AudioCueDefinition definition) || definition.CueId != evt.CueId)
            {
                missingCueBus = MapCoarseCueBus(evt.Bus);
            }

            TryPlayCueInternal(evt.CueId, missingCueBus, evt.Position, evt.IsSpatial, evt.Volume, evt.Pitch, evt.Priority, 0.0f);
        }

        private static AudioBusId MapCoarseCueBus(AudioCueBus bus)
        {
            switch (bus)
            {
                case AudioCueBus.Music: return AudioBusId.Music;
                case AudioCueBus.Ambience: return AudioBusId.Ambience;
                case AudioCueBus.Ui: return AudioBusId.Ui;
                case AudioCueBus.Effects:
                default: return AudioBusId.Gameplay;
            }
        }

        private void OnGemCollectionStreamRequested(GemCollectionStreamRequestedEvent evt)
        {
            int toolTier = Math.Max(0, (int)evt.Tool - 1);
            GemAudioPlan plan = _gemAggregator.PlanCollection(evt.GemCount, evt.DurationSeconds, toolTier, _elapsedUnscaled);
            Vector3 midpoint = (evt.SourcePosition + evt.DestinationPosition) * 0.5f;
            GemId gem = GetDominantGemForChamber(evt.Chamber);
            PlayGemPlan(plan, gem, midpoint, true, evt.DurationSeconds);
        }

        private void OnGemsExcavated(GemsExcavatedEvent evt)
        {
            if (evt.Result == null || evt.Result.ExtractedTotal <= 0)
            {
                return;
            }

            if (evt.Request.SourceKind == ExcavationSourceKind.PlayerTool)
            {
                // The player lane emits the richer positional GemCollectionStreamRequestedEvent for every accepted
                // tool action. Ignore the positional-information-poor ledger echo so manual extraction is not doubled.
                return;
            }

            GemId dominant = GetDominantGem(evt.Result.Extracted);
            int toolTier = Math.Max(0, (int)evt.Request.Tool - 1);
            GemAudioPlan plan = _gemAggregator.PlanCollection(evt.Result.ExtractedTotal, 0.0f, toolTier, _elapsedUnscaled);
            PlayGemPlan(plan, dominant, Vector3.zero, false, 0.0f);
        }

        private void PlayGemPlan(GemAudioPlan plan, GemId gem, Vector3 position, bool spatial, float durationSeconds)
        {
            if (plan.Mode == GemAudioAggregationMode.Silent || gem == GemId.None)
            {
                return;
            }

            float density = AudioMath.Clamp01(plan.EstimatedGemsPerSecond / 90.0f);
            _dynamicMix.NotifyGameplayDensity(density);
            switch (plan.Mode)
            {
                case GemAudioAggregationMode.Individual:
                    string pickupCue = GetGemCueId(GemPickupCueIds, gem);
                    for (int i = 0; i < plan.VoiceCount; i++)
                    {
                        TryPlayCue(pickupCue, position, spatial, plan.GainScale, 1.0f, 0, plan.SpacingSeconds * i);
                    }

                    break;
                case GemAudioAggregationMode.Cluster:
                    string cascadeCue = GetGemCueId(GemCascadeCueIds, gem);
                    for (int i = 0; i < plan.VoiceCount; i++)
                    {
                        TryPlayCue(cascadeCue, position, spatial, plan.GainScale, 1.0f, 0, plan.SpacingSeconds * i);
                    }

                    break;
                case GemAudioAggregationMode.Stream:
                    StartOrExtendGemStream(gem, position, spatial, plan.GainScale, Math.Max(0.8f, durationSeconds));
                    break;
            }
        }

        private void StartOrExtendGemStream(GemId gem, Vector3 position, bool spatial, float gainScale, float durationSeconds)
        {
            if (_loops == null)
            {
                return;
            }

            string cueId = GetGemCueId(GemStreamCueIds, gem);
            float stopDuration = Math.Max(0.8f, durationSeconds + 0.35f);
            bool reusable = _gemStreamHandle.IsValid &&
                            _gemStreamCueId == cueId &&
                            _loops.IsLoopActive(_gemStreamHandle) &&
                            !_loops.IsLoopStopping(_gemStreamHandle);
            if (!reusable)
            {
                AudioLoopHandle handle = _loops.StartLoop(new AudioLoopRequest(cueId, position, spatial, 1.0f, 1.0f, 0.12f));
                if (handle.IsValid)
                {
                    if (_gemStreamHandle.IsValid && _gemStreamHandle.Id != handle.Id)
                    {
                        _loops.StopLoop(_gemStreamHandle, 0.08f);
                    }

                    _gemStreamHandle = handle;
                    _gemStreamCueId = cueId;
                }
            }
            else
            {
                _loops.SetLoopPosition(_gemStreamHandle, position);
            }

            if (_gemStreamHandle.IsValid && _loops.IsLoopActive(_gemStreamHandle))
            {
                _loops.SetLoopParameters(_gemStreamHandle, gainScale, 1.0f);
            }

            _gemStreamStopAt = _elapsedUnscaled + stopDuration;
        }

        private static string[] CreateGemCueIds(int kind)
        {
            var result = new string[16];
            for (int i = 1; i < result.Length; i++)
            {
                var gem = (GemId)i;
                result[i] = kind switch
                {
                    0 => AudioCueIds.GetGemPickupCue(gem),
                    1 => AudioCueIds.GetGemCascadeCue(gem),
                    _ => AudioCueIds.GetGemStreamCue(gem),
                };
            }

            return result;
        }

        private static string GetGemCueId(string[] cueIds, GemId gem)
        {
            int index = (int)gem;
            return index > 0 && index < cueIds.Length ? cueIds[index] : cueIds[(int)GemId.Sapphire];
        }

        private void OnChamberEmptied(ChamberEmptiedEvent evt)
        {
            bool final = evt.Chamber == ChamberId.Hoard;
            TryPlayCue(final ? AudioCueIds.StingerFinalCompletion : AudioCueIds.StingerVaultCompletion, Vector3.zero, false, 1.0f, 1.0f, 20, 0.0f);
            _completionHushUntil = _elapsedUnscaled + 2.4;
            _dynamicMix.NotifyReward(1.0f);
        }

        private void OnGemLayerExposed(GemLayerExposedEvent evt)
        {
            TryPlayCue(AudioCueIds.StingerLayer, Vector3.zero, false, 1.0f, 1.0f, 8, 0.0f);
        }

        private void OnBagFilled(BagFilledEvent evt)
        {
            TryPlayCue(AudioCueIds.BagFilled, Vector3.zero, false, 1.0f, 1.0f, 8, 0.0f);
        }

        private void OnBagEmptied(BagEmptiedEvent evt)
        {
            TryPlayCue(AudioCueIds.BagEmptied, Vector3.zero, false, 1.0f, 1.0f, 0, 0.0f);
        }

        private void OnGemsFenced(GemsFencedEvent evt)
        {
            if (evt.Result == null || !evt.Result.Completed || evt.Result.Quote == null)
            {
                TryPlayCue(AudioCueIds.UiDeny, Vector3.zero, false, 1.0f, 1.0f, 5, 0.0f);
                return;
            }

            TryPlayCue(_firstSaleCompleted ? AudioCueIds.StingerSale : AudioCueIds.StingerFirstSale, Vector3.zero, false, 1.0f, 1.0f, 15, 0.0f);
            _firstSaleCompleted = true;
            float reward = AudioMath.Clamp01((float)(Math.Log10(1.0 + Math.Max(0L, evt.Result.Quote.TotalCents)) / 6.0));
            _dynamicMix.NotifyReward(reward);
        }

        private void OnPurchaseCompleted(PurchaseCompletedEvent evt)
        {
            TryPlayCue(evt.Result != null && evt.Result.Completed ? AudioCueIds.UiPurchase : AudioCueIds.UiDeny, Vector3.zero, false, 1.0f, 1.0f, 8, 0.0f);
        }

        private void OnMachineStateChanged(MachineStateChangedEvent evt)
        {
            if (evt.After == null)
            {
                return;
            }

            MachineInstanceId id = evt.After.Id;
            bool hadLoop = _machineLoops.TryGetValue(id, out AudioLoopHandle existingHandle) &&
                           existingHandle.IsValid &&
                           _loops != null &&
                           _loops.IsLoopActive(existingHandle) &&
                           !_loops.IsLoopStopping(existingHandle);
            if (_machineLoops.TryGetValue(id, out AudioLoopHandle staleHandle) && !hadLoop)
            {
                _machineLoops.Remove(id);
                _activeMachineLoops = Math.Max(0, _activeMachineLoops - 1);
            }

            bool becameActive = evt.After.OperationalState == MachineOperationalState.Active;
            bool stateChanged = evt.Before == null || evt.Before.OperationalState != evt.After.OperationalState;
            if (stateChanged)
            {
                Vector3 position = GetMachinePosition(id, out bool spatial);
                float pitch = evt.After.OperationalState == MachineOperationalState.Broken ? 0.72f : 1.0f;
                TryPlayCue(AudioCueIds.GetMachineOneShotCue(id.Kind), position, spatial, 0.82f, pitch, 4, 0.0f);
            }

            if (becameActive && !hadLoop)
            {
                Vector3 position = GetMachinePosition(id, out bool spatial);
                AudioLoopHandle handle = StartLoop(new AudioLoopRequest(AudioCueIds.GetMachineLoopCue(id.Kind), position, spatial, 1.0f, 1.0f, 0.22f));
                if (handle.IsValid)
                {
                    _machineLoops[id] = handle;
                    _activeMachineLoops++;
                }
            }
            else if (!becameActive && hadLoop)
            {
                StopLoop(existingHandle, 0.28f);
                _machineLoops.Remove(id);
                _activeMachineLoops = Math.Max(0, _activeMachineLoops - 1);
            }
        }

        private void OnMachineProcessedGems(MachineProcessedGemsEvent evt)
        {
            long count = GemStackUtility.SumCounts(evt.Processed);
            if (count <= 0)
            {
                return;
            }

            Vector3 position = GetMachinePosition(evt.Machine, out bool spatial);
            GemId dominant = GetDominantGem(evt.Processed);
            GemAudioPlan plan = _gemAggregator.PlanCollection(count, 0.35f, 4, _elapsedUnscaled);
            if (plan.Mode == GemAudioAggregationMode.Stream)
            {
                plan = new GemAudioPlan(GemAudioAggregationMode.Cluster, 1, 0.0f, plan.GainScale, plan.Brightness, plan.EstimatedGemsPerSecond, plan.HighFrequencyDamping01);
            }

            PlayGemPlan(plan, dominant, position, spatial, 0.35f);
            _dynamicMix.NotifyGameplayDensity(AudioMath.Clamp01(count / 120.0f));
        }

        private void OnActiveToolChanged(ActiveToolChangedEvent evt)
        {
            if (evt.PlayerIndex == 0)
            {
                TryPlayCue(AudioCueIds.ToolSwitch, Vector3.zero, false, 1.0f, 1.0f, 4, 0.0f);
                _musicContext.ActiveToolTier = Math.Max(0, (int)evt.ActiveTool - 1);
            }
        }

        private void OnChamberUnlocked(ChamberUnlockedEvent evt)
        {
            PrepareMusicChamber(evt.Chamber);
        }

        private void OnHatchOpened(HatchOpenedEvent evt)
        {
            TryPlayCue(AudioCueIds.StingerHatch, Vector3.zero, false, 1.0f, 1.0f, 12, 0.0f);
            _hatchOpenUntil = _elapsedUnscaled + 4.0;
            SetCurrentChamber(evt.DestinationChamber);
            PrepareMusicChamber(evt.DestinationChamber);
        }

        private void OnObjectiveStatusChanged(ObjectiveStatusChangedEvent evt)
        {
            if (evt.Snapshot != null && evt.Snapshot.Status == ObjectiveStatus.Completed)
            {
                TryPlayCue(AudioCueIds.StingerQuest, Vector3.zero, false, 1.0f, 1.0f, 6, 0.0f);
            }
        }

        private void OnAchievementUnlocked(AchievementUnlockedEvent evt)
        {
            TryPlayCue(AudioCueIds.UiAchievement, Vector3.zero, false, 1.0f, 1.0f, 12, 0.0f);
            _dynamicMix.NotifyReward(0.45f);
        }

        private void OnFacetCutCompleted(FacetCutCompletedEvent evt)
        {
            if (evt.StoneComplete)
            {
                TryPlayCue(AudioCueIds.UiAchievement, Vector3.zero, false, 0.82f, 1.12f, 7, 0.0f);
            }
            else
            {
                TryPlayCue(AudioCueIds.UiConfirm, Vector3.zero, false, 0.55f, 1.18f, 0, 0.0f);
            }
        }

        private void OnRareGemCollected(RareGemCollectedEvent evt)
        {
            TryPlayCue(AudioCueIds.GemRare, Vector3.zero, false, 1.0f, 1.0f, 20, 0.0f);
            _dynamicMix.NotifyReward(0.82f);
        }

        private void OnGeodeCracked(GeodeCrackedEvent evt)
        {
            TryPlayCue(AudioCueIds.GemGeodeCrack, Vector3.zero, false, 1.0f, 1.0f, 15, 0.0f);
            _dynamicMix.NotifyReward(0.48f);
        }

        private void UpdateDerivedContexts(float deltaSeconds)
        {
            float rate01 = AudioMath.Clamp01(_gemAggregator.SmoothedGemsPerSecond / 80.0f);
            _externalReward01 = AudioMath.MoveTowards(_externalReward01, 0.0f, Math.Max(0.0f, deltaSeconds) * 0.55f);
            bool completionHushEvent = _completionHushUntil >= 0.0 && _elapsedUnscaled < _completionHushUntil;
            if (_completionHushUntil >= 0.0 && _elapsedUnscaled >= _completionHushUntil)
            {
                _completionHushUntil = -1.0;
            }

            AdaptiveMusicContext mergedMusic = _hasExternalMusicContext ? _externalMusicContext : _musicContext;
            if (!_hasExternalMusicContext)
            {
                mergedMusic.CollectionRate01 = rate01;
                mergedMusic.Automation01 = AudioMath.Clamp01(_activeMachineLoops / 8.0f);
                if (_gemLedger != null && mergedMusic.Chamber != ChamberId.None)
                {
                    long original = _gemLedger.GetOriginalCount(mergedMusic.Chamber);
                    long remaining = _gemLedger.GetRemainingCount(mergedMusic.Chamber);
                    mergedMusic.RemainingGems01 = original > 0 ? AudioMath.Clamp01(remaining / (float)original) : 1.0f;
                }
            }

            float contextReward = _hasExternalMusicContext ? mergedMusic.RecentReward01 : 0.0f;
            mergedMusic.RecentReward01 = Math.Max(contextReward, Math.Max(_dynamicMix.Reward01, _externalReward01));
            mergedMusic.CompletionHush = completionHushEvent || (_hasExternalMusicContext && mergedMusic.CompletionHush);
            mergedMusic.IsPaused = _paused;
            _musicContext = mergedMusic;

            bool hatchOpenEvent = _hatchOpenUntil >= 0.0 && _elapsedUnscaled < _hatchOpenUntil;
            if (_hatchOpenUntil >= 0.0 && _elapsedUnscaled >= _hatchOpenUntil)
            {
                _hatchOpenUntil = -1.0;
            }

            AmbienceContext mergedAmbience = _hasExternalAmbienceContext ? _externalAmbienceContext : _ambienceContext;
            mergedAmbience.HatchOpen = hatchOpenEvent || (_hasExternalAmbienceContext && mergedAmbience.HatchOpen);
            mergedAmbience.IsPaused = _paused;
            _ambienceContext = mergedAmbience;
        }

        private void SetCurrentChamber(ChamberId chamber)
        {
            if (chamber == ChamberId.None)
            {
                return;
            }

            _musicContext.Chamber = chamber;
            _externalMusicContext.Chamber = chamber;
            _ambienceContext.Chamber = chamber;
            _externalAmbienceContext.Chamber = chamber;
        }

        private void UpdateMachineLoopPositions()
        {
            if (_loops == null || _machineLoops.Count == 0)
            {
                return;
            }

            foreach (KeyValuePair<MachineInstanceId, AudioLoopHandle> pair in _machineLoops)
            {
                if (_machineAnchors.TryGetValue(pair.Key, out Transform? anchor) && anchor != null)
                {
                    _loops.SetLoopPosition(pair.Value, anchor.position);
                }
            }
        }

        private Vector3 GetMachinePosition(MachineInstanceId id, out bool spatial)
        {
            if (_machineAnchors.TryGetValue(id, out Transform? anchor) && anchor != null)
            {
                spatial = true;
                return anchor.position;
            }

            spatial = false;
            return Vector3.zero;
        }

        private static GemId GetDominantGem(IReadOnlyList<GemStack> stacks)
        {
            GemId dominant = GemId.None;
            long best = -1L;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i].Count > best)
                {
                    best = stacks[i].Count;
                    dominant = stacks[i].Gem;
                }
            }

            return dominant == GemId.None ? GemId.Sapphire : dominant;
        }

        private GemId GetDominantGemForChamber(ChamberId chamber)
        {
            if (_gemLedger != null)
            {
                GemId dominant = GetDominantGem(_gemLedger.GetRemainingByGem(chamber));
                if (dominant != GemId.None)
                {
                    return dominant;
                }
            }

            switch (chamber)
            {
                case ChamberId.Strongroom: return GemId.Topaz;
                case ChamberId.Hoard: return GemId.Peridot;
                case ChamberId.Vault:
                default: return GemId.Sapphire;
            }
        }

        private void EmitCaption(AudioCueDefinition definition, Vector3 position, bool spatial)
        {
            if (!_settingsData.CaptionsEnabled || _context == null || string.IsNullOrEmpty(definition.CaptionText))
            {
                return;
            }

            float importance = AudioMath.Clamp01(definition.Priority / 100.0f);
            _context.Events.Publish(new AudioCaptionRequestedEvent(definition.CueId, definition.CaptionText, position, spatial, importance));
        }

        private void PrewarmOneShotCatalog()
        {
            if (_clipCache == null)
            {
                return;
            }

            if (_options.PrewarmVariantLimit <= 0)
            {
                return;
            }

            IReadOnlyList<AudioCueDefinition> definitions = AudioCueLibrary.All;
            var recipes = new List<ProceduralSoundRecipe>(192);
            for (int i = 0; i < definitions.Count; i++)
            {
                AudioCueDefinition definition = definitions[i];
                if (definition.IsLoop || definition.DurationSeconds > 2.4f || definition.Priority < _options.MinimumPrewarmPriority)
                {
                    continue;
                }

                int variantLimit = Math.Min(definition.VariantCount, _options.PrewarmVariantLimit);
                for (int variant = 0; variant < variantLimit; variant++)
                {
                    recipes.Add(definition.CreateRecipe(variant));
                }
            }

            if (recipes.Count > 0)
            {
                _clipCache.PrewarmRecipes(recipes);
            }
        }

        private void EnsureListenerIntegration()
        {
            if (_listenerTransform != null)
            {
                return;
            }

            AudioListener? listener = UnityEngine.Object.FindAnyObjectByType<AudioListener>();
            if (listener == null && _root != null)
            {
                listener = _root.AddComponent<AudioListener>();
            }

            if (listener != null)
            {
                _listenerTransform = listener.transform;
                _loops?.SetListener(listener.transform);
                AttachMonoFilter(listener.transform);
            }
        }

        private void AttachMonoFilter(Transform listener)
        {
            if (listener == null)
            {
                return;
            }

            _monoFilter = listener.GetComponent<AudioMonoDownmixFilter>();
            if (_monoFilter == null)
            {
                _monoFilter = listener.gameObject.AddComponent<AudioMonoDownmixFilter>();
            }

            _monoFilter.MonoEnabled = _settingsData.MonoDownmix;
        }

        [Serializable]
        private sealed class AudioPresentationSaveData
        {
            public AudioSettingsSaveData Settings = new AudioSettingsSaveData();
            public long PresentationRandomState;
            public bool FirstSaleCompleted;
        }
    }

    internal static class AudioSettingsSaveDataExtensions
    {
        public static void CopyTo(this AudioSettingsSaveData source, AudioSettingsSaveData destination)
        {
            destination.MasterVolume = source.MasterVolume;
            destination.MusicVolume = source.MusicVolume;
            destination.AmbienceVolume = source.AmbienceVolume;
            destination.EffectsVolume = source.EffectsVolume;
            destination.UiVolume = source.UiVolume;
            destination.MachineryVolume = source.MachineryVolume;
            destination.DroneVolume = source.DroneVolume;
            destination.MonoDownmix = source.MonoDownmix;
            destination.ReducedAudioIntensity = source.ReducedAudioIntensity;
            destination.CaptionsEnabled = source.CaptionsEnabled;
        }
    }
}
