using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeVault
{
    internal enum VaultSurface
    {
        Brass,
        DarkSteel,
        Malachite,
        Midnight,
        Ruby,
        Emerald,
        Sapphire,
        Amethyst,
        Topaz,
        LampGlow,
        StainedBlue,
        StainedViolet,
        StainedTeal,
        SkyPane
    }

    /// <summary>Jewel-toned look of each merged dressing surface.</summary>
    internal static class VaultSurfacePalette
    {
        public static Material CreateMaterial(VaultSurface surface)
        {
            switch (surface)
            {
                case VaultSurface.Brass:
                    return Solid(surface, new Color(0.80f, 0.56f, 0.24f), 0.62f, 0.9f);
                case VaultSurface.DarkSteel:
                    return Solid(surface, new Color(0.27f, 0.31f, 0.38f), 0.55f, 0.75f);
                case VaultSurface.Malachite:
                    return Solid(surface, new Color(0.09f, 0.45f, 0.36f), 0.6f, 0.15f);
                case VaultSurface.Midnight:
                    return Solid(surface, new Color(0.19f, 0.22f, 0.42f), 0.3f, 0.1f);
                case VaultSurface.Ruby:
                    return Glowing(surface, new Color(0.90f, 0.05f, 0.14f), 0.26f);
                case VaultSurface.Emerald:
                    return Glowing(surface, new Color(0.04f, 0.80f, 0.34f), 0.22f);
                case VaultSurface.Sapphire:
                    return Glowing(surface, new Color(0.10f, 0.34f, 1.00f), 0.3f);
                case VaultSurface.Amethyst:
                    return Glowing(surface, new Color(0.60f, 0.20f, 0.95f), 0.26f);
                case VaultSurface.Topaz:
                    return Glowing(surface, new Color(1.00f, 0.55f, 0.10f), 0.26f);
                case VaultSurface.LampGlow:
                    return Glowing(surface, new Color(1.00f, 0.74f, 0.40f), 0.9f);
                case VaultSurface.StainedBlue:
                    return Glowing(surface, new Color(0.14f, 0.34f, 0.85f), 0.3f);
                case VaultSurface.StainedViolet:
                    return Glowing(surface, new Color(0.42f, 0.18f, 0.72f), 0.3f);
                case VaultSurface.StainedTeal:
                    return Glowing(surface, new Color(0.08f, 0.58f, 0.58f), 0.3f);
                case VaultSurface.SkyPane:
                    return Glowing(surface, new Color(0.78f, 0.90f, 1.00f), 0.75f);
                default:
                    throw new ArgumentOutOfRangeException(nameof(surface), surface, "Unsupported vault surface.");
            }
        }

        public static bool CastsShadow(VaultSurface surface)
        {
            return surface == VaultSurface.Brass || surface == VaultSurface.DarkSteel || surface == VaultSurface.Malachite;
        }

        private static Material Solid(VaultSurface surface, Color color, float smoothness, float metallic)
        {
            return VaultMaterialFactory.CreatePresentationMaterial("Vault_" + surface, color, smoothness, metallic, Color.black);
        }

        private static Material Glowing(VaultSurface surface, Color color, float emission)
        {
            return VaultMaterialFactory.CreatePresentationMaterial("Vault_" + surface, color, 0.86f, 0.05f, color * emission);
        }
    }
}
