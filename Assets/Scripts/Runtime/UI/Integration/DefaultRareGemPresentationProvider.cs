#nullable enable

using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Canonical 3×3 rare-case ordering and original flavor text. Benefit copy is intentionally blank unless a
    /// data-backed progression provider is registered; UI never invents numerical bonuses.
    /// </summary>
    public sealed class DefaultRareGemPresentationProvider : IRareGemPresentationProvider
    {
        public static readonly string[] CanonicalRareGemIds =
        {
            "star_ruby",
            "cats_eye",
            "star_sapphire",
            "royal_amethyst",
            "pink_diamond",
            "moonstone",
            "black_opal",
            "blue_diamond",
            "rainbow_diamond"
        };

        private static readonly Dictionary<string, RareGemPresentation> Presentations = CreateTable();

        public bool TryGetPresentation(string rareGemId, out RareGemPresentation presentation)
        {
            return Presentations.TryGetValue(UiTextUtility.NormalizeKey(rareGemId), out presentation);
        }

        public RareGemPresentation GetOrFallback(string rareGemId)
        {
            RareGemPresentation presentation;
            if (TryGetPresentation(rareGemId, out presentation))
            {
                return presentation;
            }

            return new RareGemPresentation(
                rareGemId,
                UiTextUtility.HumanizeIdentifier(rareGemId, "Rare Gem"),
                string.Empty,
                "A singular stone claimed for the case.",
                new Color32(220, 220, 235, 255));
        }

        private static Dictionary<string, RareGemPresentation> CreateTable()
        {
            var table = new Dictionary<string, RareGemPresentation>();
            Add(table, "star_ruby", "Star Ruby", "A red spark that seems to move when the lamps sweep past.", C(226, 42, 76));
            Add(table, "cats_eye", "Cat's Eye", "A narrow band of light watches from the polished surface.", C(202, 176, 82));
            Add(table, "star_sapphire", "Star Sapphire", "A blue depth crossed by a bright, silent star.", C(45, 105, 232));
            Add(table, "royal_amethyst", "Royal Amethyst", "Violet facets with a cold ceremonial shine.", C(151, 72, 218));
            Add(table, "pink_diamond", "Pink Diamond", "A bright blush of impossible hardness.", C(255, 119, 177));
            Add(table, "moonstone", "Moonstone", "A pale glow drifting beneath the surface.", C(173, 205, 226));
            Add(table, "black_opal", "Black Opal", "Dark stone split by green and violet fire.", C(48, 58, 76));
            Add(table, "blue_diamond", "Blue Diamond", "A glacial blue flash cut to a severe point.", C(77, 179, 241));
            Add(table, "rainbow_diamond", "Rainbow Diamond", "Every color in the vault argues for attention.", C(245, 205, 92));
            return table;
        }

        private static void Add(Dictionary<string, RareGemPresentation> table, string id, string displayName, string flavor, Color32 color, string benefit = "")
        {
            table[UiTextUtility.NormalizeKey(id)] = new RareGemPresentation(id, displayName, benefit, flavor, color);
        }

        private static Color32 C(byte r, byte g, byte b)
        {
            return new Color32(r, g, b, 255);
        }
    }
}
