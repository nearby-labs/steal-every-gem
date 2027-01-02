#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Builds the continuous colored underlay beneath shell instances. The underlay ensures excavation never reveals voids
    /// and carries far-field granular color when individual shell gems are no longer emitted.
    /// </summary>
    public static class GemAggregateSurfaceMesher
    {
        public static Mesh BuildMesh(
            GemVisualChamberField field,
            GemCatalog catalog,
            GemVisualQualitySettings settings,
            string meshName)
        {
            if (field == null)
            {
                throw new ArgumentNullException(nameof(field));
            }

            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (settings == null || !settings.Validate())
            {
                throw new ArgumentException("Valid gem visual quality settings are required.", nameof(settings));
            }

            int radial = settings.AggregateRadialSegments;
            int angular = settings.AggregateAngularSegments;
            int vertexCount = 1 + radial * angular;
            var vertices = new Vector3[vertexCount];
            var colors = new Color32[vertexCount];
            var uvs = new Vector2[vertexCount];
            var indices = new int[angular * (2 * radial - 1) * 3];

            GemDefinition?[] definitions = BuildDefinitionLookup(catalog);
            ChunkLookup lookup = new ChunkLookup(field.Chunks);
            GemVisualComposition fallback = BuildFallbackComposition(field.Chunks);
            float surfaceRelative = field.Frame.SurfaceY - field.Frame.Center.y;

            vertices[0] = new Vector3(0.0f, surfaceRelative, 0.0f);
            uvs[0] = new Vector2(0.5f, 0.5f);
            colors[0] = SampleColor(field, lookup, fallback, definitions, 0.0f, 0.0f, settings.LayoutSeed);

            for (int ring = 1; ring <= radial; ring++)
            {
                float radiusFraction = ring / (float)radial;
                for (int segment = 0; segment < angular; segment++)
                {
                    float angle = segment * Mathf.PI * 2.0f / angular;
                    float x = Mathf.Cos(angle) * radiusFraction * field.Frame.RadiusX;
                    float z = Mathf.Sin(angle) * radiusFraction * field.Frame.RadiusZ;
                    int vertexIndex = 1 + (ring - 1) * angular + segment;
                    float density;
                    Color32 color = SampleColorAndDensity(field, lookup, fallback, definitions, x, z, settings.LayoutSeed, out density);
                    float edgeBowl = -0.08f * radiusFraction * radiusFraction;
                    float excavation = -(1.0f - density) * field.Frame.ExcavationDepth;
                    float undulation = LowFrequencyHeight(x, z, settings.LayoutSeed) * (0.25f + 0.75f * density);
                    vertices[vertexIndex] = new Vector3(x, surfaceRelative + edgeBowl + excavation + undulation, z);
                    colors[vertexIndex] = color;
                    uvs[vertexIndex] = new Vector2(x / (field.Frame.RadiusX * 2.0f) + 0.5f, z / (field.Frame.RadiusZ * 2.0f) + 0.5f);
                }
            }

            int cursor = 0;
            for (int segment = 0; segment < angular; segment++)
            {
                int next = (segment + 1) % angular;
                indices[cursor++] = 0;
                indices[cursor++] = 1 + next;
                indices[cursor++] = 1 + segment;
            }

            for (int ring = 1; ring < radial; ring++)
            {
                int innerStart = 1 + (ring - 1) * angular;
                int outerStart = 1 + ring * angular;
                for (int segment = 0; segment < angular; segment++)
                {
                    int next = (segment + 1) % angular;
                    int inner0 = innerStart + segment;
                    int inner1 = innerStart + next;
                    int outer1 = outerStart + next;
                    int outer0 = outerStart + segment;
                    indices[cursor++] = inner0;
                    indices[cursor++] = inner1;
                    indices[cursor++] = outer1;
                    indices[cursor++] = inner0;
                    indices[cursor++] = outer1;
                    indices[cursor++] = outer0;
                }
            }

            var mesh = new Mesh
            {
                name = meshName,
                indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static int ExpectedVertexCount(GemVisualQualitySettings settings)
        {
            return 1 + settings.AggregateRadialSegments * settings.AggregateAngularSegments;
        }

        public static int ExpectedTriangleCount(GemVisualQualitySettings settings)
        {
            return settings.AggregateAngularSegments * (2 * settings.AggregateRadialSegments - 1);
        }

        private static Color32 SampleColor(
            GemVisualChamberField field,
            ChunkLookup lookup,
            GemVisualComposition fallback,
            GemDefinition?[] definitions,
            float x,
            float z,
            uint seed)
        {
            return SampleColorAndDensity(field, lookup, fallback, definitions, x, z, seed, out _);
        }

        private static Color32 SampleColorAndDensity(
            GemVisualChamberField field,
            ChunkLookup lookup,
            GemVisualComposition fallback,
            GemDefinition?[] definitions,
            float x,
            float z,
            uint seed,
            out float density)
        {
            GemVisualComposition composition = fallback;
            density = 0.0f;
            if (lookup.TrySample(field.Frame, x, z, out GemVisualChunkVisual chunk))
            {
                composition = chunk.Composition.Count > 0 ? chunk.Composition : fallback;
                density = chunk.Density;
            }

            Color mixed = new Color(0.0f, 0.0f, 0.0f, 1.0f);
            float total = 0.0f;
            for (int i = 0; i < composition.Count; i++)
            {
                GemId gem = composition.GetGemAt(i);
                float weight = composition.GetWeightAt(i);
                if ((int)gem >= definitions.Length || definitions[(int)gem] == null)
                {
                    continue;
                }

                GemDefinition definition = definitions[(int)gem]!;
                float vein = VeinNoise(x, z, seed + (uint)gem * 977u);
                Color primary = definition.PrimaryColor;
                Color secondary = definition.SecondaryColor;
                mixed += Color.Lerp(primary, secondary, vein) * weight;
                total += weight;
            }

            if (total <= 0.0f)
            {
                mixed = new Color(0.045f, 0.065f, 0.075f, 1.0f);
            }
            else
            {
                mixed /= total;
            }

            float excavationDarkening = Mathf.Lerp(0.58f, 1.0f, density);
            mixed.r *= excavationDarkening;
            mixed.g *= excavationDarkening;
            mixed.b *= excavationDarkening;
            mixed.a = 1.0f;
            return mixed;
        }

        private static float LowFrequencyHeight(float x, float z, uint seed)
        {
            float a = (seed & 255u) * 0.01f;
            float b = ((seed >> 8) & 255u) * 0.01f;
            return Mathf.Sin(x * 0.71f + a) * Mathf.Cos(z * 0.53f + b) * 0.055f
                + Mathf.Sin((x + z) * 1.37f + b) * 0.018f;
        }

        private static float VeinNoise(float x, float z, uint seed)
        {
            float a = (seed & 1023u) * 0.013f;
            float value = Mathf.Sin(x * 0.93f + a) + Mathf.Sin(z * 1.31f - a * 0.7f) + Mathf.Sin((x - z) * 0.47f + a * 0.31f);
            return Mathf.Clamp01(0.28f + value * 0.16f + 0.28f);
        }

        private static GemVisualComposition BuildFallbackComposition(GemVisualChunkVisual[] chunks)
        {
            var fallback = new GemVisualComposition();
            for (int i = 0; i < chunks.Length; i++)
            {
                GemVisualComposition composition = chunks[i].Composition;
                for (int slot = 0; slot < composition.Count; slot++)
                {
                    fallback.Add(composition.GetGemAt(slot), composition.GetWeightAt(slot) * chunks[i].RemainingCount);
                }
            }

            fallback.Normalize();
            return fallback;
        }

        private static GemDefinition?[] BuildDefinitionLookup(GemCatalog catalog)
        {
            var definitions = new GemDefinition?[16];
            for (int i = 1; i < definitions.Length; i++)
            {
                if (catalog.TryGet((GemId)i, out GemDefinition definition))
                {
                    definitions[i] = definition;
                }
            }

            return definitions;
        }

        private sealed class ChunkLookup
        {
            private readonly Dictionary<long, GemVisualChunkVisual> _bySurfaceColumn = new Dictionary<long, GemVisualChunkVisual>();
            private readonly int _minX;
            private readonly int _minZ;
            private readonly int _width;
            private readonly int _depth;

            public ChunkLookup(GemVisualChunkVisual[] chunks)
            {
                if (chunks.Length == 0)
                {
                    _minX = 0;
                    _minZ = 0;
                    _width = 1;
                    _depth = 1;
                    return;
                }

                _minX = chunks[0].Coordinate.X;
                _minZ = chunks[0].Coordinate.Z;
                int maxX = chunks[0].Coordinate.X;
                int maxZ = chunks[0].Coordinate.Z;
                for (int i = 0; i < chunks.Length; i++)
                {
                    GemVisualChunkVisual chunk = chunks[i];
                    _minX = Math.Min(_minX, chunk.Coordinate.X);
                    _minZ = Math.Min(_minZ, chunk.Coordinate.Z);
                    maxX = Math.Max(maxX, chunk.Coordinate.X);
                    maxZ = Math.Max(maxZ, chunk.Coordinate.Z);
                }

                _width = Math.Max(1, maxX - _minX + 1);
                _depth = Math.Max(1, maxZ - _minZ + 1);
                for (int i = 0; i < chunks.Length; i++)
                {
                    GemVisualChunkVisual chunk = chunks[i];
                    long key = Key(chunk.Coordinate.X, chunk.Coordinate.Z);
                    if (!_bySurfaceColumn.TryGetValue(key, out GemVisualChunkVisual existing) || chunk.Coordinate.Y < existing.Coordinate.Y)
                    {
                        _bySurfaceColumn[key] = chunk;
                    }
                }
            }

            public bool TrySample(GemVisualChamberFrame frame, float localX, float localZ, out GemVisualChunkVisual chunk)
            {
                float u = Mathf.Clamp01(localX / (frame.RadiusX * 2.0f) + 0.5f);
                float v = Mathf.Clamp01(localZ / (frame.RadiusZ * 2.0f) + 0.5f);
                int x = _minX + Mathf.Clamp(Mathf.FloorToInt(u * _width), 0, _width - 1);
                int z = _minZ + Mathf.Clamp(Mathf.FloorToInt(v * _depth), 0, _depth - 1);
                return _bySurfaceColumn.TryGetValue(Key(x, z), out chunk);
            }

            private static long Key(int x, int z)
            {
                return ((long)x << 32) ^ (uint)z;
            }
        }
    }
}
