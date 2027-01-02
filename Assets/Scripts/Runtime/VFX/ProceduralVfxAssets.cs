#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Original procedural runtime assets. No reference media, textures, meshes, or shader graphs are imported here;
    /// simple source-clean primitives are generated once and shared by pooled visual systems.
    /// </summary>
    public static class ProceduralVfxAssets
    {
        public static Mesh CreateGemShardMesh()
        {
            const int sides = 6;
            const float radius = 0.42f;
            const float ringHalfHeight = 0.22f;
            const float apexHeight = 0.68f;
            var vertices = new List<Vector3>(sides * 12);
            var triangles = new List<int>(sides * 24);
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2.0f / sides;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                bottom[i] = new Vector3(x, -ringHalfHeight, z);
                top[i] = new Vector3(x, ringHalfHeight, z);
            }

            Vector3 bottomApex = new Vector3(0.0f, -apexHeight, 0.0f);
            Vector3 topApex = new Vector3(0.0f, apexHeight, 0.0f);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                AddTriangle(vertices, triangles, bottom[i], top[i], top[next]);
                AddTriangle(vertices, triangles, bottom[i], top[next], bottom[next]);
                AddTriangle(vertices, triangles, top[i], topApex, top[next]);
                AddTriangle(vertices, triangles, bottom[i], bottom[next], bottomApex);
            }

            var mesh = new Mesh { name = "VFX Procedural Gem Shard" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateRingMesh(int segments = 48, float innerRadius = 0.78f, float outerRadius = 1.0f)
        {
            segments = Mathf.Clamp(segments, 8, 128);
            var vertices = new Vector3[segments * 4];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                float a0 = i * Mathf.PI * 2.0f / segments;
                float a1 = next * Mathf.PI * 2.0f / segments;
                Vector3 outer0 = new Vector3(Mathf.Cos(a0) * outerRadius, 0.0f, Mathf.Sin(a0) * outerRadius);
                Vector3 inner0 = new Vector3(Mathf.Cos(a0) * innerRadius, 0.0f, Mathf.Sin(a0) * innerRadius);
                Vector3 outer1 = new Vector3(Mathf.Cos(a1) * outerRadius, 0.0f, Mathf.Sin(a1) * outerRadius);
                Vector3 inner1 = new Vector3(Mathf.Cos(a1) * innerRadius, 0.0f, Mathf.Sin(a1) * innerRadius);
                int v = i * 4;
                vertices[v] = outer0;
                vertices[v + 1] = inner0;
                vertices[v + 2] = outer1;
                vertices[v + 3] = inner1;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }

            var mesh = new Mesh { name = "VFX Procedural Shockwave Ring" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateLightShaftMesh(int segments = 32, float bottomRadius = 0.8f, float topRadius = 2.1f, float height = 5.5f)
        {
            segments = Mathf.Clamp(segments, 8, 96);
            var vertices = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2.0f / segments;
                float cosine = Mathf.Cos(angle);
                float sine = Mathf.Sin(angle);
                vertices[i * 2] = new Vector3(cosine * bottomRadius, 0.0f, sine * bottomRadius);
                vertices[i * 2 + 1] = new Vector3(cosine * topRadius, height, sine * topRadius);
                int next = (i + 1) % segments;
                int t = i * 6;
                int b0 = i * 2;
                int t0 = b0 + 1;
                int b1 = next * 2;
                int t1 = b1 + 1;
                triangles[t] = b0;
                triangles[t + 1] = b1;
                triangles[t + 2] = t0;
                triangles[t + 3] = t0;
                triangles[t + 4] = b1;
                triangles[t + 5] = t1;
            }

            var mesh = new Mesh { name = "VFX Procedural Hatch Light Shaft" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Texture2D CreateSoftCircleTexture(int size = 64)
        {
            size = Mathf.Clamp(size, 16, 256);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1.0f - distance);
                    alpha = alpha * alpha * (3.0f - 2.0f * alpha);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255.0f));
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "VFX Procedural Soft Circle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static Material CreateParticleMaterial(Texture2D texture, bool additive)
        {
            Shader? shader = FindFirstShader(additive
                ? new[] { "Universal Render Pipeline/Particles/Unlit", "Particles/Additive", "Sprites/Default" }
                : new[] { "Universal Render Pipeline/Particles/Unlit", "Particles/Alpha Blended", "Sprites/Default" });
            if (shader == null)
            {
                throw new InvalidOperationException("No suitable particle shader is available for procedural VFX.");
            }

            var material = new Material(shader)
            {
                name = additive ? "VFX Particle Additive" : "VFX Particle Alpha",
                enableInstancing = true
            };
            AssignTexture(material, texture);
            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1.0f);
            }

            if (material.HasProperty("_Blend"))
            {
                material.SetFloat("_Blend", additive ? 2.0f : 0.0f);
            }

            if (material.HasProperty("_Cull"))
            {
                material.SetFloat("_Cull", (float)CullMode.Off);
            }

            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        public static Material CreateUnlitMaterial(Color color, bool transparent, string name)
        {
            Shader? shader = FindFirstShader(transparent
                ? new[] { "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit", "Sprites/Default" }
                : new[] { "Universal Render Pipeline/Unlit", "Standard", "Sprites/Default" });
            if (shader == null)
            {
                throw new InvalidOperationException("No suitable unlit shader is available for procedural VFX.");
            }

            var material = new Material(shader)
            {
                name = name,
                enableInstancing = true
            };
            SetMaterialColor(material, color);
            if (transparent)
            {
                if (material.HasProperty("_Surface"))
                {
                    material.SetFloat("_Surface", 1.0f);
                }

                if (material.HasProperty("_Blend"))
                {
                    material.SetFloat("_Blend", 0.0f);
                }

                if (material.HasProperty("_Cull"))
                {
                    material.SetFloat("_Cull", (float)CullMode.Off);
                }

                material.doubleSidedGI = true;
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }

            return material;
        }

        public static void SetMaterialColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            if (material.HasProperty("_TintColor"))
            {
                material.SetColor("_TintColor", color);
            }
        }

        public static void AssignTexture(Material material, Texture2D texture)
        {
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }

            if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }
        }

        private static Shader? FindFirstShader(string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Shader? shader = Shader.Find(names[i]);
                if (shader != null)
                {
                    return shader;
                }
            }

            return null;
        }

        private static void AddTriangle(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
        {
            int index = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
        }
    }
}
