using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.World.SpikeVault
{
    internal static class VaultArchitectureMeshFactory
    {
        public static Mesh CreateLobbyFloorMesh(VaultPrototypeDefinition definition)
        {
            ValidateDefinition(definition);
            int angularSegments = Mathf.Max(32, definition.radialSegments);
            int rings = Mathf.Max(2, definition.floorTransitionRings);
            int rowLength = rings + 1;
            var builder = new ProceduralMeshBuilder();
            int[,] grid = new int[angularSegments + 1, rowLength];
            float halfWidth = definition.lobbyWidth * 0.5f;
            float halfDepth = definition.lobbyDepth * 0.5f;

            for (int segment = 0; segment <= angularSegments; segment++)
            {
                float theta = segment / (float)angularSegments * Mathf.PI * 2f;
                float innerRadius = VaultPitGeometry.EvaluatePlanRadius(
                    theta,
                    definition.pitSemiWidth,
                    definition.pitSemiDepth,
                    definition.pitPlan);
                float outerRadius = VaultPitGeometry.EvaluateRectangleRadius(theta, halfWidth, halfDepth);
                if (outerRadius <= innerRadius + definition.pitRimWidth)
                {
                    throw new InvalidOperationException(
                        "The lobby rectangle must fully contain the pit plus its brass rim.");
                }

                for (int ring = 0; ring <= rings; ring++)
                {
                    float t = ring / (float)rings;
                    float radius = Mathf.Lerp(innerRadius, outerRadius, t);
                    Vector3 position = new Vector3(
                        Mathf.Cos(theta) * radius,
                        0f,
                        Mathf.Sin(theta) * radius);
                    Vector2 uv = new Vector2(
                        position.x / (definition.checkerTileSize * 2f),
                        position.z / (definition.checkerTileSize * 2f));
                    grid[segment, ring] = builder.AddVertex(position, Vector3.up, uv);
                }
            }

            for (int segment = 0; segment < angularSegments; segment++)
            {
                for (int ring = 0; ring < rings; ring++)
                {
                    int a = grid[segment, ring];
                    int b = grid[segment + 1, ring];
                    int c = grid[segment + 1, ring + 1];
                    int d = grid[segment, ring + 1];
                    builder.AddQuadIndices(a, b, c, d, Vector3.up);
                }
            }

            return builder.BuildMesh("VaultLobby_CheckerFloorProcedural");
        }

        public static Mesh CreatePitWallMesh(VaultPrototypeDefinition definition)
        {
            ValidateDefinition(definition);
            int angularSegments = Mathf.Max(32, definition.radialSegments);
            const int verticalRows = 4;
            var builder = new ProceduralMeshBuilder();
            int[,] grid = new int[angularSegments + 1, verticalRows + 1];
            float circumferenceTiles = angularSegments / 8f;

            for (int segment = 0; segment <= angularSegments; segment++)
            {
                float theta = segment / (float)angularSegments * Mathf.PI * 2f;
                float radius = VaultPitGeometry.EvaluatePlanRadius(
                    theta,
                    definition.pitSemiWidth,
                    definition.pitSemiDepth,
                    definition.pitPlan) - 0.035f;
                Vector3 outward = VaultPitGeometry.EvaluatePlanOutwardNormal(
                    theta,
                    definition.pitSemiWidth,
                    definition.pitSemiDepth,
                    definition.pitPlan);
                Vector3 inward = -outward;
                float u = VaultPitGeometry.NormalizeAngle01(theta) * circumferenceTiles;

                for (int row = 0; row <= verticalRows; row++)
                {
                    float depthT = row / (float)verticalRows;
                    float y = Mathf.Lerp(0f, -definition.pitDepth, depthT);
                    Vector3 position = new Vector3(outward.x * radius, y, outward.z * radius);
                    grid[segment, row] = builder.AddVertex(
                        position,
                        inward,
                        new Vector2(u, depthT * Mathf.Max(1f, definition.pitDepth / 1.6f)));
                }
            }

            for (int segment = 0; segment < angularSegments; segment++)
            {
                float midTheta = (segment + 0.5f) / angularSegments * Mathf.PI * 2f;
                Vector3 inward = -VaultPitGeometry.EvaluatePlanOutwardNormal(
                    midTheta,
                    definition.pitSemiWidth,
                    definition.pitSemiDepth,
                    definition.pitPlan);
                for (int row = 0; row < verticalRows; row++)
                {
                    int a = grid[segment, row];
                    int b = grid[segment + 1, row];
                    int c = grid[segment + 1, row + 1];
                    int d = grid[segment, row + 1];
                    builder.AddQuadIndices(a, b, c, d, inward);
                }
            }

            return builder.BuildMesh("VaultPit_BlackGreenWallProcedural");
        }

        public static Mesh CreatePitFloorMesh(VaultPrototypeDefinition definition)
        {
            ValidateDefinition(definition);
            int angularSegments = Mathf.Max(32, definition.radialSegments);
            var builder = new ProceduralMeshBuilder();
            float y = -definition.pitDepth;
            int center = builder.AddVertex(new Vector3(0f, y, 0f), Vector3.up, new Vector2(0.5f, 0.5f));
            int[] ring = new int[angularSegments + 1];

            for (int segment = 0; segment <= angularSegments; segment++)
            {
                float theta = segment / (float)angularSegments * Mathf.PI * 2f;
                Vector3 position = VaultPitGeometry.EvaluatePlanPosition(
                    theta,
                    definition.pitSemiWidth,
                    definition.pitSemiDepth,
                    definition.pitPlan,
                    y,
                    -0.04f);
                Vector2 uv = new Vector2(
                    position.x / (definition.pitSemiWidth * 2f) + 0.5f,
                    position.z / (definition.pitSemiDepth * 2f) + 0.5f);
                ring[segment] = builder.AddVertex(position, Vector3.up, uv);
            }

            for (int segment = 0; segment < angularSegments; segment++)
            {
                builder.AddOrientedTriangle(center, ring[segment], ring[segment + 1], Vector3.up);
            }

            return builder.BuildMesh("VaultPit_FloorProcedural");
        }

        public static Mesh CreatePitRimMesh(VaultPrototypeDefinition definition)
        {
            ValidateDefinition(definition);
            int angularSegments = Mathf.Max(32, definition.radialSegments);
            var builder = new ProceduralMeshBuilder();
            int[,] grid = new int[angularSegments + 1, 2];

            for (int segment = 0; segment <= angularSegments; segment++)
            {
                float theta = segment / (float)angularSegments * Mathf.PI * 2f;
                Vector3 direction = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                float radius = VaultPitGeometry.EvaluatePlanRadius(
                    theta,
                    definition.pitSemiWidth,
                    definition.pitSemiDepth,
                    definition.pitPlan);

                for (int row = 0; row < 2; row++)
                {
                    float offset = Mathf.Lerp(-0.03f, definition.pitRimWidth, row);
                    Vector3 position = direction * (radius + offset);
                    position.y = definition.pitRimHeight;
                    grid[segment, row] = builder.AddVertex(
                        position,
                        Vector3.up,
                        new Vector2(position.x * 0.35f, position.z * 0.35f));
                }
            }

            for (int segment = 0; segment < angularSegments; segment++)
            {
                builder.AddQuadIndices(
                    grid[segment, 0],
                    grid[segment + 1, 0],
                    grid[segment + 1, 1],
                    grid[segment, 1],
                    Vector3.up);
            }

            return builder.BuildMesh("VaultPit_BrassRimProcedural");
        }

        public static Mesh CreateBannerMesh(float width, float height, float waveAmplitude)
        {
            if (width <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Banner width must be positive.");
            }

            if (height <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "Banner height must be positive.");
            }

            const int columns = 6;
            const int rows = 12;
            var builder = new ProceduralMeshBuilder();
            int[,] grid = new int[columns + 1, rows + 1];

            for (int row = 0; row <= rows; row++)
            {
                float v = row / (float)rows;
                float taper = Mathf.Lerp(1f, 0.84f, v);
                for (int column = 0; column <= columns; column++)
                {
                    float u = column / (float)columns;
                    float x = (u - 0.5f) * width * taper;
                    float y = -v * height;
                    float z = Mathf.Sin((u * 2f + v * 3.5f) * Mathf.PI) * waveAmplitude;
                    grid[column, row] = builder.AddVertex(
                        new Vector3(x, y, z),
                        Vector3.forward,
                        new Vector2(u, v));
                }
            }

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    builder.AddQuadIndices(
                        grid[column, row],
                        grid[column + 1, row],
                        grid[column + 1, row + 1],
                        grid[column, row + 1],
                        Vector3.forward);
                }
            }

            return builder.BuildMesh("VaultBanner_ClothProcedural");
        }

        public static Mesh CreateDiamondEmblemMesh(float width, float height)
        {
            var builder = new ProceduralMeshBuilder();
            builder.AddVerticalPolygon(
                new[]
                {
                    new Vector2(0f, height * 0.5f),
                    new Vector2(width * 0.5f, 0f),
                    new Vector2(0f, -height * 0.5f),
                    new Vector2(-width * 0.5f, 0f)
                },
                0f,
                Vector3.forward,
                0.8f);
            return builder.BuildMesh("VaultBanner_GemEmblemProcedural");
        }

        public static Mesh CreateLightShaftMesh(VaultPrototypeDefinition definition)
        {
            ValidateDefinition(definition);
            const int angularSegments = 40;
            const int verticalRows = 5;
            var builder = new ProceduralMeshBuilder();

            AddShaftSurface(builder, definition, angularSegments, verticalRows, 1f);
            AddShaftSurface(builder, definition, angularSegments, verticalRows, -1f);
            return builder.BuildMesh("VaultSkylight_VolumeProcedural");
        }

        public static List<Vector3> CreatePitLoopPath(
            VaultPrototypeDefinition definition,
            float y,
            float radialOffset,
            int pointCount)
        {
            ValidateDefinition(definition);
            pointCount = Mathf.Max(8, pointCount);
            var points = new List<Vector3>(pointCount);
            for (int i = 0; i < pointCount; i++)
            {
                float theta = i / (float)pointCount * Mathf.PI * 2f;
                points.Add(VaultPitGeometry.EvaluatePlanPosition(
                    theta,
                    definition.pitSemiWidth,
                    definition.pitSemiDepth,
                    definition.pitPlan,
                    y,
                    radialOffset));
            }

            return points;
        }

        public static bool TryValidateMesh(Mesh mesh, out string error)
        {
            if (mesh == null)
            {
                error = "Mesh is null.";
                return false;
            }

            if (mesh.vertexCount == 0)
            {
                error = mesh.name + " has no vertices.";
                return false;
            }

            int[] triangles = mesh.triangles;
            if (triangles.Length == 0 || triangles.Length % 3 != 0)
            {
                error = mesh.name + " has an invalid triangle list.";
                return false;
            }

            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            if (normals.Length != vertices.Length)
            {
                error = mesh.name + " has mismatched vertex and normal counts.";
                return false;
            }

            for (int i = 0; i < triangles.Length; i++)
            {
                if (triangles[i] < 0 || triangles[i] >= vertices.Length)
                {
                    error = mesh.name + " has an out-of-range triangle index at " + i + ".";
                    return false;
                }
            }

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 vertex = vertices[i];
                Vector3 normal = normals[i];
                if (!IsFinite(vertex.x) || !IsFinite(vertex.y) || !IsFinite(vertex.z))
                {
                    error = mesh.name + " contains a non-finite vertex at index " + i + ".";
                    return false;
                }

                if (!IsFinite(normal.x) || !IsFinite(normal.y) || !IsFinite(normal.z))
                {
                    error = mesh.name + " contains a non-finite normal at index " + i + ".";
                    return false;
                }
            }

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                Vector3 geometricNormal = Vector3.Cross(
                    vertices[triangles[i + 1]] - vertices[triangles[i]],
                    vertices[triangles[i + 2]] - vertices[triangles[i]]);
                Vector3 assignedNormal = normals[triangles[i]] + normals[triangles[i + 1]] + normals[triangles[i + 2]];
                if (Vector3.Dot(geometricNormal, assignedNormal) < -0.0001f)
                {
                    error = mesh.name + " has triangle winding opposing its normals at triangle " + (i / 3) + ".";
                    return false;
                }
            }

            if (mesh.bounds.extents.x < 0f || mesh.bounds.extents.y < 0f || mesh.bounds.extents.z < 0f)
            {
                error = mesh.name + " has invalid bounds.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static void AddShaftSurface(
            ProceduralMeshBuilder builder,
            VaultPrototypeDefinition definition,
            int angularSegments,
            int verticalRows,
            float normalSign)
        {
            int[,] grid = new int[angularSegments + 1, verticalRows + 1];
            for (int segment = 0; segment <= angularSegments; segment++)
            {
                float theta = segment / (float)angularSegments * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                for (int row = 0; row <= verticalRows; row++)
                {
                    float t = row / (float)verticalRows;
                    float y = Mathf.Lerp(0f, definition.skylightHeight, t);
                    float radius = Mathf.Lerp(
                        definition.skylightBottomRadius,
                        definition.skylightTopRadius,
                        t);
                    Vector3 position = new Vector3(
                        definition.skylightOffset.x + radial.x * radius,
                        y + 0.2f,
                        definition.skylightOffset.y + radial.z * radius);
                    Vector3 normal = (radial - Vector3.up * 0.22f).normalized * normalSign;
                    grid[segment, row] = builder.AddVertex(
                        position,
                        normal,
                        new Vector2(segment / (float)angularSegments * 3f, t));
                }
            }

            for (int segment = 0; segment < angularSegments; segment++)
            {
                float midTheta = (segment + 0.5f) / angularSegments * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(midTheta), 0f, Mathf.Sin(midTheta)) * normalSign;
                for (int row = 0; row < verticalRows; row++)
                {
                    builder.AddQuadIndices(
                        grid[segment, row],
                        grid[segment + 1, row],
                        grid[segment + 1, row + 1],
                        grid[segment, row + 1],
                        outward);
                }
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void ValidateDefinition(VaultPrototypeDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
        }
    }
}
