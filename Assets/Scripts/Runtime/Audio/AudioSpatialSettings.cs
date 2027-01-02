#nullable enable

using System;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Unity-spatialization tuning carried by cue definitions. Values are applied only when a request is spatial.
    /// </summary>
    public readonly struct AudioSpatialSettings
    {
        public AudioSpatialSettings(float spatialBlend, float minDistance, float maxDistance, float dopplerLevel)
        {
            if (!AudioMath.IsFinite(spatialBlend) || !AudioMath.IsFinite(minDistance) || !AudioMath.IsFinite(maxDistance) || !AudioMath.IsFinite(dopplerLevel))
            {
                throw new ArgumentOutOfRangeException(nameof(spatialBlend), "Spatial settings must be finite.");
            }

            if (minDistance < 0.0f || maxDistance < minDistance)
            {
                throw new ArgumentOutOfRangeException(nameof(minDistance), "Spatial distances must be non-negative and ordered.");
            }

            SpatialBlend = AudioMath.Clamp01(spatialBlend);
            MinDistance = minDistance;
            MaxDistance = maxDistance;
            DopplerLevel = AudioMath.Clamp(dopplerLevel, 0.0f, 1.0f);
        }

        public float SpatialBlend { get; }

        public float MinDistance { get; }

        public float MaxDistance { get; }

        public float DopplerLevel { get; }

        public static AudioSpatialSettings NonSpatial => new AudioSpatialSettings(0.0f, 1.0f, 12.0f, 0.0f);

        public static AudioSpatialSettings Gem => new AudioSpatialSettings(1.0f, 1.0f, 12.0f, 0.0f);

        public static AudioSpatialSettings PlayerTool => new AudioSpatialSettings(0.65f, 1.0f, 18.0f, 0.0f);

        public static AudioSpatialSettings Machine => new AudioSpatialSettings(1.0f, 4.0f, 60.0f, 0.0f);

        public static AudioSpatialSettings Drone => new AudioSpatialSettings(1.0f, 2.0f, 35.0f, 0.2f);
    }
}
