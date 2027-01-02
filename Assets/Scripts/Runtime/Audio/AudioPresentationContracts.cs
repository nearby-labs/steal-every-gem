#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using UnityEngine;

namespace StealEveryGem.Audio
{
    public readonly struct AudioLoopHandle : IEquatable<AudioLoopHandle>
    {
        public static readonly AudioLoopHandle Invalid = new AudioLoopHandle(0);

        public AudioLoopHandle(int id)
        {
            Id = id;
        }

        public int Id { get; }

        public bool IsValid => Id != 0;

        public bool Equals(AudioLoopHandle other)
        {
            return Id == other.Id;
        }

        public override bool Equals(object? obj)
        {
            return obj is AudioLoopHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Id;
        }
    }

    public readonly struct AudioLoopRequest
    {
        public AudioLoopRequest(string cueId, Vector3 position, bool spatial, float volumeScale, float pitchScale, float fadeInSeconds, AudioBusId? busOverride = null)
        {
            CueId = cueId ?? string.Empty;
            Position = position;
            Spatial = spatial;
            VolumeScale = volumeScale;
            PitchScale = pitchScale;
            FadeInSeconds = Math.Max(0.0f, fadeInSeconds);
            BusOverride = busOverride;
        }

        public string CueId { get; }

        public Vector3 Position { get; }

        public bool Spatial { get; }

        public float VolumeScale { get; }

        public float PitchScale { get; }

        public float FadeInSeconds { get; }

        /// <summary>Optional detailed bus override for local/remote tool routing; null uses the cue's authored bus.</summary>
        public AudioBusId? BusOverride { get; }

        public static AudioLoopRequest NonSpatial(string cueId, float volumeScale = 1.0f, float pitchScale = 1.0f, AudioBusId? busOverride = null)
        {
            return new AudioLoopRequest(cueId, Vector3.zero, false, volumeScale, pitchScale, 0.15f, busOverride);
        }
    }

    public readonly struct AudioCaptionRequestedEvent
    {
        public AudioCaptionRequestedEvent(string captionId, string text, Vector3 worldPosition, bool isWorldAnchored, float importance01)
        {
            CaptionId = captionId ?? string.Empty;
            Text = text ?? string.Empty;
            WorldPosition = worldPosition;
            IsWorldAnchored = isWorldAnchored;
            Importance01 = AudioMath.Clamp01(importance01);
        }

        public string CaptionId { get; }

        public string Text { get; }

        public Vector3 WorldPosition { get; }

        public bool IsWorldAnchored { get; }

        public float Importance01 { get; }
    }

    public readonly struct AudioDebugSnapshot
    {
        public AudioDebugSnapshot(
            int activeVoices,
            int activeLoops,
            int pooledVoices,
            int pooledLoops,
            long proceduralClipBytes,
            int missingCueCount,
            float musicGain,
            float ambienceGain,
            float estimatedGemsPerSecond,
            GemAudioAggregationMode aggregationMode,
            int activeVoiceBudget = 0,
            int activeLoopBudget = 0,
            bool performanceDegraded = false)
        {
            ActiveVoices = activeVoices;
            ActiveLoops = activeLoops;
            PooledVoices = pooledVoices;
            PooledLoops = pooledLoops;
            ProceduralClipBytes = proceduralClipBytes;
            MissingCueCount = missingCueCount;
            MusicGain = musicGain;
            AmbienceGain = ambienceGain;
            EstimatedGemsPerSecond = estimatedGemsPerSecond;
            AggregationMode = aggregationMode;
            ActiveVoiceBudget = activeVoiceBudget;
            ActiveLoopBudget = activeLoopBudget;
            PerformanceDegraded = performanceDegraded;
        }

        public int ActiveVoices { get; }

        public int ActiveLoops { get; }

        public int PooledVoices { get; }

        public int PooledLoops { get; }

        public long ProceduralClipBytes { get; }

        public int MissingCueCount { get; }

        public float MusicGain { get; }

        public float AmbienceGain { get; }

        public float EstimatedGemsPerSecond { get; }

        public GemAudioAggregationMode AggregationMode { get; }

        public int ActiveVoiceBudget { get; }

        public int ActiveLoopBudget { get; }

        public bool PerformanceDegraded { get; }
    }

    /// <summary>
    /// Presentation-owned audio surface. Simulation lanes should prefer typed event-bus contracts; world/player
    /// presentation adapters may use these hooks for loops, spatial anchors, and richer music context.
    /// </summary>
    public interface IAudioPresentationService
    {
        bool TryPlayCue(string cueId, Vector3 position, bool spatial, float volumeScale = 1.0f, float pitchScale = 1.0f, int priorityOffset = 0, float delaySeconds = 0.0f);

        /// <summary>Plays a cue through an explicit detailed bus, primarily for local-player versus remote-player tool routing.</summary>
        bool TryPlayCueOnBus(string cueId, AudioBusId busOverride, Vector3 position, bool spatial, float volumeScale = 1.0f, float pitchScale = 1.0f, int priorityOffset = 0, float delaySeconds = 0.0f);

        AudioLoopHandle StartLoop(in AudioLoopRequest request);

        void StopLoop(AudioLoopHandle handle, float fadeOutSeconds = 0.2f);

        void SetLoopParameters(AudioLoopHandle handle, float volumeScale, float pitchScale);

        void SetLoopPosition(AudioLoopHandle handle, Vector3 position);

        void RegisterMachineAnchor(MachineInstanceId machine, Transform anchor);

        void UnregisterMachineAnchor(MachineInstanceId machine);

        void SetMusicContext(in AdaptiveMusicContext context);

        void SetAmbienceContext(in AmbienceContext context);

        void PrepareMusicChamber(StealEveryGem.Data.ChamberId chamber);

        void SetListenerTransform(Transform listener);

        void SetPaused(bool paused);

        /// <summary>Temporarily halves the bounded voice/loop budgets and softens repetitive detail while frame cost is high.</summary>
        void SetPerformanceDegraded(bool degraded);

        void SetVolume(AudioVolumeChannel channel, float linearVolume);

        void SetMonoDownmixEnabled(bool enabled);

        void SetReducedAudioIntensity(bool enabled);

        void SetCaptionsEnabled(bool enabled);

        AudioSettingsSnapshot CaptureSettings();

        void ApplySettings(in AudioSettingsSnapshot settings);

        AudioDebugSnapshot CaptureDebugSnapshot();
    }
}
