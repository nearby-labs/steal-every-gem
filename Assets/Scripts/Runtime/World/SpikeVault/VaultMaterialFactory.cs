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
                : CreateLitMaterial(set, "VaultWall_BlackGreen_Fallback", Color.white, wallTexture, 0.34f, 0.28f);
            set.Brass = definition.brassMaterial != null
                ? definition.brassMaterial
                : CreateLitMaterial(set, "VaultBrass_Fallback", definition.brassColor, null, 0.58f, 0.86f);
            set.BlackMetal = definition.blackMetalMaterial != null
                ? definition.blackMetalMaterial
                : CreateLitMaterial(set, "VaultBlackMetal_Fallback", definition.blackMetalColor, null, 0.4f, 0.72f);
            set.Carpet = definition.carpetMaterial != null
                ? definition.carpetMaterial
                : CreateLitMaterial(set, "VaultCarpet_Red_Fallback", Color.white, carpetTexture, 0.18f, 0f);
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
            SetFloat(material, "_VaultDepth", 1f);
            set.CreatedResources.Add(material);
            return material;
        }

        internal static Material CreatePresentationMaterial(
            string name,
            Color color,
            float smoothness,
            float metallic,
            Color emission,
            Texture texture = null)
        {
            var material = new Material(FindLitShader())
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave
            };
            SetColor(material, color);
            SetTexture(material, texture);
            SetFloat(material, "_Smoothness", smoothness);
            SetFloat(material, "_Metallic", metallic);
            SetFloat(material, "_VaultDepth", 1f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }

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
                material.SetColor("_EmissionColor", new Color(color.r, color.g, color.b, 1f) * 0.35f);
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
            const int size = 256;
            const int cell = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool lightCell = ((x / cell) + (y / cell)) % 2 == 0;
                    bool grout = x % cell < 2 || y % cell < 2;
                    float vein = MarbleVein(x, y, size, lightCell ? 0.3f : 2.1f);
                    float noise = Hash01(x, y, 17) * 0.012f;
                    Color color;
                    if (grout)
                    {
                        color = new Color(0.45f, 0.32f, 0.13f);
                    }
                    else if (lightCell)
                    {
                        color = Color.Lerp(new Color(0.66f, 0.62f, 0.56f), new Color(0.46f, 0.43f, 0.42f), vein * 0.6f);
                    }
                    else
                    {
                        color = Color.Lerp(new Color(0.10f, 0.14f, 0.17f), new Color(0.22f, 0.36f, 0.36f), vein * 0.5f);
                    }

                    pixels[y * size + x] = ToOpaqueColor32(color, noise);
                }
            }

            return CreateTexture(set, "VaultChecker_ProceduralFallback", size, pixels, FilterMode.Bilinear);
        }

        private static Texture2D CreateWallTileTexture(VaultPrototypeMaterialSet set)
        {
            const int size = 256;
            const int tile = 128;
            const int bevel = 6;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int localX = x % tile;
                    int localY = y % tile;
                    bool grout = localX < 2 || localY < 2;
                    float noise = Hash01(x, y, 31) * 0.025f;
                    Color color;
                    if (grout)
                    {
                        color = new Color(0.62f, 0.43f, 0.17f);
                    }
                    else
                    {
                        float vein = MarbleVein(x, y, size, 1.2f);
                        color = Color.Lerp(new Color(0.07f, 0.34f, 0.29f), new Color(0.15f, 0.48f, 0.39f), vein * 0.7f);
                        bool litEdge = localX < bevel || localY >= tile - bevel;
                        bool shadedEdge = localX >= tile - bevel || localY < bevel;
                        color *= litEdge ? 1.45f : shadedEdge ? 0.55f : 1f;
                    }

                    pixels[y * size + x] = ToOpaqueColor32(color, noise);
                }
            }

            return CreateTexture(set, "VaultWallTile_ProceduralFallback", size, pixels, FilterMode.Bilinear);
        }

        private static Texture2D CreateCarpetTexture(VaultPrototypeMaterialSet set)
        {
            const int size = 256;
            const int motif = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float noise = Hash01(x, y, 47) * 0.03f;
                    int diamond = Mathf.Abs(x % motif - motif / 2) + Mathf.Abs(y % motif - motif / 2);
                    bool outline = diamond >= 24 && diamond < 27;
                    bool heart = diamond < 7;
                    Color color = outline || heart
                        ? new Color(0.66f, 0.30f, 0.12f)
                        : diamond < 24
                            ? new Color(0.50f, 0.045f, 0.085f)
                            : new Color(0.38f, 0.025f, 0.06f);
                    if ((x + y) % 4 == 0)
                    {
                        color *= 0.94f;
                    }

                    pixels[y * size + x] = ToOpaqueColor32(color, noise);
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
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = filterMode,
                anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            set.CreatedResources.Add(texture);
            return texture;
        }

        // Every frequency is a whole number of cycles per texture, so the result tiles without seams.
        private static float MarbleVein(int x, int y, int size, float phase)
        {
            float u = x / (float)size * Mathf.PI * 2f;
            float v = y / (float)size * Mathf.PI * 2f;
            float warp = 1.3f * Mathf.Sin(v * 2f + phase) + 0.7f * Mathf.Sin(u * 3f - v * 2f + phase * 2.3f) + 0.35f * Mathf.Sin(u * 7f + v * 5f);
            float ridge = 1f - Mathf.Abs(Mathf.Sin(u + v * 2f + warp));
            return ridge * ridge * ridge * ridge;
        }

        private static Color32 ToOpaqueColor32(Color color, float noise)
        {
            return new Color32(ToByte(color.r + noise), ToByte(color.g + noise), ToByte(color.b + noise), 255);
        }

        private static byte ToByte(float value)
        {
            return (byte)(Mathf.Clamp01(value) * 255f);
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
