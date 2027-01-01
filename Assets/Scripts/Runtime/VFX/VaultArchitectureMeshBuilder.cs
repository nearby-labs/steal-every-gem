#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.VFX
{
    public sealed class VaultArchitectureMeshSet : IDisposable
    {
        public VaultArchitectureMeshSet(Mesh stoneFloor, Mesh enamelWall, Mesh brassDetails, Mesh blackMetal, Mesh carpet, Mesh lampGlass)
        {
            StoneFloor = stoneFloor;
            EnamelWall = enamelWall;
            BrassDetails = brassDetails;
            BlackMetal = blackMetal;
            Carpet = carpet;
            LampGlass = lampGlass;
        }

        public Mesh StoneFloor { get; }
        public Mesh EnamelWall { get; }
        public Mesh BrassDetails { get; }
        public Mesh BlackMetal { get; }
        public Mesh Carpet { get; }
        public Mesh LampGlass { get; }

        public VaultArchitectureStats GetStats()
        {
            int vertices = StoneFloor.vertexCount + EnamelWall.vertexCount + BrassDetails.vertexCount + BlackMetal.vertexCount + Carpet.vertexCount + LampGlass.vertexCount;
            int triangles = (StoneFloor.triangles.Length + EnamelWall.triangles.Length + BrassDetails.triangles.Length + BlackMetal.triangles.Length + Carpet.triangles.Length + LampGlass.triangles.Length) / 3;
            return new VaultArchitectureStats(6, vertices, triangles, 6);
        }

        public void Dispose()
        {
            Destroy(StoneFloor);
            Destroy(EnamelWall);
            Destroy(BrassDetails);
            Destroy(BlackMetal);
            Destroy(Carpet);
            Destroy(LampGlass);
        }

        private static void Destroy(Mesh mesh)
        {
            if (mesh != null)
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }

    /// <summary>
    /// Procedural source-clean machine-age vault kit: annular floors, hollow ceramic shell, brass rail/inlay/ribs,
    /// black support metal, radial carpet runners, and pendant lamp crystals.
    /// </summary>
    public static class VaultArchitectureMeshBuilder
    {
        public static VaultArchitectureMeshSet BuildAll(VaultArchitectureSpec spec)
        {
            if (!spec.Validate())
            {
                throw new ArgumentException("Vault architecture specification is invalid.", nameof(spec));
            }

            return new VaultArchitectureMeshSet(
                BuildStoneFloor(spec),
                BuildEnamelWall(spec),
                BuildBrassDetails(spec),
                BuildBlackMetal(spec),
                BuildCarpet(spec),
                BuildLampGlass(spec));
        }

        public static Mesh BuildStoneFloor(VaultArchitectureSpec spec)
        {
            var builder = new ProceduralMeshBuilder();
            builder.AddRingBand(spec.PitRadius + 0.18f, spec.LobbyOuterRadius - 0.32f, 0.0f, spec.RadialSegments);

            float stepDepth = spec.PitDepth * 0.16f;
            float terraceWidth = Mathf.Min(1.1f, spec.PitRadius / (spec.TerraceCount + 2.0f));
            for (int terrace = 0; terrace < spec.TerraceCount; terrace++)
            {
                float outer = spec.PitRadius - terrace * terraceWidth;
                float inner = outer - terraceWidth * 0.72f;
                float y = -0.12f - terrace * stepDepth;
                builder.AddRingBand(inner, outer, y, spec.RadialSegments);
            }

            builder.AddRingBand(spec.PitRadius * 0.18f, spec.PitRadius * 0.28f, -spec.PitDepth * 0.72f, Mathf.Max(32, spec.RadialSegments / 2));
            return builder.BuildMesh($"VaultStoneFloor_{spec.Chamber}");
        }

        public static Mesh BuildEnamelWall(VaultArchitectureSpec spec)
        {
            var builder = new ProceduralMeshBuilder();
            float outerRadius = spec.LobbyOuterRadius;
            float thickness = 0.42f;
            AddHollowCylinder(builder, outerRadius - thickness, outerRadius, 0.0f, spec.WallHeight, spec.RadialSegments);

            int panelCount = spec.RibCount;
            for (int i = 0; i < panelCount; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2.0f / panelCount;
                float radius = outerRadius - thickness - 0.012f;
                Vector3 center = new Vector3(Mathf.Cos(angle) * radius, spec.WallHeight * 0.42f, Mathf.Sin(angle) * radius);
                float panelWidth = Mathf.Max(0.42f, outerRadius * Mathf.PI * 2.0f / panelCount * 0.56f);
                Quaternion rotation = GemVisualMath.EulerZxy(0.0f, 90.0f - angle * Mathf.Rad2Deg, 0.0f);
                builder.AddBox(center, new Vector3(0.045f, spec.WallHeight * 0.58f, panelWidth), rotation);
            }

            return builder.BuildMesh($"VaultEnamelWall_{spec.Chamber}");
        }

        public static Mesh BuildBrassDetails(VaultArchitectureSpec spec)
        {
            var builder = new ProceduralMeshBuilder();
            float railRadius = spec.PitRadius + 0.28f;
            float railBaseY = 0.08f;
            float railTopY = 1.08f;
            int railSegments = spec.RailPostCount * 2;

            for (int i = 0; i < railSegments; i++)
            {
                float a0 = i * Mathf.PI * 2.0f / railSegments;
                float a1 = (i + 1) * Mathf.PI * 2.0f / railSegments;
                Vector3 top0 = Polar(railRadius, a0, railTopY);
                Vector3 top1 = Polar(railRadius, a1, railTopY);
                Vector3 mid0 = Polar(railRadius, a0, railBaseY + 0.58f);
                Vector3 mid1 = Polar(railRadius, a1, railBaseY + 0.58f);
                AddBeam(builder, top0, top1, 0.11f);
                AddBeam(builder, mid0, mid1, 0.065f);
            }

            for (int i = 0; i < spec.RailPostCount; i++)
            {
                float angle = i * Mathf.PI * 2.0f / spec.RailPostCount;
                Vector3 bottom = Polar(railRadius, angle, railBaseY);
                Vector3 top = Polar(railRadius, angle, railTopY + 0.05f);
                AddBeam(builder, bottom, top, 0.095f);
            }

            int inlayCount = spec.RibCount / 2;
            for (int i = 0; i < inlayCount; i++)
            {
                float angle = i * Mathf.PI * 2.0f / inlayCount;
                float inner = spec.PitRadius + 1.25f;
                float outer = spec.LobbyOuterRadius - 1.0f;
                Vector3 start = Polar(inner, angle, 0.026f);
                Vector3 end = Polar(outer, angle, 0.026f);
                AddBeam(builder, start, end, 0.075f);
            }

            builder.AddRingBand(spec.PitRadius + 0.55f, spec.PitRadius + 0.68f, 0.032f, spec.RadialSegments);
            builder.AddRingBand(spec.LobbyOuterRadius - 1.12f, spec.LobbyOuterRadius - 0.98f, 0.032f, spec.RadialSegments);

            for (int i = 0; i < spec.RibCount; i++)
            {
                float angle = i * Mathf.PI * 2.0f / spec.RibCount;
                float wallRadius = spec.LobbyOuterRadius - 0.52f;
                Vector3 bottom = Polar(wallRadius, angle, 0.05f);
                Vector3 top = Polar(wallRadius, angle, spec.WallHeight * 0.86f);
                AddBeam(builder, bottom, top, 0.13f);

                Vector3 archStart = Polar(wallRadius, angle, spec.WallHeight * 0.80f);
                Vector3 archEnd = Polar(spec.PitRadius + 1.2f, angle, spec.WallHeight * 0.96f);
                AddBeam(builder, archStart, archEnd, 0.16f);
            }

            float hatchRadius = spec.PitRadius * 0.28f;
            builder.AddRingBand(hatchRadius * 0.78f, hatchRadius, -spec.PitDepth * 0.70f, Mathf.Max(32, spec.RadialSegments / 2));
            return builder.BuildMesh($"VaultBrassDetails_{spec.Chamber}");
        }

        public static Mesh BuildBlackMetal(VaultArchitectureSpec spec)
        {
            var builder = new ProceduralMeshBuilder();
            float wallRadius = spec.LobbyOuterRadius - 0.46f;
            int grateLines = spec.RibCount / 2;
            for (int i = 0; i < grateLines; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2.0f / grateLines;
                Vector3 bottom = Polar(wallRadius, angle, spec.WallHeight * 0.13f);
                Vector3 top = Polar(wallRadius, angle, spec.WallHeight * 0.79f);
                AddBeam(builder, bottom, top, 0.035f);
            }

            for (int band = 0; band < 4; band++)
            {
                float y = spec.WallHeight * (0.18f + band * 0.16f);
                int segments = spec.RibCount;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2.0f / segments;
                    float a1 = (i + 1) * Mathf.PI * 2.0f / segments;
                    AddBeam(builder, Polar(wallRadius, a0, y), Polar(wallRadius, a1, y), 0.032f);
                }
            }

            int chainCount = Mathf.Max(6, spec.RibCount / 4);
            for (int chain = 0; chain < chainCount; chain++)
            {
                float angle = chain * Mathf.PI * 2.0f / chainCount + 0.11f;
                float radius = spec.PitRadius + 1.05f;
                Vector3 top = Polar(radius, angle, spec.WallHeight * 0.92f);
                int links = 7 + chain % 3;
                for (int link = 0; link < links; link++)
                {
                    Vector3 center = top + new Vector3(0.0f, -link * 0.23f, 0.0f);
                    Quaternion rotation = GemVisualMath.EulerZxy(0.0f, angle * Mathf.Rad2Deg + (link & 1) * 90.0f, 0.0f);
                    builder.AddBox(center, new Vector3(0.065f, 0.16f, 0.12f), rotation);
                }
            }

            return builder.BuildMesh($"VaultBlackMetal_{spec.Chamber}");
        }

        public static Mesh BuildCarpet(VaultArchitectureSpec spec)
        {
            var builder = new ProceduralMeshBuilder();
            float inner = spec.PitRadius + 0.95f;
            float outer = spec.LobbyOuterRadius - 1.55f;
            float length = outer - inner;
            float centerRadius = (inner + outer) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 center = Polar(centerRadius, angle, 0.018f);
                Quaternion rotation = GemVisualMath.EulerZxy(0.0f, 90.0f - angle * Mathf.Rad2Deg, 0.0f);
                builder.AddBox(center, new Vector3(1.22f, 0.026f, length), rotation);

                Vector3 medallionCenter = Polar(inner + 0.55f, angle, 0.035f);
                builder.AddBox(medallionCenter, new Vector3(1.55f, 0.018f, 0.72f), rotation * GemVisualMath.EulerZxy(0.0f, 45.0f, 0.0f));
            }

            return builder.BuildMesh($"VaultCarpet_{spec.Chamber}");
        }

        public static Mesh BuildLampGlass(VaultArchitectureSpec spec)
        {
            var builder = new ProceduralMeshBuilder();
            int lampCount = Mathf.Max(6, spec.RibCount / 3);
            float radius = Mathf.Lerp(spec.PitRadius, spec.LobbyOuterRadius, 0.67f);
            for (int i = 0; i < lampCount; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2.0f / lampCount;
                Vector3 center = Polar(radius, angle, spec.WallHeight * 0.66f);
                AddOctahedron(builder, center, new Vector3(0.28f, 0.52f, 0.28f), spec.Seed + (uint)i * 17u);
            }

            return builder.BuildMesh($"VaultLampGlass_{spec.Chamber}");
        }

        private static void AddHollowCylinder(ProceduralMeshBuilder builder, float innerRadius, float outerRadius, float bottomY, float topY, int segments)
        {
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2.0f / segments;
                float a1 = (i + 1) * Mathf.PI * 2.0f / segments;
                Vector3 outerBottom0 = Polar(outerRadius, a0, bottomY);
                Vector3 outerBottom1 = Polar(outerRadius, a1, bottomY);
                Vector3 outerTop0 = Polar(outerRadius, a0, topY);
                Vector3 outerTop1 = Polar(outerRadius, a1, topY);
                Vector3 innerBottom0 = Polar(innerRadius, a0, bottomY);
                Vector3 innerBottom1 = Polar(innerRadius, a1, bottomY);
                Vector3 innerTop0 = Polar(innerRadius, a0, topY);
                Vector3 innerTop1 = Polar(innerRadius, a1, topY);

                builder.AddQuad(outerBottom0, outerTop0, outerTop1, outerBottom1);
                builder.AddQuad(innerBottom0, innerBottom1, innerTop1, innerTop0);
                builder.AddQuad(innerTop0, innerTop1, outerTop1, outerTop0);
                builder.AddQuad(innerBottom0, outerBottom0, outerBottom1, innerBottom1);
            }
        }

        private static void AddBeam(ProceduralMeshBuilder builder, Vector3 start, Vector3 end, float thickness)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length <= 0.0001f)
            {
                return;
            }

            Quaternion rotation = Quaternion.FromToRotation(Vector3.forward, delta.normalized);
            builder.AddBox((start + end) * 0.5f, new Vector3(thickness, thickness, length), rotation);
        }

        private static void AddOctahedron(ProceduralMeshBuilder builder, Vector3 center, Vector3 halfExtents, uint seed)
        {
            float jitter = GemVisualHash.Range(GemVisualHash.Hash(seed, 713), -0.035f, 0.035f);
            Vector3 px = center + new Vector3(halfExtents.x, 0.0f, 0.0f);
            Vector3 nx = center - new Vector3(halfExtents.x, 0.0f, 0.0f);
            Vector3 py = center + new Vector3(0.0f, halfExtents.y + jitter, 0.0f);
            Vector3 ny = center - new Vector3(0.0f, halfExtents.y, 0.0f);
            Vector3 pz = center + new Vector3(0.0f, 0.0f, halfExtents.z);
            Vector3 nz = center - new Vector3(0.0f, 0.0f, halfExtents.z);
            AddOutward(builder, py, px, pz, center);
            AddOutward(builder, py, pz, nx, center);
            AddOutward(builder, py, nx, nz, center);
            AddOutward(builder, py, nz, px, center);
            AddOutward(builder, ny, pz, px, center);
            AddOutward(builder, ny, nx, pz, center);
            AddOutward(builder, ny, nz, nx, center);
            AddOutward(builder, ny, px, nz, center);
        }

        private static void AddOutward(ProceduralMeshBuilder builder, Vector3 a, Vector3 b, Vector3 c, Vector3 interior)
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

        private static Vector3 Polar(float radius, float angleRadians, float y)
        {
            return new Vector3(Mathf.Cos(angleRadians) * radius, y, Mathf.Sin(angleRadians) * radius);
        }
    }
}
