#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Data
{
    public enum GemVisualShapeHint
    {
        OvalFacetFill = 0,
        RectangularCut = 1,
        CrystalCluster = 2,
        BrilliantCut = 3,
        IrregularNugget = 4
    }

    /// <summary>
    /// Serializable tuning for one gem variety. Values are original baseline tuning informed by observable mechanics,
    /// not copied assets or presentation.
    /// </summary>
    [Serializable]
    public sealed class GemDefinition
    {
        [SerializeField] private GemId id;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private ChamberId chamber;
        [SerializeField] private int layerIndex;
        [SerializeField] private long baseFenceValueCents;
        [SerializeField] private int hardnessTier = 1;
        [SerializeField] private float lodeWeight = 1.0f;
        [SerializeField] private Color32 primaryColor;
        [SerializeField] private Color32 secondaryColor;
        [SerializeField] private GemVisualShapeHint shapeHint;

        public GemDefinition()
        {
        }

        public GemDefinition(
            GemId id,
            string displayName,
            ChamberId chamber,
            int layerIndex,
            long baseFenceValueCents,
            int hardnessTier,
            float lodeWeight,
            Color32 primaryColor,
            Color32 secondaryColor,
            GemVisualShapeHint shapeHint)
        {
            this.id = id;
            this.displayName = displayName;
            this.chamber = chamber;
            this.layerIndex = layerIndex;
            this.baseFenceValueCents = baseFenceValueCents;
            this.hardnessTier = hardnessTier;
            this.lodeWeight = lodeWeight;
            this.primaryColor = primaryColor;
            this.secondaryColor = secondaryColor;
            this.shapeHint = shapeHint;
        }

        public GemId Id => id;

        public string DisplayName => displayName;

        public ChamberId Chamber => chamber;

        public int LayerIndex => layerIndex;

        /// <summary>Fixed-point cents before facet, momentum, rare, or other multipliers.</summary>
        public long BaseFenceValueCents => baseFenceValueCents;

        /// <summary>Relative depth resistance. Tools remain usable but lose efficiency against higher tiers.</summary>
        public int HardnessTier => hardnessTier;

        /// <summary>Relative abundance inside lodes. A value of one is the baseline.</summary>
        public float LodeWeight => lodeWeight;

        public Color32 PrimaryColor => primaryColor;

        public Color32 SecondaryColor => secondaryColor;

        public GemVisualShapeHint ShapeHint => shapeHint;
    }
}
