using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Creates original procedural first-person tool silhouettes from Unity primitives.
    /// These are functional spike viewmodels, not copied reference art; authored art can
    /// replace them through <see cref="SpikeToolDefinition.ViewModelPrefab"/>.
    /// </summary>
    public static class SpikeToolViewmodelFactory
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        private static readonly Dictionary<Color, Material> MaterialCache = new Dictionary<Color, Material>();

        private static readonly Color GloveBlack = new Color(0.025f, 0.028f, 0.035f);
        private static readonly Color RubberBlack = new Color(0.015f, 0.018f, 0.022f);
        private static readonly Color Brass = new Color(0.72f, 0.46f, 0.12f);
        private static readonly Color DarkBrass = new Color(0.38f, 0.23f, 0.07f);
        private static readonly Color ClothBrown = new Color(0.24f, 0.12f, 0.055f);
        private static readonly Color VacTeal = new Color(0.04f, 0.32f, 0.34f);
        private static readonly Color LauncherGreen = new Color(0.12f, 0.42f, 0.18f);
        private static readonly Color NetCord = new Color(0.11f, 0.18f, 0.12f);
        private static readonly Color LensRed = new Color(0.9f, 0.025f, 0.018f);
        private static readonly Color Steel = new Color(0.36f, 0.4f, 0.42f);

        public static GameObject CreateViewmodel(string toolId)
        {
            string normalizedId = string.IsNullOrWhiteSpace(toolId) ? SpikeToolIds.Hands : toolId.Trim().ToLowerInvariant();
            GameObject root = new GameObject("Viewmodel_" + normalizedId);

            switch (normalizedId)
            {
                case SpikeToolIds.Hands:
                    BuildHands(root);
                    break;
                case SpikeToolIds.Bucket:
                    BuildBucket(root);
                    break;
                case SpikeToolIds.Suitcase:
                    BuildSuitcase(root);
                    break;
                case SpikeToolIds.GemVac:
                    BuildGemVac(root, false);
                    break;
                case SpikeToolIds.BackpackVac:
                    BuildGemVac(root, true);
                    break;
                case SpikeToolIds.CargoNet:
                    BuildCargoNet(root);
                    break;
                case SpikeToolIds.NetLauncher:
                    BuildNetLauncher(root);
                    break;
                case SpikeToolIds.TubeLance:
                    BuildTubeLance(root);
                    break;
                case SpikeToolIds.LaserPointer:
                    BuildLaserPointer(root);
                    break;
                default:
                    BuildHands(root);
                    root.name = "Viewmodel_unknown_" + normalizedId;
                    break;
            }

            return root;
        }

        private static void BuildHands(GameObject root)
        {
            Part(root, "RightGlove", PrimitiveType.Sphere, new Vector3(0.12f, -0.02f, 0.08f), new Vector3(0.14f, 0.09f, 0.19f), new Vector3(-12f, -14f, 0f), GloveBlack);
            Part(root, "RightCuff", PrimitiveType.Cube, new Vector3(0.13f, -0.025f, -0.055f), new Vector3(0.13f, 0.08f, 0.08f), new Vector3(-8f, -10f, 0f), RubberBlack);
            Part(root, "LeftGlove", PrimitiveType.Sphere, new Vector3(-0.12f, -0.035f, 0.075f), new Vector3(0.14f, 0.09f, 0.19f), new Vector3(-12f, 14f, 0f), GloveBlack);
            Part(root, "LeftCuff", PrimitiveType.Cube, new Vector3(-0.13f, -0.035f, -0.06f), new Vector3(0.13f, 0.08f, 0.08f), new Vector3(-8f, 10f, 0f), RubberBlack);
        }

        private static void BuildBucket(GameObject root)
        {
            Part(root, "BucketBody", PrimitiveType.Cylinder, new Vector3(0.08f, -0.08f, 0.12f), new Vector3(0.17f, 0.12f, 0.17f), new Vector3(72f, 0f, -8f), RubberBlack);
            Part(root, "BucketRim", PrimitiveType.Cylinder, new Vector3(0.08f, -0.015f, 0.04f), new Vector3(0.19f, 0.018f, 0.19f), new Vector3(72f, 0f, -8f), Brass);
            Part(root, "BucketHandleLeft", PrimitiveType.Cube, new Vector3(-0.005f, 0.02f, 0.06f), new Vector3(0.018f, 0.13f, 0.018f), new Vector3(20f, 0f, -25f), DarkBrass);
            Part(root, "BucketHandleRight", PrimitiveType.Cube, new Vector3(0.16f, 0.02f, 0.06f), new Vector3(0.018f, 0.13f, 0.018f), new Vector3(20f, 0f, 25f), DarkBrass);
        }

        private static void BuildSuitcase(GameObject root)
        {
            Part(root, "Case", PrimitiveType.Cube, new Vector3(0.05f, -0.1f, 0.12f), new Vector3(0.36f, 0.22f, 0.12f), new Vector3(-4f, -8f, 0f), ClothBrown);
            Part(root, "CaseLidBand", PrimitiveType.Cube, new Vector3(0.05f, -0.1f, 0.055f), new Vector3(0.38f, 0.035f, 0.012f), new Vector3(-4f, -8f, 0f), Brass);
            Part(root, "CaseHandle", PrimitiveType.Cube, new Vector3(0.05f, 0.035f, 0.11f), new Vector3(0.16f, 0.032f, 0.04f), Vector3.zero, RubberBlack);
            Part(root, "CaseHandlePostL", PrimitiveType.Cube, new Vector3(-0.025f, 0.005f, 0.11f), new Vector3(0.025f, 0.06f, 0.035f), Vector3.zero, DarkBrass);
            Part(root, "CaseHandlePostR", PrimitiveType.Cube, new Vector3(0.125f, 0.005f, 0.11f), new Vector3(0.025f, 0.06f, 0.035f), Vector3.zero, DarkBrass);
        }

        private static void BuildGemVac(GameObject root, bool backpack)
        {
            float scale = backpack ? 1.18f : 1f;
            Part(root, "NozzleTube", PrimitiveType.Cylinder, new Vector3(0.06f, -0.035f, 0.19f), new Vector3(0.07f * scale, 0.22f * scale, 0.07f * scale), new Vector3(90f, 0f, 0f), VacTeal);
            Part(root, "NozzleMouth", PrimitiveType.Cylinder, new Vector3(0.06f, -0.035f, 0.42f * scale), new Vector3(0.14f * scale, 0.045f * scale, 0.14f * scale), new Vector3(90f, 0f, 0f), Brass);
            Part(root, "Grip", PrimitiveType.Cube, new Vector3(0.06f, -0.14f, 0.03f), new Vector3(0.07f, 0.17f, 0.075f), new Vector3(-14f, 0f, 0f), RubberBlack);
            Part(root, "MotorBody", PrimitiveType.Cube, new Vector3(0.06f, 0.025f, -0.04f), new Vector3(0.16f * scale, 0.12f * scale, 0.16f * scale), new Vector3(0f, -5f, 0f), Steel);

            if (backpack)
            {
                Part(root, "BackpackCanister", PrimitiveType.Cylinder, new Vector3(0.0f, 0.11f, -0.23f), new Vector3(0.19f, 0.18f, 0.19f), new Vector3(18f, 0f, 0f), DarkBrass);
                Part(root, "HoseLoop", PrimitiveType.Cylinder, new Vector3(0.03f, 0.075f, -0.13f), new Vector3(0.055f, 0.18f, 0.055f), new Vector3(72f, 0f, 12f), RubberBlack);
            }
        }

        private static void BuildCargoNet(GameObject root)
        {
            Part(root, "GatheredNetCore", PrimitiveType.Sphere, new Vector3(0.04f, -0.07f, 0.08f), new Vector3(0.22f, 0.12f, 0.18f), Vector3.zero, NetCord);
            for (int x = -1; x <= 1; x++)
            {
                Part(root, "NetCordX" + x, PrimitiveType.Cube, new Vector3(0.04f + x * 0.055f, -0.06f, 0.08f), new Vector3(0.01f, 0.012f, 0.23f), new Vector3(0f, x * 8f, 0f), Brass);
            }

            for (int z = -1; z <= 1; z++)
            {
                Part(root, "NetCordZ" + z, PrimitiveType.Cube, new Vector3(0.04f, -0.057f + z * 0.012f, 0.08f + z * 0.052f), new Vector3(0.22f, 0.01f, 0.01f), new Vector3(0f, 0f, z * 8f), Brass);
            }

            Part(root, "NetThrowWeight", PrimitiveType.Sphere, new Vector3(0.04f, -0.02f, 0.23f), new Vector3(0.08f, 0.08f, 0.08f), Vector3.zero, DarkBrass);
        }

        private static void BuildNetLauncher(GameObject root)
        {
            Part(root, "LauncherBody", PrimitiveType.Cube, new Vector3(0.05f, -0.04f, 0.13f), new Vector3(0.13f, 0.14f, 0.42f), new Vector3(-2f, -3f, 0f), LauncherGreen);
            Part(root, "LauncherBarrel", PrimitiveType.Cylinder, new Vector3(0.05f, 0.015f, 0.35f), new Vector3(0.085f, 0.24f, 0.085f), new Vector3(90f, 0f, 0f), Brass);
            Part(root, "LauncherMuzzle", PrimitiveType.Cylinder, new Vector3(0.05f, 0.015f, 0.58f), new Vector3(0.13f, 0.035f, 0.13f), new Vector3(90f, 0f, 0f), DarkBrass);
            Part(root, "LauncherGrip", PrimitiveType.Cube, new Vector3(0.05f, -0.15f, 0.03f), new Vector3(0.075f, 0.17f, 0.08f), new Vector3(-15f, 0f, 0f), RubberBlack);
            Part(root, "NetCanister", PrimitiveType.Cylinder, new Vector3(0.05f, 0.105f, 0.13f), new Vector3(0.11f, 0.11f, 0.11f), new Vector3(90f, 0f, 0f), NetCord);
        }

        private static void BuildTubeLance(GameObject root)
        {
            Part(root, "LanceMainTube", PrimitiveType.Cylinder, new Vector3(0.03f, -0.02f, 0.28f), new Vector3(0.075f, 0.46f, 0.075f), new Vector3(90f, 0f, 0f), Brass);
            Part(root, "LanceReinforcedTip", PrimitiveType.Cylinder, new Vector3(0.03f, -0.02f, 0.72f), new Vector3(0.12f, 0.09f, 0.12f), new Vector3(90f, 0f, 0f), DarkBrass);
            Part(root, "LanceGrip", PrimitiveType.Cube, new Vector3(0.03f, -0.14f, 0.05f), new Vector3(0.075f, 0.18f, 0.085f), new Vector3(-12f, 0f, 0f), RubberBlack);
            Part(root, "LanceValve", PrimitiveType.Cylinder, new Vector3(0.03f, 0.065f, 0.05f), new Vector3(0.11f, 0.028f, 0.11f), Vector3.zero, Steel);
            Part(root, "LanceHose", PrimitiveType.Cylinder, new Vector3(-0.06f, -0.09f, -0.08f), new Vector3(0.05f, 0.24f, 0.05f), new Vector3(60f, -15f, -20f), RubberBlack);
        }

        private static void BuildLaserPointer(GameObject root)
        {
            Part(root, "PointerBody", PrimitiveType.Cube, new Vector3(0.04f, -0.04f, 0.08f), new Vector3(0.09f, 0.095f, 0.28f), new Vector3(-3f, -4f, 0f), RubberBlack);
            Part(root, "PointerBrassBand", PrimitiveType.Cylinder, new Vector3(0.04f, -0.02f, 0.22f), new Vector3(0.095f, 0.025f, 0.095f), new Vector3(90f, 0f, 0f), Brass);
            Part(root, "PointerLens", PrimitiveType.Cylinder, new Vector3(0.04f, -0.02f, 0.255f), new Vector3(0.065f, 0.012f, 0.065f), new Vector3(90f, 0f, 0f), LensRed);
            Part(root, "PointerGrip", PrimitiveType.Cube, new Vector3(0.04f, -0.12f, -0.005f), new Vector3(0.065f, 0.13f, 0.07f), new Vector3(-14f, 0f, 0f), GloveBlack);
        }

        private static GameObject Part(
            GameObject root,
            string name,
            PrimitiveType primitiveType,
            Vector3 localPosition,
            Vector3 localScale,
            Vector3 localEulerAngles,
            Color color)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.name = name;
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.transform.localRotation = SpikeQuaternionMath.EulerDegrees(localEulerAngles);

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            MeshRenderer meshRenderer = part.GetComponent<MeshRenderer>();
            if (meshRenderer != null)
            {
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.sharedMaterial = ResolvePartMaterial(color);
            }

            return part;
        }

        private static Material ResolvePartMaterial(Color color)
        {
            if (MaterialCache.TryGetValue(color, out Material cached) && cached != null)
            {
                return cached;
            }

            Shader shader = FindViewmodelShader();
            var material = new Material(shader)
            {
                name = "SpikeViewmodel_" + ColorUtility.ToHtmlStringRGB(color),
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = false
            };
            if (material.HasProperty(BaseColorId))
            {
                material.SetColor(BaseColorId, color);
            }

            if (material.HasProperty(LegacyColorId))
            {
                material.SetColor(LegacyColorId, color);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.42f);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0.05f);
            }

            MaterialCache[color] = material;
            return material;
        }

        private static Shader FindViewmodelShader()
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

            throw new System.InvalidOperationException("No supported viewmodel shader was found.");
        }
    }
}
