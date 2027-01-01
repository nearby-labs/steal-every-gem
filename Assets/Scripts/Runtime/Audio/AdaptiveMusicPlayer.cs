#nullable enable

using System;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Synchronized six-stem adaptive music player. Layer targets are committed on bar boundaries;
    /// completion hushes may bypass quantization for immediate silence.
    /// </summary>
    public sealed class AdaptiveMusicPlayer : IDisposable
    {
        private static readonly AudioBusId[] StemBuses =
        {
            AudioBusId.MusicPulse,
            AudioBusId.MusicPluck,
            AudioBusId.MusicGroove,
            AudioBusId.MusicMachinery,
            AudioBusId.MusicSparkle,
            AudioBusId.MusicFinale
        };

        private readonly StemVoice[] _stems = new StemVoice[AdaptiveMusicDirector.LayerCount];
        private readonly AdaptiveMusicDirector _director = new AdaptiveMusicDirector();
        private readonly AudioPlaybackEngine _engine;
        private AdaptiveMusicContext _context;
        private bool _hasContext;
        private bool _active;
        private bool _disposed;
        private bool _targetsCommitted;
        private ChamberId _preparedChamber = ChamberId.None;
        private ChamberId _loadedChamber = ChamberId.None;
        private ChamberId _pendingChamber = ChamberId.None;
        private double _loopStartDsp;
        private double _stopAtDsp = -1.0;
        private int _barCursor = -1;

        public AdaptiveMusicPlayer(AudioPlaybackEngine engine, Transform parent)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            var root = new GameObject("AdaptiveMusic");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < _stems.Length; i++)
            {
                var child = new GameObject("Stem_" + ((MusicLayerId)i).ToString());
                child.transform.SetParent(root.transform, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0.0f;
                source.priority = 64;
                string cueId = AudioCueIds.GetMusicStemCue((MusicLayerId)i);
                AudioCueLibrary.TryGet(cueId, out AudioCueDefinition definition);
                _stems[i] = new StemVoice(source, definition, StemBuses[i]);
            }
        }

        public bool IsActive => _active;

        public AdaptiveMusicDirector Director => _director;

        public void SetContext(in AdaptiveMusicContext context)
        {
            ChamberId chamber = NormalizeChamber(context.Chamber);
            if (_hasContext && chamber != NormalizeChamber(_context.Chamber) && chamber != _pendingChamber)
            {
                _pendingChamber = chamber;
                PrepareChamber(chamber);
            }

            _context = context;
            _hasContext = true;
        }

        /// <summary>Synchronously renders the chamber arrangement into the procedural cache. Call during chamber loads/transitions.</summary>
        public void PrepareChamber(ChamberId chamber)
        {
            chamber = NormalizeChamber(chamber);
            if (_preparedChamber == chamber)
            {
                return;
            }

            int variant = GetChamberVariant(chamber);
            var recipes = new ProceduralSoundRecipe[_stems.Length];
            for (int i = 0; i < _stems.Length; i++)
            {
                recipes[i] = _stems[i].Definition.CreateRecipe(variant);
            }

            _engine.ClipCache.PrewarmRecipes(recipes);
            _preparedChamber = chamber;
        }

        public void Tick(float unscaledDeltaSeconds)
        {
            if (_disposed || !_hasContext)
            {
                return;
            }

            ChamberId chamber = NormalizeChamber(_context.Chamber);
            if (!_active)
            {
                PrepareChamber(chamber);
                LoadPreparedChamber(chamber);
                StartScheduled();
            }

            double now = AudioSettings.dspTime;
            double elapsed = now - _loopStartDsp;
            if (elapsed < 0.0)
            {
                elapsed = 0.0;
            }

            int bar = (int)Math.Floor(elapsed / ProceduralSoundRenderer.MusicBarSeconds);
            bool boundary = bar != _barCursor;
            if (!_targetsCommitted || boundary || _context.CompletionHush)
            {
                if (_pendingChamber != ChamberId.None && boundary)
                {
                    StopImmediate();
                    LoadPreparedChamber(_pendingChamber);
                    StartScheduled();
                    _pendingChamber = ChamberId.None;
                    elapsed = 0.0;
                    bar = 0;
                }

                _barCursor = bar;
                _director.ComputeTargets(_context);
                _targetsCommitted = true;
            }

            _director.Advance(unscaledDeltaSeconds, _context.CompletionHush);
            ApplyVolumes();
            if (_stopAtDsp >= 0.0 && now >= _stopAtDsp)
            {
                StopImmediate();
            }
        }

        public void Stop(float fadeOutSeconds = 0.4f)
        {
            if (!_active)
            {
                return;
            }

            if (fadeOutSeconds <= 0.01f)
            {
                StopImmediate();
                return;
            }

            // Stems are persistent loops. A short target-zero hush is musically safer than an abrupt stop;
            // StopImmediate occurs when the runtime shuts down or the hush has completed naturally.
            AdaptiveMusicContext stopped = _context;
            stopped.CompletionHush = true;
            _context = stopped;
            _stopAtDsp = AudioSettings.dspTime + Math.Max(0.02f, fadeOutSeconds);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopImmediate();
        }

        private void StartScheduled()
        {
            double start = AudioSettings.dspTime + 0.08;
            for (int i = 0; i < _stems.Length; i++)
            {
                StemVoice stem = _stems[i];
                stem.Source.Stop();
                stem.Source.volume = 0.0f;
                stem.Source.outputAudioMixerGroup = _engine.GetMixerGroup(stem.Bus);
                stem.Source.PlayScheduled(start);
            }

            _loopStartDsp = start;
            _stopAtDsp = -1.0;
            _barCursor = -1;
            _targetsCommitted = false;
            _active = true;
        }

        private void LoadPreparedChamber(ChamberId chamber)
        {
            chamber = NormalizeChamber(chamber);
            int variant = GetChamberVariant(chamber);
            for (int i = 0; i < _stems.Length; i++)
            {
                StemVoice stem = _stems[i];
                stem.Source.clip = _engine.ClipCache.GetClip(stem.Definition.CreateRecipe(variant));
            }

            _loadedChamber = chamber;
        }

        private void ApplyVolumes()
        {
            for (int i = 0; i < _stems.Length; i++)
            {
                StemVoice stem = _stems[i];
                float layer = _director.GetCurrentGain((MusicLayerId)i);
                float volume = layer * stem.Definition.Volume * _engine.GetPlaybackGain(stem.Bus);
                stem.Source.volume = AudioMath.Clamp(volume, 0.0f, 1.5f);
            }
        }

        private void StopImmediate()
        {
            for (int i = 0; i < _stems.Length; i++)
            {
                if (_stems[i].Source.isPlaying)
                {
                    _stems[i].Source.Stop();
                }

                _stems[i].Source.volume = 0.0f;
            }

            _active = false;
            _stopAtDsp = -1.0;
            _barCursor = -1;
            _targetsCommitted = false;
            _director.Reset();
        }

        private static ChamberId NormalizeChamber(ChamberId chamber)
        {
            return chamber == ChamberId.Strongroom || chamber == ChamberId.Hoard ? chamber : ChamberId.Vault;
        }

        private static int GetChamberVariant(ChamberId chamber)
        {
            switch (NormalizeChamber(chamber))
            {
                case ChamberId.Strongroom: return 1;
                case ChamberId.Hoard: return 2;
                default: return 0;
            }
        }

        private sealed class StemVoice
        {
            public StemVoice(AudioSource source, AudioCueDefinition definition, AudioBusId bus)
            {
                Source = source;
                Definition = definition;
                Bus = bus;
            }

            public AudioSource Source { get; }

            public AudioCueDefinition Definition { get; }

            public AudioBusId Bus { get; }
        }
    }
}
