#nullable enable

using System;
using StealEveryGem.Core.Random;
using UnityEngine;
using UnityEngine.Audio;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Fixed-size voice pool, mixer router, repetition controller, and dynamic-gain fallback.
    /// No managed allocation occurs when playing ordinary cues after startup.
    /// </summary>
    public sealed class AudioPlaybackEngine : IDisposable
    {
        public const int DefaultVoiceCount = 48;
        public const int ReservedPriorityVoiceCount = 6;

        private readonly PooledVoice[] _voices;
        private readonly AudioMixerGroup?[] _groups = new AudioMixerGroup?[AudioBusHierarchy.BusCount];
        private readonly AudioVariantSelector[] _variantSelectors;
        private readonly int[] _activeInstancesPerCue;
        private readonly double[] _lastPlayDspPerCue;
        private readonly ProceduralAudioClipCache _clipCache;
        private readonly AudioBusMatrix _busMatrix;
        private readonly IRandomSource _random;
        private readonly Transform _voiceParent;
        private AudioMixer? _mixer;
        private bool _disposed;
        private bool _reducedIntensity;
        private bool _paused;
        private int _activeVoiceBudget;

        public AudioPlaybackEngine(Transform voiceParent, ProceduralAudioClipCache clipCache, AudioBusMatrix busMatrix, IRandomSource random, int voiceCount = DefaultVoiceCount)
        {
            _voiceParent = voiceParent != null ? voiceParent : throw new ArgumentNullException(nameof(voiceParent));
            _clipCache = clipCache ?? throw new ArgumentNullException(nameof(clipCache));
            _busMatrix = busMatrix ?? throw new ArgumentNullException(nameof(busMatrix));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _voices = new PooledVoice[Math.Max(8, voiceCount)];
            _activeVoiceBudget = _voices.Length;
            int cueCount = AudioCueLibrary.Count;
            _variantSelectors = new AudioVariantSelector[cueCount];
            _activeInstancesPerCue = new int[cueCount];
            _lastPlayDspPerCue = new double[cueCount];
            for (int i = 0; i < cueCount; i++)
            {
                _variantSelectors[i] = new AudioVariantSelector();
                _variantSelectors[i].Reset(AudioCueLibrary.All[i].VariantCount);
                _lastPlayDspPerCue[i] = -1000.0;
            }

            ConfigureDefaultTrims();
            LoadMixer();
            CreateVoices();
        }

        public int PooledVoiceCount => _voices.Length;

        public int ActiveVoiceBudget => _activeVoiceBudget;

        public int ActiveVoiceCount { get; private set; }

        public int MissingCueCount { get; private set; }

        public bool ReducedIntensity => _reducedIntensity;

        public bool HasMixer => _mixer != null;

        internal ProceduralAudioClipCache ClipCache => _clipCache;

        internal Transform VoiceParent => _voiceParent;

        private void CreateVoices()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                var child = new GameObject("AudioVoice_" + i.ToString("00"));
                child.transform.SetParent(_voiceParent, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0.0f;
                source.dopplerLevel = 0.0f;
                var lowPass = child.AddComponent<AudioLowPassFilter>();
                lowPass.enabled = false;
                lowPass.cutoffFrequency = 22000.0f;
                _voices[i] = new PooledVoice(source, lowPass);
            }
        }

        private void LoadMixer()
        {
            _mixer = Resources.Load<AudioMixer>(AudioResourcePaths.MixerResourcePath);
            if (_mixer == null)
            {
                return;
            }

            bool complete = true;
            for (int i = 0; i < AudioBusHierarchy.BusCount; i++)
            {
                AudioBusId bus = (AudioBusId)i;
                AudioMixerGroup[] matches = _mixer.FindMatchingGroups(AudioBusHierarchy.GetMixerPath(bus));
                if (matches.Length > 0)
                {
                    _groups[i] = matches[0];
                }
                else
                {
                    complete = false;
                }
            }

            if (!complete || !HasRequiredExposedParameters(_mixer))
            {
                // A partial mixer would silently discard user channel gains for unrouted buses or unexposed
                // parameters. Prefer the exact deterministic matrix fallback; central integration can regenerate it.
                Array.Clear(_groups, 0, _groups.Length);
                _mixer = null;
            }
        }

        private static bool HasRequiredExposedParameters(AudioMixer mixer)
        {
            return mixer.GetFloat(AudioMixerParameterNames.MasterVolume, out _) &&
                   mixer.GetFloat(AudioMixerParameterNames.MusicVolume, out _) &&
                   mixer.GetFloat(AudioMixerParameterNames.AmbienceVolume, out _) &&
                   mixer.GetFloat(AudioMixerParameterNames.GameplayVolume, out _) &&
                   mixer.GetFloat(AudioMixerParameterNames.UiVolume, out _) &&
                   mixer.GetFloat(AudioMixerParameterNames.StingersVolume, out _) &&
                   mixer.GetFloat(AudioMixerParameterNames.MachinesVolume, out _) &&
                   mixer.GetFloat(AudioMixerParameterNames.DronesVolume, out _);
        }

        private void ConfigureDefaultTrims()
        {
            _busMatrix.SetTrimGain(AudioBusId.Music, AudioMath.DecibelsToLinear(-9.0f));
            _busMatrix.SetTrimGain(AudioBusId.Ambience, AudioMath.DecibelsToLinear(-14.0f));
            _busMatrix.SetTrimGain(AudioBusId.Gems, AudioMath.DecibelsToLinear(-3.5f));
            _busMatrix.SetTrimGain(AudioBusId.ToolsPlayer, AudioMath.DecibelsToLinear(-4.0f));
            _busMatrix.SetTrimGain(AudioBusId.ToolsCoop, AudioMath.DecibelsToLinear(-7.0f));
            _busMatrix.SetTrimGain(AudioBusId.Machines, AudioMath.DecibelsToLinear(-6.0f));
            _busMatrix.SetTrimGain(AudioBusId.Drones, AudioMath.DecibelsToLinear(-7.5f));
            _busMatrix.SetTrimGain(AudioBusId.Ui, AudioMath.DecibelsToLinear(-3.0f));
            _busMatrix.SetTrimGain(AudioBusId.Stingers, AudioMath.DecibelsToLinear(-2.0f));
        }

        public bool Play(string cueId, Vector3 position, bool spatial, float volumeScale, float pitchScale, int priorityOffset, float delaySeconds, AudioBusId? busOverride = null)
        {
            if (_disposed || string.IsNullOrEmpty(cueId))
            {
                return false;
            }

            bool known = AudioCueLibrary.TryGet(cueId, out AudioCueDefinition definition);
            if (!known)
            {
                MissingCueCount++;
            }

            int cueIndex = definition.Index;
            double now = AudioSettings.dspTime;
            if (definition.CooldownSeconds > 0.0f && now - _lastPlayDspPerCue[cueIndex] < definition.CooldownSeconds)
            {
                return false;
            }

            if (_activeInstancesPerCue[cueIndex] >= definition.MaxInstances)
            {
                return false;
            }

            int priority = Mathf.Clamp(128 - definition.Priority - priorityOffset, 0, 255);
            PooledVoice? voice = AcquireVoice(priority);
            if (voice == null)
            {
                return false;
            }

            int variant = _variantSelectors[cueIndex].Next(_random);
            AudioClip clip = _clipCache.GetClip(definition.CreateRecipe(variant));
            float randomVolume = AudioMath.DecibelsToLinear(((float)_random.NextDouble() * 2.0f - 1.0f) * definition.VolumeVariationDb);
            float randomPitch = AudioMath.CentsToPitch(((float)_random.NextDouble() * 2.0f - 1.0f) * definition.PitchVariationCents);
            AudioBusId playbackBus = busOverride ?? definition.Bus;
            float gain = definition.Volume * volumeScale * randomVolume * GetPlaybackGain(playbackBus);
            float pitch = definition.Pitch * pitchScale * randomPitch;

            voice.StartPlayback(
                clip,
                definition,
                cueIndex,
                position,
                spatial,
                gain,
                pitch,
                priority,
                Math.Max(0.0f, delaySeconds),
                GetMixerGroup(playbackBus),
                IsComfortSensitive(playbackBus),
                _reducedIntensity && IsComfortSensitive(playbackBus));

            if (_paused)
            {
                voice.Pause();
            }

            _activeInstancesPerCue[cueIndex]++;
            _lastPlayDspPerCue[cueIndex] = now;
            ActiveVoiceCount++;
            return true;
        }

        public void Tick()
        {
            double now = AudioSettings.dspTime;
            int active = 0;
            for (int i = 0; i < _voices.Length; i++)
            {
                PooledVoice voice = _voices[i];
                if (!voice.Active)
                {
                    continue;
                }

                if (voice.IsFinished(now))
                {
                    if (voice.CueIndex >= 0)
                    {
                        _activeInstancesPerCue[voice.CueIndex] = Math.Max(0, _activeInstancesPerCue[voice.CueIndex] - 1);
                    }

                    voice.Release();
                    continue;
                }

                active++;
            }

            ActiveVoiceCount = active;
        }

        public void StopAll(float immediate = 0.0f)
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                if (!_voices[i].Active)
                {
                    continue;
                }

                if (_voices[i].CueIndex >= 0)
                {
                    _activeInstancesPerCue[_voices[i].CueIndex] = 0;
                }

                _voices[i].Release();
            }

            ActiveVoiceCount = 0;
        }

        public void ApplySettings(in AudioSettingsSnapshot settings)
        {
            SetChannel(AudioVolumeChannel.Master, settings.MasterVolume);
            SetChannel(AudioVolumeChannel.Music, settings.MusicVolume);
            SetChannel(AudioVolumeChannel.Ambience, settings.AmbienceVolume);
            SetChannel(AudioVolumeChannel.Effects, settings.EffectsVolume);
            SetChannel(AudioVolumeChannel.Ui, settings.UiVolume);
            SetChannel(AudioVolumeChannel.Machinery, settings.MachineryVolume);
            SetChannel(AudioVolumeChannel.Drones, settings.DroneVolume);
        }

        public void SetChannel(AudioVolumeChannel channel, float linearVolume)
        {
            linearVolume = AudioMath.Clamp01(linearVolume);
            switch (channel)
            {
                case AudioVolumeChannel.Master:
                    _busMatrix.SetUserGain(AudioBusId.Master, linearVolume);
                    SetMixerParameter(AudioMixerParameterNames.MasterVolume, linearVolume);
                    break;
                case AudioVolumeChannel.Music:
                    _busMatrix.SetUserGain(AudioBusId.Music, linearVolume);
                    SetMixerParameter(AudioMixerParameterNames.MusicVolume, linearVolume);
                    break;
                case AudioVolumeChannel.Ambience:
                    _busMatrix.SetUserGain(AudioBusId.Ambience, linearVolume);
                    SetMixerParameter(AudioMixerParameterNames.AmbienceVolume, linearVolume);
                    break;
                case AudioVolumeChannel.Effects:
                    _busMatrix.SetUserGain(AudioBusId.Gameplay, linearVolume);
                    SetMixerParameter(AudioMixerParameterNames.GameplayVolume, linearVolume);
                    break;
                case AudioVolumeChannel.Ui:
                    _busMatrix.SetUserGain(AudioBusId.Ui, linearVolume);
                    _busMatrix.SetUserGain(AudioBusId.Stingers, linearVolume);
                    SetMixerParameter(AudioMixerParameterNames.UiVolume, linearVolume);
                    SetMixerParameter(AudioMixerParameterNames.StingersVolume, linearVolume);
                    break;
                case AudioVolumeChannel.Machinery:
                    _busMatrix.SetUserGain(AudioBusId.Machines, linearVolume);
                    SetMixerParameter(AudioMixerParameterNames.MachinesVolume, linearVolume);
                    break;
                case AudioVolumeChannel.Drones:
                    _busMatrix.SetUserGain(AudioBusId.Drones, linearVolume);
                    SetMixerParameter(AudioMixerParameterNames.DronesVolume, linearVolume);
                    break;
            }
        }

        public void SetReducedIntensity(bool reducedIntensity)
        {
            _reducedIntensity = reducedIntensity;
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i].SetComfortFilter(reducedIntensity && _voices[i].ComfortSensitive);
            }
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (!_voices[i].Active)
                {
                    continue;
                }

                if (paused)
                {
                    _voices[i].Pause();
                }
                else
                {
                    _voices[i].Unpause();
                }
            }
        }

        internal int NextVariant(AudioCueDefinition definition)
        {
            return _variantSelectors[definition.Index].Next(_random);
        }

        internal float GetPlaybackGain(AudioBusId bus)
        {
            bool mixerHandlesUserGain = _mixer != null;
            return _busMatrix.GetEffectiveGain(bus, !mixerHandlesUserGain, true);
        }

        internal AudioMixerGroup? GetMixerGroup(AudioBusId bus)
        {
            return _groups[(int)bus];
        }

        internal static bool IsComfortSensitive(AudioBusId bus)
        {
            return bus == AudioBusId.Gems || bus == AudioBusId.ToolsPlayer || bus == AudioBusId.ToolsCoop || bus == AudioBusId.Machines || bus == AudioBusId.Drones;
        }

        private void SetMixerParameter(string parameterName, float linearVolume)
        {
            if (_mixer != null)
            {
                _mixer.SetFloat(parameterName, AudioMath.LinearToDecibels(linearVolume));
            }
        }

        public void SetActiveVoiceBudget(int voiceBudget)
        {
            _activeVoiceBudget = Mathf.Clamp(voiceBudget, 8, _voices.Length);
        }

        private PooledVoice? AcquireVoice(int priority)
        {
            int firstFree = -1;
            int firstReservedFree = -1;
            int stealIndex = -1;
            int worstPriority = -1;
            double oldestStart = double.MaxValue;
            int reservedCount = Math.Min(ReservedPriorityVoiceCount, Math.Max(2, _activeVoiceBudget / 4));
            int unrestrictedCount = Math.Max(1, _activeVoiceBudget - reservedCount);

            for (int i = 0; i < _activeVoiceBudget; i++)
            {
                PooledVoice voice = _voices[i];
                if (!voice.Active)
                {
                    if (i < unrestrictedCount && firstFree < 0)
                    {
                        firstFree = i;
                    }
                    else if (firstReservedFree < 0)
                    {
                        firstReservedFree = i;
                    }

                    continue;
                }

                if (voice.Priority > worstPriority || (voice.Priority == worstPriority && voice.StartedAtDsp < oldestStart))
                {
                    worstPriority = voice.Priority;
                    oldestStart = voice.StartedAtDsp;
                    stealIndex = i;
                }
            }

            if (firstFree >= 0)
            {
                return _voices[firstFree];
            }

            if (priority <= 100 && firstReservedFree >= 0)
            {
                return _voices[firstReservedFree];
            }

            if (stealIndex >= 0 && priority <= worstPriority)
            {
                PooledVoice victim = _voices[stealIndex];
                if (victim.CueIndex >= 0)
                {
                    _activeInstancesPerCue[victim.CueIndex] = Math.Max(0, _activeInstancesPerCue[victim.CueIndex] - 1);
                }

                victim.Release();
                ActiveVoiceCount = Math.Max(0, ActiveVoiceCount - 1);
                return victim;
            }

            return null;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopAll();
        }

        private sealed class PooledVoice
        {
            private readonly AudioSource _source;
            private readonly AudioLowPassFilter _lowPass;
            private double _endsAtDsp;
            private double _pauseStartedDsp = -1.0;

            public PooledVoice(AudioSource source, AudioLowPassFilter lowPass)
            {
                _source = source;
                _lowPass = lowPass;
            }

            public bool Active { get; private set; }

            public int CueIndex { get; private set; } = -1;

            public int Priority { get; private set; }

            public double StartedAtDsp { get; private set; }

            public bool ComfortSensitive { get; private set; }

            public void StartPlayback(
                AudioClip clip,
                AudioCueDefinition definition,
                int cueIndex,
                Vector3 position,
                bool spatial,
                float volume,
                float pitch,
                int priority,
                float delaySeconds,
                AudioMixerGroup? outputGroup,
                bool comfortSensitive,
                bool comfortFilterActive)
            {
                CueIndex = cueIndex;
                Priority = priority;
                ComfortSensitive = comfortSensitive;
                StartedAtDsp = AudioSettings.dspTime;
                _source.clip = clip;
                _source.outputAudioMixerGroup = outputGroup;
                _source.volume = AudioMath.Clamp(volume, 0.0f, 1.5f);
                _source.pitch = Mathf.Clamp(pitch, 0.25f, 3.0f);
                _source.priority = priority;
                _source.panStereo = 0.0f;
                if (spatial)
                {
                    _source.transform.position = position;
                    _source.spatialBlend = definition.SpatialSettings.SpatialBlend;
                    _source.minDistance = definition.SpatialSettings.MinDistance;
                    _source.maxDistance = definition.SpatialSettings.MaxDistance;
                    _source.dopplerLevel = definition.SpatialSettings.DopplerLevel;
                    _source.rolloffMode = AudioRolloffMode.Logarithmic;
                }
                else
                {
                    _source.transform.localPosition = Vector3.zero;
                    _source.spatialBlend = 0.0f;
                    _source.dopplerLevel = 0.0f;
                }

                SetComfortFilter(comfortFilterActive);
                Active = true;
                double effectiveDelay = Math.Max(0.0f, delaySeconds);
                if (effectiveDelay > 0.0001)
                {
                    _source.PlayDelayed((float)effectiveDelay);
                }
                else
                {
                    _source.Play();
                }

                _endsAtDsp = StartedAtDsp + effectiveDelay + clip.length / Math.Max(0.25f, Mathf.Abs(_source.pitch)) + 0.08;
            }

            public bool IsFinished(double now)
            {
                return !Active || (_pauseStartedDsp < 0.0 && now >= _endsAtDsp);
            }

            public void SetComfortFilter(bool enabled)
            {
                _lowPass.enabled = enabled;
                _lowPass.cutoffFrequency = enabled ? 6800.0f : 22000.0f;
            }

            public void Pause()
            {
                if (Active && _pauseStartedDsp < 0.0)
                {
                    _pauseStartedDsp = AudioSettings.dspTime;
                    _source.Pause();
                }
            }

            public void Unpause()
            {
                if (!Active)
                {
                    return;
                }

                if (_pauseStartedDsp >= 0.0)
                {
                    _endsAtDsp += Math.Max(0.0, AudioSettings.dspTime - _pauseStartedDsp);
                    _pauseStartedDsp = -1.0;
                }

                _source.UnPause();
            }

            public void Release()
            {
                if (_source.isPlaying)
                {
                    _source.Stop();
                }

                _source.clip = null;
                _source.outputAudioMixerGroup = null;
                _lowPass.enabled = false;
                Active = false;
                CueIndex = -1;
                Priority = 128;
                StartedAtDsp = 0.0;
                _endsAtDsp = 0.0;
                _pauseStartedDsp = -1.0;
                ComfortSensitive = false;
            }
        }
    }
}
