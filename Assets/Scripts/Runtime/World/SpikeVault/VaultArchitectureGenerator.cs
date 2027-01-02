using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.World.SpikeVault
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class VaultArchitectureGenerator : MonoBehaviour
    {
        private const string GeneratedRootName = "GeneratedVaultArchitecture";
        private const HideFlags ProceduralHideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;

        [SerializeField] private VaultPrototypeDefinition definition;
        [SerializeField] private bool generateOnEnable = true;
        [SerializeField] private bool includePreviewLighting = true;
        [SerializeField] private bool buildColliders = true;

        private readonly List<Mesh> createdMeshes = new List<Mesh>();
        private Transform generatedRoot;
        private VaultPrototypeDefinition runtimeFallbackDefinition;
        private VaultPrototypeMaterialSet materialSet;
        private VaultArchitectureValidationReport lastValidationReport;

        public VaultPrototypeDefinition Definition
        {
            get => definition;
            set => definition = value;
        }

        /// <summary>The assigned definition, or the runtime fallback when none is assigned.</summary>
        public VaultPrototypeDefinition ActiveDefinition => GetActiveDefinition();

        public bool GenerateOnEnable
        {
            get => generateOnEnable;
            set => generateOnEnable = value;
        }

        public bool IncludePreviewLighting
        {
            get => includePreviewLighting;
            set => includePreviewLighting = value;
        }

        public bool BuildColliders
        {
            get => buildColliders;
            set => buildColliders = value;
        }

        public VaultArchitectureValidationReport LastValidationReport => lastValidationReport;

        private void OnEnable()
        {
            if (generateOnEnable)
            {
                Generate();
            }
        }

        private void OnDestroy()
        {
            ClearGenerated();
            DestroyOwnedResources();
            if (runtimeFallbackDefinition != null)
            {
                DestroyGeneratedObject(runtimeFallbackDefinition);
                runtimeFallbackDefinition = null;
            }
        }

        [ContextMenu("Generate Vault Architecture")]
        public void Generate()
        {
            VaultPrototypeDefinition activeDefinition = GetActiveDefinition();
            ClearGenerated();
            DestroyOwnedResources();

            materialSet = VaultMaterialFactory.CreateMaterialSet(activeDefinition);
            for (int i = 0; i < materialSet.CreatedResources.Count; i++)
            {
                materialSet.CreatedResources[i].hideFlags = ProceduralHideFlags;
            }

            var root = new GameObject(GeneratedRootName);
            root.hideFlags = ProceduralHideFlags;
            generatedRoot = root.transform;
            generatedRoot.SetParent(transform, false);
            generatedRoot.localPosition = Vector3.zero;
            generatedRoot.localRotation = Quaternion.identity;
            generatedRoot.localScale = Vector3.one;

            Transform architecture = CreateGroup(generatedRoot, "Architecture");
            BuildFloorAndPit(architecture, activeDefinition, materialSet);
            BuildPerimeterWalls(architecture, activeDefinition, materialSet);
            BuildCarpet(architecture, activeDefinition, materialSet);
            BuildBanners(architecture, activeDefinition, materialSet);
            BuildSkylight(architecture, activeDefinition, materialSet);
            BuildBalconyAndSignage(architecture, activeDefinition, materialSet);
            BuildHatchAndRope(architecture, activeDefinition, materialSet);

            Transform mounts = CreateGroup(generatedRoot, "IntegrationMounts");
            BuildIntegrationMounts(mounts, activeDefinition);

            if (includePreviewLighting)
            {
                BuildPreviewLighting(generatedRoot, activeDefinition);
            }

            lastValidationReport = ValidateGenerated();
        }

        [ContextMenu("Clear Generated Vault")]
        public void ClearGenerated()
        {
            var meshesToDestroy = new HashSet<Mesh>();
            if (generatedRoot != null)
            {
                CollectGeneratedMeshes(generatedRoot, meshesToDestroy);
                DestroyGeneratedObject(generatedRoot.gameObject);
                generatedRoot = null;
            }

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == GeneratedRootName)
                {
                    CollectGeneratedMeshes(child, meshesToDestroy);
                    DestroyGeneratedObject(child.gameObject);
                }
            }

            foreach (Mesh mesh in meshesToDestroy)
            {
                if (mesh != null)
                {
                    DestroyGeneratedObject(mesh);
                }
            }

            createdMeshes.Clear();
            lastValidationReport = null;
        }

        public VaultArchitectureValidationReport ValidateGenerated()
        {
            Transform root = FindGeneratedRoot();
            if (root == null)
            {
                return new VaultArchitectureValidationReport(0, 0, 0, 0, 0, 0, false, false, false, false, false, false);
            }

            int generatedChildCount = root.GetComponentsInChildren<Transform>(true).Length - 1;
            MeshFilter[] meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
            VaultArchitectureAnchor[] anchors = root.GetComponentsInChildren<VaultArchitectureAnchor>(true);
            int missingMeshCount = 0;
            int vertexCount = 0;
            int triangleCount = 0;
            bool hasInvalidMesh = false;

            for (int i = 0; i < meshFilters.Length; i++)
            {
                Mesh mesh = meshFilters[i].sharedMesh;
                if (mesh == null)
                {
                    missingMeshCount++;
                    continue;
                }

                vertexCount += mesh.vertexCount;
                triangleCount += mesh.triangles.Length / 3;
                string error;
                if (!VaultArchitectureMeshFactory.TryValidateMesh(mesh, out error))
                {
                    hasInvalidMesh = true;
                }
            }

            bool hasHatch = false;
            bool hasRopeTop = false;
            bool hasRopeBottom = false;
            bool hasBalconySignage = false;
            bool hasLayerSignage = false;
            bool hasTeleport = false;
            for (int i = 0; i < anchors.Length; i++)
            {
                hasHatch |= anchors[i].Role == VaultAnchorRole.Hatch;
                hasRopeTop |= anchors[i].Role == VaultAnchorRole.RopeDescentTop;
                hasRopeBottom |= anchors[i].Role == VaultAnchorRole.RopeDescentBottom;
                hasBalconySignage |= anchors[i].Role == VaultAnchorRole.BalconySignage;
                hasLayerSignage |= anchors[i].Role == VaultAnchorRole.LayerSignage;
                hasTeleport |= anchors[i].Role == VaultAnchorRole.TeleportPad;
            }

            return new VaultArchitectureValidationReport(
                generatedChildCount,
                meshFilters.Length,
                missingMeshCount,
                anchors.Length,
                vertexCount,
                triangleCount,
                hasHatch,
                hasRopeTop && hasRopeBottom,
                hasBalconySignage,
                hasLayerSignage,
                hasTeleport,
                hasInvalidMesh);
        }

        [ContextMenu("Log Validation Report")]
        public void LogValidationReport()
        {
            lastValidationReport = ValidateGenerated();
            Debug.Log(lastValidationReport.ToString(), this);
        }

        private VaultPrototypeDefinition GetActiveDefinition()
        {
            if (definition != null)
            {
                return definition;
            }

            if (runtimeFallbackDefinition == null)
            {
                runtimeFallbackDefinition = ScriptableObject.CreateInstance<VaultPrototypeDefinition>();
                runtimeFallbackDefinition.hideFlags = HideFlags.HideAndDontSave;
            }

            return runtimeFallbackDefinition;
        }

        private Transform FindGeneratedRoot()
        {
            if (generatedRoot != null)
            {
                return generatedRoot;
            }

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.name == GeneratedRootName)
                {
                    generatedRoot = child;
                    return generatedRoot;
                }
            }

            return null;
        }

        private void BuildFloorAndPit(
            Transform parent,
            VaultPrototypeDefinition activeDefinition,
            VaultPrototypeMaterialSet materials)
        {
            Mesh floorMesh = VaultArchitectureMeshFactory.CreateLobbyFloorMesh(activeDefinition);
            CreateMeshObject(parent, "Lobby_CheckerFloor", floorMesh, materials.LobbyChecker, true);

            Mesh rimMesh = VaultArchitectureMeshFactory.CreatePitRimMesh(activeDefinition);
            CreateMeshObject(parent, "Pit_BrassRim", rimMesh, materials.Brass, false);

            Mesh pitWallMesh = VaultArchitectureMeshFactory.CreatePitWallMesh(activeDefinition);
            CreateMeshObject(parent, "Pit_BlackGreenWall", pitWallMesh, materials.WallTile, true);

            Mesh pitFloorMesh = VaultArchitectureMeshFactory.CreatePitFloorMesh(activeDefinition);
            CreateMeshObject(parent, "Pit_FloorPan", pitFloorMesh, materials.PitFloor, true);

            var brassGrid = new ProceduralMeshBuilder();
            int loopPoints = Mathf.Max(32, activeDefinition.radialSegments / 2);
            float[] gridDepths = { 0.18f, 0.38f, 0.58f, 0.78f };
            for (int i = 0; i < gridDepths.Length; i++)
            {
                float y = -activeDefinition.pitDepth * gridDepths[i];
                brassGrid.AddTube(
                    VaultArchitectureMeshFactory.CreatePitLoopPath(activeDefinition, y, -0.1f, loopPoints),
                    0.018f,
                    5,
                    true);
            }

            const int ribCount = 16;
            for (int i = 0; i < ribCount; i++)
            {
                float theta = i / (float)ribCount * Mathf.PI * 2f;
                Vector3 top = VaultPitGeometry.EvaluatePlanPosition(
                    theta,
                    activeDefinition.pitSemiWidth,
                    activeDefinition.pitSemiDepth,
                    activeDefinition.pitPlan,
                    -0.08f,
                    -0.11f);
                Vector3 bottom = VaultPitGeometry.EvaluatePlanPosition(
                    theta,
                    activeDefinition.pitSemiWidth,
                    activeDefinition.pitSemiDepth,
                    activeDefinition.pitPlan,
                    -activeDefinition.pitDepth + 0.12f,
                    -0.11f);
                brassGrid.AddCylinderBetween(top, bottom, 0.016f, 5, false);
            }

            CreateMeshObject(
                parent,
                "Pit_BrassWallGrid",
                brassGrid.BuildMesh("VaultPit_BrassGridProcedural"),
                materials.Brass,
                false);

            BuildRails(parent, activeDefinition, materials);
        }

        private void BuildRails(
            Transform parent,
            VaultPrototypeDefinition activeDefinition,
            VaultPrototypeMaterialSet materials)
        {
            var brass = new ProceduralMeshBuilder();
            int loopPoints = Mathf.Max(40, activeDefinition.radialSegments / 2);
            brass.AddTube(
                VaultArchitectureMeshFactory.CreatePitLoopPath(
                    activeDefinition,
                    activeDefinition.railHeight,
                    activeDefinition.railOutset,
                    loopPoints),
                activeDefinition.upperRailRadius,
                8,
                true);
            brass.AddTube(
                VaultArchitectureMeshFactory.CreatePitLoopPath(
                    activeDefinition,
                    activeDefinition.railHeight * 0.58f,
                    activeDefinition.railOutset,
                    loopPoints),
                activeDefinition.lowerRailRadius,
                7,
                true);

            for (int i = 0; i < activeDefinition.railPostCount; i++)
            {
                float theta = i / (float)activeDefinition.railPostCount * Mathf.PI * 2f;
                Vector3 basePosition = VaultPitGeometry.EvaluatePlanPosition(
                    theta,
                    activeDefinition.pitSemiWidth,
                    activeDefinition.pitSemiDepth,
                    activeDefinition.pitPlan,
                    0.035f,
                    activeDefinition.railOutset);
                Vector3 topPosition = basePosition + Vector3.up * activeDefinition.railHeight;
                brass.AddCylinderBetween(basePosition, topPosition, 0.035f, 6, true);
            }

            CreateMeshObject(
                parent,
                "Pit_BrassRailSystem",
                brass.BuildMesh("VaultPit_BrassRailSystemProcedural"),
                materials.Brass,
                true);

            var blackSupports = new ProceduralMeshBuilder();
            for (int i = 0; i < activeDefinition.railPostCount; i++)
            {
                float theta = (i + 0.5f) / activeDefinition.railPostCount * Mathf.PI * 2f;
                Vector3 lower = VaultPitGeometry.EvaluatePlanPosition(
                    theta,
                    activeDefinition.pitSemiWidth,
                    activeDefinition.pitSemiDepth,
                    activeDefinition.pitPlan,
                    0.08f,
                    activeDefinition.railOutset + 0.08f);
                Vector3 upper = VaultPitGeometry.EvaluatePlanPosition(
                    theta + 0.035f,
                    activeDefinition.pitSemiWidth,
                    activeDefinition.pitSemiDepth,
                    activeDefinition.pitPlan,
                    activeDefinition.railHeight * 0.55f,
                    activeDefinition.railOutset + 0.02f);
                blackSupports.AddCylinderBetween(lower, upper, 0.015f, 5, false);
            }

            CreateMeshObject(
                parent,
                "Pit_BlackRailBracing",
                blackSupports.BuildMesh("VaultPit_BlackRailBracingProcedural"),
                materials.BlackMetal,
                false);
        }

        private void BuildPerimeterWalls(
            Transform parent,
            VaultPrototypeDefinition activeDefinition,
            VaultPrototypeMaterialSet materials)
        {
            float halfWidth = activeDefinition.lobbyWidth * 0.5f;
            float halfDepth = activeDefinition.lobbyDepth * 0.5f;
            float height = activeDefinition.wallHeight;
            float thickness = activeDefinition.wallThickness;
            var wall = new ProceduralMeshBuilder();
            var brass = new ProceduralMeshBuilder();
            var black = new ProceduralMeshBuilder();

            wall.AddBox(
                new Vector3(0f, height * 0.5f, halfDepth + thickness * 0.5f),
                new Vector3(activeDefinition.lobbyWidth + thickness * 2f, height, thickness),
                Quaternion.identity);
            wall.AddBox(
                new Vector3(0f, height * 0.5f, -halfDepth - thickness * 0.5f),
                new Vector3(activeDefinition.lobbyWidth + thickness * 2f, height, thickness),
                Quaternion.identity);
            wall.AddBox(
                new Vector3(halfWidth + thickness * 0.5f, height * 0.5f, 0f),
                new Vector3(thickness, height, activeDefinition.lobbyDepth),
                Quaternion.identity);
            wall.AddBox(
                new Vector3(-halfWidth - thickness * 0.5f, height * 0.5f, 0f),
                new Vector3(thickness, height, activeDefinition.lobbyDepth),
                Quaternion.identity);

            AddWallTrim(brass, halfWidth, halfDepth, height, activeDefinition.lobbyWidth, activeDefinition.lobbyDepth);
            AddWallPanels(black, halfWidth, halfDepth, height, activeDefinition.lobbyWidth, activeDefinition.lobbyDepth);

            CreateMeshObject(
                parent,
                "Lobby_BlackGreenPerimeterWalls",
                wall.BuildMesh("VaultLobby_PerimeterWallsProcedural"),
                materials.WallTile,
                true);
            CreateMeshObject(
                parent,
                "Lobby_BrassWallGrid",
                brass.BuildMesh("VaultLobby_BrassWallGridProcedural"),
                materials.Brass,
                false);
            CreateMeshObject(
                parent,
                "Lobby_BlackSupportMeshPanels",
                black.BuildMesh("VaultLobby_BlackSupportPanelsProcedural"),
                materials.BlackMetal,
                false);
        }

        private static void AddWallTrim(
            ProceduralMeshBuilder brass,
            float halfWidth,
            float halfDepth,
            float height,
            float width,
            float depth)
        {
            float[] trimHeights = { 0.24f, height * 0.56f, height - 0.16f };
            for (int i = 0; i < trimHeights.Length; i++)
            {
                float y = trimHeights[i];
                brass.AddBox(new Vector3(0f, y, halfDepth - 0.026f), new Vector3(width, 0.075f, 0.052f), Quaternion.identity);
                brass.AddBox(new Vector3(0f, y, -halfDepth + 0.026f), new Vector3(width, 0.075f, 0.052f), Quaternion.identity);
                brass.AddBox(new Vector3(halfWidth - 0.026f, y, 0f), new Vector3(0.052f, 0.075f, depth), Quaternion.identity);
                brass.AddBox(new Vector3(-halfWidth + 0.026f, y, 0f), new Vector3(0.052f, 0.075f, depth), Quaternion.identity);
            }

            int xBays = Mathf.Max(3, Mathf.FloorToInt(width / 2.5f));
            for (int i = 0; i <= xBays; i++)
            {
                float x = Mathf.Lerp(-halfWidth + 1.15f, halfWidth - 1.15f, i / (float)xBays);
                brass.AddBox(new Vector3(x, height * 0.5f, halfDepth - 0.028f), new Vector3(0.055f, height * 0.72f, 0.056f), Quaternion.identity);
                brass.AddBox(new Vector3(x, height * 0.5f, -halfDepth + 0.028f), new Vector3(0.055f, height * 0.72f, 0.056f), Quaternion.identity);
            }

            int zBays = Mathf.Max(3, Mathf.FloorToInt(depth / 2.5f));
            for (int i = 0; i <= zBays; i++)
            {
                float z = Mathf.Lerp(-halfDepth + 1.15f, halfDepth - 1.15f, i / (float)zBays);
                brass.AddBox(new Vector3(halfWidth - 0.028f, height * 0.5f, z), new Vector3(0.056f, height * 0.72f, 0.055f), Quaternion.identity);
                brass.AddBox(new Vector3(-halfWidth + 0.028f, height * 0.5f, z), new Vector3(0.056f, height * 0.72f, 0.055f), Quaternion.identity);
            }
        }

        private static void AddWallPanels(
            ProceduralMeshBuilder black,
            float halfWidth,
            float halfDepth,
            float height,
            float width,
            float depth)
        {
            float panelY = height * 0.52f;
            float panelHeight = height * 0.28f;
            const float panelWidth = 2.25f;
            int xBays = Mathf.Max(2, Mathf.FloorToInt(width / 5f));
            for (int i = 0; i < xBays; i++)
            {
                float x = Mathf.Lerp(-halfWidth + 3f, halfWidth - 3f, xBays == 1 ? 0.5f : i / (float)(xBays - 1));
                AddLatticePanel(
                    black,
                    new Vector3(x, panelY, halfDepth - 0.045f),
                    panelWidth,
                    panelHeight,
                    true);
                AddLatticePanel(
                    black,
                    new Vector3(x, panelY, -halfDepth + 0.045f),
                    panelWidth,
                    panelHeight,
                    true);
            }

            int zBays = Mathf.Max(2, Mathf.FloorToInt(depth / 5f));
            for (int i = 0; i < zBays; i++)
            {
                float z = Mathf.Lerp(-halfDepth + 3f, halfDepth - 3f, zBays == 1 ? 0.5f : i / (float)(zBays - 1));
                AddLatticePanel(
                    black,
                    new Vector3(halfWidth - 0.045f, panelY, z),
                    panelWidth,
                    panelHeight,
                    false);
                AddLatticePanel(
                    black,
                    new Vector3(-halfWidth + 0.045f, panelY, z),
                    panelWidth,
                    panelHeight,
                    false);
            }
        }

        private static void AddLatticePanel(
            ProceduralMeshBuilder builder,
            Vector3 center,
            float width,
            float height,
            bool horizontalAxisIsX)
        {
            Vector3 horizontal = horizontalAxisIsX ? Vector3.right : Vector3.forward;
            Vector3 halfHorizontal = horizontal * (width * 0.5f);
            Vector3 halfVertical = Vector3.up * (height * 0.5f);
            Vector3 bottomLeft = center - halfHorizontal - halfVertical;
            Vector3 bottomRight = center + halfHorizontal - halfVertical;
            Vector3 topRight = center + halfHorizontal + halfVertical;
            Vector3 topLeft = center - halfHorizontal + halfVertical;
            const float rodRadius = 0.018f;

            builder.AddCylinderBetween(bottomLeft, bottomRight, rodRadius, 4, false);
            builder.AddCylinderBetween(bottomRight, topRight, rodRadius, 4, false);
            builder.AddCylinderBetween(topRight, topLeft, rodRadius, 4, false);
            builder.AddCylinderBetween(topLeft, bottomLeft, rodRadius, 4, false);
            builder.AddCylinderBetween(bottomLeft, topRight, rodRadius * 0.82f, 4, false);
            builder.AddCylinderBetween(bottomRight, topLeft, rodRadius * 0.82f, 4, false);
        }

        private void BuildCarpet(
            Transform parent,
            VaultPrototypeDefinition activeDefinition,
            VaultPrototypeMaterialSet materials)
        {
            float zStart = activeDefinition.pitSemiDepth + activeDefinition.carpetPitGap;
            float zEnd = activeDefinition.lobbyDepth * 0.5f - 0.85f;
            float zCenter = (zStart + zEnd) * 0.5f;
            float length = zEnd - zStart;
            var red = new ProceduralMeshBuilder();
            var gold = new ProceduralMeshBuilder();
            float y = activeDefinition.carpetRaise;

            red.AddXZRectangle(new Vector3(0f, y, zCenter), new Vector2(activeDefinition.carpetWidth, length), 0.35f);
            float borderWidth = 0.11f;
            gold.AddXZRectangle(
                new Vector3(-activeDefinition.carpetWidth * 0.5f + borderWidth * 0.5f, y + 0.004f, zCenter),
                new Vector2(borderWidth, length),
                0.5f);
            gold.AddXZRectangle(
                new Vector3(activeDefinition.carpetWidth * 0.5f - borderWidth * 0.5f, y + 0.004f, zCenter),
                new Vector2(borderWidth, length),
                0.5f);

            Vector2 starCenter = new Vector2(0f, zEnd - 2.35f);
            gold.AddXZPolygon(
                CreateStarPoints(starCenter, 1.05f, 0.42f, 8, Mathf.PI * 0.5f),
                y + 0.008f,
                0.6f);

            for (int i = 0; i < 3; i++)
            {
                float z = zStart + 0.9f + i * 1.15f;
                Vector2 chevronPoint = new Vector2(0f, z - 0.22f);
                AddXZThickLine(
                    gold,
                    new Vector2(-0.86f, z + 0.42f),
                    chevronPoint,
                    0.28f,
                    y + 0.007f,
                    0.6f);
                AddXZThickLine(
                    gold,
                    chevronPoint,
                    new Vector2(0.86f, z + 0.42f),
                    0.28f,
                    y + 0.007f,
                    0.6f);
            }

            CreateMeshObject(
                parent,
                "Lobby_RedArtDecoCarpet",
                red.BuildMesh("VaultLobby_RedCarpetProcedural"),
                materials.Carpet,
                false);
            CreateMeshObject(
                parent,
                "Lobby_GoldArtDecoCarpetGeometry",
                gold.BuildMesh("VaultLobby_CarpetGoldGeometryProcedural"),
                materials.CarpetAccent,
                false);
        }

        private void BuildBanners(
            Transform parent,
            VaultPrototypeDefinition activeDefinition,
            VaultPrototypeMaterialSet materials)
        {
            Mesh bannerMesh = VaultArchitectureMeshFactory.CreateBannerMesh(
                activeDefinition.bannerWidth,
                activeDefinition.bannerHeight,
                activeDefinition.bannerWaveAmplitude);
            Mesh emblemMesh = VaultArchitectureMeshFactory.CreateDiamondEmblemMesh(
                activeDefinition.bannerWidth * 0.5f,
                activeDefinition.bannerHeight * 0.27f);

            Mesh rodMesh = CreateRodMesh(activeDefinition.bannerWidth * 1.28f, 0.035f);
            Material[] bannerMaterials =
            {
                materials.BannerPurple,
                materials.BannerRed,
                materials.BannerGreen,
                materials.BannerPurple,
                materials.BannerRed,
                materials.BannerGreen
            };

            float halfWidth = activeDefinition.lobbyWidth * 0.5f;
            float halfDepth = activeDefinition.lobbyDepth * 0.5f;
            float topY = activeDefinition.wallHeight - 1.05f;
            Vector3[] positions =
            {
                new Vector3(-halfWidth + 4.1f, topY, halfDepth - 0.12f),
                new Vector3(halfWidth - 4.1f, topY, halfDepth - 0.12f),
                new Vector3(-halfWidth + 5.0f, topY, -halfDepth + 0.12f),
                new Vector3(halfWidth - 5.0f, topY, -halfDepth + 0.12f),
                new Vector3(-halfWidth + 0.12f, topY, -halfDepth + 4.4f),
                new Vector3(halfWidth - 0.12f, topY, halfDepth - 4.4f)
            };
            float[] rotations = { 180f, 180f, 0f, 0f, 90f, -90f };
            string[] names = { "NorthWest", "NorthEast", "SouthWest", "SouthEast", "West", "East" };

            for (int i = 0; i < positions.Length; i++)
            {
                Transform bannerRoot = CreateGroup(parent, "Banner_" + names[i]);
                bannerRoot.localPosition = positions[i];
                bannerRoot.localRotation = Quaternion.Euler(0f, rotations[i], 0f);
                CreateMeshObject(bannerRoot, "Cloth", bannerMesh, bannerMaterials[i], false);
                GameObject emblem = CreateMeshObject(bannerRoot, "GemEmblem", emblemMesh, materials.CarpetAccent, false);
                emblem.transform.localPosition = new Vector3(0f, -activeDefinition.bannerHeight * 0.43f, 0.055f);
                GameObject topRod = CreateMeshObject(bannerRoot, "TopRod", rodMesh, materials.Brass, false);
                topRod.transform.localPosition = new Vector3(0f, 0.025f, 0f);
                GameObject bottomRod = CreateMeshObject(bannerRoot, "BottomRod", rodMesh, materials.Brass, false);
                bottomRod.transform.localPosition = new Vector3(0f, -activeDefinition.bannerHeight, 0f);
            }
        }

        private void BuildSkylight(
            Transform parent,
            VaultPrototypeDefinition activeDefinition,
            VaultPrototypeMaterialSet materials)
        {
            Mesh shaftMesh = VaultArchitectureMeshFactory.CreateLightShaftMesh(activeDefinition);
            GameObject shaft = CreateMeshObject(parent, "Skylight_VolumetricShaft", shaftMesh, materials.Skylight, false);
            MeshRenderer shaftRenderer = shaft.GetComponent<MeshRenderer>();
            if (shaftRenderer != null)
            {
                shaftRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var brass = new ProceduralMeshBuilder();
            int ringPoints = 40;
            var topRing = new List<Vector3>(ringPoints);
            float topY = activeDefinition.skylightHeight + 0.22f;
            for (int i = 0; i < ringPoints; i++)
            {
                float theta = i / (float)ringPoints * Mathf.PI * 2f;
                topRing.Add(new Vector3(
                    activeDefinition.skylightOffset.x + Mathf.Cos(theta) * (activeDefinition.skylightTopRadius + 0.12f),
                    topY,
                    activeDefinition.skylightOffset.y + Mathf.Sin(theta) * (activeDefinition.skylightTopRadius + 0.12f)));
            }

            brass.AddTube(topRing, 0.075f, 8, true);
            CreateMeshObject(
                parent,
                "Skylight_BrassTopRing",
                brass.BuildMesh("VaultSkylight_BrassRingProcedural"),
                materials.Brass,
                false);

            var black = new ProceduralMeshBuilder();
            float beamY = activeDefinition.wallHeight + 0.03f;
            float openingHalf = activeDefinition.skylightBottomRadius + 0.65f;
            float centerX = activeDefinition.skylightOffset.x;
            float centerZ = activeDefinition.skylightOffset.y;
            black.AddBox(new Vector3(centerX, beamY, centerZ - openingHalf), new Vector3(openingHalf * 2.5f, 0.16f, 0.22f), Quaternion.identity);
            black.AddBox(new Vector3(centerX, beamY, centerZ + openingHalf), new Vector3(openingHalf * 2.5f, 0.16f, 0.22f), Quaternion.identity);
            black.AddBox(new Vector3(centerX - openingHalf, beamY, centerZ), new Vector3(0.22f, 0.16f, openingHalf * 2.5f), Quaternion.identity);
            black.AddBox(new Vector3(centerX + openingHalf, beamY, centerZ), new Vector3(0.22f, 0.16f, openingHalf * 2.5f), Quaternion.identity);

            float halfWidth = activeDefinition.lobbyWidth * 0.5f;
            float halfDepth = activeDefinition.lobbyDepth * 0.5f;
            float[] crossBeamZ =
            {
                -halfDepth + 1.2f,
                centerZ - openingHalf - 1.1f,
                centerZ + openingHalf + 1.1f,
                halfDepth - 1.2f
            };
            for (int i = 0; i < crossBeamZ.Length; i++)
            {
                black.AddBox(
                    new Vector3(0f, beamY, crossBeamZ[i]),
                    new Vector3(activeDefinition.lobbyWidth - 1.4f, 0.14f, 0.2f),
                    Quaternion.identity);
            }

            float[] longitudinalBeamX =
            {
                -halfWidth + 1.2f,
                centerX - openingHalf - 1.1f,
                centerX + openingHalf + 1.1f,
                halfWidth - 1.2f
            };
            for (int i = 0; i < longitudinalBeamX.Length; i++)
            {
                black.AddBox(
                    new Vector3(longitudinalBeamX[i], beamY, 0f),
                    new Vector3(0.2f, 0.14f, activeDefinition.lobbyDepth - 1.4f),
                    Quaternion.identity);
            }

            CreateMeshObject(
                parent,
                "Skylight_CofferFrame",
                black.BuildMesh("VaultSkylight_CofferFrameProcedural"),
                materials.BlackMetal,
                false);
        }

        private void BuildBalconyAndSignage(
            Transform parent,
            VaultPrototypeDefinition activeDefinition,
            VaultPrototypeMaterialSet materials)
        {
            float halfDepth = activeDefinition.lobbyDepth * 0.5f;
            float wallZ = -halfDepth;
            float platformZ = wallZ + activeDefinition.wallThickness + activeDefinition.balconyDepth * 0.5f;
            float frontZ = platformZ + activeDefinition.balconyDepth * 0.5f;
            float y = activeDefinition.balconyHeight;
            var black = new ProceduralMeshBuilder();
            var brass = new ProceduralMeshBuilder();

            black.AddBox(
                new Vector3(0f, y, platformZ),
                new Vector3(activeDefinition.balconyWidth, 0.18f, activeDefinition.balconyDepth),
                Quaternion.identity);
            black.AddBox(
                new Vector3(0f, y + 0.62f, frontZ),
                new Vector3(activeDefinition.balconyWidth, 0.055f, 0.055f),
                Quaternion.identity);

            int postCount = Mathf.Max(4, Mathf.FloorToInt(activeDefinition.balconyWidth / 1.4f));
            for (int i = 0; i <= postCount; i++)
            {
                float x = Mathf.Lerp(-activeDefinition.balconyWidth * 0.5f, activeDefinition.balconyWidth * 0.5f, i / (float)postCount);
                brass.AddCylinderBetween(
                    new Vector3(x, y + 0.08f, frontZ),
                    new Vector3(x, y + 0.92f, frontZ),
                    0.027f,
                    6,
                    true);
            }

            brass.AddBox(
                new Vector3(0f, y + 0.94f, frontZ),
                new Vector3(activeDefinition.balconyWidth + 0.18f, 0.07f, 0.07f),
                Quaternion.identity);
            brass.AddBox(
                new Vector3(0f, y + 0.09f, frontZ - 0.04f),
                new Vector3(activeDefinition.balconyWidth + 0.12f, 0.08f, 0.08f),
                Quaternion.identity);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * activeDefinition.balconyWidth * 0.38f;
                brass.AddCylinderBetween(
                    new Vector3(x, y - 1.05f, wallZ + 0.06f),
                    new Vector3(x, y - 0.09f, frontZ - 0.18f),
                    0.045f,
                    6,
                    true);
            }

            AddSignageFrames(brass, black, activeDefinition, wallZ);

            CreateMeshObject(
                parent,
                "Balcony_BlackPlatform",
                black.BuildMesh("VaultBalcony_BlackPlatformProcedural"),
                materials.BlackMetal,
                true);
            CreateMeshObject(
                parent,
                "Balcony_BrassRailsAndSignage",
                brass.BuildMesh("VaultBalcony_BrassRailsSignageProcedural"),
                materials.Brass,
                true);
        }

        private static void AddSignageFrames(
            ProceduralMeshBuilder brass,
            ProceduralMeshBuilder black,
            VaultPrototypeDefinition definition,
            float wallZ)
        {
            float signY = definition.balconyHeight + 1.32f;
            float signZ = wallZ + definition.wallThickness + 0.04f;
            float spacing = definition.signageWidth + 0.55f;
            for (int i = -1; i <= 1; i++)
            {
                float x = i * spacing;
                black.AddBox(
                    new Vector3(x, signY, signZ),
                    new Vector3(definition.signageWidth, definition.signageHeight, 0.055f),
                    Quaternion.identity);
                brass.AddBox(
                    new Vector3(x, signY + definition.signageHeight * 0.5f, signZ + 0.025f),
                    new Vector3(definition.signageWidth + 0.12f, 0.065f, 0.065f),
                    Quaternion.identity);
                brass.AddBox(
                    new Vector3(x, signY - definition.signageHeight * 0.5f, signZ + 0.025f),
                    new Vector3(definition.signageWidth + 0.12f, 0.065f, 0.065f),
                    Quaternion.identity);
                brass.AddBox(
                    new Vector3(x - definition.signageWidth * 0.5f, signY, signZ + 0.025f),
                    new Vector3(0.065f, definition.signageHeight + 0.1f, 0.065f),
                    Quaternion.identity);
                brass.AddBox(
                    new Vector3(x + definition.signageWidth * 0.5f, signY, signZ + 0.025f),
                    new Vector3(0.065f, definition.signageHeight + 0.1f, 0.065f),
                    Quaternion.identity);
            }
        }

        private void BuildHatchAndRope(
            Transform parent,
            VaultPrototypeDefinition activeDefinition,
            VaultPrototypeMaterialSet materials)
        {
            Vector3 hatchCenter = activeDefinition.GetHatchCenter();
            var hatch = new ProceduralMeshBuilder();
            var brass = new ProceduralMeshBuilder();
            var rope = new ProceduralMeshBuilder();

            hatch.AddBox(
                hatchCenter,
                new Vector3(activeDefinition.hatchWidth, activeDefinition.hatchThickness, activeDefinition.hatchDepth),
                Quaternion.identity);

            float frameY = hatchCenter.y + activeDefinition.hatchThickness * 0.62f;
            float halfW = activeDefinition.hatchWidth * 0.5f;
            float halfD = activeDefinition.hatchDepth * 0.5f;
            brass.AddBox(new Vector3(hatchCenter.x, frameY, hatchCenter.z - halfD), new Vector3(activeDefinition.hatchWidth + 0.28f, 0.1f, 0.12f), Quaternion.identity);
            brass.AddBox(new Vector3(hatchCenter.x, frameY, hatchCenter.z + halfD), new Vector3(activeDefinition.hatchWidth + 0.28f, 0.1f, 0.12f), Quaternion.identity);
            brass.AddBox(new Vector3(hatchCenter.x - halfW, frameY, hatchCenter.z), new Vector3(0.12f, 0.1f, activeDefinition.hatchDepth + 0.28f), Quaternion.identity);
            brass.AddBox(new Vector3(hatchCenter.x + halfW, frameY, hatchCenter.z), new Vector3(0.12f, 0.1f, activeDefinition.hatchDepth + 0.28f), Quaternion.identity);
            brass.AddCylinderBetween(
                new Vector3(hatchCenter.x - halfW, frameY + 0.05f, hatchCenter.z - halfD - 0.08f),
                new Vector3(hatchCenter.x + halfW, frameY + 0.05f, hatchCenter.z - halfD - 0.08f),
                0.055f,
                8,
                true);

            CreateMeshObject(
                parent,
                "Hatch_ClosedDoor",
                hatch.BuildMesh("VaultHatch_ClosedDoorProcedural"),
                materials.Hatch,
                true);
            CreateMeshObject(
                parent,
                "Hatch_BrassFrameAndHinge",
                brass.BuildMesh("VaultHatch_BrassFrameProcedural"),
                materials.Brass,
                true);

            Vector3 anchorBase = new Vector3(activeDefinition.ropeAnchorOffset.x, 0.03f, activeDefinition.ropeAnchorOffset.y);
            Vector3 ropeHangPoint = GetRopeHangPoint(activeDefinition);
            Vector3 postTop = anchorBase + Vector3.up * 0.48f;
            Vector3 armEnd = ropeHangPoint + Vector3.up * 0.05f;
            brass = new ProceduralMeshBuilder();
            brass.AddCylinderBetween(anchorBase, postTop, 0.045f, 8, true);
            brass.AddCylinderBetween(postTop, armEnd, 0.034f, 8, true);
            brass.AddCylinderBetween(
                anchorBase + Vector3.up * 0.18f,
                Vector3.Lerp(postTop, armEnd, 0.58f) + Vector3.down * 0.035f,
                0.023f,
                6,
                true);
            List<Vector3> eyelet = CreateCirclePath(
                ropeHangPoint,
                0.15f,
                Vector3.right,
                Vector3.forward,
                24);
            brass.AddTube(eyelet, 0.025f, 6, true);
            CreateMeshObject(
                parent,
                "Rope_BrassAnchorPost",
                brass.BuildMesh("VaultRope_BrassAnchorPostProcedural"),
                materials.Brass,
                true);

            var coilPath = new List<Vector3>();
            const int coilPoints = 150;
            const float coilTurns = 5.5f;
            for (int i = 0; i < coilPoints; i++)
            {
                float t = i / (float)(coilPoints - 1);
                float angle = t * coilTurns * Mathf.PI * 2f;
                float radius = Mathf.Lerp(0.46f, 0.12f, t);
                coilPath.Add(new Vector3(
                    anchorBase.x + Mathf.Cos(angle) * radius,
                    0.055f + t * 0.025f,
                    anchorBase.z + Mathf.Sin(angle) * radius));
            }

            rope.AddTube(coilPath, 0.028f, 5, false, true);
            Vector3 ropeBottom = new Vector3(
                ropeHangPoint.x,
                -activeDefinition.pitDepth + 0.32f,
                ropeHangPoint.z);
            rope.AddTube(
                new[]
                {
                    ropeHangPoint + Vector3.down * 0.06f,
                    Vector3.Lerp(ropeHangPoint, ropeBottom, 0.42f) + new Vector3(0.045f, 0f, -0.025f),
                    ropeBottom
                },
                0.026f,
                6,
                false,
                true);
            rope.AddTube(
                new[]
                {
                    new Vector3(anchorBase.x - 0.34f, 0.06f, anchorBase.z + 0.18f),
                    new Vector3(anchorBase.x - 0.72f, 0.07f, anchorBase.z + 0.42f),
                    new Vector3(anchorBase.x - 0.9f, 0.1f, anchorBase.z + 0.82f)
                },
                0.028f,
                5,
                false,
                true);
            CreateMeshObject(
                parent,
                "Rope_CoiledDescentLine",
                rope.BuildMesh("VaultRope_CoiledLineProcedural"),
                materials.Rope,
                false);
        }

        private void BuildIntegrationMounts(Transform parent, VaultPrototypeDefinition activeDefinition)
        {
            float halfWidth = activeDefinition.lobbyWidth * 0.5f;
            float halfDepth = activeDefinition.lobbyDepth * 0.5f;
            Vector3 hatchCenter = activeDefinition.GetHatchCenter();
            Vector3 ropeHangPoint = GetRopeHangPoint(activeDefinition);
            Vector3 ropeBottom = new Vector3(
                ropeHangPoint.x,
                -activeDefinition.pitDepth + 0.26f,
                ropeHangPoint.z);

            CreateAnchor(parent, VaultAnchorRole.Hatch, "HatchCenter", hatchCenter + Vector3.up * 0.28f, "Hatch opening controller attaches here.");
            CreateAnchor(parent, VaultAnchorRole.RopeDescentTop, "RopeTop", ropeHangPoint, "Rope descent start/pulley attachment.");
            CreateAnchor(parent, VaultAnchorRole.RopeDescentBottom, "RopeBottom", ropeBottom, "Rope descent end and lower-chamber handoff.");

            float signY = activeDefinition.balconyHeight + 1.32f;
            float signZ = -halfDepth + activeDefinition.wallThickness + 0.16f;
            float spacing = activeDefinition.signageWidth + 0.55f;
            for (int i = -1; i <= 1; i++)
            {
                CreateAnchor(
                    parent,
                    VaultAnchorRole.BalconySignage,
                    "BalconySign" + (i + 2),
                    new Vector3(i * spacing, signY, signZ),
                    "Layer/completion signage plaque mount.");
            }

            for (int i = 0; i < 4; i++)
            {
                float theta = (i + 0.5f) / 4f * Mathf.PI * 2f;
                Vector3 position = VaultPitGeometry.EvaluatePlanPosition(
                    theta,
                    activeDefinition.pitSemiWidth,
                    activeDefinition.pitSemiDepth,
                    activeDefinition.pitPlan,
                    -1.25f - i * 1.15f,
                    -0.28f);
                CreateAnchor(
                    parent,
                    VaultAnchorRole.LayerSignage,
                    "PitLayerSign" + (i + 1),
                    position,
                    "In-pit layer progress sign mount.");
            }

            for (int i = 0; i < 4; i++)
            {
                float theta = i / 4f * Mathf.PI * 2f;
                Vector3 position = VaultPitGeometry.EvaluatePlanPosition(
                    theta,
                    activeDefinition.pitSemiWidth,
                    activeDefinition.pitSemiDepth,
                    activeDefinition.pitPlan,
                    0.06f,
                    activeDefinition.railOutset + 1.05f);
                CreateAnchor(
                    parent,
                    VaultAnchorRole.TeleportPad,
                    "TeleportPad" + (i + 1),
                    position,
                    "Teleport return pad mount; no interaction logic is included in this spike.");
            }

            CreateAnchor(
                parent,
                VaultAnchorRole.FenceStation,
                "FenceStation",
                new Vector3(4.8f, 0.08f, halfDepth - 3.1f),
                "Fence machine placement socket.");
            CreateAnchor(
                parent,
                VaultAnchorRole.BlackMarketWall,
                "BlackMarketWall",
                new Vector3(halfWidth - 0.18f, 1.35f, 3.8f),
                "Black-market wall display mount.",
                Quaternion.Euler(0f, -90f, 0f));
            CreateAnchor(
                parent,
                VaultAnchorRole.FacetsBoard,
                "FacetsBoard",
                new Vector3(-halfWidth + 0.18f, 1.45f, -2.8f),
                "FACETS lightboard wall mount.",
                Quaternion.Euler(0f, 90f, 0f));

            Vector3 pitAccess = VaultPitGeometry.EvaluatePlanPosition(
                Mathf.PI * 0.5f,
                activeDefinition.pitSemiWidth,
                activeDefinition.pitSemiDepth,
                activeDefinition.pitPlan,
                0.08f,
                activeDefinition.railOutset + 0.5f);
            CreateAnchor(parent, VaultAnchorRole.PitAccess, "PitAccessSouth", pitAccess, "Player pit entry/exit alignment point.");
        }

        private void BuildPreviewLighting(Transform parent, VaultPrototypeDefinition activeDefinition)
        {
            Transform lightRoot = CreateGroup(parent, "PreviewLighting");
            var brassFixtures = new ProceduralMeshBuilder();
            var blackFixtures = new ProceduralMeshBuilder();
            GameObject key = CreateGeneratedChild(lightRoot, "Skylight_KeyLight");
            key.transform.localPosition = new Vector3(
                activeDefinition.skylightOffset.x,
                activeDefinition.skylightHeight - 0.8f,
                activeDefinition.skylightOffset.y);
            key.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Light keyLight = key.AddComponent<Light>();
            keyLight.type = LightType.Spot;
            keyLight.color = new Color(0.72f, 0.9f, 1f, 1f);
            keyLight.intensity = 34f;
            keyLight.range = 16f;
            keyLight.spotAngle = 104f;
            keyLight.innerSpotAngle = 58f;
            keyLight.shadows = LightShadows.None;

            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? -activeDefinition.lobbyWidth * 0.32f : activeDefinition.lobbyWidth * 0.32f;
                float z = i % 2 == 0 ? -activeDefinition.lobbyDepth * 0.32f : activeDefinition.lobbyDepth * 0.32f;
                Vector3 pendantPosition = new Vector3(x, activeDefinition.wallHeight - 0.65f, z);
                AddPendantFixtureGeometry(brassFixtures, blackFixtures, pendantPosition, activeDefinition.wallHeight + 0.03f);

                GameObject pendant = CreateGeneratedChild(lightRoot, "WarmPendant" + (i + 1));
                pendant.transform.localPosition = pendantPosition;
                Light pendantLight = pendant.AddComponent<Light>();
                pendant.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                pendantLight.type = LightType.Spot;
                pendantLight.color = new Color(1f, 0.66f, 0.34f, 1f);
                pendantLight.intensity = 20f;
                pendantLight.range = 9f;
                pendantLight.spotAngle = 128f;
                pendantLight.innerSpotAngle = 70f;
                pendantLight.shadows = LightShadows.None;
            }

            CreateMeshObject(
                lightRoot,
                "PendantLamps_BrassChainsAndRims",
                brassFixtures.BuildMesh("VaultLobby_PendantBrassProcedural"),
                materialSet.Brass,
                false);
            CreateMeshObject(
                lightRoot,
                "PendantLamps_BlackShades",
                blackFixtures.BuildMesh("VaultLobby_PendantShadesProcedural"),
                materialSet.BlackMetal,
                false);
        }

        private static void AddPendantFixtureGeometry(
            ProceduralMeshBuilder brass,
            ProceduralMeshBuilder black,
            Vector3 pendantPosition,
            float ceilingY)
        {
            brass.AddCylinderBetween(
                pendantPosition + Vector3.up * 0.11f,
                new Vector3(pendantPosition.x, ceilingY, pendantPosition.z),
                0.012f,
                5,
                false);
            brass.AddCylinderBetween(
                pendantPosition + Vector3.up * 0.11f,
                pendantPosition + Vector3.up * 0.015f,
                0.06f,
                8,
                true);
            AddPendantShade(black, pendantPosition + Vector3.down * 0.07f, 0.075f, 0.25f, 0.24f, 6);
            brass.AddTube(
                CreateCirclePath(
                    pendantPosition + Vector3.down * 0.19f,
                    0.25f,
                    Vector3.right,
                    Vector3.forward,
                    24),
                0.012f,
                5,
                true);
        }

        private static void AddPendantShade(
            ProceduralMeshBuilder builder,
            Vector3 center,
            float topRadius,
            float bottomRadius,
            float height,
            int sides)
        {
            sides = Mathf.Max(3, sides);
            for (int side = 0; side < sides; side++)
            {
                float thetaA = side / (float)sides * Mathf.PI * 2f;
                float thetaB = (side + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 radialA = new Vector3(Mathf.Cos(thetaA), 0f, Mathf.Sin(thetaA));
                Vector3 radialB = new Vector3(Mathf.Cos(thetaB), 0f, Mathf.Sin(thetaB));
                float topY = center.y + height * 0.5f;
                float bottomY = center.y - height * 0.5f;
                Vector3 topA = new Vector3(center.x, topY, center.z) + radialA * topRadius;
                Vector3 topB = new Vector3(center.x, topY, center.z) + radialB * topRadius;
                Vector3 bottomA = new Vector3(center.x, bottomY, center.z) + radialA * bottomRadius;
                Vector3 bottomB = new Vector3(center.x, bottomY, center.z) + radialB * bottomRadius;
                Vector3 radialMid = (radialA + radialB).normalized;
                Vector3 normal = new Vector3(
                    radialMid.x,
                    -(bottomRadius - topRadius) / height,
                    radialMid.z).normalized;
                builder.AddQuad(topA, topB, bottomB, bottomA, normal);
            }
        }

        private Mesh CreateRodMesh(float width, float radius)
        {
            var builder = new ProceduralMeshBuilder();
            builder.AddCylinderBetween(
                new Vector3(-width * 0.5f, 0f, 0f),
                new Vector3(width * 0.5f, 0f, 0f),
                radius,
                8,
                true);
            return builder.BuildMesh("VaultBanner_RodProcedural");
        }

        private GameObject CreateMeshObject(
            Transform parent,
            string name,
            Mesh mesh,
            Material material,
            bool addCollider)
        {
            GameObject child = CreateGeneratedChild(parent, name);
            if (mesh != null)
            {
                mesh.hideFlags = ProceduralHideFlags;
                if (!createdMeshes.Contains(mesh))
                {
                    createdMeshes.Add(mesh);
                }
            }

            MeshFilter filter = child.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (addCollider && buildColliders && mesh != null)
            {
                MeshCollider collider = child.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
            }

            return child;
        }

        private Transform CreateGroup(Transform parent, string name)
        {
            GameObject child = CreateGeneratedChild(parent, name);
            return child.transform;
        }

        private GameObject CreateGeneratedChild(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.hideFlags = ProceduralHideFlags;
            child.transform.SetParent(parent, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            return child;
        }

        private VaultArchitectureAnchor CreateAnchor(
            Transform parent,
            VaultAnchorRole role,
            string label,
            Vector3 localPosition,
            string hint)
        {
            return CreateAnchor(parent, role, label, localPosition, hint, Quaternion.identity);
        }

        private VaultArchitectureAnchor CreateAnchor(
            Transform parent,
            VaultAnchorRole role,
            string label,
            Vector3 localPosition,
            string hint,
            Quaternion localRotation)
        {
            GameObject child = CreateGeneratedChild(parent, "Anchor_" + label);
            child.transform.localPosition = localPosition;
            child.transform.localRotation = localRotation;
            VaultArchitectureAnchor anchor = child.AddComponent<VaultArchitectureAnchor>();
            anchor.Configure(role, label, hint);
            return anchor;
        }

        private static void AddXZThickLine(
            ProceduralMeshBuilder builder,
            Vector2 start,
            Vector2 end,
            float width,
            float y,
            float uvScale)
        {
            Vector2 delta = end - start;
            float length = Mathf.Sqrt(delta.x * delta.x + delta.y * delta.y);
            if (length <= 0.0001f)
            {
                return;
            }

            Vector2 perpendicular = new Vector2(-delta.y, delta.x) / length * (width * 0.5f);
            builder.AddXZPolygon(
                new[]
                {
                    start + perpendicular,
                    end + perpendicular,
                    end - perpendicular,
                    start - perpendicular
                },
                y,
                uvScale);
        }

        private static Vector2[] CreateStarPoints(
            Vector2 center,
            float outerRadius,
            float innerRadius,
            int pointCount,
            float rotationRadians)
        {
            var points = new Vector2[pointCount * 2];
            for (int i = 0; i < pointCount * 2; i++)
            {
                float radius = i % 2 == 0 ? outerRadius : innerRadius;
                float angle = rotationRadians + i / (float)(pointCount * 2) * Mathf.PI * 2f;
                points[i] = new Vector2(
                    center.x + Mathf.Cos(angle) * radius,
                    center.y + Mathf.Sin(angle) * radius);
            }

            return points;
        }

        private static Vector3 GetRopeHangPoint(VaultPrototypeDefinition definition)
        {
            float theta = Mathf.Atan2(definition.ropeAnchorOffset.y, definition.ropeAnchorOffset.x);
            return VaultPitGeometry.EvaluatePlanPosition(
                theta,
                definition.pitSemiWidth,
                definition.pitSemiDepth,
                definition.pitPlan,
                0.62f,
                -0.75f);
        }

        private static List<Vector3> CreateCirclePath(
            Vector3 center,
            float radius,
            Vector3 axisA,
            Vector3 axisB,
            int pointCount)
        {
            var points = new List<Vector3>(pointCount);
            for (int i = 0; i < pointCount; i++)
            {
                float theta = i / (float)pointCount * Mathf.PI * 2f;
                points.Add(center + axisA * (Mathf.Cos(theta) * radius) + axisB * (Mathf.Sin(theta) * radius));
            }

            return points;
        }

        private void DestroyOwnedResources()
        {
            if (materialSet != null)
            {
                for (int i = 0; i < materialSet.CreatedResources.Count; i++)
                {
                    if (materialSet.CreatedResources[i] != null)
                    {
                        DestroyGeneratedObject(materialSet.CreatedResources[i]);
                    }
                }

                materialSet = null;
            }

            for (int i = 0; i < createdMeshes.Count; i++)
            {
                if (createdMeshes[i] != null)
                {
                    DestroyGeneratedObject(createdMeshes[i]);
                }
            }

            createdMeshes.Clear();
        }

        private static void CollectGeneratedMeshes(Transform root, HashSet<Mesh> meshes)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].sharedMesh != null)
                {
                    meshes.Add(filters[i].sharedMesh);
                }
            }
        }

        private static void DestroyGeneratedObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
