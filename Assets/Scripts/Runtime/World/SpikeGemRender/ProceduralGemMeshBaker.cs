using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>
    /// Creates original low-poly gem hulls with duplicated face vertices for crisp flat facets.
    /// The output is plain mesh data so generation math can be tested without creating Unity assets.
    /// </summary>
    public static class ProceduralGemMeshBaker
    {
        public const int DefaultRadialSegments = 8;
        public const int MinRadialSegments = 5;
        public const int MaxRadialSegments = 16;

        public static GemMeshBakeData Bake(GemVisualShape shape, int seed = 0, int radialSegments = DefaultRadialSegments)
        {
            radialSegments = Mathf.Clamp(radialSegments, MinRadialSegments, MaxRadialSegments);
            switch (shape)
            {
                case GemVisualShape.FacetedOval:
                    return BakeFacetedOval(seed, radialSegments);
                case GemVisualShape.RoundBrilliant:
                    return BakeRoundBrilliant(seed, radialSegments);
                case GemVisualShape.EmeraldCut:
                    return BakeEmeraldCut(seed, radialSegments);
                case GemVisualShape.CushionCut:
                    return BakeCushionCut(seed, radialSegments);
                case GemVisualShape.Teardrop:
                    return BakeTeardrop(seed, radialSegments);
                case GemVisualShape.CrystalShard:
                    return BakeCrystalShard(seed, radialSegments);
                default:
                    throw new ArgumentOutOfRangeException(nameof(shape), shape, "Unsupported procedural gem shape.");
            }
        }

        private static GemMeshBakeData BakeFacetedOval(int seed, int segments)
        {
            var rings = new[]
            {
                MakeEllipseRing(segments, 0.30f, 0.23f, -0.27f, 0f, 0.08f, 0.08f, seed, 11),
                MakeEllipseRing(segments, 0.52f, 0.39f, -0.02f, 0f, 0.06f, 0.06f, seed, 12),
                MakeEllipseRing(segments, 0.38f, 0.29f, 0.18f, 0f, 0.06f, 0.06f, seed, 13),
                MakeEllipseRing(segments, 0.22f, 0.17f, 0.33f, 0f, 0.04f, 0.04f, seed, 14)
            };
            return BuildRingStack(new Vector3(0f, -0.61f, 0f), false, rings, null, true);
        }

        private static GemMeshBakeData BakeRoundBrilliant(int seed, int segments)
        {
            var rings = new[]
            {
                MakeEllipseRing(segments, 0.33f, 0.33f, -0.25f, 0f, 0.04f, 0.04f, seed, 21),
                MakeEllipseRing(segments, 0.50f, 0.50f, -0.01f, 0f, 0.035f, 0.035f, seed, 22),
                MakeEllipseRing(segments, 0.38f, 0.38f, 0.18f, 0f, 0.035f, 0.035f, seed, 23),
                MakeEllipseRing(segments, 0.22f, 0.22f, 0.35f, 0f, 0.025f, 0.025f, seed, 24)
            };
            return BuildRingStack(new Vector3(0f, -0.64f, 0f), false, rings, null, true);
        }

        private static GemMeshBakeData BakeEmeraldCut(int seed, int segments)
        {
            var rings = new[]
            {
                MakeSuperellipseRing(segments, 0.24f, 0.17f, 4.6f, -0.48f, 0f, 0.025f, 0.025f, seed, 31),
                MakeSuperellipseRing(segments, 0.39f, 0.27f, 4.6f, -0.24f, 0f, 0.025f, 0.025f, seed, 32),
                MakeSuperellipseRing(segments, 0.50f, 0.34f, 4.6f, -0.02f, 0f, 0.02f, 0.02f, seed, 33),
                MakeSuperellipseRing(segments, 0.40f, 0.27f, 4.6f, 0.21f, 0f, 0.02f, 0.02f, seed, 34),
                MakeSuperellipseRing(segments, 0.27f, 0.18f, 4.6f, 0.35f, 0f, 0.015f, 0.015f, seed, 35)
            };
            return BuildRingStack(null, true, rings, null, true);
        }

        private static GemMeshBakeData BakeCushionCut(int seed, int segments)
        {
            var rings = new[]
            {
                MakeSuperellipseRing(segments, 0.29f, 0.29f, 2.8f, -0.25f, 0f, 0.04f, 0.04f, seed, 41),
                MakeSuperellipseRing(segments, 0.48f, 0.48f, 2.8f, -0.02f, 0f, 0.035f, 0.035f, seed, 42),
                MakeSuperellipseRing(segments, 0.36f, 0.36f, 2.8f, 0.19f, 0f, 0.035f, 0.035f, seed, 43),
                MakeSuperellipseRing(segments, 0.22f, 0.22f, 2.8f, 0.34f, 0f, 0.025f, 0.025f, seed, 44)
            };
            return BuildRingStack(new Vector3(0f, -0.57f, 0f), false, rings, null, true);
        }

        private static GemMeshBakeData BakeTeardrop(int seed, int segments)
        {
            var rings = new[]
            {
                MakeTeardropRing(segments, 0.30f, 0.35f, -0.25f, 0.01f, 0.045f, 0.045f, seed, 51),
                MakeTeardropRing(segments, 0.47f, 0.54f, -0.01f, 0.02f, 0.04f, 0.04f, seed, 52),
                MakeTeardropRing(segments, 0.35f, 0.41f, 0.19f, 0.02f, 0.035f, 0.035f, seed, 53),
                MakeTeardropRing(segments, 0.20f, 0.24f, 0.34f, 0.01f, 0.025f, 0.025f, seed, 54)
            };
            return BuildRingStack(new Vector3(0f, -0.59f, -0.04f), false, rings, null, true);
        }

        private static GemMeshBakeData BakeCrystalShard(int seed, int segments)
        {
            var rings = new[]
            {
                MakeEllipseRing(segments, 0.23f, 0.23f, -0.47f, 0f, 0.20f, 0.18f, seed, 61),
                MakeEllipseRing(segments, 0.35f, 0.32f, -0.05f, 0f, 0.24f, 0.20f, seed, 62),
                MakeEllipseRing(segments, 0.23f, 0.21f, 0.30f, 0f, 0.22f, 0.18f, seed, 63)
            };
            var apexX = (GemDensityMath.Hash01(1, 64, seed) - 0.5f) * 0.14f;
            var apexZ = (GemDensityMath.Hash01(2, 64, seed) - 0.5f) * 0.14f;
            return BuildRingStack(null, true, rings, new Vector3(apexX, 0.65f, apexZ), false);
        }

        private static GemMeshBakeData BuildRingStack(Vector3? bottomApex, bool capBottom, Vector3[][] rings, Vector3? topApex, bool capTop)
        {
            if (rings == null || rings.Length == 0)
            {
                throw new ArgumentException("At least one ring is required.", nameof(rings));
            }

            var ringSize = rings[0].Length;
            if (ringSize < 3)
            {
                throw new ArgumentException("Gem rings need at least three points.", nameof(rings));
            }

            for (var ringIndex = 1; ringIndex < rings.Length; ringIndex++)
            {
                if (rings[ringIndex].Length != ringSize)
                {
                    throw new ArgumentException("All rings in a gem hull must have the same segment count.", nameof(rings));
                }
            }

            var builder = new GemMeshBuilder();
            var referencePoint = Vector3.zero;

            if (bottomApex.HasValue)
            {
                AddApexFan(builder, bottomApex.Value, rings[0], true, referencePoint);
            }
            else if (capBottom)
            {
                AddCap(builder, rings[0], referencePoint);
            }

            for (var ringIndex = 0; ringIndex < rings.Length - 1; ringIndex++)
            {
                var lower = rings[ringIndex];
                var upper = rings[ringIndex + 1];
                for (var i = 0; i < ringSize; i++)
                {
                    var next = (i + 1) % ringSize;
                    builder.AddQuadOutward(lower[i], upper[i], upper[next], lower[next], referencePoint);
                }
            }

            var topRing = rings[rings.Length - 1];
            if (topApex.HasValue)
            {
                AddApexFan(builder, topApex.Value, topRing, false, referencePoint);
            }
            else if (capTop)
            {
                AddCap(builder, topRing, referencePoint);
            }

            return builder.Bake();
        }

        private static void AddApexFan(GemMeshBuilder builder, Vector3 apex, Vector3[] ring, bool bottom, Vector3 referencePoint)
        {
            for (var i = 0; i < ring.Length; i++)
            {
                var next = (i + 1) % ring.Length;
                if (bottom)
                {
                    builder.AddTriangleOutward(apex, ring[i], ring[next], referencePoint);
                }
                else
                {
                    builder.AddTriangleOutward(apex, ring[next], ring[i], referencePoint);
                }
            }
        }

        private static void AddCap(GemMeshBuilder builder, Vector3[] ring, Vector3 referencePoint)
        {
            var center = Vector3.zero;
            for (var i = 0; i < ring.Length; i++)
            {
                center += ring[i];
            }

            center /= ring.Length;
            for (var i = 0; i < ring.Length; i++)
            {
                var next = (i + 1) % ring.Length;
                builder.AddTriangleOutward(center, ring[next], ring[i], referencePoint);
            }
        }

        private static Vector3[] MakeEllipseRing(int segments, float radiusX, float radiusZ, float y, float centerZ, float radialJitter, float angleJitter, int seed, int salt)
        {
            var ring = new Vector3[segments];
            for (var i = 0; i < segments; i++)
            {
                var angle = i / (float)segments * Mathf.PI * 2f;
                angle += (GemDensityMath.Hash01(i, salt, seed) - 0.5f) * angleJitter;
                var radialScale = 1f + (GemDensityMath.Hash01(i, salt + 1000, seed) - 0.5f) * radialJitter;
                ring[i] = new Vector3(
                    Mathf.Cos(angle) * radiusX * radialScale,
                    y,
                    centerZ + Mathf.Sin(angle) * radiusZ * radialScale);
            }

            return ring;
        }

        private static Vector3[] MakeSuperellipseRing(int segments, float radiusX, float radiusZ, float power, float y, float centerZ, float radialJitter, float angleJitter, int seed, int salt)
        {
            var ring = new Vector3[segments];
            var exponent = 2f / Mathf.Max(2f, power);
            for (var i = 0; i < segments; i++)
            {
                var angle = i / (float)segments * Mathf.PI * 2f;
                angle += (GemDensityMath.Hash01(i, salt, seed) - 0.5f) * angleJitter;
                var radialScale = 1f + (GemDensityMath.Hash01(i, salt + 1000, seed) - 0.5f) * radialJitter;
                var cosine = Mathf.Cos(angle);
                var sine = Mathf.Sin(angle);
                var x = Mathf.Sign(cosine) * Mathf.Pow(Mathf.Abs(cosine), exponent) * radiusX;
                var z = Mathf.Sign(sine) * Mathf.Pow(Mathf.Abs(sine), exponent) * radiusZ;
                ring[i] = new Vector3(x * radialScale, y, centerZ + z * radialScale);
            }

            return ring;
        }

        private static Vector3[] MakeTeardropRing(int segments, float radiusX, float radiusZ, float y, float centerZ, float radialJitter, float angleJitter, int seed, int salt)
        {
            var ring = new Vector3[segments];
            for (var i = 0; i < segments; i++)
            {
                var angle = i / (float)segments * Mathf.PI * 2f;
                angle += (GemDensityMath.Hash01(i, salt, seed) - 0.5f) * angleJitter;
                var radialScale = 1f + (GemDensityMath.Hash01(i, salt + 1000, seed) - 0.5f) * radialJitter;
                var cosine = Mathf.Cos(angle);
                var sine = Mathf.Sin(angle);
                var widthScale = 0.72f + 0.28f * (1f - sine) * 0.5f;
                var lengthwiseOffset = 0.035f * (1f - sine);
                ring[i] = new Vector3(
                    cosine * radiusX * widthScale * radialScale,
                    y,
                    centerZ + lengthwiseOffset + sine * radiusZ * radialScale);
            }

            return ring;
        }
    }
}
