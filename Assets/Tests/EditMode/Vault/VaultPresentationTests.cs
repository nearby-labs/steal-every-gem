using System.Linq;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.VerticalSlice;
using StealEveryGem.World.SpikeGemRender;
using StealEveryGem.World.SpikeVault;
using UnityEngine;

namespace StealEveryGem.Tests.Vault
{
    public sealed class VaultPresentationTests
    {
        private static readonly VaultStationLayout Stations = new VaultStationLayout(
            new Vector3(4.8f, 0.08f, 8.9f),
            new Vector3(14.15f, 0.08f, 3.8f),
            new Vector3(-14.15f, 0.08f, -2.8f));

        private VaultPrototypeDefinition definition;
        private AmbientState ambient;

        [SetUp]
        public void SetUp()
        {
            definition = ScriptableObject.CreateInstance<VaultPrototypeDefinition>();
            ambient = AmbientState.Capture();
        }

        [TearDown]
        public void TearDown()
        {
            ambient.Restore();
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Dressing_BuildsValidMeshesWithinGeometryBudget()
        {
            VaultDressingGeometry geometry = VaultDressingGeometry.Build(definition, Stations);
            int triangles = 0;
            foreach (VaultSurface surface in geometry.Surfaces)
            {
                Mesh mesh = geometry.GetBuilder(surface).BuildMesh(surface.ToString());
                bool valid = VaultArchitectureMeshFactory.TryValidateMesh(mesh, out string error);
                triangles += geometry.GetBuilder(surface).TriangleCount;
                Object.DestroyImmediate(mesh);
                Assert.IsTrue(valid, error);
            }

            Assert.Less(triangles, 30_000);
        }

        [Test]
        public void Dressing_WithoutCollidersStaysOutOfWalkways()
        {
            float wallX = definition.lobbyWidth * 0.5f - VaultDressingGeometry.MaxWallProtrusion - 0.001f;
            float wallZ = definition.lobbyDepth * 0.5f - VaultDressingGeometry.MaxWallProtrusion - 0.001f;
            VaultDressingGeometry geometry = VaultDressingGeometry.Build(definition, Stations);
            foreach (VaultSurface surface in geometry.Surfaces)
            {
                foreach (Vector3 vertex in geometry.GetBuilder(surface).Vertices)
                {
                    bool atBodyHeight = vertex.y > 0.05f && vertex.y < 1.95f;
                    bool onWall = Mathf.Abs(vertex.x) >= wallX || Mathf.Abs(vertex.z) >= wallZ;
                    bool onStation = IsInside(vertex, Stations.Fence, 1.5f, 0.95f)
                        || IsInside(vertex, Stations.Market, 1.4f, 2.85f)
                        || IsInside(vertex, Stations.Facets, 1.55f, 2.3f);
                    bool onRail = VaultPitGeometry.ContainsPlanPosition(
                        vertex.x,
                        vertex.z,
                        definition.pitSemiWidth + 0.6f,
                        definition.pitSemiDepth + 0.6f,
                        definition.pitPlan);
                    Assert.IsTrue(!atBodyHeight || onWall || onStation || onRail, $"{surface} blocks a walkway at {vertex}");
                }
            }
        }

        [Test]
        public void Dressing_LeavesRopeAnchorClear()
        {
            const float clearance = 1f;
            VaultDressingGeometry geometry = VaultDressingGeometry.Build(definition, Stations);
            foreach (VaultSurface surface in geometry.Surfaces)
            {
                foreach (Vector3 vertex in geometry.GetBuilder(surface).Vertices)
                {
                    float planDistance = Vector2.Distance(new Vector2(vertex.x, vertex.z), definition.ropeAnchorOffset);
                    bool blocking = vertex.y > 0.05f && vertex.y < 1.95f && planDistance < clearance;
                    Assert.IsFalse(blocking, $"{surface} crowds the rope anchor at {vertex}");
                }
            }
        }

        [TestCase(true, 8)]
        [TestCase(false, 4)]
        public void Build_KeepsLightAndRendererBudget(bool hardware, int maxLocalLightsWithStations)
        {
            const int stationLights = 3;
            VaultPresentationProfile profile = hardware ? VaultPresentationProfile.Hardware : VaultPresentationProfile.Software;
            var vault = new GameObject("PresentationTestVault");
            try
            {
                VaultArchitectureGenerator generator = vault.AddComponent<VaultArchitectureGenerator>();
                generator.Generate();
                int collidersBefore = vault.GetComponentsInChildren<Collider>(true).Length;
                VaultPresentation presentation = vault.AddComponent<VaultPresentation>();
                presentation.Build(generator, Stations, profile);
                presentation.Build(generator, Stations, profile);

                Transform root = vault.transform.Find("VaultPresentation");
                Light[] active = vault.GetComponentsInChildren<Light>(true).Where(light => light.enabled).ToArray();
                Assert.AreEqual(1, vault.transform.Cast<Transform>().Count(child => child.name == "VaultPresentation"));
                Assert.AreEqual(collidersBefore, vault.GetComponentsInChildren<Collider>(true).Length);
                Assert.LessOrEqual(active.Length + stationLights, maxLocalLightsWithStations);
                Assert.IsTrue(active.All(light => light.shadows == LightShadows.None));
                Assert.LessOrEqual(root.GetComponentsInChildren<MeshRenderer>(true).Length, 14);
                Assert.LessOrEqual(root.GetComponentInChildren<ParticleSystem>(true).main.maxParticles, profile.MaxSparkleMotes);
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Assert.AreEqual("StealEveryGem/ProceduralSimpleLit", renderer.sharedMaterial.shader.name);
                }
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [TestCase(ChamberId.Vault)]
        [TestCase(ChamberId.Strongroom)]
        [TestCase(ChamberId.Hoard)]
        public void GemPalette_KeepsHueAcrossDeepAndFireTonesInEveryChamber(ChamberId chamber)
        {
            GemLayerVisual[] visuals = VerticalSliceGameController.CreateGemLayerVisuals(chamber);
            Assert.AreEqual(GemCatalog.GetChamber(chamber).Layers.Count, visuals.Length);
            foreach (GemLayerVisual visual in visuals)
            {
                Assert.Less(visual.DeepColor.maxColorComponent, visual.Color.maxColorComponent, visual.Id);
                Assert.GreaterOrEqual(visual.FireColor.maxColorComponent, visual.Color.maxColorComponent, visual.Id);
                Assert.AreEqual(DominantChannel(visual.Color), DominantChannel(visual.DeepColor), visual.Id);
                Assert.AreEqual(DominantChannel(visual.Color), DominantChannel(visual.FireColor), visual.Id);
            }
        }

        private static bool IsInside(Vector3 point, Vector3 center, float halfX, float halfZ)
        {
            return Mathf.Abs(point.x - center.x) <= halfX && Mathf.Abs(point.z - center.z) <= halfZ;
        }

        private static int DominantChannel(Color color)
        {
            return color.r >= color.g && color.r >= color.b ? 0 : color.g >= color.b ? 1 : 2;
        }

        private readonly struct AmbientState
        {
            private readonly UnityEngine.Rendering.AmbientMode mode;
            private readonly Color sky;
            private readonly Color equator;
            private readonly Color ground;

            private AmbientState(UnityEngine.Rendering.AmbientMode mode, Color sky, Color equator, Color ground)
            {
                this.mode = mode;
                this.sky = sky;
                this.equator = equator;
                this.ground = ground;
            }

            public static AmbientState Capture()
            {
                return new AmbientState(
                    RenderSettings.ambientMode,
                    RenderSettings.ambientSkyColor,
                    RenderSettings.ambientEquatorColor,
                    RenderSettings.ambientGroundColor);
            }

            public void Restore()
            {
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
            }
        }
    }
}
