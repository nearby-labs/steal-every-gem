using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>
    /// Owns the compute buffers for one indirect draw. Instance matrices are contiguous and stable;
    /// no GameObject or renderer is allocated for any individual gem.
    /// </summary>
    public sealed class GemIndirectDrawBatch : IDisposable
    {
        private static readonly int InstanceMatricesId = Shader.PropertyToID("_InstanceMatrices");
        private readonly int _matrixCapacity;
        private ComputeBuffer _matrixBuffer;
        private ComputeBuffer _argsBuffer;
        private MaterialPropertyBlock _propertyBlock;
        private Mesh _mesh;
        private Material _material;
        private Bounds _bounds;
        private int _count;

        public GemIndirectDrawBatch(int matrixCapacity)
        {
            _matrixCapacity = Mathf.Max(1, matrixCapacity);
        }

        public void Update(Mesh mesh, Material material, Bounds bounds, Matrix4x4[] matrices, int count)
        {
            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            if (material == null)
            {
                throw new ArgumentNullException(nameof(material));
            }

            if (matrices == null)
            {
                throw new ArgumentNullException(nameof(matrices));
            }

            if (count < 0 || count > matrices.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (count > _matrixCapacity)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "Indirect batch capacity was exceeded.");
            }

            _mesh = mesh;
            _material = material;
            _bounds = bounds;
            _count = count;
            if (count == 0)
            {
                return;
            }

            EnsureBuffers();
            _matrixBuffer.SetData(matrices, 0, 0, count);
            var args = GemInstanceBatchBuilder.CreateIndirectArgs(mesh.GetIndexCount(0), count);
            _argsBuffer.SetData(args);
        }

        public void Draw(int layer)
        {
            if (_count == 0 || _mesh == null || _material == null || _matrixBuffer == null || _argsBuffer == null)
            {
                return;
            }

            _propertyBlock.SetBuffer(InstanceMatricesId, _matrixBuffer);
            Graphics.DrawMeshInstancedIndirect(
                _mesh,
                0,
                _material,
                _bounds,
                _argsBuffer,
                0,
                _propertyBlock,
                ShadowCastingMode.On,
                true,
                layer);
        }

        public void Dispose()
        {
            ReleaseBuffers();
            _mesh = null;
            _material = null;
            _count = 0;
        }

        private void EnsureBuffers()
        {
            if (_matrixBuffer == null)
            {
                _matrixBuffer = new ComputeBuffer(_matrixCapacity, sizeof(float) * 16);
            }

            if (_argsBuffer == null)
            {
                _argsBuffer = new ComputeBuffer(GemInstanceBatchBuilder.IndirectArgsCount, sizeof(uint), ComputeBufferType.IndirectArguments);
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }
        }

        private void ReleaseBuffers()
        {
            if (_matrixBuffer != null)
            {
                _matrixBuffer.Release();
                _matrixBuffer = null;
            }

            if (_argsBuffer != null)
            {
                _argsBuffer.Release();
                _argsBuffer = null;
            }
        }
    }
}
