using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.World.SpikeGemRender
{
    public sealed class ProceduralGemMeshFactory : IDisposable
    {
        private readonly Dictionary<MeshCacheKey, Mesh> _meshes = new Dictionary<MeshCacheKey, Mesh>();
        private bool _disposed;

        public Mesh GetMesh(GemVisualShape shape, int seed = 0, int radialSegments = ProceduralGemMeshBaker.DefaultRadialSegments)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ProceduralGemMeshFactory));
            }

            radialSegments = Mathf.Clamp(radialSegments, ProceduralGemMeshBaker.MinRadialSegments, ProceduralGemMeshBaker.MaxRadialSegments);
            var key = new MeshCacheKey(shape, seed, radialSegments);
            if (_meshes.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            var data = ProceduralGemMeshBaker.Bake(shape, seed, radialSegments);
            var mesh = new Mesh
            {
                name = $"ProceduralGem_{shape}_{seed}_{radialSegments}",
                hideFlags = HideFlags.HideAndDontSave,
                indexFormat = data.Vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };

            mesh.vertices = data.Vertices;
            mesh.normals = data.Normals;
            mesh.triangles = data.Triangles;
            mesh.bounds = data.Bounds;
            mesh.UploadMeshData(false);
            _meshes[key] = mesh;
            return mesh;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            foreach (var pair in _meshes)
            {
                if (pair.Value == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(pair.Value);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(pair.Value);
                }
            }

            _meshes.Clear();
            _disposed = true;
        }

        private readonly struct MeshCacheKey : IEquatable<MeshCacheKey>
        {
            private readonly GemVisualShape _shape;
            private readonly int _seed;
            private readonly int _segments;

            public MeshCacheKey(GemVisualShape shape, int seed, int segments)
            {
                _shape = shape;
                _seed = seed;
                _segments = segments;
            }

            public bool Equals(MeshCacheKey other)
            {
                return _shape == other._shape && _seed == other._seed && _segments == other._segments;
            }

            public override bool Equals(object obj)
            {
                return obj is MeshCacheKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = (int)_shape;
                    hash = (hash * 397) ^ _seed;
                    hash = (hash * 397) ^ _segments;
                    return hash;
                }
            }
        }
    }
}
