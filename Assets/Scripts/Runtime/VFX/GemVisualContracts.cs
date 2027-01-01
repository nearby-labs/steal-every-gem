#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    public enum GemVisualLod
    {
        Near = 0,
        Mid = 1,
        Far = 2
    }

    public enum GemRenderBackendKind
    {
        Unavailable = 0,
        IndirectGraphicsBuffer = 1,
        ProceduralInstancedFallback = 2
    }

    /// <summary>
    /// Presentation-only quality budget. These values bound representative visual instances; they never alter exact ledger counts.
    /// </summary>
    [Serializable]
    public sealed class GemVisualQualitySettings
    {
        [SerializeField] private int maxShellInstances = 60000;
        [SerializeField] private int maxSamplesPerChunk = 48;
        [SerializeField] private float detailRadius = 18.0f;
        [SerializeField] private float nearLodDistance = 5.5f;
        [SerializeField] private float midLodDistance = 12.0f;
        [SerializeField] private float cameraRebuildHysteresis = 0.65f;
        [SerializeField] private float baseGemDiameter = 0.115f;
        [SerializeField] private float maxVisualExcavationDepth = 2.4f;
        [SerializeField] private int aggregateRadialSegments = 40;
        [SerializeField] private int aggregateAngularSegments = 128;
        [SerializeField] private uint layoutSeed = 0x5EED123u;

        public int MaxShellInstances => maxShellInstances;
        public int MaxSamplesPerChunk => maxSamplesPerChunk;
        public float DetailRadius => detailRadius;
        public float NearLodDistance => nearLodDistance;
        public float MidLodDistance => midLodDistance;
        public float CameraRebuildHysteresis => cameraRebuildHysteresis;
        public float BaseGemDiameter => baseGemDiameter;
        public float MaxVisualExcavationDepth => maxVisualExcavationDepth;
        public int AggregateRadialSegments => aggregateRadialSegments;
        public int AggregateAngularSegments => aggregateAngularSegments;
        public uint LayoutSeed => layoutSeed;

        public static GemVisualQualitySettings CreateDefault()
        {
            return new GemVisualQualitySettings();
        }

        public bool Validate()
        {
            return maxShellInstances > 0
                && maxSamplesPerChunk > 0
                && detailRadius > 0.0f
                && nearLodDistance > 0.0f
                && midLodDistance > nearLodDistance
                && detailRadius >= midLodDistance
                && cameraRebuildHysteresis >= 0.0f
                && baseGemDiameter > 0.0f
                && maxVisualExcavationDepth >= 0.0f
                && aggregateRadialSegments >= 3
                && aggregateAngularSegments >= 8
                && layoutSeed != 0u;
        }
    }

    /// <summary>Fixed-capacity normalized composition for the five gem layers in one chamber.</summary>
    public struct GemVisualComposition
    {
        public int Count;
        public GemId Gem0;
        public GemId Gem1;
        public GemId Gem2;
        public GemId Gem3;
        public GemId Gem4;
        public float Weight0;
        public float Weight1;
        public float Weight2;
        public float Weight3;
        public float Weight4;

        public void Add(GemId gem, float weight)
        {
            if (gem == GemId.None || weight <= 0.0f)
            {
                return;
            }

            int existing = IndexOf(gem);
            if (existing >= 0)
            {
                SetWeight(existing, GetWeightAt(existing) + weight);
                return;
            }

            if (Count >= 5)
            {
                return;
            }

            SetGem(Count, gem);
            SetWeight(Count, weight);
            Count++;
        }

        public void Normalize()
        {
            float total = Weight0 + Weight1 + Weight2 + Weight3 + Weight4;
            if (total <= 0.0f)
            {
                Count = 0;
                return;
            }

            float inverse = 1.0f / total;
            Weight0 *= inverse;
            Weight1 *= inverse;
            Weight2 *= inverse;
            Weight3 *= inverse;
            Weight4 *= inverse;
        }

        public GemId GetDominantGem()
        {
            GemId best = GemId.None;
            float bestWeight = -1.0f;
            for (int i = 0; i < Count; i++)
            {
                float weight = GetWeightAt(i);
                if (weight > bestWeight)
                {
                    bestWeight = weight;
                    best = GetGemAt(i);
                }
            }

            return best;
        }

        public float GetWeight(GemId gem)
        {
            int index = IndexOf(gem);
            return index >= 0 ? GetWeightAt(index) : 0.0f;
        }

        public GemId GetGemAt(int index)
        {
            return index switch
            {
                0 => Gem0,
                1 => Gem1,
                2 => Gem2,
                3 => Gem3,
                4 => Gem4,
                _ => GemId.None
            };
        }

        public float GetWeightAt(int index)
        {
            return index switch
            {
                0 => Weight0,
                1 => Weight1,
                2 => Weight2,
                3 => Weight3,
                4 => Weight4,
                _ => 0.0f
            };
        }

        private int IndexOf(GemId gem)
        {
            for (int i = 0; i < Count; i++)
            {
                if (GetGemAt(i) == gem)
                {
                    return i;
                }
            }

            return -1;
        }

        private void SetGem(int index, GemId gem)
        {
            switch (index)
            {
                case 0: Gem0 = gem; break;
                case 1: Gem1 = gem; break;
                case 2: Gem2 = gem; break;
                case 3: Gem3 = gem; break;
                case 4: Gem4 = gem; break;
            }
        }

        private void SetWeight(int index, float weight)
        {
            switch (index)
            {
                case 0: Weight0 = weight; break;
                case 1: Weight1 = weight; break;
                case 2: Weight2 = weight; break;
                case 3: Weight3 = weight; break;
                case 4: Weight4 = weight; break;
            }
        }
    }

    public readonly struct GemVisualChamberFrame
    {
        public GemVisualChamberFrame(Vector3 center, float radiusX, float radiusZ, float surfaceY, float excavationDepth)
        {
            Center = center;
            RadiusX = radiusX;
            RadiusZ = radiusZ;
            SurfaceY = surfaceY;
            ExcavationDepth = excavationDepth;
        }

        public Vector3 Center { get; }
        public float RadiusX { get; }
        public float RadiusZ { get; }
        public float SurfaceY { get; }
        public float ExcavationDepth { get; }
    }

    public readonly struct GemVisualChunkPlacement
    {
        public GemVisualChunkPlacement(Vector3 center, Vector3 size, float surfaceY)
        {
            Center = center;
            Size = size;
            SurfaceY = surfaceY;
        }

        public Vector3 Center { get; }
        public Vector3 Size { get; }
        public float SurfaceY { get; }
    }

    public readonly struct GemVisualChunkFieldContext
    {
        public GemVisualChunkFieldContext(
            ChamberId chamber,
            GemChunkCoordinate minimum,
            GemChunkCoordinate maximum,
            int coordinateCount)
        {
            Chamber = chamber;
            Minimum = minimum;
            Maximum = maximum;
            CoordinateCount = coordinateCount;
        }

        public ChamberId Chamber { get; }
        public GemChunkCoordinate Minimum { get; }
        public GemChunkCoordinate Maximum { get; }
        public int CoordinateCount { get; }
    }

    /// <summary>
    /// Adapter boundary for mapping implementation-independent ledger chunk coordinates into visual world positions.
    /// The world-simulation lane can provide a lane-owned implementation without this assembly owning terrain rules.
    /// </summary>
    public interface IGemVisualChunkPlacementSource
    {
        GemVisualChamberFrame GetFrame(GemVisualChunkFieldContext context);

        GemVisualChunkPlacement GetPlacement(GemVisualChunkFieldContext context, GemChunkCoordinate coordinate);
    }

    public struct GemVisualChunkVisual
    {
        public GemChunkCoordinate Coordinate;
        public Vector3 Center;
        public Vector3 Size;
        public float SurfaceY;
        public float Density;
        public long OriginalCount;
        public long RemainingCount;
        public GemVisualComposition Composition;
    }

    public struct GemVisualInstance
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float Scale;
        public GemId Gem;
        public GemVisualShapeHint Shape;
        public Color32 PrimaryColor;
        public Color32 SecondaryColor;
        public uint VariationSeed;
    }

    public sealed class GemVisualChamberField
    {
        public GemVisualChamberField(
            ChamberId chamber,
            GemVisualChamberFrame frame,
            GemVisualChunkVisual[] chunks,
            long originalCount,
            long remainingCount,
            int instanceStart,
            int instanceCount)
        {
            Chamber = chamber;
            Frame = frame;
            Chunks = chunks ?? throw new ArgumentNullException(nameof(chunks));
            OriginalCount = originalCount;
            RemainingCount = remainingCount;
            InstanceStart = instanceStart;
            InstanceCount = instanceCount;
        }

        public ChamberId Chamber { get; }
        public GemVisualChamberFrame Frame { get; }
        public GemVisualChunkVisual[] Chunks { get; }
        public long OriginalCount { get; }
        public long RemainingCount { get; }
        public int InstanceStart { get; }
        public int InstanceCount { get; }
    }

    public sealed class GemDensityVisualBuildResult
    {
        public GemDensityVisualBuildResult(
            GemVisualInstance[] instances,
            GemVisualChamberField[] chambers,
            long logicalOriginalCount,
            long logicalRemainingCount,
            int generatedInstanceCount,
            int visualizedChunkCount,
            int totalChunkCount,
            uint deterministicDigest)
        {
            Instances = instances ?? throw new ArgumentNullException(nameof(instances));
            Chambers = chambers ?? throw new ArgumentNullException(nameof(chambers));
            LogicalOriginalCount = logicalOriginalCount;
            LogicalRemainingCount = logicalRemainingCount;
            GeneratedInstanceCount = generatedInstanceCount;
            VisualizedChunkCount = visualizedChunkCount;
            TotalChunkCount = totalChunkCount;
            DeterministicDigest = deterministicDigest;
        }

        public GemVisualInstance[] Instances { get; }
        public GemVisualChamberField[] Chambers { get; }
        public long LogicalOriginalCount { get; }
        public long LogicalRemainingCount { get; }
        public int GeneratedInstanceCount { get; }
        public int VisualizedChunkCount { get; }
        public int TotalChunkCount { get; }
        public uint DeterministicDigest { get; }
        public float RepresentationRatio => LogicalRemainingCount > 0L ? GeneratedInstanceCount / (float)LogicalRemainingCount : 0.0f;
    }

    public readonly struct GemDensityRenderMetrics
    {
        public GemDensityRenderMetrics(
            GemRenderBackendKind backend,
            int shellInstances,
            int renderedShellInstances,
            int drawCount,
            int visualizedChunks,
            long logicalRemainingCount,
            long gpuInstanceBytes,
            uint contentRevision)
        {
            Backend = backend;
            ShellInstances = shellInstances;
            RenderedShellInstances = renderedShellInstances;
            DrawCount = drawCount;
            VisualizedChunks = visualizedChunks;
            LogicalRemainingCount = logicalRemainingCount;
            GpuInstanceBytes = gpuInstanceBytes;
            ContentRevision = contentRevision;
        }

        public GemRenderBackendKind Backend { get; }
        public int ShellInstances { get; }
        public int RenderedShellInstances { get; }
        public int DrawCount { get; }
        public int VisualizedChunks { get; }
        public long LogicalRemainingCount { get; }
        public long GpuInstanceBytes { get; }
        public uint ContentRevision { get; }
    }

    public interface IGemDensityRenderService
    {
        GemDensityRenderMetrics Metrics { get; }

        void ApplySnapshot(GemLedgerSnapshot snapshot, IGemVisualChunkPlacementSource? placementSource = null);

        void Clear();

        void ForceRefresh();
    }
}
