#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    /// <summary>Small deterministic mesh construction helper. Every emitted triangle owns its vertices so facets stay hard-edged.</summary>
    public sealed class ProceduralMeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(256);
        private readonly List<int> _indices = new List<int>(768);

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _indices.Count / 3;

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int index = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _indices.Add(index);
            _indices.Add(index + 1);
            _indices.Add(index + 2);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTriangle(a, b, c);
            AddTriangle(a, c, d);
        }

        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 half = size * 0.5f;
            Vector3 x = rotation * new Vector3(half.x, 0.0f, 0.0f);
            Vector3 y = rotation * new Vector3(0.0f, half.y, 0.0f);
            Vector3 z = rotation * new Vector3(0.0f, 0.0f, half.z);

            Vector3 c000 = center - x - y - z;
            Vector3 c100 = center + x - y - z;
            Vector3 c101 = center + x - y + z;
            Vector3 c001 = center - x - y + z;
            Vector3 c010 = center - x + y - z;
            Vector3 c110 = center + x + y - z;
            Vector3 c111 = center + x + y + z;
            Vector3 c011 = center - x + y + z;

            AddQuad(c000, c100, c101, c001); // bottom
            AddQuad(c010, c011, c111, c110); // top
            AddQuad(c000, c010, c110, c100); // negative z
            AddQuad(c001, c101, c111, c011); // positive z
            AddQuad(c000, c001, c010, c011); // negative x
            AddQuad(c100, c110, c111, c101); // positive x
        }

        public void AddRingBand(float innerRadius, float outerRadius, float y, int segments)
        {
            if (segments < 3)
            {
                throw new ArgumentOutOfRangeException(nameof(segments));
            }

            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2.0f / segments;
                float a1 = (i + 1) * Mathf.PI * 2.0f / segments;
                Vector3 outer0 = new Vector3(Mathf.Cos(a0) * outerRadius, y, Mathf.Sin(a0) * outerRadius);
                Vector3 outer1 = new Vector3(Mathf.Cos(a1) * outerRadius, y, Mathf.Sin(a1) * outerRadius);
                Vector3 inner0 = new Vector3(Mathf.Cos(a0) * innerRadius, y, Mathf.Sin(a0) * innerRadius);
                Vector3 inner1 = new Vector3(Mathf.Cos(a1) * innerRadius, y, Mathf.Sin(a1) * innerRadius);
                AddQuad(inner0, inner1, outer1, outer0);
            }
        }

        public Mesh BuildMesh(string name)
        {
            var mesh = new Mesh
            {
                name = name,
                indexFormat = _vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(_vertices);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void CopyPositionsInto(List<Vector3> destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            destination.Clear();
            destination.AddRange(_vertices);
        }
    }
}
