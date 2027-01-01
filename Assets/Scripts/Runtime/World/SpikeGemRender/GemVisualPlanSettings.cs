using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public struct GemVisualPlanSettings
    {
        public int MaxInstancesPerChunk;
        public float SurfaceLift;
        public float MaxTiltDegrees;
        public float MinimumScale;
        public float ScaleVariation;

        public static GemVisualPlanSettings CreateDefault()
        {
            return new GemVisualPlanSettings
            {
                MaxInstancesPerChunk = 384,
                SurfaceLift = 0.035f,
                MaxTiltDegrees = 17f,
                MinimumScale = 0.78f,
                ScaleVariation = 0.44f
            };
        }

        public void Validate()
        {
            if (MaxInstancesPerChunk <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxInstancesPerChunk), "A chunk needs a positive visible-instance budget.");
            }

            if (MinimumScale <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(MinimumScale), "Minimum gem scale must be positive.");
            }

            if (ScaleVariation < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(ScaleVariation), "Scale variation cannot be negative.");
            }
        }
    }
}
