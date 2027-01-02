#nullable enable

using System;
using StealEveryGem.Core.Random;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Immutable cue tuning and procedural-generation recipe template. Variants differ by deterministic seed;
    /// playback additionally applies controlled pitch/volume variation.
    /// </summary>
    public sealed class AudioCueDefinition
    {
        private readonly ProceduralSoundRecipe[] _recipes;

        public AudioCueDefinition(
            string cueId,
            AudioBusId bus,
            ProceduralSoundKind kind,
            int subtype,
            float baseFrequency,
            float durationSeconds,
            float brightness,
            float intensity,
            float density,
            bool stereo,
            bool seamlessLoop,
            int variantCount,
            float volume,
            float pitch,
            float pitchVariationCents,
            float volumeVariationDb,
            float cooldownSeconds,
            int maxInstances,
            int priority,
            AudioSpatialSettings spatialSettings,
            string captionText = "")
        {
            if (string.IsNullOrWhiteSpace(cueId))
            {
                throw new ArgumentException("Cue id is required.", nameof(cueId));
            }

            if (variantCount < 1 || variantCount > 8)
            {
                throw new ArgumentOutOfRangeException(nameof(variantCount), "Cue variants must be in the range 1..8.");
            }

            if (maxInstances < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxInstances));
            }

            CueId = cueId;
            Bus = bus;
            Kind = kind;
            Subtype = subtype;
            BaseFrequency = baseFrequency;
            DurationSeconds = durationSeconds;
            Brightness = AudioMath.Clamp01(brightness);
            Intensity = AudioMath.Clamp01(intensity);
            Density = Math.Max(0.0f, density);
            Stereo = stereo;
            SeamlessLoop = seamlessLoop;
            VariantCount = variantCount;
            Volume = AudioMath.Clamp(volume, 0.0f, 1.5f);
            Pitch = AudioMath.Clamp(pitch, 0.25f, 4.0f);
            PitchVariationCents = Math.Max(0.0f, pitchVariationCents);
            VolumeVariationDb = Math.Max(0.0f, volumeVariationDb);
            CooldownSeconds = Math.Max(0.0f, cooldownSeconds);
            MaxInstances = maxInstances;
            Priority = priority;
            SpatialSettings = spatialSettings;
            CaptionText = captionText ?? string.Empty;
            StableSeed = unchecked((int)(ComputeStableSeed(cueId) & 0x7fffffff));
            _recipes = new ProceduralSoundRecipe[VariantCount];
            for (int i = 0; i < _recipes.Length; i++)
            {
                _recipes[i] = CreateRecipeCore(i);
            }
        }

        public string CueId { get; }

        public AudioBusId Bus { get; }

        public ProceduralSoundKind Kind { get; }

        public int Subtype { get; }

        public float BaseFrequency { get; }

        public float DurationSeconds { get; }

        public float Brightness { get; }

        public float Intensity { get; }

        public float Density { get; }

        public bool Stereo { get; }

        public bool SeamlessLoop { get; }

        public bool IsLoop => SeamlessLoop;

        public int VariantCount { get; }

        public float Volume { get; }

        public float Pitch { get; }

        public float PitchVariationCents { get; }

        public float VolumeVariationDb { get; }

        public float CooldownSeconds { get; }

        public int MaxInstances { get; }

        public int Priority { get; }

        public AudioSpatialSettings SpatialSettings { get; }

        public string CaptionText { get; }

        public int StableSeed { get; }

        public int Index { get; internal set; } = -1;

        public bool HasCaption => CaptionText.Length > 0;

        private static ulong ComputeStableSeed(string text)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 1099511628211UL;
                }

                return DeterministicRandomUtility.Mix64(hash);
            }
        }

        private static int GetRecipeSampleRate(ProceduralSoundKind kind)
        {
            switch (kind)
            {
                case ProceduralSoundKind.MusicStem:
                case ProceduralSoundKind.AmbienceLoop:
                case ProceduralSoundKind.MachineLoop:
                case ProceduralSoundKind.ToolLoop:
                    return 32000;
                default:
                    return ProceduralSoundRenderer.DefaultSampleRate;
            }
        }

        public ProceduralSoundRecipe CreateRecipe(int variant)
        {
            if ((uint)variant >= (uint)VariantCount)
            {
                throw new ArgumentOutOfRangeException(nameof(variant));
            }

            return _recipes[variant];
        }

        private ProceduralSoundRecipe CreateRecipeCore(int variant)
        {
            string key = CueId + "#v" + variant;
            int seed = unchecked(StableSeed + variant * 7919);
            return new ProceduralSoundRecipe(
                key,
                Kind,
                seed,
                DurationSeconds,
                GetRecipeSampleRate(Kind),
                Stereo ? 2 : 1,
                BaseFrequency,
                Brightness,
                Intensity,
                Density,
                Subtype,
                SeamlessLoop,
                variant);
        }
    }
}
