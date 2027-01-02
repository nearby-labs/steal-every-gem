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
        public int RadialSegments;

        public static GemVisualPlanSettings CreateDefault()
        {
            return new GemVisualPlanSettings
            {
                MaxInstancesPerChunk = 384,
                SurfaceLift = 0.035f,
                MaxTiltDegrees = 17f,
                MinimumScale = 0.78f,
                ScaleVariation = 0.44f,
                RadialSegments = ProceduralGemMeshBaker.DefaultRadialSegments
            };
        }

        /// <summary>
        /// Budget for gems seated in the mound crust. CPU rasterizers get fewer gems with fewer facets;
        /// the crust supplies the density between them.
        /// </summary>
        public static GemVisualPlanSettings CreateForMound(bool softwareRenderer)
        {
            var settings = CreateDefault();
            settings.SurfaceLift = 0.045f;
            settings.MaxTiltDegrees = 34f;
            settings.MaxInstancesPerChunk = softwareRenderer ? 128 : 320;
            settings.MinimumScale = softwareRenderer ? 0.72f : 0.66f;
            settings.ScaleVariation = softwareRenderer ? 0.5f : 0.48f;
            settings.RadialSegments = softwareRenderer ? 6 : ProceduralGemMeshBaker.DefaultRadialSegments;
            return settings;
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
