#nullable enable

using System;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Bounded startup and runtime audio resource budget. The default preserves the full lane;
    /// software-rendered players use a smaller deterministic pool and reduced startup prewarming.
    /// </summary>
    public sealed class AudioRuntimeOptions
    {
        public AudioRuntimeOptions(
            int voiceCount = AudioPlaybackEngine.DefaultVoiceCount,
            int loopCount = AudioLoopController.DefaultLoopCount,
            bool enableAmbientOneShots = true,
            int prewarmVariantLimit = int.MaxValue,
            int minimumPrewarmPriority = 0)
        {
            VoiceCount = Math.Max(8, voiceCount);
            LoopCount = Math.Max(4, loopCount);
            EnableAmbientOneShots = enableAmbientOneShots;
            PrewarmVariantLimit = Math.Max(0, prewarmVariantLimit);
            MinimumPrewarmPriority = Math.Max(0, minimumPrewarmPriority);
        }

        public int VoiceCount { get; }

        public int LoopCount { get; }

        public bool EnableAmbientOneShots { get; }

        /// <summary>Maximum variants rendered at startup for each one-shot cue; zero disables catalog prewarming.</summary>
        public int PrewarmVariantLimit { get; }

        /// <summary>Startup prewarming skips cues below this priority, leaving them to bounded lazy rendering.</summary>
        public int MinimumPrewarmPriority { get; }

        public int DegradedVoiceBudget => Math.Max(8, VoiceCount / 2);

        public int DegradedLoopBudget => Math.Max(4, LoopCount / 2);

        public static AudioRuntimeOptions CreateDefault()
        {
            return new AudioRuntimeOptions();
        }

        public static AudioRuntimeOptions CreateSoftwareRenderer()
        {
            return new AudioRuntimeOptions(
                voiceCount: 32,
                loopCount: 16,
                enableAmbientOneShots: false,
                prewarmVariantLimit: 1,
                minimumPrewarmPriority: 55);
        }

        public static AudioRuntimeOptions CreateForCurrentDevice()
        {
            return IsSoftwareRenderer() ? CreateSoftwareRenderer() : CreateDefault();
        }

        public static bool IsSoftwareRenderer()
        {
            string deviceName = UnityEngine.SystemInfo.graphicsDeviceName ?? string.Empty;
            return deviceName.IndexOf("llvmpipe", System.StringComparison.OrdinalIgnoreCase) >= 0
                || deviceName.IndexOf("softpipe", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
