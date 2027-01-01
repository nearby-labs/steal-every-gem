using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    public sealed class GemInstanceBatch
    {
        public GemInstanceBatch(int layerIndex, GemVisualShape shape, Matrix4x4[] matrices, int count, Bounds bounds)
        {
            if (matrices == null)
            {
                throw new ArgumentNullException(nameof(matrices));
            }

            if (count < 0 || count > matrices.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            LayerIndex = layerIndex;
            Shape = shape;
            Matrices = matrices;
            Count = count;
            Bounds = bounds;
        }

        public int LayerIndex { get; }
        public GemVisualShape Shape { get; }
        public Matrix4x4[] Matrices { get; }
        public int Count { get; }
        public Bounds Bounds { get; }
    }
}
