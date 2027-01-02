#nullable enable

using System;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Generates original low-poly faceted gem meshes at several LODs. Output is deterministic for a shape/LOD pair.
    /// Meshes are normalized around the origin; instance scale controls world size.
    /// </summary>
    public static class ProceduralGemMeshFactory
    {
        public const int LodCount = 3;

        public static Mesh CreateMesh(GemVisualShapeHint shape, GemVisualLod lod)
        {
            var builder = new ProceduralMeshBuilder();
            int segments = lod switch
            {
                GemVisualLod.Near => 8,
                GemVisualLod.Mid => 6,
                _ => 4
            };

            switch (shape)
            {
                case GemVisualShapeHint.OvalFacetFill:
                    BuildOvalFacet(builder, segments, lod);
                    break;
                case GemVisualShapeHint.RectangularCut:
                    BuildRectangularCut(builder, segments, lod);
                    break;
                case GemVisualShapeHint.CrystalCluster:
                    BuildCrystalCluster(builder, segments, lod);
                    break;
                case GemVisualShapeHint.BrilliantCut:
                    BuildBrilliantCut(builder, segments, lod);
                    break;
                case GemVisualShapeHint.IrregularNugget:
                    BuildIrregularNugget(builder, segments, lod);
                    break;
                default:
                    BuildBrilliantCut(builder, segments, lod);
                    break;
            }

            return builder.BuildMesh($"Gem_{shape}_{lod}");
        }

        public static ulong ComputeMeshChecksum(Mesh mesh)
        {
            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            Vector3[] vertices = mesh.vertices;
            int[] indices = mesh.triangles;
            ulong hash = 1469598103934665603UL;
            unchecked
            {
                for (int i = 0; i < vertices.Length; i++)
                {
                    hash = (hash ^ (uint)Mathf.RoundToInt(vertices[i].x * 100000.0f)) * 1099511628211UL;
                    hash = (hash ^ (uint)Mathf.RoundToInt(vertices[i].y * 100000.0f)) * 1099511628211UL;
                    hash = (hash ^ (uint)Mathf.RoundToInt(vertices[i].z * 100000.0f)) * 1099511628211UL;
                }

                for (int i = 0; i < indices.Length; i++)
                {
                    hash = (hash ^ (uint)indices[i]) * 1099511628211UL;
                }
            }

            return hash;
        }

        private static void BuildBrilliantCut(ProceduralMeshBuilder builder, int sides, GemVisualLod lod)
        {
            Vector3[] table = Ring(sides, 0.23f, 0.27f, 1.0f, 1.0f);
            Vector3[] crown = Ring(sides, 0.46f, 0.09f, 1.0f, 1.0f);
            Vector3[] girdle = Ring(sides, 0.52f, 0.0f, 1.0f, 1.0f);
            Vector3 tableCenter = new Vector3(0.0f, 0.285f, 0.0f);
            Vector3 apex = new Vector3(0.0f, -0.56f, 0.0f);

            AddTopCap(builder, tableCenter, table);
            ConnectRings(builder, crown, table);
            ConnectRings(builder, girdle, crown);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                builder.AddTriangle(girdle[i], girdle[next], apex);
            }
        }

        private static void BuildRectangularCut(ProceduralMeshBuilder builder, int sides, GemVisualLod lod)
        {
            Vector3[] top = Ring(sides, 0.31f, 0.25f, 1.35f, 0.82f);
            Vector3[] shoulder = Ring(sides, 0.45f, 0.10f, 1.35f, 0.82f);
            Vector3[] belly = Ring(sides, 0.49f, -0.03f, 1.35f, 0.82f);
            Vector3[] bottom = Ring(sides, 0.34f, -0.28f, 1.35f, 0.82f);
            Vector3 topCenter = new Vector3(0.0f, 0.265f, 0.0f);
            Vector3 bottomCenter = new Vector3(0.0f, -0.295f, 0.0f);

            AddTopCap(builder, topCenter, top);
            ConnectRings(builder, shoulder, top);
            ConnectRings(builder, belly, shoulder);
            ConnectRings(builder, bottom, belly);
            AddBottomCap(builder, bottomCenter, bottom);
        }

        private static void BuildOvalFacet(ProceduralMeshBuilder builder, int sides, GemVisualLod lod)
        {
            float xScale = 0.78f;
            Vector3[] r0 = Ring(sides, 0.07f, 0.41f, xScale, 1.0f);
            Vector3[] r1 = Ring(sides, 0.36f, 0.28f, xScale, 1.0f);
            Vector3[] r2 = Ring(sides, 0.51f, 0.0f, xScale, 1.0f);
            Vector3[] r3 = Ring(sides, 0.38f, -0.28f, xScale, 1.0f);
            Vector3[] r4 = Ring(sides, 0.07f, -0.42f, xScale, 1.0f);
            AddTopCap(builder, new Vector3(0.0f, 0.425f, 0.0f), r0);
            ConnectRings(builder, r1, r0);
            ConnectRings(builder, r2, r1);
            ConnectRings(builder, r3, r2);
            ConnectRings(builder, r4, r3);
            AddBottomCap(builder, new Vector3(0.0f, -0.435f, 0.0f), r4);
        }

        private static void BuildCrystalCluster(ProceduralMeshBuilder builder, int sides, GemVisualLod lod)
        {
            int crystalCount = lod == GemVisualLod.Near ? 4 : lod == GemVisualLod.Mid ? 3 : 2;
            for (int i = 0; i < crystalCount; i++)
            {
                ulong hash = GemVisualHash.Hash(7211u, (int)GemVisualShapeHint.CrystalCluster, i, (int)lod);
                float angle = i * Mathf.PI * 2.0f / crystalCount + GemVisualHash.Range(hash, -0.25f, 0.25f);
                float radial = i == 0 ? 0.0f : 0.17f + 0.04f * i;
                Vector3 center = new Vector3(Mathf.Cos(angle) * radial, -0.18f, Mathf.Sin(angle) * radial);
                float height = i == 0 ? 0.82f : 0.56f + GemVisualHash.Range(hash ^ 17UL, 0.0f, 0.18f);
                float radius = i == 0 ? 0.18f : 0.12f + GemVisualHash.Range(hash ^ 29UL, 0.0f, 0.045f);
                float leanDegrees = i == 0 ? 0.0f : 8.0f + GemVisualHash.Range(hash ^ 43UL, 0.0f, 12.0f);
                Quaternion rotation = GemVisualMath.AxisAngle(new Vector3(Mathf.Cos(angle + 1.3f), 0.0f, Mathf.Sin(angle + 1.3f)), leanDegrees) * GemVisualMath.EulerZxy(0.0f, angle * Mathf.Rad2Deg, 0.0f);
                AddHexCrystal(builder, center, rotation, height, radius, Mathf.Max(3, sides - 4));
            }
        }

        private static void BuildIrregularNugget(ProceduralMeshBuilder builder, int sides, GemVisualLod lod)
        {
            Vector3[] axes =
            {
                new Vector3(0.52f, 0.0f, 0.0f),
                new Vector3(-0.48f, 0.0f, 0.0f),
                new Vector3(0.0f, 0.42f, 0.0f),
                new Vector3(0.0f, -0.39f, 0.0f),
                new Vector3(0.0f, 0.0f, 0.48f),
                new Vector3(0.0f, 0.0f, -0.50f)
            };

            for (int i = 0; i < axes.Length; i++)
            {
                ulong hash = GemVisualHash.Hash(9317u, (int)GemVisualShapeHint.IrregularNugget, i, (int)lod);
                float multiplier = GemVisualHash.Range(hash, 0.82f, 1.16f);
                Vector3 tangentJitter = new Vector3(
                    GemVisualHash.Range(hash ^ 3UL, -0.08f, 0.08f),
                    GemVisualHash.Range(hash ^ 5UL, -0.06f, 0.06f),
                    GemVisualHash.Range(hash ^ 7UL, -0.08f, 0.08f));
                axes[i] = axes[i] * multiplier + tangentJitter * 0.35f;
            }

            int[,] faces =
            {
                { 2, 0, 4 }, { 2, 4, 1 }, { 2, 1, 5 }, { 2, 5, 0 },
                { 3, 4, 0 }, { 3, 1, 4 }, { 3, 5, 1 }, { 3, 0, 5 }
            };

            for (int i = 0; i < faces.GetLength(0); i++)
            {
                AddTriangleOutward(builder, axes[faces[i, 0]], axes[faces[i, 1]], axes[faces[i, 2]], Vector3.zero);
            }
        }

        private static void AddHexCrystal(ProceduralMeshBuilder builder, Vector3 center, Quaternion rotation, float height, float radius, int sides)
        {
            Vector3[] bottom = new Vector3[sides];
            Vector3[] middle = new Vector3[sides];
            Vector3[] shoulder = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2.0f / sides;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
                bottom[i] = center + rotation * (radial * radius + new Vector3(0.0f, -height * 0.5f, 0.0f));
                middle[i] = center + rotation * (radial * radius + new Vector3(0.0f, height * 0.05f, 0.0f));
                shoulder[i] = center + rotation * (radial * radius * 0.72f + new Vector3(0.0f, height * 0.28f, 0.0f));
            }

            Vector3 bottomCenter = center + rotation * new Vector3(0.0f, -height * 0.52f, 0.0f);
            Vector3 apex = center + rotation * new Vector3(0.0f, height * 0.5f, 0.0f);
            AddBottomCap(builder, bottomCenter, bottom);
            ConnectRings(builder, middle, bottom);
            ConnectRings(builder, shoulder, middle);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                AddTriangleOutward(builder, shoulder[i], shoulder[next], apex, center);
            }
        }

        private static Vector3[] Ring(int sides, float radius, float y, float xScale, float zScale)
        {
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2.0f / sides;
                ring[i] = new Vector3(Mathf.Cos(angle) * radius * xScale, y, Mathf.Sin(angle) * radius * zScale);
            }

            return ring;
        }

        private static void ConnectRings(ProceduralMeshBuilder builder, Vector3[] lower, Vector3[] upper)
        {
            int sides = lower.Length;
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                builder.AddQuad(lower[i], upper[i], upper[next], lower[next]);
            }
        }

        private static void AddTopCap(ProceduralMeshBuilder builder, Vector3 center, Vector3[] ring)
        {
            for (int i = 0; i < ring.Length; i++)
            {
                int next = (i + 1) % ring.Length;
                builder.AddTriangle(center, ring[next], ring[i]);
            }
        }

        private static void AddBottomCap(ProceduralMeshBuilder builder, Vector3 center, Vector3[] ring)
        {
            for (int i = 0; i < ring.Length; i++)
            {
                int next = (i + 1) % ring.Length;
                builder.AddTriangle(center, ring[i], ring[next]);
            }
        }

        private static void AddTriangleOutward(ProceduralMeshBuilder builder, Vector3 a, Vector3 b, Vector3 c, Vector3 interior)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            Vector3 centroid = (a + b + c) / 3.0f;
            if (Vector3.Dot(normal, centroid - interior) < 0.0f)
            {
                builder.AddTriangle(a, c, b);
            }
            else
            {
                builder.AddTriangle(a, b, c);
            }
        }
    }
}
