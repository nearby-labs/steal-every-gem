#nullable enable

using System;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Audio
{
    /// <summary>Four continuously running ambience beds with depth/chamber crossfades, hatch filtering, and sparse detail emitters.</summary>
    public sealed class AmbiencePlayer : IDisposable
    {
        private static readonly string[] LoopCueIds =
        {
            AudioCueIds.AmbienceLobbyLoop,
            AudioCueIds.AmbienceVaultLoop,
            AudioCueIds.AmbienceStrongroomLoop,
            AudioCueIds.AmbienceHoardLoop
        };

        private readonly AmbienceVoice[] _voices = new AmbienceVoice[AmbienceDirector.ZoneCount];
        private readonly AmbienceDirector _director = new AmbienceDirector();
        private readonly AmbientOneShotScheduler _oneShotScheduler;
        private readonly AudioPlaybackEngine _engine;
        private AmbienceContext _context;
        private bool _hasContext;
        private bool _started;
        private bool _disposed;
        private bool _detailOneShotsEnabled;
        private double _elapsed;

        public AmbiencePlayer(AudioPlaybackEngine engine, Transform parent, ulong oneShotSeed, bool detailOneShotsEnabled = true)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _oneShotScheduler = new AmbientOneShotScheduler(oneShotSeed);
            _detailOneShotsEnabled = detailOneShotsEnabled;
            var root = new GameObject("AmbienceBeds");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < _voices.Length; i++)
            {
                var child = new GameObject("Bed_" + ((AmbienceZoneId)i).ToString());
                child.transform.SetParent(root.transform, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0.0f;
                source.priority = 110;
                var lowPass = child.AddComponent<AudioLowPassFilter>();
                lowPass.enabled = false;
                AudioCueLibrary.TryGet(LoopCueIds[i], out AudioCueDefinition definition);
                source.clip = engine.ClipCache.GetClip(definition.CreateRecipe(0));
                source.outputAudioMixerGroup = engine.GetMixerGroup(definition.Bus);
                _voices[i] = new AmbienceVoice(source, lowPass, definition);
            }
        }

        public AmbienceDirector Director => _director;

        public bool DetailOneShotsEnabled => _detailOneShotsEnabled;

        public void SetDetailOneShotsEnabled(bool enabled)
        {
            _detailOneShotsEnabled = enabled;
        }

        public void SetContext(in AmbienceContext context)
        {
            _context = context;
            _hasContext = true;
        }

        public void Tick(float unscaledDeltaSeconds)
        {
            if (_disposed || !_hasContext)
            {
                return;
            }

            if (!_started)
            {
                StartBeds();
            }

            _elapsed += Math.Max(0.0f, unscaledDeltaSeconds);
            _director.Update(_context, unscaledDeltaSeconds);
            float occlusion = _director.HatchOcclusion01;
            for (int i = 0; i < _voices.Length; i++)
            {
                AmbienceVoice voice = _voices[i];
                float weight = _director.GetCurrentWeight((AmbienceZoneId)i);
                float volume = weight * voice.Definition.Volume * _engine.GetPlaybackGain(voice.Definition.Bus);
                voice.Source.volume = AudioMath.Clamp(volume, 0.0f, 1.5f);
                voice.LowPass.enabled = occlusion > 0.01f;
                if (voice.LowPass.enabled)
                {
                    voice.LowPass.cutoffFrequency = Mathf.Lerp(22000.0f, 1350.0f, occlusion);
                }
            }

            if (!_context.IsPaused && _detailOneShotsEnabled && _oneShotScheduler.TryConsumeDue(_elapsed, 0.35f + AudioMath.Clamp01(_context.DescendDepth01) * 0.4f, out string cueId))
            {
                _engine.Play(cueId, Vector3.zero, false, 1.0f, 1.0f, 0, 0.0f);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Source.isPlaying)
                {
                    _voices[i].Source.Stop();
                }
            }
        }

        private void StartBeds()
        {
            double start = AudioSettings.dspTime + 0.05;
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i].Source.volume = 0.0f;
                _voices[i].Source.PlayScheduled(start);
            }

            _started = true;
            _oneShotScheduler.Reset(_elapsed);
        }

        private sealed class AmbienceVoice
        {
            public AmbienceVoice(AudioSource source, AudioLowPassFilter lowPass, AudioCueDefinition definition)
            {
                Source = source;
                LowPass = lowPass;
                Definition = definition;
            }

            public AudioSource Source { get; }

            public AudioLowPassFilter LowPass { get; }

            public AudioCueDefinition Definition { get; }
        }
    }
}
