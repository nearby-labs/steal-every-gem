#nullable enable

using System;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Player.Viewmodels
{
    /// <summary>
    /// Builds simple original procedural first-person silhouettes for every canonical tool. Geometry is assembled at
    /// runtime from generated primitive meshes and is intended as replaceable original placeholder production art.
    /// </summary>
    public static class ProceduralToolViewFactory
    {
        public static PlayerProceduralToolView Create(ToolId toolId, Transform parent)
        {
            if (parent == null)
            {
                throw new ArgumentNullException(nameof(parent));
            }

            var root = new GameObject(toolId + "Viewmodel");
            Transform rootTransform = root.transform;
            rootTransform.SetParent(parent, false);
            rootTransform.localPosition = new Vector3(0.27f, -0.24f, 0.32f);
            rootTransform.localRotation = Quaternion.identity;
            rootTransform.localScale = Vector3.one;

            PlayerProceduralToolView view = root.AddComponent<PlayerProceduralToolView>();
            switch (toolId)
            {
                case ToolId.BareHands:
                    BuildBareHands(rootTransform, view);
                    break;
                case ToolId.Bucket:
                    BuildBucket(rootTransform, view);
                    break;
                case ToolId.Suitcase:
                    BuildSuitcase(rootTransform, view);
                    break;
                case ToolId.GemVac:
                    BuildGemVac(rootTransform, view);
                    break;
                case ToolId.BackpackVac:
                    BuildBackpackVac(rootTransform, view);
                    break;
                case ToolId.CargoNet:
                    BuildCargoNet(rootTransform, view);
                    break;
                case ToolId.NetLauncher:
                    BuildNetLauncher(rootTransform, view);
                    break;
                case ToolId.TubeLance:
                    BuildTubeLance(rootTransform, view);
                    break;
                case ToolId.LaserPointer:
                    BuildLaserPointer(rootTransform, view);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(toolId), toolId, "No procedural viewmodel exists for this tool.");
            }

            view.SetVisible(false);
            return view;
        }

        private static void BuildBareHands(Transform root, PlayerProceduralToolView view)
        {
            Material skin = CreateMaterial("HandWarmMatte", new Color(0.63f, 0.39f, 0.25f, 1.0f), 0.18f);
            Material glove = CreateMaterial("HandUmberFabric", new Color(0.19f, 0.12f, 0.08f, 1.0f), 0.32f);
            Transform right = new GameObject("RightHand").transform;
            right.SetParent(root, false);
            right.localPosition = new Vector3(0.02f, -0.005f, 0.0f);
            CreatePart(right, PrimitiveType.Cube, "Palm", new Vector3(0.0f, 0.0f, 0.05f), new Vector3(5.0f, -8.0f, 0.0f), new Vector3(0.10f, 0.045f, 0.13f), skin);
            CreatePart(right, PrimitiveType.Cube, "KnuckleWrap", new Vector3(0.0f, 0.018f, 0.12f), new Vector3(7.0f, -8.0f, 0.0f), new Vector3(0.105f, 0.025f, 0.035f), glove);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.038f + i * 0.025f;
                CreatePart(right, PrimitiveType.Cube, "Finger" + i, new Vector3(x, 0.0f, 0.155f), new Vector3(13.0f, -8.0f, 0.0f), new Vector3(0.018f, 0.026f, 0.07f), skin);
            }

            CreatePart(right, PrimitiveType.Cube, "Thumb", new Vector3(-0.061f, -0.004f, 0.08f), new Vector3(4.0f, -38.0f, 0.0f), new Vector3(0.022f, 0.026f, 0.06f), skin);
            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.0f, 0.18f), Vector3.zero);
            view.Configure(ToolId.BareHands, output, right, null, null);
        }

        private static void BuildBucket(Transform root, PlayerProceduralToolView view)
        {
            Material steel = CreateMaterial("BucketBlueSteel", new Color(0.16f, 0.24f, 0.31f, 1.0f), 0.5f);
            Material rim = CreateMaterial("BucketWornRim", new Color(0.52f, 0.60f, 0.64f, 1.0f), 0.62f);
            Transform bucket = new GameObject("Bucket").transform;
            bucket.SetParent(root, false);
            CreatePart(bucket, PrimitiveType.Cylinder, "TaperedBody", new Vector3(0.0f, 0.0f, 0.09f), new Vector3(14.0f, 0.0f, 0.0f), new Vector3(0.19f, 0.14f, 0.16f), steel);
            CreatePart(bucket, PrimitiveType.Cylinder, "TopRim", new Vector3(0.0f, 0.11f, 0.065f), new Vector3(14.0f, 0.0f, 0.0f), new Vector3(0.205f, 0.012f, 0.175f), rim);
            CreatePart(bucket, PrimitiveType.Cube, "HandleLeft", new Vector3(-0.095f, 0.14f, 0.075f), new Vector3(0.0f, 0.0f, -16.0f), new Vector3(0.012f, 0.105f, 0.012f), rim);
            CreatePart(bucket, PrimitiveType.Cube, "HandleRight", new Vector3(0.095f, 0.14f, 0.075f), new Vector3(0.0f, 0.0f, 16.0f), new Vector3(0.012f, 0.105f, 0.012f), rim);
            CreatePart(bucket, PrimitiveType.Cube, "HandleTop", new Vector3(0.0f, 0.19f, 0.075f), Vector3.zero, new Vector3(0.18f, 0.012f, 0.012f), rim);
            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.10f, 0.10f), Vector3.zero);
            view.Configure(ToolId.Bucket, output, bucket, null, null);
        }

        private static void BuildSuitcase(Transform root, PlayerProceduralToolView view)
        {
            Material shell = CreateMaterial("SuitcaseOchreShell", new Color(0.40f, 0.22f, 0.10f, 1.0f), 0.38f);
            Material trim = CreateMaterial("SuitcaseDarkTrim", new Color(0.09f, 0.065f, 0.05f, 1.0f), 0.55f);
            Material brass = CreateMaterial("SuitcaseBrass", new Color(0.78f, 0.54f, 0.18f, 1.0f), 0.72f);
            Transform suitcase = new GameObject("Suitcase").transform;
            suitcase.SetParent(root, false);
            CreatePart(suitcase, PrimitiveType.Cube, "CaseBody", new Vector3(0.0f, 0.0f, 0.08f), new Vector3(3.0f, -5.0f, 0.0f), new Vector3(0.25f, 0.16f, 0.10f), shell);
            CreatePart(suitcase, PrimitiveType.Cube, "Seam", new Vector3(0.0f, 0.0f, 0.135f), new Vector3(3.0f, -5.0f, 0.0f), new Vector3(0.257f, 0.012f, 0.012f), trim);
            CreatePart(suitcase, PrimitiveType.Cube, "LeftLatch", new Vector3(-0.075f, 0.01f, 0.145f), Vector3.zero, new Vector3(0.026f, 0.038f, 0.018f), brass);
            CreatePart(suitcase, PrimitiveType.Cube, "RightLatch", new Vector3(0.075f, 0.01f, 0.145f), Vector3.zero, new Vector3(0.026f, 0.038f, 0.018f), brass);
            CreatePart(suitcase, PrimitiveType.Cube, "HandleGrip", new Vector3(0.0f, 0.095f, 0.06f), Vector3.zero, new Vector3(0.105f, 0.022f, 0.03f), trim);
            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.03f, 0.16f), Vector3.zero);
            view.Configure(ToolId.Suitcase, output, suitcase, null, null);
        }

        private static void BuildGemVac(Transform root, PlayerProceduralToolView view)
        {
            Material body = CreateMaterial("VacGraphiteBody", new Color(0.10f, 0.13f, 0.15f, 1.0f), 0.58f);
            Material intake = CreateMaterial("VacCopperIntake", new Color(0.65f, 0.29f, 0.12f, 1.0f), 0.68f);
            Material glow = CreateMaterial("VacTealGlow", new Color(0.08f, 0.85f, 0.69f, 1.0f), 0.25f);
            Transform vac = new GameObject("GemVac").transform;
            vac.SetParent(root, false);
            Transform tube = CreatePart(vac, PrimitiveType.Cylinder, "MainTube", new Vector3(0.0f, 0.0f, 0.11f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.075f, 0.19f, 0.075f), body);
            Transform rotor = CreatePart(vac, PrimitiveType.Cylinder, "VisibleRotor", new Vector3(0.0f, 0.0f, 0.30f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.088f, 0.018f, 0.088f), intake);
            CreatePart(vac, PrimitiveType.Cube, "RotorBladeA", new Vector3(0.0f, 0.0f, 0.30f), Vector3.zero, new Vector3(0.15f, 0.012f, 0.012f), glow).SetParent(rotor, true);
            CreatePart(vac, PrimitiveType.Cube, "RotorBladeB", new Vector3(0.0f, 0.0f, 0.30f), new Vector3(0.0f, 90.0f, 0.0f), new Vector3(0.15f, 0.012f, 0.012f), glow).SetParent(rotor, true);
            CreatePart(vac, PrimitiveType.Cylinder, "MouthRing", new Vector3(0.0f, 0.0f, 0.315f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.115f, 0.018f, 0.115f), intake);
            CreatePart(vac, PrimitiveType.Cube, "Grip", new Vector3(0.0f, -0.055f, 0.02f), new Vector3(-14.0f, 0.0f, 0.0f), new Vector3(0.052f, 0.12f, 0.06f), body);
            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.0f, 0.34f), Vector3.zero);
            view.Configure(ToolId.GemVac, output, vac, rotor, tube);
        }

        private static void BuildBackpackVac(Transform root, PlayerProceduralToolView view)
        {
            Material body = CreateMaterial("BackVacCharcoal", new Color(0.07f, 0.09f, 0.11f, 1.0f), 0.55f);
            Material hose = CreateMaterial("BackVacHose", new Color(0.16f, 0.19f, 0.20f, 1.0f), 0.45f);
            Material amber = CreateMaterial("BackVacAmber", new Color(0.95f, 0.48f, 0.08f, 1.0f), 0.28f);
            Transform vac = new GameObject("BackpackVac").transform;
            vac.SetParent(root, false);
            Transform nozzle = CreatePart(vac, PrimitiveType.Cylinder, "WideNozzle", new Vector3(0.0f, 0.0f, 0.18f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.12f, 0.23f, 0.12f), body);
            CreatePart(vac, PrimitiveType.Cylinder, "WideMouth", new Vector3(0.0f, 0.0f, 0.42f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.18f, 0.026f, 0.18f), amber);
            Transform fan = CreatePart(vac, PrimitiveType.Cylinder, "FanHub", new Vector3(0.0f, 0.0f, 0.425f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.13f, 0.012f, 0.13f), amber);
            for (int i = 0; i < 3; i++)
            {
                Transform blade = CreatePart(vac, PrimitiveType.Cube, "FanBlade" + i, new Vector3(0.0f, 0.0f, 0.425f), new Vector3(0.0f, i * 120.0f, 0.0f), new Vector3(0.20f, 0.012f, 0.018f), amber);
                blade.SetParent(fan, true);
            }

            for (int i = 0; i < 4; i++)
            {
                CreatePart(vac, PrimitiveType.Cylinder, "HoseRib" + i, new Vector3(-0.075f, -0.01f, -0.02f + i * 0.035f), new Vector3(90.0f, 0.0f, 15.0f), new Vector3(0.075f, 0.015f, 0.075f), hose);
            }

            CreatePart(vac, PrimitiveType.Cube, "Grip", new Vector3(0.0f, -0.065f, 0.04f), new Vector3(-12.0f, 0.0f, 0.0f), new Vector3(0.06f, 0.13f, 0.065f), body);
            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.0f, 0.47f), Vector3.zero);
            view.Configure(ToolId.BackpackVac, output, vac, fan, nozzle);
        }

        private static void BuildCargoNet(Transform root, PlayerProceduralToolView view)
        {
            Material cord = CreateMaterial("NetCord", new Color(0.28f, 0.20f, 0.10f, 1.0f), 0.42f);
            Material weight = CreateMaterial("NetWeights", new Color(0.36f, 0.39f, 0.40f, 1.0f), 0.65f);
            Transform net = new GameObject("CargoNet").transform;
            net.SetParent(root, false);
            Transform bundle = new GameObject("FoldedBundle").transform;
            bundle.SetParent(net, false);
            bundle.localPosition = new Vector3(0.0f, 0.0f, 0.10f);
            bundle.localRotation = Quaternion.Euler(12.0f, 0.0f, 0.0f);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.08f + i * 0.04f;
                CreatePart(bundle, PrimitiveType.Cube, "FoldVertical" + i, new Vector3(x, 0.0f, 0.0f), new Vector3(0.0f, 0.0f, 35.0f), new Vector3(0.008f, 0.12f, 0.008f), cord);
                CreatePart(bundle, PrimitiveType.Cube, "FoldHorizontal" + i, new Vector3(x, 0.0f, 0.0f), new Vector3(0.0f, 90.0f, -35.0f), new Vector3(0.008f, 0.12f, 0.008f), cord);
            }

            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f;
                CreatePart(bundle, PrimitiveType.Sphere, "CornerWeight" + i, new Vector3(Mathf.Cos(angle) * 0.10f, Mathf.Sin(angle) * 0.07f, 0.02f), Vector3.zero, new Vector3(0.025f, 0.025f, 0.025f), weight);
            }

            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.0f, 0.18f), Vector3.zero);
            view.Configure(ToolId.CargoNet, output, net, null, null);
        }

        private static void BuildNetLauncher(Transform root, PlayerProceduralToolView view)
        {
            Material metal = CreateMaterial("NetLauncherMetal", new Color(0.20f, 0.24f, 0.27f, 1.0f), 0.62f);
            Material frame = CreateMaterial("NetLauncherFrame", new Color(0.70f, 0.30f, 0.08f, 1.0f), 0.46f);
            Material dark = CreateMaterial("NetLauncherDark", new Color(0.06f, 0.07f, 0.08f, 1.0f), 0.55f);
            Transform launcher = new GameObject("NetLauncher").transform;
            launcher.SetParent(root, false);
            CreatePart(launcher, PrimitiveType.Cube, "Receiver", new Vector3(0.0f, 0.0f, 0.08f), Vector3.zero, new Vector3(0.12f, 0.11f, 0.22f), metal);
            CreatePart(launcher, PrimitiveType.Cube, "TopRail", new Vector3(0.0f, 0.074f, 0.13f), Vector3.zero, new Vector3(0.045f, 0.025f, 0.30f), frame);
            CreatePart(launcher, PrimitiveType.Cube, "LeftProng", new Vector3(-0.07f, 0.02f, 0.29f), Vector3.zero, new Vector3(0.022f, 0.025f, 0.24f), frame);
            CreatePart(launcher, PrimitiveType.Cube, "RightProng", new Vector3(0.07f, 0.02f, 0.29f), Vector3.zero, new Vector3(0.022f, 0.025f, 0.24f), frame);
            CreatePart(launcher, PrimitiveType.Cube, "CrossbowTip", new Vector3(0.0f, 0.02f, 0.41f), Vector3.zero, new Vector3(0.17f, 0.022f, 0.022f), frame);
            CreatePart(launcher, PrimitiveType.Cube, "Grip", new Vector3(0.0f, -0.08f, 0.03f), new Vector3(-17.0f, 0.0f, 0.0f), new Vector3(0.06f, 0.14f, 0.065f), dark);
            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.02f, 0.44f), Vector3.zero);
            view.Configure(ToolId.NetLauncher, output, launcher, null, null);
        }

        private static void BuildTubeLance(Transform root, PlayerProceduralToolView view)
        {
            Material lanceMetal = CreateMaterial("LanceBrushedMetal", new Color(0.30f, 0.35f, 0.38f, 1.0f), 0.72f);
            Material lanceCore = CreateMaterial("LanceCore", new Color(0.08f, 0.62f, 0.88f, 1.0f), 0.30f);
            Material gripMat = CreateMaterial("LanceGrip", new Color(0.09f, 0.06f, 0.045f, 1.0f), 0.48f);
            Transform lance = new GameObject("TubeLance").transform;
            lance.SetParent(root, false);
            Transform shaft = CreatePart(lance, PrimitiveType.Cylinder, "ExtractionShaft", new Vector3(0.0f, 0.0f, 0.25f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.050f, 0.33f, 0.050f), lanceMetal);
            CreatePart(lance, PrimitiveType.Cylinder, "CoreGlow", new Vector3(0.0f, 0.0f, 0.25f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.023f, 0.345f, 0.023f), lanceCore);
            for (int i = 0; i < 3; i++)
            {
                CreatePart(lance, PrimitiveType.Cylinder, "StabilizerRing" + i, new Vector3(0.0f, 0.0f, 0.04f + i * 0.20f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.072f, 0.012f, 0.072f), gripMat);
            }

            CreatePart(lance, PrimitiveType.Cylinder, "Bit", new Vector3(0.0f, 0.0f, 0.59f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.08f, 0.035f, 0.08f), lanceMetal);
            CreatePart(lance, PrimitiveType.Cube, "RearGrip", new Vector3(0.0f, -0.06f, 0.01f), new Vector3(-12.0f, 0.0f, 0.0f), new Vector3(0.055f, 0.13f, 0.06f), gripMat);
            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.0f, 0.63f), Vector3.zero);
            view.Configure(ToolId.TubeLance, output, lance, shaft, shaft);
        }

        private static void BuildLaserPointer(Transform root, PlayerProceduralToolView view)
        {
            Material body = CreateMaterial("PointerBody", new Color(0.13f, 0.14f, 0.16f, 1.0f), 0.60f);
            Material accent = CreateMaterial("PointerAccent", new Color(0.95f, 0.16f, 0.08f, 1.0f), 0.30f);
            Material lens = CreateMaterial("PointerLens", new Color(1.0f, 0.55f, 0.25f, 1.0f), 0.12f);
            Transform pointer = new GameObject("LaserPointer").transform;
            pointer.SetParent(root, false);
            CreatePart(pointer, PrimitiveType.Cylinder, "EmitterBody", new Vector3(0.0f, 0.0f, 0.08f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.045f, 0.12f, 0.045f), body);
            CreatePart(pointer, PrimitiveType.Cylinder, "LensRing", new Vector3(0.0f, 0.0f, 0.205f), new Vector3(90.0f, 0.0f, 0.0f), new Vector3(0.058f, 0.018f, 0.058f), accent);
            Transform beam = CreatePart(pointer, PrimitiveType.Cube, "ShortVisibleBeam", new Vector3(0.0f, 0.0f, 0.32f), Vector3.zero, new Vector3(0.006f, 0.006f, 0.20f), lens);
            CreatePart(pointer, PrimitiveType.Cube, "SelectorSwitch", new Vector3(0.0f, 0.035f, 0.09f), Vector3.zero, new Vector3(0.025f, 0.018f, 0.055f), accent);
            Transform output = CreateEmpty(root, "Output", new Vector3(0.0f, 0.0f, 0.22f), Vector3.zero);
            view.Configure(ToolId.LaserPointer, output, pointer, null, beam);
        }

        private static Transform CreatePart(
            Transform parent,
            PrimitiveType primitive,
            string name,
            Vector3 localPosition,
            Vector3 localEuler,
            Vector3 localScale,
            Material material)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            Transform partTransform = part.transform;
            partTransform.SetParent(parent, false);
            partTransform.localPosition = localPosition;
            partTransform.localRotation = Quaternion.Euler(localEuler);
            partTransform.localScale = localScale;
            Collider? collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(collider);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(collider);
                }
            }

            MeshRenderer renderer = part.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            return partTransform;
        }

        private static Transform CreateEmpty(Transform parent, string name, Vector3 localPosition, Vector3 localEuler)
        {
            var obj = new GameObject(name);
            Transform t = obj.transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            t.localRotation = Quaternion.Euler(localEuler);
            return t;
        }

        private static Material CreateMaterial(string name, Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            if (shader == null)
            {
                shader = Shader.Find("Diffuse");
            }

            var material = new Material(shader) { name = "PlayerView" + name, color = color };
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }

            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", smoothness);
            }

            return material;
        }
    }
}
