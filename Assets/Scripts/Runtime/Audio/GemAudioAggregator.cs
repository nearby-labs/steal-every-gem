#nullable enable

using System;

namespace StealEveryGem.Audio
{
    public enum GemAudioAggregationMode
    {
        Silent = 0,
        Individual = 1,
        Cluster = 2,
        Stream = 3
    }

    public readonly struct GemAudioPlan
    {
        public GemAudioPlan(
            GemAudioAggregationMode mode,
            int voiceCount,
            float spacingSeconds,
            float gainScale,
            float brightness,
            float estimatedGemsPerSecond,
            float highFrequencyDamping01)
        {
            Mode = mode;
            VoiceCount = voiceCount;
            SpacingSeconds = spacingSeconds;
            GainScale = gainScale;
            Brightness = brightness;
            EstimatedGemsPerSecond = estimatedGemsPerSecond;
            HighFrequencyDamping01 = highFrequencyDamping01;
        }

        public GemAudioAggregationMode Mode { get; }

        public int VoiceCount { get; }

        public float SpacingSeconds { get; }

        public float GainScale { get; }

        public float Brightness { get; }

        public float EstimatedGemsPerSecond { get; }

        public float HighFrequencyDamping01 { get; }

        public static GemAudioPlan Silent => new GemAudioPlan(GemAudioAggregationMode.Silent, 0, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f);
    }

    /// <summary>
    /// Converts exact collection counts into bounded individual/cluster/stream audio plans. It deliberately caps voices
    /// before they scale with gem count, and darkens compressed high-rate cascades to reduce fatigue.
    /// </summary>
    public sealed class GemAudioAggregator
    {
        private double _lastEventTime = -1.0;
        private float _smoothedGemsPerSecond;

        public bool ReducedIntensity { get; private set; }

        public float SmoothedGemsPerSecond => _smoothedGemsPerSecond;

        public void SetReducedIntensity(bool reducedIntensity)
        {
            ReducedIntensity = reducedIntensity;
        }

        public void Reset()
        {
            _lastEventTime = -1.0;
            _smoothedGemsPerSecond = 0.0f;
        }

        /// <summary>Decays the rate estimate while no new collection events arrive; presentation-only and allocation-free.</summary>
        public void Tick(float deltaSeconds)
        {
            if (_smoothedGemsPerSecond <= 0.0f)
            {
                return;
            }

            float decay = (float)Math.Exp(-Math.Max(0.0f, deltaSeconds) * 0.9f);
            _smoothedGemsPerSecond *= decay;
            if (_smoothedGemsPerSecond < 0.01f)
            {
                _smoothedGemsPerSecond = 0.0f;
            }
        }

        public GemAudioPlan PlanCollection(long gemCount, float durationSeconds, int toolTier, double nowSeconds)
        {
            if (gemCount <= 0)
            {
                return GemAudioPlan.Silent;
            }

            double duration = durationSeconds > 0.0001f ? durationSeconds : 0.0;
            double instantaneousRate;
            if (duration > 0.0)
            {
                instantaneousRate = gemCount / duration;
            }
            else if (_lastEventTime >= 0.0 && nowSeconds > _lastEventTime)
            {
                instantaneousRate = gemCount / Math.Max(0.05, nowSeconds - _lastEventTime);
            }
            else
            {
                instantaneousRate = gemCount;
            }

            _lastEventTime = nowSeconds;
            float rate = (float)Math.Min(1000000.0, Math.Max(0.0, instantaneousRate));
            float smoothing = rate > _smoothedGemsPerSecond ? 0.65f : 0.18f;
            _smoothedGemsPerSecond = AudioMath.Lerp(_smoothedGemsPerSecond, rate, smoothing);

            float effectiveRate = Math.Max(rate, _smoothedGemsPerSecond * 0.55f);
            float individualLimit = ReducedIntensity ? 7.0f : 12.0f;
            float clusterLimit = ReducedIntensity ? 24.0f : 40.0f;
            int maxIndividualVoices = ReducedIntensity ? 2 : 4;
            float tier01 = AudioMath.Clamp01(toolTier / 8.0f);
            float compression = 1.0f / (float)Math.Sqrt(1.0 + effectiveRate / 140.0);
            float damping = AudioMath.Clamp01(effectiveRate / 160.0f);
            float brightness = AudioMath.Clamp01(0.62f + tier01 * 0.2f - damping * 0.28f);

            if (effectiveRate <= individualLimit && gemCount <= maxIndividualVoices * 2)
            {
                int voices = (int)Math.Min((long)maxIndividualVoices, gemCount);
                return new GemAudioPlan(
                    GemAudioAggregationMode.Individual,
                    voices,
                    ReducedIntensity ? 0.07f : 0.045f,
                    compression,
                    brightness,
                    effectiveRate,
                    damping);
            }

            if (effectiveRate <= clusterLimit || gemCount <= 80)
            {
                int voices = gemCount > 30 && !ReducedIntensity ? 2 : 1;
                return new GemAudioPlan(
                    GemAudioAggregationMode.Cluster,
                    voices,
                    0.09f,
                    compression * 0.95f,
                    brightness,
                    effectiveRate,
                    damping);
            }

            return new GemAudioPlan(
                GemAudioAggregationMode.Stream,
                1,
                0.0f,
                compression,
                brightness,
                effectiveRate,
                damping);
        }
    }
}
