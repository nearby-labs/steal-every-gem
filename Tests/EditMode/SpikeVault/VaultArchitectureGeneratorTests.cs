using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.World.SpikeVault;
using UnityEngine;

namespace StealEveryGem.Tests.SpikeVault
{
    public sealed class VaultArchitectureGeneratorTests
    {
        private readonly List<GameObject> ownedGameObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = ownedGameObjects.Count - 1; i >= 0; i--)
            {
                if (ownedGameObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedGameObjects[i]);
                }
            }

            ownedGameObjects.Clear();
        }

        [Test]
        public void GeneratedArchitecturePassesValidationReport()
        {
            VaultArchitectureGenerator generator = CreateGenerator();
            generator.Generate();

            VaultArchitectureValidationReport report = generator.LastValidationReport;
            Assert.That(report, Is.Not.Null);
            Assert.That(report.IsValid, Is.True, report.ToString());
            Assert.That(report.MeshCount, Is.GreaterThanOrEqualTo(12));
            Assert.That(report.VertexCount, Is.GreaterThan(1000));
            Assert.That(report.TriangleCount, Is.GreaterThan(500));
            Assert.That(report.AnchorCount, Is.GreaterThanOrEqualTo(15));
        }

        [Test]
        public void GenerateIsIdempotentAndKeepsSingleGeneratedRoot()
        {
            VaultArchitectureGenerator generator = CreateGenerator();
            generator.Generate();
            generator.Generate();
            generator.Generate();

            int rootCount = 0;
            for (int i = 0; i < generator.transform.childCount; i++)
            {
                if (generator.transform.GetChild(i).name == "GeneratedVaultArchitecture")
                {
                    rootCount++;
                }
            }

            Assert.That(rootCount, Is.EqualTo(1));
        }

        [Test]
        public void GeneratedHierarchyContainsRequiredArchitecturalPieces()
        {
            VaultArchitectureGenerator generator = CreateGenerator();
            generator.Generate();
            string[] requiredNames =
            {
                "Lobby_CheckerFloor",
                "Pit_BrassRim",
                "Pit_BlackGreenWall",
                "Pit_FloorPan",
                "Pit_BrassWallGrid",
                "Pit_BrassRailSystem",
                "Lobby_BlackGreenPerimeterWalls",
                "Lobby_BrassWallGrid",
                "Lobby_RedArtDecoCarpet",
                "Lobby_GoldArtDecoCarpetGeometry",
                "Skylight_VolumetricShaft",
                "Balcony_BlackPlatform",
                "Balcony_BrassRailsAndSignage",
                "Hatch_ClosedDoor",
                "Hatch_BrassFrameAndHinge",
                "Rope_BrassAnchorPost",
                "Rope_CoiledDescentLine",
                "PendantLamps_BrassChainsAndRims",
                "PendantLamps_BlackShades"
            };

            Transform root = generator.transform.Find("GeneratedVaultArchitecture");
            Assert.That(root, Is.Not.Null);
            for (int i = 0; i < requiredNames.Length; i++)
            {
                Assert.That(FindDescendant(root, requiredNames[i]), Is.Not.Null, requiredNames[i]);
            }

            Assert.That(FindDescendant(root, "Banner_NorthWest"), Is.Not.Null);
            Assert.That(FindDescendant(root, "Banner_East"), Is.Not.Null);
        }

        [Test]
        public void IntegrationAnchorsExposeRequiredRoles()
        {
            VaultArchitectureGenerator generator = CreateGenerator();
            generator.Generate();
            VaultArchitectureAnchor[] anchors = generator.GetComponentsInChildren<VaultArchitectureAnchor>(true);
            var roles = new HashSet<VaultAnchorRole>();
            for (int i = 0; i < anchors.Length; i++)
            {
                roles.Add(anchors[i].Role);
                Assert.That(float.IsNaN(anchors[i].transform.localPosition.x), Is.False);
                Assert.That(float.IsNaN(anchors[i].transform.localPosition.y), Is.False);
                Assert.That(float.IsNaN(anchors[i].transform.localPosition.z), Is.False);
                Assert.That(anchors[i].IntegrationHint, Is.Not.Empty);
            }

            Assert.That(roles.Contains(VaultAnchorRole.Hatch), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.RopeDescentTop), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.RopeDescentBottom), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.BalconySignage), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.LayerSignage), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.TeleportPad), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.FenceStation), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.BlackMarketWall), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.FacetsBoard), Is.True);
            Assert.That(roles.Contains(VaultAnchorRole.PitAccess), Is.True);
        }

        [Test]
        public void RopeDescentAnchorsAreAlignedInsidePitOpening()
        {
            VaultArchitectureGenerator generator = CreateGenerator();
            generator.Generate();
            VaultArchitectureAnchor[] anchors = generator.GetComponentsInChildren<VaultArchitectureAnchor>(true);
            Vector3 top = Vector3.zero;
            Vector3 bottom = Vector3.zero;
            bool foundTop = false;
            bool foundBottom = false;
            for (int i = 0; i < anchors.Length; i++)
            {
                if (anchors[i].Role == VaultAnchorRole.RopeDescentTop)
                {
                    top = anchors[i].transform.localPosition;
                    foundTop = true;
                }
                else if (anchors[i].Role == VaultAnchorRole.RopeDescentBottom)
                {
                    bottom = anchors[i].transform.localPosition;
                    foundBottom = true;
                }
            }

            Assert.That(foundTop, Is.True);
            Assert.That(foundBottom, Is.True);
            Assert.That(Mathf.Abs(top.x - bottom.x), Is.LessThan(0.001f));
            Assert.That(Mathf.Abs(top.z - bottom.z), Is.LessThan(0.001f));
            Assert.That(top.y, Is.GreaterThan(0f));
            Assert.That(bottom.y, Is.LessThan(0f));
            Assert.That(bottom.y, Is.GreaterThan(-7.5f));
            Assert.That(
                VaultPitGeometry.ContainsPlanPosition(top.x, top.z, 8.6f, 5.4f, VaultPitPlan.Elliptical, 0.98f),
                Is.True,
                "Rope descent line must hang inside the pit opening.");
        }

        [Test]
        public void GeneratedMeshesAreValidAndCollidersArePresentOnWalkableArchitecture()
        {
            VaultArchitectureGenerator generator = CreateGenerator();
            generator.Generate();
            MeshFilter[] filters = generator.GetComponentsInChildren<MeshFilter>(true);

            Assert.That(filters.Length, Is.GreaterThan(20));
            for (int i = 0; i < filters.Length; i++)
            {
                string error;
                Assert.That(filters[i].sharedMesh, Is.Not.Null, filters[i].name);
                Assert.That(
                    VaultArchitectureMeshFactory.TryValidateMesh(filters[i].sharedMesh, out error),
                    Is.True,
                    filters[i].name + ": " + error);
            }

            AssertColliderPresent(generator, "Lobby_CheckerFloor");
            AssertColliderPresent(generator, "Pit_BlackGreenWall");
            AssertColliderPresent(generator, "Pit_FloorPan");
            AssertColliderPresent(generator, "Pit_BrassRailSystem");
            AssertColliderPresent(generator, "Lobby_BlackGreenPerimeterWalls");
            AssertColliderPresent(generator, "Hatch_ClosedDoor");
        }

        [Test]
        public void RectilinearDefinitionGeneratesValidArchitectureAndRopeInsideOpening()
        {
            VaultPrototypeDefinition definition = ScriptableObject.CreateInstance<VaultPrototypeDefinition>();
            try
            {
                definition.pitPlan = VaultPitPlan.Rectilinear;
                VaultArchitectureGenerator generator = CreateGenerator();
                generator.Definition = definition;
                generator.Generate();

                VaultArchitectureValidationReport report = generator.LastValidationReport;
                Assert.That(report.IsValid, Is.True, report.ToString());
                VaultArchitectureAnchor[] anchors = generator.GetComponentsInChildren<VaultArchitectureAnchor>(true);
                for (int i = 0; i < anchors.Length; i++)
                {
                    if (anchors[i].Role != VaultAnchorRole.RopeDescentTop)
                    {
                        continue;
                    }

                    Vector3 position = anchors[i].transform.localPosition;
                    Assert.That(
                        VaultPitGeometry.ContainsPlanPosition(
                            position.x,
                            position.z,
                            definition.pitSemiWidth,
                            definition.pitSemiDepth,
                            VaultPitPlan.Rectilinear,
                            0.98f),
                        Is.True);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void NullDefinitionUsesDeterministicFallbackDefinition()
        {
            VaultArchitectureGenerator generator = CreateGenerator();
            generator.Definition = null;
            generator.Generate();
            VaultArchitectureValidationReport first = generator.LastValidationReport;
            generator.Generate();
            VaultArchitectureValidationReport second = generator.LastValidationReport;

            Assert.That(first.IsValid, Is.True, first.ToString());
            Assert.That(second.IsValid, Is.True, second.ToString());
            Assert.That(second.MeshCount, Is.EqualTo(first.MeshCount));
            Assert.That(second.VertexCount, Is.EqualTo(first.VertexCount));
            Assert.That(second.TriangleCount, Is.EqualTo(first.TriangleCount));
        }

        private VaultArchitectureGenerator CreateGenerator()
        {
            var host = new GameObject("VaultArchitectureGenerator_TestHost");
            ownedGameObjects.Add(host);
            return host.AddComponent<VaultArchitectureGenerator>();
        }

        private static void AssertColliderPresent(VaultArchitectureGenerator generator, string childName)
        {
            Transform root = generator.transform.Find("GeneratedVaultArchitecture");
            Transform child = FindDescendant(root, childName);
            Assert.That(child, Is.Not.Null, childName);
            Assert.That(child.GetComponent<MeshCollider>(), Is.Not.Null, childName);
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform result = FindDescendant(root.GetChild(i), name);
                if (result != null)
                {
                    return result;
                }
            }

            return null;
        }
    }
}
