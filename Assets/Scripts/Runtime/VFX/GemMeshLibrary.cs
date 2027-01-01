#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>Owns the small set of procedural gem meshes shared by every renderer instance.</summary>
    public sealed class GemMeshLibrary : IDisposable
    {
        public static readonly GemVisualShapeHint[] ShapeOrder =
        {
            GemVisualShapeHint.OvalFacetFill,
            GemVisualShapeHint.RectangularCut,
            GemVisualShapeHint.CrystalCluster,
            GemVisualShapeHint.BrilliantCut,
            GemVisualShapeHint.IrregularNugget
        };

        private readonly Dictionary<int, Mesh> _meshes = new Dictionary<int, Mesh>(ShapeOrder.Length * ProceduralGemMeshFactory.LodCount);
        private bool _disposed;

        public GemMeshLibrary()
        {
            for (int shapeIndex = 0; shapeIndex < ShapeOrder.Length; shapeIndex++)
            {
                for (int lod = 0; lod < ProceduralGemMeshFactory.LodCount; lod++)
                {
                    GemVisualShapeHint shape = ShapeOrder[shapeIndex];
                    Mesh mesh = ProceduralGemMeshFactory.CreateMesh(shape, (GemVisualLod)lod);
                    mesh.hideFlags = HideFlags.HideAndDontSave;
                    _meshes.Add(Key(shape, lod), mesh);
                }
            }
        }

        public static int ShapeCount => ShapeOrder.Length;

        public static int GetShapeIndex(GemVisualShapeHint shape)
        {
            for (int i = 0; i < ShapeOrder.Length; i++)
            {
                if (ShapeOrder[i] == shape)
                {
                    return i;
                }
            }

            return (int)GemVisualShapeHint.BrilliantCut;
        }

        public Mesh GetMesh(GemVisualShapeHint shape, GemVisualLod lod)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GemMeshLibrary));
            }

            return _meshes[Key(shape, (int)lod)];
        }

        public Mesh GetMesh(int shapeIndex, int lod)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GemMeshLibrary));
            }

            if (shapeIndex < 0 || shapeIndex >= ShapeOrder.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(shapeIndex));
            }

            return _meshes[Key(ShapeOrder[shapeIndex], lod)];
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            foreach (KeyValuePair<int, Mesh> pair in _meshes)
            {
                if (pair.Value != null)
                {
                    UnityEngine.Object.DestroyImmediate(pair.Value);
                }
            }

            _meshes.Clear();
            _disposed = true;
        }

        private static int Key(GemVisualShapeHint shape, int lod)
        {
            return (int)shape * ProceduralGemMeshFactory.LodCount + lod;
        }
    }
}
