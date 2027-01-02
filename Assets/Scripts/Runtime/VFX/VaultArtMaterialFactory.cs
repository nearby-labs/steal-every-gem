#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.VFX
{
    public sealed class VaultArchitectureMaterialSet : IDisposable
    {
        public VaultArchitectureMaterialSet(
            Material enamel,
            Material brass,
            Material stone,
            Material blackMetal,
            Material carpet,
            Material lampGlass)
        {
            Enamel = enamel;
            Brass = brass;
            Stone = stone;
            BlackMetal = blackMetal;
            Carpet = carpet;
            LampGlass = lampGlass;
        }

        public Material Enamel { get; }
        public Material Brass { get; }
        public Material Stone { get; }
        public Material BlackMetal { get; }
        public Material Carpet { get; }
        public Material LampGlass { get; }

        public void Dispose()
        {
            Destroy(Enamel);
            Destroy(Brass);
            Destroy(Stone);
            Destroy(BlackMetal);
            Destroy(Carpet);
            Destroy(LampGlass);
        }

        private static void Destroy(Material material)
        {
            if (material != null)
            {
                UnityEngine.Object.DestroyImmediate(material);
            }
        }
    }

    public static class VaultArtMaterialFactory
    {
        public const string GemInstancedShaderName = "StealEveryGem/Gem Instanced Surface";
        public const string AggregateSurfaceShaderName = "StealEveryGem/Gem Aggregate Surface";
        public const string UniversalLitShaderName = "Universal Render Pipeline/Lit";

        public static Material CreateGemShellMaterial()
        {
            Shader shader = Shader.Find(GemInstancedShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Required shader '{GemInstancedShaderName}' was not found.");
            }

            var material = new Material(shader)
            {
                name = "SEG_GemShell_Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
            return material;
        }

        public static Material CreateAggregateSurfaceMaterial()
        {
            Shader shader = Shader.Find(AggregateSurfaceShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Required shader '{AggregateSurfaceShaderName}' was not found.");
            }

            var material = new Material(shader)
            {
                name = "SEG_GemAggregateSurface_Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
            return material;
        }

        public static VaultArchitectureMaterialSet CreateArchitectureMaterials()
        {
            return new VaultArchitectureMaterialSet(
                CreateLitMaterial("SEG_VaultEnamel_Runtime", new Color(0.025f, 0.105f, 0.125f), 0.18f, 0.42f),
                CreateLitMaterial("SEG_VaultBrass_Runtime", new Color(0.52f, 0.25f, 0.075f), 0.86f, 0.58f),
                CreateLitMaterial("SEG_VaultStone_Runtime", new Color(0.64f, 0.66f, 0.61f), 0.02f, 0.24f),
                CreateLitMaterial("SEG_VaultBlackMetal_Runtime", new Color(0.012f, 0.017f, 0.022f), 0.65f, 0.34f),
                CreateLitMaterial("SEG_VaultCarpet_Runtime", new Color(0.26f, 0.018f, 0.045f), 0.0f, 0.13f),
                CreateLitMaterial("SEG_VaultLampGlass_Runtime", new Color(1.0f, 0.42f, 0.10f), 0.05f, 0.7f, new Color(2.2f, 0.72f, 0.18f)));
        }

        public static Material CreateLitMaterial(string name, Color baseColor, float metallic, float smoothness, Color? emission = null)
        {
            Shader shader = Shader.Find(UniversalLitShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Required shader '{UniversalLitShaderName}' was not found.");
            }

            var material = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                color = baseColor
            };
            material.SetColor(Shader.PropertyToID("_BaseColor"), baseColor);
            material.SetFloat(Shader.PropertyToID("_Metallic"), metallic);
            material.SetFloat(Shader.PropertyToID("_Smoothness"), smoothness);
            if (emission.HasValue && emission.Value.maxColorComponent > 0.0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor(Shader.PropertyToID("_EmissionColor"), emission.Value);
            }

            return material;
        }
    }
}
