using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public sealed class GemLayerVisual
    {
        public string Id = "sapphire";
        public Color Color = new Color(0.05f, 0.24f, 0.95f, 1f);
        public GemVisualShape Shape = GemVisualShape.FacetedOval;
        [Min(0.01f)] public float BaseScale = 0.16f;
        [Range(0f, 1f)] public float Smoothness = 0.72f;
        [Range(0f, 1f)] public float Metallic = 0.05f;
        [Range(0f, 2f)] public float Emission = 0.08f;

        public GemLayerVisual()
        {
        }

        public GemLayerVisual(string id, Color color, GemVisualShape shape, float baseScale, float smoothness = 0.72f, float metallic = 0.05f, float emission = 0.08f)
        {
            Id = id;
            Color = color;
            Shape = shape;
            BaseScale = Mathf.Max(0.01f, baseScale);
            Smoothness = Mathf.Clamp01(smoothness);
            Metallic = Mathf.Clamp01(metallic);
            Emission = Mathf.Clamp(emission, 0f, 2f);
        }

        /// <summary>Saturated dark tone for facets turned away from the light.</summary>
        public Color DeepColor => new Color(
            0.45f * Color.r * Color.r + 0.02f,
            0.45f * Color.g * Color.g + 0.02f,
            0.45f * Color.b * Color.b + 0.02f,
            Color.a);

        /// <summary>Near-white flash color that still carries the gem's hue.</summary>
        public Color FireColor => new Color(
            Mathf.Lerp(Color.r, 1f, 0.5f),
            Mathf.Lerp(Color.g, 1f, 0.5f),
            Mathf.Lerp(Color.b, 1f, 0.5f),
            Color.a);

        public static GemLayerVisual[] CreateVaultDefaults()
        {
            return new[]
            {
                new GemLayerVisual("sapphire", new Color(0.04f, 0.22f, 0.96f), GemVisualShape.FacetedOval, 0.15f, 0.78f, 0.04f, 0.10f),
                new GemLayerVisual("emerald", new Color(0.02f, 0.72f, 0.24f), GemVisualShape.EmeraldCut, 0.18f, 0.74f, 0.03f, 0.08f),
                new GemLayerVisual("amethyst", new Color(0.48f, 0.12f, 0.82f), GemVisualShape.CrystalShard, 0.17f, 0.68f, 0.02f, 0.10f),
                new GemLayerVisual("ruby", new Color(0.88f, 0.03f, 0.12f), GemVisualShape.CushionCut, 0.17f, 0.80f, 0.04f, 0.11f),
                new GemLayerVisual("diamond", new Color(0.86f, 0.95f, 1.00f), GemVisualShape.RoundBrilliant, 0.15f, 0.92f, 0.00f, 0.18f)
            };
        }

        public static GemLayerVisual[] CreateFullDefaults()
        {
            return new[]
            {
                new GemLayerVisual("sapphire", new Color(0.04f, 0.22f, 0.96f), GemVisualShape.FacetedOval, 0.15f, 0.78f, 0.04f, 0.10f),
                new GemLayerVisual("emerald", new Color(0.02f, 0.72f, 0.24f), GemVisualShape.EmeraldCut, 0.18f, 0.74f, 0.03f, 0.08f),
                new GemLayerVisual("amethyst", new Color(0.48f, 0.12f, 0.82f), GemVisualShape.CrystalShard, 0.17f, 0.68f, 0.02f, 0.10f),
                new GemLayerVisual("ruby", new Color(0.88f, 0.03f, 0.12f), GemVisualShape.CushionCut, 0.17f, 0.80f, 0.04f, 0.11f),
                new GemLayerVisual("diamond", new Color(0.86f, 0.95f, 1.00f), GemVisualShape.RoundBrilliant, 0.15f, 0.92f, 0.00f, 0.18f),
                new GemLayerVisual("topaz", new Color(1.00f, 0.42f, 0.04f), GemVisualShape.EmeraldCut, 0.18f, 0.76f, 0.04f, 0.10f),
                new GemLayerVisual("citrine", new Color(1.00f, 0.72f, 0.06f), GemVisualShape.CushionCut, 0.16f, 0.76f, 0.04f, 0.10f),
                new GemLayerVisual("aquamarine", new Color(0.05f, 0.82f, 0.90f), GemVisualShape.Teardrop, 0.17f, 0.82f, 0.02f, 0.11f),
                new GemLayerVisual("tsavorite", new Color(0.10f, 0.95f, 0.38f), GemVisualShape.CrystalShard, 0.17f, 0.74f, 0.02f, 0.11f),
                new GemLayerVisual("alexandrite", new Color(0.22f, 0.72f, 0.68f), GemVisualShape.RoundBrilliant, 0.16f, 0.86f, 0.04f, 0.14f),
                new GemLayerVisual("peridot", new Color(0.48f, 0.92f, 0.05f), GemVisualShape.FacetedOval, 0.15f, 0.74f, 0.03f, 0.10f),
                new GemLayerVisual("spinel", new Color(0.92f, 0.08f, 0.34f), GemVisualShape.Teardrop, 0.17f, 0.80f, 0.03f, 0.12f),
                new GemLayerVisual("morganite", new Color(1.00f, 0.45f, 0.58f), GemVisualShape.CushionCut, 0.17f, 0.78f, 0.02f, 0.11f),
                new GemLayerVisual("black_opal", new Color(0.08f, 0.12f, 0.24f), GemVisualShape.CrystalShard, 0.18f, 0.88f, 0.10f, 0.20f),
                new GemLayerVisual("red_diamond", new Color(1.00f, 0.02f, 0.05f), GemVisualShape.RoundBrilliant, 0.17f, 0.95f, 0.00f, 0.24f)
            };
        }
    }
}
