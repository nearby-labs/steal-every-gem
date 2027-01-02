#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>Static validation helpers shared by lane tests and future editor validation menus.</summary>
    public static class GemVisualValidation
    {
        public static bool ValidateProceduralMesh(Mesh mesh, int maxTriangles, List<string> errors)
        {
            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            int startErrorCount = errors.Count;
            Vector3[] vertices = mesh.vertices;
            int[] indices = mesh.triangles;
            Vector3[] normals = mesh.normals;
            if (vertices.Length == 0)
            {
                errors.Add($"{mesh.name}: mesh has no vertices.");
            }

            if (indices.Length == 0 || indices.Length % 3 != 0)
            {
                errors.Add($"{mesh.name}: mesh index count {indices.Length} is not a nonzero triangle list.");
            }

            int triangleCount = indices.Length / 3;
            if (triangleCount > maxTriangles)
            {
                errors.Add($"{mesh.name}: triangle count {triangleCount} exceeds budget {maxTriangles}.");
            }

            if (normals.Length != vertices.Length)
            {
                errors.Add($"{mesh.name}: normal count {normals.Length} does not match vertex count {vertices.Length}.");
            }

            for (int i = 0; i < vertices.Length; i++)
            {
                if (!IsFinite(vertices[i]))
                {
                    errors.Add($"{mesh.name}: vertex {i} is not finite.");
                    break;
                }
            }

            for (int i = 0; i < normals.Length; i++)
            {
                if (!IsFinite(normals[i]) || normals[i].sqrMagnitude < 0.5f)
                {
                    errors.Add($"{mesh.name}: normal {i} is invalid.");
                    break;
                }
            }

            for (int i = 0; i < indices.Length; i++)
            {
                if (indices[i] < 0 || indices[i] >= vertices.Length)
                {
                    errors.Add($"{mesh.name}: index {i} is outside the vertex buffer.");
                    break;
                }
            }

            Bounds bounds = mesh.bounds;
            if (!IsFinite(bounds.center) || !IsFinite(bounds.size) || bounds.size.x <= 0.0f || bounds.size.y <= 0.0f || bounds.size.z <= 0.0f)
            {
                errors.Add($"{mesh.name}: bounds are invalid or empty.");
            }

            return errors.Count == startErrorCount;
        }

        public static bool ValidateBuildResult(GemDensityVisualBuildResult result, GemVisualQualitySettings settings, List<string> errors)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            int startErrorCount = errors.Count;
            if (result.GeneratedInstanceCount > settings.MaxShellInstances)
            {
                errors.Add($"visual shell instances {result.GeneratedInstanceCount} exceed budget {settings.MaxShellInstances}.");
            }

            if (result.GeneratedInstanceCount != result.Instances.Length)
            {
                errors.Add($"visual instance count metadata {result.GeneratedInstanceCount} does not match array length {result.Instances.Length}.");
            }

            if (result.LogicalRemainingCount < 0L || result.LogicalOriginalCount < result.LogicalRemainingCount)
            {
                errors.Add("logical gem totals are inconsistent.");
            }

            for (int i = 0; i < result.Instances.Length; i++)
            {
                GemVisualInstance instance = result.Instances[i];
                if (!IsFinite(instance.Position) || instance.Scale <= 0.0f || !IsFinite(instance.Scale))
                {
                    errors.Add($"visual instance {i} has invalid transform data.");
                    break;
                }
            }

            for (int chamber = 0; chamber < result.Chambers.Length; chamber++)
            {
                GemVisualChamberField field = result.Chambers[chamber];
                if (field.InstanceStart < 0 || field.InstanceCount < 0 || field.InstanceStart + field.InstanceCount > result.Instances.Length)
                {
                    errors.Add($"chamber {field.Chamber} visual instance range is invalid.");
                }
            }

            return errors.Count == startErrorCount;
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
