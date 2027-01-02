using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.World.SpikeVault
{
    internal sealed class VaultPrototypeMaterialSet
    {
        public Material LobbyChecker;
        public Material WallTile;
        public Material Brass;
        public Material BlackMetal;
        public Material Carpet;
        public Material CarpetAccent;
        public Material BannerRed;
        public Material BannerPurple;
        public Material BannerGreen;
        public Material Rope;
        public Material Skylight;
        public Material Hatch;
        public Material PitFloor;
        public readonly List<UnityEngine.Object> CreatedResources = new List<UnityEngine.Object>();
    }

    internal static class VaultMaterialFactory
    {
        public static VaultPrototypeMaterialSet CreateMaterialSet(VaultPrototypeDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            var set = new VaultPrototypeMaterialSet();
            Texture2D checkerTexture = definition.checkerTexture != null
                ? definition.checkerTexture
                : CreateCheckerTexture(set);
            Texture2D wallTexture = definition.wallTileTexture != null
                ? definition.wallTileTexture
                : CreateWallTileTexture(set);
            Texture2D carpetTexture = definition.carpetTexture != null
                ? definition.carpetTexture
                : CreateCarpetTexture(set);
            Texture2D bannerTexture = definition.bannerWeaveTexture != null
                ? definition.bannerWeaveTexture
                : CreateBannerWeaveTexture(set);

            set.LobbyChecker = definition.lobbyCheckerMaterial != null
                ? definition.lobbyCheckerMaterial
                : CreateLitMaterial(set, "VaultLobby_Checker_Fallback", new Color(0.82f, 0.84f, 0.8f, 1f), checkerTexture, 0.28f, 0f);
            set.WallTile = definition.wallTileMaterial != null
                ? definition.wallTileMaterial
                : CreateLitMaterial(set, "VaultWall_BlackGreen_Fallback", definition.wallBaseColor, wallTexture, 0.34f, 0.28f);
            set.Brass = definition.brassMaterial != null
                ? definition.brassMaterial
                : CreateLitMaterial(set, "VaultBrass_Fallback", definition.brassColor, null, 0.58f, 0.86f);
            set.BlackMetal = definition.blackMetalMaterial != null
                ? definition.blackMetalMaterial
                : CreateLitMaterial(set, "VaultBlackMetal_Fallback", definition.blackMetalColor, null, 0.4f, 0.72f);
            set.Carpet = definition.carpetMaterial != null
                ? definition.carpetMaterial
                : CreateLitMaterial(set, "VaultCarpet_Red_Fallback", definition.carpetColor, carpetTexture, 0.18f, 0f);
            set.CarpetAccent = definition.carpetAccentMaterial != null
                ? definition.carpetAccentMaterial
                : CreateLitMaterial(set, "VaultCarpetAccent_Fallback", definition.carpetAccentColor, null, 0.46f, 0.65f);
            set.BannerRed = definition.bannerRedMaterial != null
                ? definition.bannerRedMaterial
                : CreateLitMaterial(set, "VaultBanner_Red_Fallback", definition.bannerRedColor, bannerTexture, 0.22f, 0f);
            set.BannerPurple = definition.bannerPurpleMaterial != null
                ? definition.bannerPurpleMaterial
                : CreateLitMaterial(set, "VaultBanner_Purple_Fallback", definition.bannerPurpleColor, bannerTexture, 0.22f, 0f);
            set.BannerGreen = definition.bannerGreenMaterial != null
                ? definition.bannerGreenMaterial
                : CreateLitMaterial(set, "VaultBanner_Green_Fallback", definition.bannerGreenColor, bannerTexture, 0.22f, 0f);
            set.Rope = definition.ropeMaterial != null
                ? definition.ropeMaterial
                : CreateLitMaterial(set, "VaultRope_Fallback", definition.ropeColor, null, 0.16f, 0f);
            set.Hatch = definition.hatchMaterial != null
                ? definition.hatchMaterial
                : CreateLitMaterial(set, "VaultHatch_Fallback", definition.hatchColor, null, 0.38f, 0.55f);
            set.PitFloor = definition.pitFloorMaterial != null
                ? definition.pitFloorMaterial
                : CreateLitMaterial(set, "VaultPitFloor_Fallback", definition.pitFloorColor, null, 0.2f, 0.08f);
            set.Skylight = definition.skylightMaterial != null
                ? definition.skylightMaterial
                : CreateSkylightMaterial(set, definition.skylightColor);

            return set;
        }

        private static Material CreateLitMaterial(
            VaultPrototypeMaterialSet set,
            string name,
            Color color,
            Texture texture,
            float smoothness,
            float metallic)
        {
            Material material = new Material(FindLitShader())
            {
                name = name,
                enableInstancing = false
            };
            SetColor(material, color);
            SetTexture(material, texture);
            SetFloat(material, "_Smoothness", smoothness);
            SetFloat(material, "_Glossiness", smoothness);
            SetFloat(material, "_Metallic", metallic);
            set.CreatedResources.Add(material);
            return material;
        }

        private static Material CreateSkylightMaterial(VaultPrototypeMaterialSet set, Color color)
        {
            color.a = Mathf.Min(color.a, 0.075f);
            Material material = new Material(FindLitShader())
            {
                name = "VaultSkylight_Fallback",
                enableInstancing = false
            };
            SetColor(material, color);
            SetFloat(material, "_Surface", 1f);
            SetFloat(material, "_Blend", 0f);
            SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloat(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(material, "_ZWrite", 0f);
            SetFloat(material, "_Cull", (float)CullMode.Back);
            SetFloat(material, "_Smoothness", 0.7f);
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", new Color(color.r, color.g, color.b, 1f) * 0.65f);
            }

            set.CreatedResources.Add(material);
            return material;
        }

        private static Shader FindLitShader()
        {
            string[] shaderNames =
            {
                "StealEveryGem/ProceduralSimpleLit",
                "Universal Render Pipeline/Lit",
                "Standard",
                "Legacy Shaders/Diffuse"
            };

            for (int i = 0; i < shaderNames.Length; i++)
            {
                Shader shader = Shader.Find(shaderNames[i]);
                if (shader != null)
                {
                    return shader;
                }
            }

            throw new InvalidOperationException("No supported Lit shader was found for procedural vault materials.");
        }

        private static void SetColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
        }

        private static void SetTexture(Material material, Texture texture)
        {
            if (texture == null)
            {
                return;
            }

            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }

            if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property))
            {
                material.SetFloat(property, value);
            }
        }

        private static Texture2D CreateCheckerTexture(VaultPrototypeMaterialSet set)
        {
            const int size = 128;
            const int cell = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool lightCell = ((x / cell) + (y / cell)) % 2 == 0;
                    bool grout = x % cell < 2 || y % cell < 2;
                    float noise = Hash01(x, y, 17) * 0.055f;
                    Color32 color;
                    if (grout)
                    {
                        color = new Color32(42, 48, 45, 255);
                    }
                    else if (lightCell)
                    {
                        byte value = (byte)(205 + (int)(noise * 255f));
                        color = new Color32(value, (byte)Mathf.Min(255, value + 5), (byte)(value - 8), 255);
                    }
                    else
                    {
                        byte value = (byte)(12 + (int)(noise * 160f));
                        color = new Color32(value, (byte)(value + 4), (byte)(value + 3), 255);
                    }

                    pixels[y * size + x] = color;
                }
            }

            return CreateTexture(set, "VaultChecker_ProceduralFallback", size, pixels, FilterMode.Bilinear);
        }

        private static Texture2D CreateWallTileTexture(VaultPrototypeMaterialSet set)
        {
            const int size = 256;
            const int tile = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool grout = x % tile < 2 || y % tile < 2;
                    float noise = Hash01(x, y, 31);
                    if (grout)
                    {
                        byte brassNoise = (byte)(84 + (int)(noise * 35f));
                        pixels[y * size + x] = new Color32(brassNoise, (byte)(brassNoise * 0.65f), 24, 255);
                    }
                    else
                    {
                        byte green = (byte)(19 + (int)(noise * 25f));
                        pixels[y * size + x] = new Color32(5, green, (byte)(green * 0.76f), 255);
                    }
                }
            }

            return CreateTexture(set, "VaultWallTile_ProceduralFallback", size, pixels, FilterMode.Bilinear);
        }

        private static Texture2D CreateCarpetTexture(VaultPrototypeMaterialSet set)
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float noise = Hash01(x, y, 47) * 0.12f;
                    bool weave = (x + y) % 9 == 0 || (x - y + size) % 13 == 0;
                    byte red = (byte)(82 + (int)(noise * 90f));
                    byte green = (byte)(5 + (int)(noise * 24f));
                    byte blue = (byte)(8 + (int)(noise * 20f));
                    if (weave)
                    {
                        red = (byte)Mathf.Min(255, red + 20);
                        green = (byte)Mathf.Min(255, green + 4);
                    }

                    pixels[y * size + x] = new Color32(red, green, blue, 255);
                }
            }

            return CreateTexture(set, "VaultCarpet_ProceduralFallback", size, pixels, FilterMode.Bilinear);
        }

        private static Texture2D CreateBannerWeaveTexture(VaultPrototypeMaterialSet set)
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float noise = Hash01(x, y, 73) * 0.1f;
                    bool thread = x % 7 == 0 || y % 5 == 0;
                    byte value = (byte)(170 + (int)(noise * 255f));
                    if (thread)
                    {
                        value = (byte)Mathf.Min(255, value + 18);
                    }

                    pixels[y * size + x] = new Color32(value, value, value, 255);
                }
            }

            return CreateTexture(set, "VaultBannerWeave_ProceduralFallback", size, pixels, FilterMode.Bilinear);
        }

        private static Texture2D CreateTexture(
            VaultPrototypeMaterialSet set,
            string name,
            int size,
            Color32[] pixels,
            FilterMode filterMode)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = filterMode,
                anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            set.CreatedResources.Add(texture);
            return texture;
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint hash = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                hash ^= hash >> 16;
                return (hash & 0x00FFFFFF) / 16777215f;
            }
        }
    }
}
