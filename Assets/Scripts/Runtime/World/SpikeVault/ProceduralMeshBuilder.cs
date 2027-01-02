using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.World.SpikeVault
{
    internal sealed class ProceduralMeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        public int VertexCount => vertices.Count;
        public int TriangleCount => triangles.Count / 3;
        public IReadOnlyList<Vector3> Vertices => vertices;

        public int AddVertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            vertices.Add(position);
            normals.Add(normal.normalized);
            uvs.Add(uv);
            return vertices.Count - 1;
        }

        public void AddTriangle(int a, int b, int c)
        {
            ValidateIndex(a);
            ValidateIndex(b);
            ValidateIndex(c);
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        public void AddOrientedTriangle(int a, int b, int c, Vector3 desiredNormal)
        {
            ValidateIndex(a);
            ValidateIndex(b);
            ValidateIndex(c);

            Vector3 geometricNormal = Vector3.Cross(
                vertices[b] - vertices[a],
                vertices[c] - vertices[a]);
            if (Vector3.Dot(geometricNormal, desiredNormal) < 0f)
            {
                AddTriangle(a, c, b);
            }
            else
            {
                AddTriangle(a, b, c);
            }
        }

        public void AddQuadIndices(int a, int b, int c, int d, Vector3 desiredNormal)
        {
            AddOrientedTriangle(a, b, c, desiredNormal);
            AddOrientedTriangle(a, c, d, desiredNormal);
        }

        public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal)
        {
            AddQuad(
                p0,
                p1,
                p2,
                p3,
                normal,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f));
        }

        public void AddQuad(
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            Vector3 normal,
            Vector2 uv0,
            Vector2 uv1,
            Vector2 uv2,
            Vector2 uv3)
        {
            int a = AddVertex(p0, normal, uv0);
            int b = AddVertex(p1, normal, uv1);
            int c = AddVertex(p2, normal, uv2);
            int d = AddVertex(p3, normal, uv3);
            AddQuadIndices(a, b, c, d, normal);
        }

        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 x = rotation * Vector3.right * (size.x * 0.5f);
            Vector3 y = rotation * Vector3.up * (size.y * 0.5f);
            Vector3 z = rotation * Vector3.forward * (size.z * 0.5f);

            AddBoxFace(center + x, z, y, rotation * Vector3.right);
            AddBoxFace(center - x, z, y, rotation * Vector3.left);
            AddBoxFace(center + y, x, z, rotation * Vector3.up);
            AddBoxFace(center - y, x, z, rotation * Vector3.down);
            AddBoxFace(center + z, x, y, rotation * Vector3.forward);
            AddBoxFace(center - z, x, y, rotation * Vector3.back);
        }

        public void AddCylinderBetween(
            Vector3 start,
            Vector3 end,
            float radius,
            int sides,
            bool includeCaps = true)
        {
            if (radius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "Radius must be positive.");
            }

            sides = Mathf.Max(3, sides);
            Vector3 axis = end - start;
            float length = axis.magnitude;
            if (length <= 0.0001f)
            {
                throw new ArgumentException("Cylinder endpoints must be distinct.", nameof(end));
            }

            axis /= length;
            Vector3 reference = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) < 0.98f
                ? Vector3.up
                : Vector3.right;
            Vector3 tangentA = Vector3.Cross(axis, reference).normalized;
            Vector3 tangentB = Vector3.Cross(axis, tangentA).normalized;

            int[] startRing = new int[sides];
            int[] endRing = new int[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i / (float)sides * Mathf.PI * 2f;
                Vector3 radial = (tangentA * Mathf.Cos(angle) + tangentB * Mathf.Sin(angle)).normalized;
                Vector2 uv = new Vector2(i / (float)sides, 0f);
                startRing[i] = AddVertex(start + radial * radius, radial, uv);
                endRing[i] = AddVertex(end + radial * radius, radial, new Vector2(uv.x, length));
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 outward = ((vertices[startRing[i]] - start) + (vertices[endRing[i]] - end)).normalized;
                AddQuadIndices(startRing[i], startRing[next], endRing[next], endRing[i], outward);
            }

            if (includeCaps)
            {
                AddDisc(start, -axis, radius, sides, tangentA, tangentB);
                AddDisc(end, axis, radius, sides, tangentA, tangentB);
            }
        }

        public void AddTube(
            IReadOnlyList<Vector3> path,
            float radius,
            int sides,
            bool closed,
            bool capEnds = false)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            if (path.Count < 2)
            {
                throw new ArgumentException("A tube path requires at least two points.", nameof(path));
            }

            if (closed && path.Count < 3)
            {
                throw new ArgumentException("A closed tube path requires at least three points.", nameof(path));
            }

            if (radius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "Radius must be positive.");
            }

            sides = Mathf.Max(3, sides);
            int count = path.Count;
            int[,] rings = new int[count, sides];
            Vector3 previousAxisA = Vector3.zero;

            for (int i = 0; i < count; i++)
            {
                Vector3 previous = path[closed ? (i + count - 1) % count : Mathf.Max(0, i - 1)];
                Vector3 next = path[closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1)];
                Vector3 tangent = (next - previous).normalized;
                if (tangent.sqrMagnitude < 0.0001f)
                {
                    tangent = Vector3.forward;
                }

                Vector3 axisA;
                if (i == 0 || previousAxisA.sqrMagnitude < 0.0001f)
                {
                    Vector3 reference = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) < 0.96f
                        ? Vector3.up
                        : Vector3.right;
                    axisA = Vector3.Cross(tangent, reference).normalized;
                }
                else
                {
                    axisA = previousAxisA - tangent * Vector3.Dot(previousAxisA, tangent);
                    if (axisA.sqrMagnitude < 0.0001f)
                    {
                        Vector3 reference = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) < 0.96f
                            ? Vector3.up
                            : Vector3.right;
                        axisA = Vector3.Cross(tangent, reference);
                    }

                    axisA.Normalize();
                }

                Vector3 axisB = Vector3.Cross(tangent, axisA).normalized;
                previousAxisA = axisA;

                for (int side = 0; side < sides; side++)
                {
                    float angle = side / (float)sides * Mathf.PI * 2f;
                    Vector3 radial = (axisA * Mathf.Cos(angle) + axisB * Mathf.Sin(angle)).normalized;
                    Vector2 uv = new Vector2(side / (float)sides, i * 0.25f);
                    rings[i, side] = AddVertex(path[i] + radial * radius, radial, uv);
                }
            }

            int segmentCount = closed ? count : count - 1;
            for (int segment = 0; segment < segmentCount; segment++)
            {
                int nextSegment = (segment + 1) % count;
                for (int side = 0; side < sides; side++)
                {
                    int nextSide = (side + 1) % sides;
                    int a = rings[segment, side];
                    int b = rings[segment, nextSide];
                    int c = rings[nextSegment, nextSide];
                    int d = rings[nextSegment, side];
                    Vector3 outward = ((vertices[a] - path[segment])
                        + (vertices[b] - path[segment])
                        + (vertices[c] - path[nextSegment])
                        + (vertices[d] - path[nextSegment])).normalized;
                    AddQuadIndices(a, b, c, d, outward);
                }
            }

            if (!closed && capEnds)
            {
                AddTubeCap(path[0], rings, 0, sides, (path[0] - path[1]).normalized);
                int last = count - 1;
                AddTubeCap(path[last], rings, last, sides, (path[last] - path[last - 1]).normalized);
            }
        }

        public void AddXZRectangle(Vector3 center, Vector2 size, float uvScale = 1f)
        {
            float halfX = size.x * 0.5f;
            float halfZ = size.y * 0.5f;
            AddXZPolygon(
                new[]
                {
                    new Vector2(center.x - halfX, center.z - halfZ),
                    new Vector2(center.x + halfX, center.z - halfZ),
                    new Vector2(center.x + halfX, center.z + halfZ),
                    new Vector2(center.x - halfX, center.z + halfZ)
                },
                center.y,
                uvScale);
        }

        public void AddXZPolygon(IReadOnlyList<Vector2> points, float y, float uvScale = 1f)
        {
            if (points == null)
            {
                throw new ArgumentNullException(nameof(points));
            }

            if (points.Count < 3)
            {
                throw new ArgumentException("A polygon requires at least three points.", nameof(points));
            }

            Vector2 center2 = Vector2.zero;
            for (int i = 0; i < points.Count; i++)
            {
                center2 += points[i];
            }

            center2 /= points.Count;
            int center = AddVertex(
                new Vector3(center2.x, y, center2.y),
                Vector3.up,
                new Vector2(center2.x * uvScale, center2.y * uvScale));
            int[] ring = new int[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                ring[i] = AddVertex(
                    new Vector3(points[i].x, y, points[i].y),
                    Vector3.up,
                    new Vector2(points[i].x * uvScale, points[i].y * uvScale));
            }

            for (int i = 0; i < points.Count; i++)
            {
                int next = (i + 1) % points.Count;
                AddOrientedTriangle(center, ring[i], ring[next], Vector3.up);
            }
        }

        public void AddVerticalPolygon(
            IReadOnlyList<Vector2> points,
            float z,
            Vector3 normal,
            float uvScale = 1f)
        {
            if (points == null)
            {
                throw new ArgumentNullException(nameof(points));
            }

            if (points.Count < 3)
            {
                throw new ArgumentException("A polygon requires at least three points.", nameof(points));
            }

            Vector2 center2 = Vector2.zero;
            for (int i = 0; i < points.Count; i++)
            {
                center2 += points[i];
            }

            center2 /= points.Count;
            int center = AddVertex(
                new Vector3(center2.x, center2.y, z),
                normal,
                new Vector2(center2.x * uvScale, center2.y * uvScale));
            int[] ring = new int[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                ring[i] = AddVertex(
                    new Vector3(points[i].x, points[i].y, z),
                    normal,
                    new Vector2(points[i].x * uvScale, points[i].y * uvScale));
            }

            for (int i = 0; i < points.Count; i++)
            {
                int next = (i + 1) % points.Count;
                AddOrientedTriangle(center, ring[i], ring[next], normal);
            }
        }

        public Mesh BuildMesh(string name)
        {
            Mesh mesh = new Mesh
            {
                name = name
            };

            if (vertices.Count > 65535)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private void AddBoxFace(Vector3 center, Vector3 halfAxisA, Vector3 halfAxisB, Vector3 normal)
        {
            const float uvScale = 0.35f;
            Vector3 corner = center - halfAxisA - halfAxisB;
            Vector3 edgeA = halfAxisA * 2f;
            Vector3 edgeB = halfAxisB * 2f;
            float uLength = edgeA.magnitude * uvScale;
            float vLength = edgeB.magnitude * uvScale;
            AddQuad(
                corner,
                corner + edgeA,
                corner + edgeA + edgeB,
                corner + edgeB,
                normal,
                new Vector2(0f, 0f),
                new Vector2(uLength, 0f),
                new Vector2(uLength, vLength),
                new Vector2(0f, vLength));
        }

        private void AddDisc(
            Vector3 center,
            Vector3 normal,
            float radius,
            int sides,
            Vector3 tangentA,
            Vector3 tangentB)
        {
            int centerIndex = AddVertex(center, normal, new Vector2(0.5f, 0.5f));
            int[] ring = new int[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i / (float)sides * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                Vector3 radial = (tangentA * cos + tangentB * sin).normalized;
                ring[i] = AddVertex(
                    center + radial * radius,
                    normal,
                    new Vector2(cos * 0.5f + 0.5f, sin * 0.5f + 0.5f));
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                AddOrientedTriangle(centerIndex, ring[i], ring[next], normal);
            }
        }

        private void AddTubeCap(Vector3 center, int[,] rings, int ringIndex, int sides, Vector3 normal)
        {
            int centerIndex = AddVertex(center, normal, new Vector2(0.5f, 0.5f));
            int[] ring = new int[sides];
            for (int i = 0; i < sides; i++)
            {
                Vector3 sourcePosition = vertices[rings[ringIndex, i]];
                ring[i] = AddVertex(sourcePosition, normal, new Vector2(0.5f, 0.5f));
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                AddOrientedTriangle(centerIndex, ring[i], ring[next], normal);
            }
        }

        private void ValidateIndex(int index)
        {
            if (index < 0 || index >= vertices.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Mesh vertex index is out of range.");
            }
        }
    }
}
