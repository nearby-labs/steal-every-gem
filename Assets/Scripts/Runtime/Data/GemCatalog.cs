#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.Data
{
    /// <summary>
    /// Catalog asset shape for all fifteen gem varieties. CreateDefault supplies the initial code-owned baseline;
    /// tuning lanes can author replacement catalog assets without changing consumers.
    /// </summary>
    public sealed class GemCatalog : ScriptableObject
    {
        private static readonly GemId[] CanonicalOrder =
        {
            GemId.Sapphire, GemId.Emerald, GemId.Amethyst, GemId.Ruby, GemId.Diamond,
            GemId.Topaz, GemId.Aquamarine, GemId.Garnet, GemId.Tanzanite, GemId.Alexandrite,
            GemId.Peridot, GemId.Spinel, GemId.FireOpal, GemId.BlackDiamond, GemId.RedDiamond
        };

        [SerializeField] private List<GemDefinition> gems = new List<GemDefinition>();

        public IReadOnlyList<GemDefinition> Gems => gems;

        public static int CanonicalGemCount => CanonicalOrder.Length;

        public static GemId GetCanonicalGemId(int index)
        {
            return CanonicalOrder[index];
        }

        public static GemCatalog CreateDefault()
        {
            GemCatalog catalog = CreateInstance<GemCatalog>();
            catalog.gems = new List<GemDefinition>
            {
                Gem(GemId.Sapphire, "Sapphire", ChamberId.Vault, 0, 1000, 1, 1.00f, C(30, 92, 220), C(54, 150, 255), GemVisualShapeHint.OvalFacetFill),
                Gem(GemId.Emerald, "Emerald", ChamberId.Vault, 1, 1900, 2, 1.00f, C(12, 174, 83), C(69, 224, 134), GemVisualShapeHint.RectangularCut),
                Gem(GemId.Amethyst, "Amethyst", ChamberId.Vault, 2, 3300, 3, 1.00f, C(126, 61, 194), C(184, 103, 238), GemVisualShapeHint.CrystalCluster),
                Gem(GemId.Ruby, "Ruby", ChamberId.Vault, 3, 5600, 4, 1.00f, C(198, 32, 66), C(255, 78, 110), GemVisualShapeHint.BrilliantCut),
                Gem(GemId.Diamond, "Diamond", ChamberId.Vault, 4, 9000, 5, 1.00f, C(210, 231, 241), C(255, 255, 255), GemVisualShapeHint.BrilliantCut),

                Gem(GemId.Topaz, "Topaz", ChamberId.Strongroom, 0, 15000, 4, 1.00f, C(224, 116, 22), C(255, 174, 58), GemVisualShapeHint.RectangularCut),
                Gem(GemId.Aquamarine, "Aquamarine", ChamberId.Strongroom, 1, 27000, 5, 1.00f, C(42, 183, 202), C(114, 230, 232), GemVisualShapeHint.RectangularCut),
                Gem(GemId.Garnet, "Garnet", ChamberId.Strongroom, 2, 48000, 6, 1.00f, C(156, 22, 63), C(231, 68, 105), GemVisualShapeHint.CrystalCluster),
                Gem(GemId.Tanzanite, "Tanzanite", ChamberId.Strongroom, 3, 90000, 7, 1.00f, C(78, 67, 196), C(139, 127, 255), GemVisualShapeHint.RectangularCut),
                Gem(GemId.Alexandrite, "Alexandrite", ChamberId.Strongroom, 4, 170000, 8, 1.00f, C(53, 151, 111), C(143, 74, 179), GemVisualShapeHint.BrilliantCut),

                Gem(GemId.Peridot, "Peridot", ChamberId.Hoard, 0, 250000, 7, 1.00f, C(105, 190, 48), C(176, 238, 87), GemVisualShapeHint.OvalFacetFill),
                Gem(GemId.Spinel, "Spinel", ChamberId.Hoard, 1, 500000, 8, 1.00f, C(202, 38, 113), C(255, 94, 157), GemVisualShapeHint.OvalFacetFill),
                Gem(GemId.FireOpal, "Fire Opal", ChamberId.Hoard, 2, 900000, 9, 1.00f, C(238, 94, 24), C(255, 184, 64), GemVisualShapeHint.IrregularNugget),
                Gem(GemId.BlackDiamond, "Black Diamond", ChamberId.Hoard, 3, 1600000, 10, 1.00f, C(22, 28, 38), C(114, 138, 168), GemVisualShapeHint.BrilliantCut),
                Gem(GemId.RedDiamond, "Red Diamond", ChamberId.Hoard, 4, 2700000, 11, 1.00f, C(210, 12, 49), C(255, 105, 128), GemVisualShapeHint.BrilliantCut)
            };
            return catalog;
        }

        public bool TryGet(GemId id, out GemDefinition definition)
        {
            for (int i = 0; i < gems.Count; i++)
            {
                if (gems[i] != null && gems[i].Id == id)
                {
                    definition = gems[i];
                    return true;
                }
            }

            definition = null!;
            return false;
        }

        public IReadOnlyList<GemDefinition> GetGemsForChamber(ChamberId chamber)
        {
            var result = new List<GemDefinition>();
            for (int i = 0; i < gems.Count; i++)
            {
                if (gems[i] != null && gems[i].Chamber == chamber)
                {
                    result.Add(gems[i]);
                }
            }

            result.Sort((left, right) => left.LayerIndex.CompareTo(right.LayerIndex));
            return result;
        }

        public bool Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            if (gems == null)
            {
                errors.Add("Gem catalog list is null.");
                return false;
            }

            if (gems.Count != CanonicalOrder.Length)
            {
                errors.Add($"Gem catalog must contain exactly {CanonicalOrder.Length} gems; found {gems.Count}.");
            }

            var seen = new HashSet<GemId>();
            var chamberCounts = new Dictionary<ChamberId, int>();
            var layerUse = new Dictionary<ChamberId, bool[]>();
            for (int i = 0; i < gems.Count; i++)
            {
                GemDefinition gem = gems[i];
                if (gem == null)
                {
                    errors.Add($"Gem entry {i} is null.");
                    continue;
                }

                if (!Enum.IsDefined(typeof(GemId), gem.Id))
                {
                    errors.Add($"Gem id {gem.Id} is not a defined gem id.");
                }

                if (gem.Id == GemId.None || !seen.Add(gem.Id))
                {
                    errors.Add($"Gem id {gem.Id} is missing or duplicated.");
                }

                if (!Enum.IsDefined(typeof(ChamberId), gem.Chamber) || gem.Chamber == ChamberId.None)
                {
                    errors.Add($"Gem {gem.Id} has no valid chamber.");
                }

                if (gem.LayerIndex < 0 || gem.LayerIndex > 4)
                {
                    errors.Add($"Gem {gem.Id} layer index {gem.LayerIndex} is outside 0-4.");
                }
                else
                {
                    if (!layerUse.TryGetValue(gem.Chamber, out bool[]? layers))
                    {
                        layers = new bool[5];
                        layerUse[gem.Chamber] = layers;
                    }

                    if (layers[gem.LayerIndex])
                    {
                        errors.Add($"Chamber {gem.Chamber} uses layer {gem.LayerIndex} more than once.");
                    }

                    layers[gem.LayerIndex] = true;
                }

                if (gem.BaseFenceValueCents <= 0)
                {
                    errors.Add($"Gem {gem.Id} must have a positive base fence value.");
                }

                if (gem.HardnessTier <= 0)
                {
                    errors.Add($"Gem {gem.Id} must have a positive hardness tier.");
                }

                if (!IsFinite(gem.LodeWeight) || gem.LodeWeight <= 0.0f)
                {
                    errors.Add($"Gem {gem.Id} must have a positive finite lode weight.");
                }

                chamberCounts[gem.Chamber] = chamberCounts.TryGetValue(gem.Chamber, out int count) ? count + 1 : 1;
            }

            ValidateChamber(errors, chamberCounts, layerUse, ChamberId.Vault);
            ValidateChamber(errors, chamberCounts, layerUse, ChamberId.Strongroom);
            ValidateChamber(errors, chamberCounts, layerUse, ChamberId.Hoard);
            return errors.Count == 0;
        }

        private static void ValidateChamber(List<string> errors, Dictionary<ChamberId, int> counts, Dictionary<ChamberId, bool[]> layers, ChamberId chamber)
        {
            if (!counts.TryGetValue(chamber, out int count) || count != 5)
            {
                errors.Add($"Chamber {chamber} must contain exactly five gem varieties; found {count}.");
            }

            if (!layers.TryGetValue(chamber, out bool[]? layerUse))
            {
                errors.Add($"Chamber {chamber} has no layer assignments.");
                return;
            }

            for (int i = 0; i < layerUse.Length; i++)
            {
                if (!layerUse[i])
                {
                    errors.Add($"Chamber {chamber} is missing layer {i}.");
                }
            }
        }

        private static GemDefinition Gem(
            GemId id,
            string name,
            ChamberId chamber,
            int layer,
            long valueCents,
            int hardnessTier,
            float weight,
            Color32 primary,
            Color32 secondary,
            GemVisualShapeHint shape)
        {
            return new GemDefinition(id, name, chamber, layer, valueCents, hardnessTier, weight, primary, secondary, shape);
        }

        private static Color32 C(byte r, byte g, byte b)
        {
            return new Color32(r, g, b, 255);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
