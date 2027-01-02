using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>
    /// Groups stable gem slots by visual layer and packs world matrices contiguously.
    /// The same packed batches can feed DrawMeshInstanced directly or a compute-buffer-backed indirect draw.
    /// </summary>
    public static class GemInstanceBatchBuilder
    {
        public const int DefaultMaxInstancesPerDraw = 1023;
        public const int IndirectArgsCount = 5;

        public static List<GemInstanceBatch> Build(
            IReadOnlyList<GemInstanceTransform> instances,
            IReadOnlyList<GemLayerVisual> layerVisuals,
            int maxInstancesPerDraw = DefaultMaxInstancesPerDraw)
        {
            if (instances == null)
            {
                throw new ArgumentNullException(nameof(instances));
            }

            if (layerVisuals == null || layerVisuals.Count == 0)
            {
                throw new ArgumentException("At least one gem layer visual is required.", nameof(layerVisuals));
            }

            maxInstancesPerDraw = Mathf.Clamp(maxInstancesPerDraw, 1, DefaultMaxInstancesPerDraw);
            var grouped = new Dictionary<int, List<Matrix4x4>>();
            for (var i = 0; i < instances.Count; i++)
            {
                var instance = instances[i];
                if (instance.LayerIndex < 0 || instance.LayerIndex >= layerVisuals.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(instances), $"Instance {i} references missing gem layer {instance.LayerIndex}.");
                }

                var layer = layerVisuals[instance.LayerIndex];
                if (layer == null)
                {
                    throw new ArgumentException($"Gem layer visual {instance.LayerIndex} is null.", nameof(layerVisuals));
                }

                if (!grouped.TryGetValue(instance.LayerIndex, out var matrices))
                {
                    matrices = new List<Matrix4x4>();
                    grouped.Add(instance.LayerIndex, matrices);
                }

                matrices.Add(GemDensityMath.CreateTRSMatrix(instance.Position, instance.Rotation, instance.Scale * layer.BaseScale));
            }

            var layerIndices = new List<int>(grouped.Keys);
            layerIndices.Sort();
            var batches = new List<GemInstanceBatch>();
            for (var layerListIndex = 0; layerListIndex < layerIndices.Count; layerListIndex++)
            {
                var layerIndex = layerIndices[layerListIndex];
                var matrices = grouped[layerIndex];
                var shape = layerVisuals[layerIndex].Shape;
                for (var offset = 0; offset < matrices.Count; offset += maxInstancesPerDraw)
                {
                    var count = Mathf.Min(maxInstancesPerDraw, matrices.Count - offset);
                    var packed = new Matrix4x4[count];
                    matrices.CopyTo(offset, packed, 0, count);
                    batches.Add(new GemInstanceBatch(layerIndex, shape, packed, count, CalculateBounds(packed, count)));
                }
            }

            return batches;
        }

        public static uint[] CreateIndirectArgs(uint indexCountPerInstance, int instanceCount)
        {
            if (indexCountPerInstance == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(indexCountPerInstance), "Indirect draws need a non-zero index count.");
            }

            if (instanceCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(instanceCount), "Indirect instance count cannot be negative.");
            }

            return new[]
            {
                indexCountPerInstance,
                (uint)instanceCount,
                0u,
                0u,
                0u
            };
        }

        private static Bounds CalculateBounds(Matrix4x4[] matrices, int count)
        {
            if (count <= 0)
            {
                return new Bounds(Vector3.zero, Vector3.zero);
            }

            var first = matrices[0].GetColumn(3);
            var center = new Vector3(first.x, first.y, first.z);
            var bounds = new Bounds(center, Vector3.zero);
            for (var i = 1; i < count; i++)
            {
                var position = matrices[i].GetColumn(3);
                bounds.Encapsulate(new Vector3(position.x, position.y, position.z));
            }

            bounds.Expand(0.75f);
            return bounds;
        }
    }
}
