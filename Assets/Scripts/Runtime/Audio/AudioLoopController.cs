#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Audio
{
    /// <summary>Persistent pooled loops for tools, machines, drones, stream beds, and other continuous emitters.</summary>
    public sealed class AudioLoopController : IDisposable
    {
        public const int DefaultLoopCount = 24;

        private readonly LoopSlot[] _loops;
        private readonly AudioPlaybackEngine _engine;
        private int _nextHandle = 1;
        private bool _disposed;
        private bool _paused;
        private int _activeLoopBudget;

        public AudioLoopController(AudioPlaybackEngine engine, int loopCount = DefaultLoopCount)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _loops = new LoopSlot[Math.Max(4, loopCount)];
            _activeLoopBudget = _loops.Length;
            for (int i = 0; i < _loops.Length; i++)
            {
                var child = new GameObject("AudioLoop_" + i.ToString("00"));
                child.transform.SetParent(engine.VoiceParent, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                var lowPass = child.AddComponent<AudioLowPassFilter>();
                lowPass.enabled = false;
                var occlusion = child.AddComponent<AudioOcclusionController>();
                occlusion.Configure(source, lowPass);
                _loops[i] = new LoopSlot(source, lowPass, occlusion);
            }
        }

        public int PooledLoopCount => _loops.Length;

        public int ActiveLoopBudget => _activeLoopBudget;

        public int ActiveLoopCount { get; private set; }

        public AudioLoopHandle StartLoop(in AudioLoopRequest request)
        {
            if (_disposed || string.IsNullOrEmpty(request.CueId))
            {
                return AudioLoopHandle.Invalid;
            }

            AudioCueLibrary.TryGet(request.CueId, out AudioCueDefinition definition);
            LoopSlot? slot = AcquireSlot(definition.Priority);
            if (slot == null)
            {
                return AudioLoopHandle.Invalid;
            }

            AudioClip clip = _engine.ClipCache.GetClip(definition.CreateRecipe(_engine.NextVariant(definition)));
            AudioBusId playbackBus = request.BusOverride ?? definition.Bus;
            int handle = _nextHandle++;
            if (_nextHandle == int.MaxValue)
            {
                _nextHandle = 1;
            }

            slot.Start(
                handle,
                clip,
                definition,
                playbackBus,
                request.Position,
                request.Spatial,
                request.VolumeScale,
                request.PitchScale,
                Math.Max(0.01f, request.FadeInSeconds),
                _engine.GetMixerGroup(playbackBus),
                _engine.GetPlaybackGain(playbackBus),
                AudioPlaybackEngine.IsComfortSensitive(playbackBus),
                _engine.ReducedIntensity);

            if (_paused)
            {
                slot.Source.Pause();
            }

            ActiveLoopCount++;
            return new AudioLoopHandle(handle);
        }

        public void StopLoop(AudioLoopHandle handle, float fadeOutSeconds)
        {
            if (!handle.IsValid)
            {
                return;
            }

            for (int i = 0; i < _loops.Length; i++)
            {
                if (_loops[i].Active && _loops[i].Handle == handle.Id)
                {
                    _loops[i].BeginStop(Math.Max(0.02f, fadeOutSeconds));
                    return;
                }
            }
        }

        public bool IsLoopActive(AudioLoopHandle handle)
        {
            return Find(handle) != null;
        }

        public bool IsLoopStopping(AudioLoopHandle handle)
        {
            LoopSlot? slot = Find(handle);
            return slot != null && slot.Stopping;
        }

        public void SetLoopParameters(AudioLoopHandle handle, float volumeScale, float pitchScale)
        {
            LoopSlot? slot = Find(handle);
            if (slot != null)
            {
                slot.ParameterVolume = AudioMath.Clamp(volumeScale, 0.0f, 1.5f);
                slot.ParameterPitch = AudioMath.Clamp(pitchScale, 0.25f, 3.0f);
            }
        }

        public void SetLoopPosition(AudioLoopHandle handle, Vector3 position)
        {
            LoopSlot? slot = Find(handle);
            if (slot != null)
            {
                slot.Source.transform.position = position;
            }
        }

        public void Tick(float unscaledDeltaSeconds)
        {
            int active = 0;
            for (int i = 0; i < _loops.Length; i++)
            {
                LoopSlot slot = _loops[i];
                if (!slot.Active)
                {
                    continue;
                }

                slot.Tick(unscaledDeltaSeconds, _engine.GetPlaybackGain(slot.Bus), _engine.ReducedIntensity);
                if (!slot.Active)
                {
                    continue;
                }

                active++;
            }

            ActiveLoopCount = active;
        }

        public void StopAll(float fadeOutSeconds)
        {
            for (int i = 0; i < _loops.Length; i++)
            {
                if (_loops[i].Active)
                {
                    _loops[i].BeginStop(Math.Max(0.01f, fadeOutSeconds));
                }
            }
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            for (int i = 0; i < _loops.Length; i++)
            {
                if (!_loops[i].Active)
                {
                    continue;
                }

                if (paused)
                {
                    _loops[i].Source.Pause();
                }
                else
                {
                    _loops[i].Source.UnPause();
                }
            }
        }

        public void SetListener(Transform listener)
        {
            for (int i = 0; i < _loops.Length; i++)
            {
                _loops[i].SetListener(listener);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            for (int i = 0; i < _loops.Length; i++)
            {
                _loops[i].Release();
            }

            ActiveLoopCount = 0;
        }

        private LoopSlot? Find(AudioLoopHandle handle)
        {
            if (!handle.IsValid)
            {
                return null;
            }

            for (int i = 0; i < _loops.Length; i++)
            {
                if (_loops[i].Active && _loops[i].Handle == handle.Id)
                {
                    return _loops[i];
                }
            }

            return null;
        }

        public void SetActiveLoopBudget(int loopBudget)
        {
            _activeLoopBudget = Mathf.Clamp(loopBudget, 4, _loops.Length);
            int excess = ActiveLoopCount - _activeLoopBudget;
            while (excess > 0)
            {
                LoopSlot? victim = null;
                for (int i = 0; i < _loops.Length; i++)
                {
                    LoopSlot candidate = _loops[i];
                    if (!candidate.Active || candidate.Stopping)
                    {
                        continue;
                    }

                    if (victim == null || candidate.Priority < victim.Priority || (candidate.Priority == victim.Priority && candidate.Handle < victim.Handle))
                    {
                        victim = candidate;
                    }
                }

                if (victim == null)
                {
                    break;
                }

                victim.BeginStop(0.12f);
                excess--;
            }
        }

        private LoopSlot? AcquireSlot(int newPriority)
        {
            if (ActiveLoopCount < _activeLoopBudget)
            {
                for (int i = 0; i < _loops.Length; i++)
                {
                    if (!_loops[i].Active)
                    {
                        return _loops[i];
                    }
                }
            }

            LoopSlot? victim = null;
            for (int i = 0; i < _loops.Length; i++)
            {
                LoopSlot candidate = _loops[i];
                if (!candidate.Active)
                {
                    continue;
                }

                if (victim == null || candidate.Priority < victim.Priority || (candidate.Priority == victim.Priority && candidate.Handle < victim.Handle))
                {
                    victim = candidate;
                }
            }

            if (victim != null && victim.Priority <= newPriority)
            {
                victim.Release();
                ActiveLoopCount = Math.Max(0, ActiveLoopCount - 1);
                return victim;
            }

            return null;
        }

        private sealed class LoopSlot
        {
            private readonly AudioOcclusionController _occlusion;
            private readonly AudioLowPassFilter _lowPass;
            private float _fade;
            private float _fadeTarget;
            private float _fadeRate;
            private bool _stopping;

            public LoopSlot(AudioSource source, AudioLowPassFilter lowPass, AudioOcclusionController occlusion)
            {
                Source = source;
                _lowPass = lowPass;
                _occlusion = occlusion;
            }

            public AudioSource Source { get; }

            public bool Active { get; private set; }

            public int Handle { get; private set; }

            public AudioBusId Bus { get; private set; }

            public float BaseVolume { get; private set; }

            public float BasePitch { get; private set; } = 1.0f;

            public float ParameterVolume { get; set; } = 1.0f;

            public float ParameterPitch { get; set; } = 1.0f;

            public bool ComfortSensitive { get; private set; }

            public int Priority { get; private set; }

            public bool Stopping => _stopping;

            public void Start(
                int handle,
                AudioClip clip,
                AudioCueDefinition definition,
                AudioBusId playbackBus,
                Vector3 position,
                bool spatial,
                float volumeScale,
                float pitchScale,
                float fadeInSeconds,
                UnityEngine.Audio.AudioMixerGroup? group,
                float playbackGain,
                bool comfortSensitive,
                bool reducedIntensity)
            {
                Handle = handle;
                Bus = playbackBus;
                BaseVolume = definition.Volume * volumeScale;
                BasePitch = definition.Pitch;
                Priority = definition.Priority;
                ParameterVolume = 1.0f;
                ParameterPitch = pitchScale;
                ComfortSensitive = comfortSensitive;
                Source.clip = clip;
                Source.outputAudioMixerGroup = group;
                Source.volume = 0.0f;
                Source.pitch = Mathf.Clamp(definition.Pitch * pitchScale, 0.25f, 3.0f);
                Source.priority = Mathf.Clamp(128 - definition.Priority, 0, 255);
                if (spatial)
                {
                    Source.transform.position = position;
                    Source.spatialBlend = definition.SpatialSettings.SpatialBlend;
                    Source.minDistance = definition.SpatialSettings.MinDistance;
                    Source.maxDistance = definition.SpatialSettings.MaxDistance;
                    Source.dopplerLevel = definition.SpatialSettings.DopplerLevel;
                    Source.rolloffMode = AudioRolloffMode.Logarithmic;
                    _occlusion.SetEnabled(true);
                }
                else
                {
                    Source.transform.localPosition = Vector3.zero;
                    Source.spatialBlend = 0.0f;
                    Source.dopplerLevel = 0.0f;
                    _occlusion.SetEnabled(false);
                }

                _fade = 0.0f;
                _fadeTarget = 1.0f;
                _fadeRate = 1.0f / Math.Max(0.01f, fadeInSeconds);
                _stopping = false;
                Active = true;
                Source.volume = 0.0f;
                Source.Play();
                Tick(0.0f, playbackGain, reducedIntensity);
            }

            public void BeginStop(float fadeOutSeconds)
            {
                if (!Active)
                {
                    return;
                }

                _stopping = true;
                _fadeTarget = 0.0f;
                _fadeRate = 1.0f / Math.Max(0.01f, fadeOutSeconds);
            }

            public void Tick(float deltaSeconds, float playbackGain, bool reducedIntensity)
            {
                if (!Active)
                {
                    return;
                }

                _fade = AudioMath.MoveTowards(_fade, _fadeTarget, _fadeRate * Math.Max(0.0f, deltaSeconds));
                _occlusion.TickOcclusion(deltaSeconds);
                float occlusionGain = _occlusion.OcclusionGain;
                float volume = BaseVolume * ParameterVolume * playbackGain * _fade * occlusionGain;
                Source.volume = AudioMath.Clamp(volume, 0.0f, 1.5f);
                Source.pitch = Mathf.Clamp(BasePitch * ParameterPitch, 0.25f, 3.0f);

                bool comfortFilter = reducedIntensity && ComfortSensitive;
                _lowPass.enabled = comfortFilter || _occlusion.IsOccluded;
                float cutoff = _occlusion.IsOccluded ? _occlusion.CurrentCutoff : 22000.0f;
                if (comfortFilter)
                {
                    cutoff = Math.Min(cutoff, 6200.0f);
                }

                _lowPass.cutoffFrequency = cutoff;

                if (_stopping && _fade <= 0.0001f)
                {
                    Release();
                }
            }

            public void SetListener(Transform listener)
            {
                _occlusion.SetListener(listener);
            }

            public void Release()
            {
                if (Source.isPlaying)
                {
                    Source.Stop();
                }

                Source.clip = null;
                Source.outputAudioMixerGroup = null;
                Source.volume = 0.0f;
                _lowPass.enabled = false;
                _occlusion.SetEnabled(false);
                Active = false;
                Handle = 0;
                Bus = AudioBusId.Master;
                BaseVolume = 0.0f;
                BasePitch = 1.0f;
                ParameterVolume = 1.0f;
                ParameterPitch = 1.0f;
                ComfortSensitive = false;
                Priority = 0;
                _fade = 0.0f;
                _fadeTarget = 0.0f;
                _stopping = false;
            }
        }
    }
}
