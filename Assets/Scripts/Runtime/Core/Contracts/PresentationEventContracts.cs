#nullable enable

using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Core.Contracts
{
    public enum AudioCueBus
    {
        Effects = 0,
        Music = 1,
        Ambience = 2,
        Ui = 3
    }

    /// <summary>
    /// Presentation-only audio request. Audio implementations subscribe; they never mutate simulation state.
    /// </summary>
    public readonly struct AudioCueRequestedEvent
    {
        public AudioCueRequestedEvent(string cueId, AudioCueBus bus, Vector3 position, bool isSpatial, float volume, float pitch, int priority)
        {
            CueId = cueId;
            Bus = bus;
            Position = position;
            IsSpatial = isSpatial;
            Volume = volume;
            Pitch = pitch;
            Priority = priority;
        }

        public string CueId { get; }

        public AudioCueBus Bus { get; }

        public Vector3 Position { get; }

        public bool IsSpatial { get; }

        public float Volume { get; }

        public float Pitch { get; }

        public int Priority { get; }

        public static AudioCueRequestedEvent NonSpatial(string cueId, AudioCueBus bus, float volume = 1.0f, float pitch = 1.0f)
        {
            return new AudioCueRequestedEvent(cueId, bus, Vector3.zero, false, volume, pitch, 0);
        }
    }

    public readonly struct VisualEffectRequestedEvent
    {
        public VisualEffectRequestedEvent(string effectId, Vector3 position, Vector3 normal, float scale, float intensity, Color32 tint, int deterministicSeed)
        {
            EffectId = effectId;
            Position = position;
            Normal = normal;
            Scale = scale;
            Intensity = intensity;
            Tint = tint;
            DeterministicSeed = deterministicSeed;
        }

        public string EffectId { get; }

        public Vector3 Position { get; }

        public Vector3 Normal { get; }

        public float Scale { get; }

        public float Intensity { get; }

        public Color32 Tint { get; }

        public int DeterministicSeed { get; }
    }

    public readonly struct GemCollectionStreamRequestedEvent
    {
        public GemCollectionStreamRequestedEvent(
            ChamberId chamber,
            ToolId tool,
            Vector3 sourcePosition,
            Vector3 destinationPosition,
            long gemCount,
            float durationSeconds,
            int deterministicSeed)
        {
            Chamber = chamber;
            Tool = tool;
            SourcePosition = sourcePosition;
            DestinationPosition = destinationPosition;
            GemCount = gemCount;
            DurationSeconds = durationSeconds;
            DeterministicSeed = deterministicSeed;
        }

        public ChamberId Chamber { get; }

        public ToolId Tool { get; }

        public Vector3 SourcePosition { get; }

        public Vector3 DestinationPosition { get; }

        public long GemCount { get; }

        public float DurationSeconds { get; }

        public int DeterministicSeed { get; }
    }

    public readonly struct CameraImpulseRequestedEvent
    {
        public CameraImpulseRequestedEvent(string impulseId, float strength, float durationSeconds)
        {
            ImpulseId = impulseId;
            Strength = strength;
            DurationSeconds = durationSeconds;
        }

        public string ImpulseId { get; }

        public float Strength { get; }

        public float DurationSeconds { get; }
    }

    public readonly struct FloatingTextRequestedEvent
    {
        public FloatingTextRequestedEvent(string text, Vector3 worldPosition, Color32 color, float scale)
        {
            Text = text;
            WorldPosition = worldPosition;
            Color = color;
            Scale = scale;
        }

        public string Text { get; }

        public Vector3 WorldPosition { get; }

        public Color32 Color { get; }

        public float Scale { get; }
    }
}
