#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using StealEveryGem.Audio;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.PlayableCore;
using StealEveryGem.VerticalSlice;
using UnityEngine;
using DataChamberId = StealEveryGem.Data.ChamberId;
using DataGemId = StealEveryGem.Data.GemId;
using DataToolId = StealEveryGem.Data.ToolId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.Tests.Audio
{
    public sealed class AdaptiveAudioRuntimeIntegrationTests
    {
        [Test]
        public void MixerBackedVoicePoolEnforcesDynamicCapAndBusRouting()
        {
            var root = new GameObject("AudioVoiceCapTest");
            ProceduralAudioClipCache? clips = null;
            AudioPlaybackEngine? engine = null;
            try
            {
                clips = new ProceduralAudioClipCache();
                engine = new AudioPlaybackEngine(root.transform, clips, new AudioBusMatrix(), new XorShift64Random(0xA51D0EUL), 16);
                engine.SetActiveVoiceBudget(8);

                Assert.AreEqual(16, engine.PooledVoiceCount);
                Assert.AreEqual(8, engine.ActiveVoiceBudget);
                Assert.IsTrue(engine.HasMixer, "The committed mixer asset should load with the complete bus hierarchy in the Editor.");
                Assert.IsNotNull(engine.GetMixerGroup(AudioBusId.ToolsPlayer));
                Assert.Less(engine.GetPlaybackGain(AudioBusId.ToolsPlayer), 1.0f, "Authored bus trims should be part of the fallback/matrix gain.");

                string[] cueIds =
                {
                    AudioCueIds.UiHover,
                    AudioCueIds.UiConfirm,
                    AudioCueIds.UiBack,
                    AudioCueIds.UiDeny,
                    AudioCueIds.UiPurchase,
                    AudioCueIds.UiPanelOpen,
                    AudioCueIds.UiPanelClose,
                    AudioCueIds.UiSliderTick,
                    AudioCueIds.UiAchievement,
                    AudioCueIds.PlayerDenied,
                    AudioCueIds.BagFilled,
                    AudioCueIds.ToolSwitch
                };

                int accepted = 0;
                for (int i = 0; i < cueIds.Length; i++)
                {
                    if (engine.Play(cueIds[i], Vector3.zero, false, 1.0f, 1.0f, 100, 0.0f))
                    {
                        accepted++;
                    }

                    Assert.LessOrEqual(engine.ActiveVoiceCount, 8, cueIds[i]);
                }

                Assert.GreaterOrEqual(accepted, 10, "High-priority distinct cues should be accepted through stealing without exceeding the cap.");
                Assert.AreEqual(8, engine.ActiveVoiceCount);
            }
            finally
            {
                engine?.Dispose();
                clips?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LoopPoolEnforcesDynamicCapWithoutGrowingVoices()
        {
            var root = new GameObject("AudioLoopCapTest");
            ProceduralAudioClipCache? clips = null;
            AudioPlaybackEngine? engine = null;
            AudioLoopController? loops = null;
            try
            {
                clips = new ProceduralAudioClipCache();
                engine = new AudioPlaybackEngine(root.transform, clips, new AudioBusMatrix(), new XorShift64Random(0xB6110EUL), 8);
                loops = new AudioLoopController(engine, 8);
                loops.SetActiveLoopBudget(4);

                string cueId = AudioCueIds.GetToolLoopCue(DataToolId.GemVac);
                for (int i = 0; i < 6; i++)
                {
                    AudioLoopHandle handle = loops.StartLoop(new AudioLoopRequest(cueId, new Vector3(i, 0.0f, 0.0f), true, 1.0f, 1.0f, 0.05f));
                    Assert.IsTrue(handle.IsValid, "Equal-priority loops should steal oldest occupants rather than growing the pool.");
                    Assert.LessOrEqual(loops.ActiveLoopCount, 4);
                }

                Assert.AreEqual(8, loops.PooledLoopCount);
                Assert.AreEqual(4, loops.ActiveLoopBudget);
                Assert.AreEqual(4, loops.ActiveLoopCount);
            }
            finally
            {
                loops?.Dispose();
                engine?.Dispose();
                clips?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RuntimeRoutesSliceEventsAppliesDegradedBudgetsAndLeavesGameplaySaveUntouched()
        {
            var options = new AudioRuntimeOptions(voiceCount: 16, loopCount: 8, enableAmbientOneShots: false, prewarmVariantLimit: 0, minimumPrewarmPriority: 0);
            var audio = new AudioRuntimeService(options);
            var runtime = new GameRuntime(new GameRuntimeOptions
            {
                RandomSeed = 0x5A17E55EED123UL,
                RegisterDefaultSaveServices = false,
                UseFileSaveStore = false
            });
            runtime.RegisterModule(new TestAudioModule(audio));

            try
            {
                runtime.Initialize();
                runtime.Start();

                audio.SetPerformanceDegraded(true);
                AudioDebugSnapshot degraded = audio.CaptureDebugSnapshot();
                Assert.IsTrue(degraded.PerformanceDegraded);
                Assert.AreEqual(8, degraded.ActiveVoiceBudget);
                Assert.AreEqual(4, degraded.ActiveLoopBudget);
                audio.SetPerformanceDegraded(false);

                var simulation = new GameSimulation();
                string gameplaySaveBefore = SaveGameSerializer.CaptureJson(simulation);
                Assert.IsFalse(runtime.Services.TryResolve<ISaveJsonSerializer>(out _), "The isolated slice audio runtime should not own gameplay save serialization.");
                Assert.IsFalse(runtime.Services.TryResolve<ISaveSlotStore>(out _), "The isolated slice audio runtime should not own gameplay save storage.");

                runtime.EventBus.Publish(AudioCueRequestedEvent.NonSpatial(AudioCueIds.PlayerDenied, AudioCueBus.Ui, 1.0f, 1.0f));
                Assert.Greater(audio.CaptureDebugSnapshot().ActiveVoices, 0, "Denied cue should route through the presentation event bus.");

                runtime.EventBus.Publish(new GemCollectionStreamRequestedEvent(
                    DataChamberId.Vault,
                    DataToolId.GemVac,
                    Vector3.zero,
                    Vector3.up,
                    500L,
                    1.0f,
                    12345));
                Assert.GreaterOrEqual(audio.CaptureDebugSnapshot().ActiveLoops, 1, "High-rate collection should route to a bounded gem stream loop.");

                var line = new StealEveryGem.Core.Contracts.SaleLine(new GemStack(DataGemId.Sapphire, 12L), 100L, 1200L);
                var quote = new SaleQuote(new StealEveryGem.Core.Contracts.SaleLine[] { line }, 1200L);
                runtime.EventBus.Publish(new GemsFencedEvent(new SaleResult(0, quote, true, string.Empty)));
                runtime.EventBus.Publish(new PurchaseCompletedEvent(new PurchaseResult("test.offer", true, 100L, string.Empty), 0));
                runtime.EventBus.Publish(new FacetCutCompletedEvent("test.stone", 1, false));
                runtime.EventBus.Publish(new HatchOpenedEvent(DataChamberId.Vault, DataChamberId.Strongroom, 0L));
                runtime.Tick(1.0 / 60.0);

                Assert.AreEqual(gameplaySaveBefore, SaveGameSerializer.CaptureJson(simulation), "Audio presentation events must not mutate deterministic gameplay/save state.");

                var serializer = new UnityJsonSaveSerializer();
                string audioSection = audio.CaptureSaveSection(serializer);
                Assert.IsFalse(string.IsNullOrWhiteSpace(audioSection));
                Assert.DoesNotThrow(() => audio.RestoreSaveSection(audioSection, AudioRuntimeService.AudioSaveSectionVersion, serializer));
                Assert.AreEqual("presentation.audio", audio.SaveSectionKey);
                Assert.AreEqual(1, audio.SaveSectionVersion);
            }
            finally
            {
                runtime.Dispose();
            }
        }

        [Test]
        public void SliceAdapterResetSuppressesRestoredHatchAndRearmsFutureTransitions()
        {
            var root = new GameObject("SliceAudioAdapterLifecycleTest");
            root.SetActive(false);
            var adapter = root.AddComponent<VerticalSliceAudio>();
            try
            {
                var events = new RecordingEventBus();
                SetPrivateField(adapter, "_events", events);
                SetPrivateField(adapter, "_audio", new StubAudioPresentationService());
                SetPrivateField(adapter, "_audioFaulted", false);

                adapter.UpdateSliceContext(PlayableChamberId.Vault, PlayableToolId.BareHands, 100UL, 100UL, false, false);
                adapter.UpdateSliceContext(PlayableChamberId.Vault, PlayableToolId.BareHands, 100UL, 100UL, false, true);
                Assert.AreEqual(1, events.Count<HatchOpenedEvent>(), "The first real hatch transition should publish presentation audio state.");

                adapter.ResetSliceState();
                adapter.UpdateSliceContext(PlayableChamberId.Vault, PlayableToolId.BareHands, 100UL, 100UL, false, true);
                Assert.AreEqual(1, events.Count<HatchOpenedEvent>(), "A hatch restored from a save should not replay its opening stinger.");

                adapter.ResetSliceState();
                adapter.UpdateSliceContext(PlayableChamberId.Vault, PlayableToolId.BareHands, 100UL, 100UL, false, false);
                adapter.UpdateSliceContext(PlayableChamberId.Vault, PlayableToolId.BareHands, 100UL, 100UL, false, true);
                Assert.AreEqual(2, events.Count<HatchOpenedEvent>(), "After lifecycle reset, a genuinely new closed-to-open transition must still publish.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo? field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing private field {fieldName} on {target.GetType().Name}.");
            field!.SetValue(target, value);
        }

        private sealed class RecordingEventBus : IEventBus
        {
            private readonly List<object> _events = new List<object>();

            public int Count<TEvent>()
            {
                int count = 0;
                for (int i = 0; i < _events.Count; i++)
                {
                    if (_events[i] is TEvent)
                    {
                        count++;
                    }
                }

                return count;
            }

            public EventSubscription Subscribe<TEvent>(Action<TEvent> handler) where TEvent : notnull
            {
                return default;
            }

            public void Unsubscribe(EventSubscription subscription)
            {
            }

            public void Publish<TEvent>(TEvent eventData) where TEvent : notnull
            {
                _events.Add(eventData);
            }

            public int GetSubscriberCount<TEvent>() where TEvent : notnull
            {
                return 0;
            }

            public void Clear()
            {
                _events.Clear();
            }
        }

        private sealed class StubAudioPresentationService : IAudioPresentationService
        {
            public bool TryPlayCue(string cueId, Vector3 position, bool spatial, float volumeScale = 1.0f, float pitchScale = 1.0f, int priorityOffset = 0, float delaySeconds = 0.0f)
            {
                return true;
            }

            public bool TryPlayCueOnBus(string cueId, AudioBusId busOverride, Vector3 position, bool spatial, float volumeScale = 1.0f, float pitchScale = 1.0f, int priorityOffset = 0, float delaySeconds = 0.0f)
            {
                return true;
            }

            public AudioLoopHandle StartLoop(in AudioLoopRequest request)
            {
                return AudioLoopHandle.Invalid;
            }

            public void StopLoop(AudioLoopHandle handle, float fadeOutSeconds = 0.2f)
            {
            }

            public void SetLoopParameters(AudioLoopHandle handle, float volumeScale, float pitchScale)
            {
            }

            public void SetLoopPosition(AudioLoopHandle handle, Vector3 position)
            {
            }

            public void RegisterMachineAnchor(MachineInstanceId machine, Transform anchor)
            {
            }

            public void UnregisterMachineAnchor(MachineInstanceId machine)
            {
            }

            public void SetMusicContext(in AdaptiveMusicContext context)
            {
            }

            public void SetAmbienceContext(in AmbienceContext context)
            {
            }

            public void PrepareMusicChamber(DataChamberId chamber)
            {
            }

            public void SetListenerTransform(Transform listener)
            {
            }

            public void SetPaused(bool paused)
            {
            }

            public void SetPerformanceDegraded(bool degraded)
            {
            }

            public void SetVolume(AudioVolumeChannel channel, float linearVolume)
            {
            }

            public void SetMonoDownmixEnabled(bool enabled)
            {
            }

            public void SetReducedAudioIntensity(bool enabled)
            {
            }

            public void SetCaptionsEnabled(bool enabled)
            {
            }

            public AudioSettingsSnapshot CaptureSettings()
            {
                return AudioSettingsSnapshot.Default;
            }

            public void ApplySettings(in AudioSettingsSnapshot settings)
            {
            }

            public AudioDebugSnapshot CaptureDebugSnapshot()
            {
                return new AudioDebugSnapshot(0, 0, 0, 0, 0L, 0, 1.0f, 1.0f, 0.0f, GemAudioAggregationMode.Silent);
            }
        }

        private sealed class TestAudioModule : IGameBootstrapModule
        {
            private readonly AudioRuntimeService _audio;

            public TestAudioModule(AudioRuntimeService audio)
            {
                _audio = audio;
            }

            public int Order => BootstrapOrders.Presentation;

            public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
            {
                services.RegisterSingleton<AudioRuntimeService>(_audio);
                services.RegisterSingleton<IAudioPresentationService>(_audio);
                services.RegisterSingleton<ISaveSectionSource>(_audio);
            }
        }
    }
}
