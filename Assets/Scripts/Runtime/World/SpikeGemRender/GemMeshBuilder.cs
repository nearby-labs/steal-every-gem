using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    internal sealed class GemMeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(256);
        private readonly List<Vector3> _normals = new List<Vector3>(256);
        private readonly List<int> _triangles = new List<int>(768);

        public void AddTriangleOutward(Vector3 a, Vector3 b, Vector3 c, Vector3 referencePoint)
        {
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 0.0000001f)
            {
                throw new InvalidOperationException("Cannot add a degenerate triangle to a procedural gem mesh.");
            }

            var faceCenter = (a + b + c) / 3f;
            if (Vector3.Dot(normal, faceCenter - referencePoint) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }

            AddFlatTriangle(a, b, c, normal.normalized);
        }

        public void AddQuadOutward(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 referencePoint)
        {
            AddTriangleOutward(a, b, c, referencePoint);
            AddTriangleOutward(a, c, d, referencePoint);
        }

        private void AddFlatTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            var start = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _normals.Add(normal);
            _normals.Add(normal);
            _normals.Add(normal);
            _triangles.Add(start);
            _triangles.Add(start + 1);
            _triangles.Add(start + 2);
        }

        public GemMeshBakeData Bake()
        {
            if (_vertices.Count == 0 || _triangles.Count == 0)
            {
                throw new InvalidOperationException("Cannot bake an empty procedural gem mesh.");
            }

            var bounds = new Bounds(_vertices[0], Vector3.zero);
            for (var i = 1; i < _vertices.Count; i++)
            {
                bounds.Encapsulate(_vertices[i]);
            }

            var data = new GemMeshBakeData(_vertices.ToArray(), _normals.ToArray(), _triangles.ToArray(), bounds);
            if (!data.TryValidate(out var error))
            {
                throw new InvalidOperationException($"Procedural gem mesh validation failed: {error}");
            }

            return data;
        }
    }
}
