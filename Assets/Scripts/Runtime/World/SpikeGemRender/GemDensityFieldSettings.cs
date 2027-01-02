using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public struct GemDensityFieldSettings
    {
        public int Seed;
        public Vector2 Center;
        public int ChunksX;
        public int ChunksZ;
        public int CellsPerChunk;
        public float ChunkSize;
        public float ChamberRadius;
        public float ChamberRadiusXScale;
        public float ChamberRadiusZScale;
        public int LayerCount;
        public long TotalVirtualGems;
        public float LodeFrequency;
        public float LayerFrequency;
        public float SurfaceAmplitude;
        public float ExcavationDepthScale;
        public float LayerDepthStride;

        public float CellSize => ChunkSize / CellsPerChunk;
        public float SpanX => ChunksX * ChunkSize;
        public float SpanZ => ChunksZ * ChunkSize;
        public float OriginX => Center.x - SpanX * 0.5f;
        public float OriginZ => Center.y - SpanZ * 0.5f;

        public static GemDensityFieldSettings CreateVaultSpike()
        {
            return new GemDensityFieldSettings
            {
                Seed = 17311,
                Center = Vector2.zero,
                ChunksX = 8,
                ChunksZ = 8,
                CellsPerChunk = 8,
                ChunkSize = 8f,
                ChamberRadius = 29f,
                ChamberRadiusXScale = 1f,
                ChamberRadiusZScale = 1f,
                LayerCount = 5,
                TotalVirtualGems = 1000000L,
                LodeFrequency = 0.075f,
                LayerFrequency = 0.026f,
                SurfaceAmplitude = 0.72f,
                ExcavationDepthScale = 2.4f,
                LayerDepthStride = GemDensityMath.DefaultLayerDepthStride
            };
        }

        public static GemDensityFieldSettings CreateStressTestHoard()
        {
            var settings = CreateVaultSpike();
            settings.ChunksX = 16;
            settings.ChunksZ = 16;
            settings.ChunkSize = 10f;
            settings.ChamberRadius = 74f;
            settings.LayerCount = 15;
            settings.TotalVirtualGems = 100000000L;
            return settings;
        }

        public void Validate()
        {
            if (ChunksX <= 0 || ChunksZ <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ChunksX), "Density fields need at least one chunk on each axis.");
            }

            if (CellsPerChunk < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(CellsPerChunk), "Density chunks need at least a two-by-two cell grid.");
            }

            if (ChunkSize <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(ChunkSize), "Chunk size must be positive.");
            }

            if (ChamberRadius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(ChamberRadius), "Chamber radius must be positive.");
            }

            if (LayerCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(LayerCount), "At least one gem layer is required.");
            }

            if (TotalVirtualGems < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(TotalVirtualGems), "Virtual gem count cannot be negative.");
            }

            if (SurfaceAmplitude < 0f || ExcavationDepthScale < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(SurfaceAmplitude), "Surface and excavation scales cannot be negative.");
            }
        }
    }
}
