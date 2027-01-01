using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    public sealed class GemMeshBakeData
    {
        public GemMeshBakeData(Vector3[] vertices, Vector3[] normals, int[] triangles, Bounds bounds)
        {
            Vertices = vertices ?? throw new ArgumentNullException(nameof(vertices));
            Normals = normals ?? throw new ArgumentNullException(nameof(normals));
            Triangles = triangles ?? throw new ArgumentNullException(nameof(triangles));
            Bounds = bounds;
        }

        public Vector3[] Vertices { get; }
        public Vector3[] Normals { get; }
        public int[] Triangles { get; }
        public Bounds Bounds { get; }
        public int TriangleCount => Triangles.Length / 3;

        public bool TryValidate(out string error)
        {
            if (Vertices.Length == 0)
            {
                error = "Mesh has no vertices.";
                return false;
            }

            if (Vertices.Length != Normals.Length)
            {
                error = "Vertex and normal counts differ.";
                return false;
            }

            if (Triangles.Length == 0 || Triangles.Length % 3 != 0)
            {
                error = "Triangle index count is not a non-zero multiple of three.";
                return false;
            }

            for (var i = 0; i < Vertices.Length; i++)
            {
                if (!IsFinite(Vertices[i]) || !IsFinite(Normals[i]))
                {
                    error = $"Mesh contains a non-finite vector at vertex {i}.";
                    return false;
                }

                if (Normals[i].sqrMagnitude < 0.5f)
                {
                    error = $"Mesh contains a near-zero normal at vertex {i}.";
                    return false;
                }
            }

            for (var i = 0; i < Triangles.Length; i++)
            {
                var index = Triangles[i];
                if (index < 0 || index >= Vertices.Length)
                {
                    error = $"Triangle index {i} is outside the vertex array.";
                    return false;
                }
            }

            for (var i = 0; i < Triangles.Length; i += 3)
            {
                var a = Vertices[Triangles[i]];
                var b = Vertices[Triangles[i + 1]];
                var c = Vertices[Triangles[i + 2]];
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 0.0000001f)
                {
                    error = $"Triangle {i / 3} is degenerate.";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
