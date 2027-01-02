using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    /// <summary>
    /// Bakes one tile of tightly packed cut gems. Red and green hold the facet normal, blue a per-gem seed and alpha
    /// the crevice shading, so the crust gets thousands of visible facets from a single texture fetch.
    /// </summary>
    public static class GemCrustTextureBaker
    {
        public const int Size = 256;
        public const int GemsPerTile = 13;

        private const int Facets = 6;
        private const float TableRadius = 0.27f;
        private const float FacetTilt = 0.62f;

        public static Color32[] Bake(int seed)
        {
            var pixels = new Color32[Size * Size];
            var centers = new Vector2[GemsPerTile * GemsPerTile];
            for (var i = 0; i < centers.Length; i++)
            {
                var x = i % GemsPerTile;
                var y = i / GemsPerTile;
                centers[i] = new Vector2(
                    x + 0.5f + (GemDensityMath.Hash01(x, y, 1, seed) - 0.5f) * 0.72f,
                    y + 0.5f + (GemDensityMath.Hash01(x, y, 2, seed) - 0.5f) * 0.72f);
            }

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    pixels[y * Size + x] = BakeTexel((x + 0.5f) * GemsPerTile / Size, (y + 0.5f) * GemsPerTile / Size, centers, seed);
                }
            }

            return pixels;
        }

        private static Color32 BakeTexel(float u, float v, Vector2[] centers, int seed)
        {
            var nearest = float.MaxValue;
            var second = float.MaxValue;
            var gem = 0;
            var offset = new Vector2(0f, 0f);
            var cellX = (int)u;
            var cellY = (int)v;
            for (var dy = -2; dy <= 2; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    var wrappedX = (cellX + dx + GemsPerTile) % GemsPerTile;
                    var wrappedY = (cellY + dy + GemsPerTile) % GemsPerTile;
                    var index = wrappedY * GemsPerTile + wrappedX;
                    var toX = u - (centers[index].x + cellX + dx - wrappedX);
                    var toY = v - (centers[index].y + cellY + dy - wrappedY);
                    var distance = Mathf.Sqrt(toX * toX + toY * toY);
                    if (distance < nearest)
                    {
                        second = nearest;
                        nearest = distance;
                        gem = index;
                        offset = new Vector2(toX, toY);
                    }
                    else if (distance < second)
                    {
                        second = distance;
                    }
                }
            }

            var spin = GemDensityMath.Hash01(gem, 3, seed) * Mathf.PI * 2f;
            var sector = Mathf.PI * 2f / Facets;
            var facet = (float)System.Math.Floor((Mathf.Atan2(offset.y, offset.x) - spin) / sector) * sector + sector * 0.5f + spin;
            var tilt = nearest < TableRadius ? 0f : FacetTilt;
            var normalX = Mathf.Cos(facet) * tilt + (GemDensityMath.Hash01(gem, 4, seed) - 0.5f) * 0.5f;
            var normalY = Mathf.Sin(facet) * tilt + (GemDensityMath.Hash01(gem, 5, seed) - 0.5f) * 0.5f;
            var crevice = GemDensityMath.Smoothstep01((second - nearest) / 0.3f);
            return new Color32(
                ToByte(normalX * 0.5f + 0.5f),
                ToByte(normalY * 0.5f + 0.5f),
                ToByte(GemDensityMath.Hash01(gem, 6, seed)),
                ToByte(0.22f + 0.78f * crevice));
        }

        private static byte ToByte(float value)
        {
            return (byte)(GemDensityMath.Clamp01(value) * 255f + 0.5f);
        }
    }
}
