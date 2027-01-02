#nullable enable

using System;

namespace StealEveryGem.Audio
{
    public enum ProceduralSoundKind
    {
        GemClink = 0,
        GemCascade = 1,
        GemStreamLoop = 2,
        ToolOneShot = 3,
        ToolLoop = 4,
        MachineOneShot = 5,
        MachineLoop = 6,
        UiCue = 7,
        Stinger = 8,
        AmbienceLoop = 9,
        MusicStem = 10,
        RareGem = 11,
        GeodeCrack = 12
    }

    /// <summary>
    /// Deterministic input to the procedural renderer. CacheKey must include every semantic field that can affect output.
    /// </summary>
    public readonly struct ProceduralSoundRecipe : IEquatable<ProceduralSoundRecipe>
    {
        public ProceduralSoundRecipe(
            string cacheKey,
            ProceduralSoundKind kind,
            int seed,
            float durationSeconds,
            int sampleRate,
            int channels,
            float baseFrequency,
            float brightness,
            float intensity,
            float density,
            int subtype,
            bool seamlessLoop,
            int variant = 0)
        {
            if (string.IsNullOrWhiteSpace(cacheKey))
            {
                throw new ArgumentException("A procedural audio cache key is required.", nameof(cacheKey));
            }

            if (!AudioMath.IsFinite(durationSeconds) || durationSeconds <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), "Duration must be finite and positive.");
            }

            if (sampleRate < 8000 || sampleRate > 96000)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleRate), "Sample rate must be in a realtime-audio range.");
            }

            if (channels < 1 || channels > 2)
            {
                throw new ArgumentOutOfRangeException(nameof(channels), "Procedural clips are mono or stereo.");
            }

            CacheKey = cacheKey;
            Kind = kind;
            Seed = seed;
            DurationSeconds = durationSeconds;
            SampleRate = sampleRate;
            Channels = channels;
            BaseFrequency = Math.Max(1.0f, baseFrequency);
            Brightness = AudioMath.Clamp01(brightness);
            Intensity = AudioMath.Clamp01(intensity);
            Density = Math.Max(0.0f, density);
            Subtype = subtype;
            SeamlessLoop = seamlessLoop;
            Variant = Math.Max(0, variant);
        }

        public string CacheKey { get; }

        public ProceduralSoundKind Kind { get; }

        public int Seed { get; }

        public float DurationSeconds { get; }

        public int SampleRate { get; }

        public int Channels { get; }

        public float BaseFrequency { get; }

        public float Brightness { get; }

        public float Intensity { get; }

        public float Density { get; }

        /// <summary>Kind-specific discriminator: gem ordinal, tool tier, machine kind, UI cue, ambience zone, or music layer.</summary>
        public int Subtype { get; }

        public bool SeamlessLoop { get; }

        /// <summary>Recipe variation index. For music stems this is the chamber arrangement index.</summary>
        public int Variant { get; }

        public bool Equals(ProceduralSoundRecipe other)
        {
            return CacheKey == other.CacheKey &&
                   Kind == other.Kind &&
                   Seed == other.Seed &&
                   DurationSeconds.Equals(other.DurationSeconds) &&
                   SampleRate == other.SampleRate &&
                   Channels == other.Channels &&
                   BaseFrequency.Equals(other.BaseFrequency) &&
                   Brightness.Equals(other.Brightness) &&
                   Intensity.Equals(other.Intensity) &&
                   Density.Equals(other.Density) &&
                   Subtype == other.Subtype &&
                   SeamlessLoop == other.SeamlessLoop &&
                   Variant == other.Variant;
        }

        public override bool Equals(object? obj)
        {
            return obj is ProceduralSoundRecipe other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = CacheKey.GetHashCode();
                hash = (hash * 397) ^ (int)Kind;
                hash = (hash * 397) ^ Seed;
                hash = (hash * 397) ^ DurationSeconds.GetHashCode();
                hash = (hash * 397) ^ SampleRate;
                hash = (hash * 397) ^ Channels;
                hash = (hash * 397) ^ BaseFrequency.GetHashCode();
                hash = (hash * 397) ^ Brightness.GetHashCode();
                hash = (hash * 397) ^ Intensity.GetHashCode();
                hash = (hash * 397) ^ Density.GetHashCode();
                hash = (hash * 397) ^ Subtype;
                hash = (hash * 397) ^ SeamlessLoop.GetHashCode();
                hash = (hash * 397) ^ Variant;
                return hash;
            }
        }
    }
}
