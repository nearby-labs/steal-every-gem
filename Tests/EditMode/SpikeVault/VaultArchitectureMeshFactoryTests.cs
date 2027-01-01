using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.World.SpikeVault;
using UnityEngine;

namespace StealEveryGem.Tests.SpikeVault
{
    public sealed class VaultArchitectureMeshFactoryTests
    {
        private readonly List<UnityEngine.Object> ownedObjects = new List<UnityEngine.Object>();
        private VaultPrototypeDefinition definition;

        [SetUp]
        public void SetUp()
        {
            definition = ScriptableObject.CreateInstance<VaultPrototypeDefinition>();
            ownedObjects.Add(definition);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = ownedObjects.Count - 1; i >= 0; i--)
            {
                if (ownedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedObjects[i]);
                }
            }

            ownedObjects.Clear();
        }

        [Test]
        public void LobbyFloorMeshHasExpectedTopologyAndRectangularOuterBounds()
        {
            Mesh mesh = Track(VaultArchitectureMeshFactory.CreateLobbyFloorMesh(definition));

            int expectedVertices = (definition.radialSegments + 1) * (definition.floorTransitionRings + 1);
            int expectedTriangles = definition.radialSegments * definition.floorTransitionRings * 2;
            Assert.That(mesh.vertexCount, Is.EqualTo(expectedVertices));
            Assert.That(mesh.triangles.Length / 3, Is.EqualTo(expectedTriangles));
            AssertMeshTrianglesAreInRange(mesh);
            AssertMeshIsValid(mesh);
            Assert.That(mesh.bounds.max.x, Is.EqualTo(definition.lobbyWidth * 0.5f).Within(0.01f));
            Assert.That(mesh.bounds.max.z, Is.EqualTo(definition.lobbyDepth * 0.5f).Within(0.01f));
            Assert.That(mesh.bounds.min.x, Is.EqualTo(-definition.lobbyWidth * 0.5f).Within(0.01f));
            Assert.That(mesh.bounds.min.z, Is.EqualTo(-definition.lobbyDepth * 0.5f).Within(0.01f));

            Vector2[] uvs = mesh.uv;
            float maximumExpectedU = definition.lobbyWidth / (definition.checkerTileSize * 2f) + 0.01f;
            float maximumExpectedV = definition.lobbyDepth / (definition.checkerTileSize * 2f) + 0.01f;
            for (int i = 0; i < uvs.Length; i++)
            {
                Assert.That(Mathf.Abs(uvs[i].x), Is.LessThanOrEqualTo(maximumExpectedU));
                Assert.That(Mathf.Abs(uvs[i].y), Is.LessThanOrEqualTo(maximumExpectedV));
            }
        }

        [Test]
        public void LobbyFloorMeshLeavesTheConfiguredPitOpeningEmpty()
        {
            Mesh mesh = Track(VaultArchitectureMeshFactory.CreateLobbyFloorMesh(definition));
            float exponent = VaultPitGeometry.GetShapeExponent(definition.pitPlan);
            Vector3[] vertices = mesh.vertices;

            for (int i = 0; i < vertices.Length; i++)
            {
                float widthTerm = Mathf.Pow(Mathf.Abs(vertices[i].x) / definition.pitSemiWidth, exponent);
                float depthTerm = Mathf.Pow(Mathf.Abs(vertices[i].z) / definition.pitSemiDepth, exponent);
                Assert.That(
                    widthTerm + depthTerm,
                    Is.GreaterThanOrEqualTo(0.995f),
                    "Floor vertex entered the pit opening at index " + i + ": " + vertices[i]);
            }
        }

        [Test]
        public void RectilinearLobbyFloorMeshIsValidAndKeepsRectilinearOpening()
        {
            definition.pitPlan = VaultPitPlan.Rectilinear;
            Mesh mesh = Track(VaultArchitectureMeshFactory.CreateLobbyFloorMesh(definition));

            AssertMeshIsValid(mesh);
            Assert.That(mesh.vertexCount, Is.EqualTo((definition.radialSegments + 1) * (definition.floorTransitionRings + 1)));
            float theta = Mathf.PI * 0.25f;
            float rectilinearRadius = VaultPitGeometry.EvaluatePlanRadius(
                theta,
                definition.pitSemiWidth,
                definition.pitSemiDepth,
                VaultPitPlan.Rectilinear);
            float ellipticalRadius = VaultPitGeometry.EvaluatePlanRadius(
                theta,
                definition.pitSemiWidth,
                definition.pitSemiDepth,
                VaultPitPlan.Elliptical);
            Assert.That(rectilinearRadius, Is.GreaterThan(ellipticalRadius));
        }

        [Test]
        public void PitWallMeshReachesFloorAndFacesInward()
        {
            Mesh mesh = Track(VaultArchitectureMeshFactory.CreatePitWallMesh(definition));

            AssertMeshIsValid(mesh);
            Assert.That(mesh.bounds.min.y, Is.EqualTo(-definition.pitDepth).Within(0.01f));
            Assert.That(mesh.bounds.max.y, Is.EqualTo(0f).Within(0.01f));

            Vector3[] normals = mesh.normals;
            Vector3[] vertices = mesh.vertices;
            int inwardSamples = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 radial = new Vector3(vertices[i].x, 0f, vertices[i].z).normalized;
                if (Vector3.Dot(normals[i], radial) < -0.7f)
                {
                    inwardSamples++;
                }
            }

            Assert.That(inwardSamples, Is.GreaterThan(vertices.Length / 2));
        }

        [Test]
        public void PitFloorMeshIsAtConfiguredDepth()
        {
            Mesh mesh = Track(VaultArchitectureMeshFactory.CreatePitFloorMesh(definition));

            AssertMeshIsValid(mesh);
            Assert.That(mesh.bounds.min.y, Is.EqualTo(-definition.pitDepth).Within(0.001f));
            Assert.That(mesh.bounds.max.y, Is.EqualTo(-definition.pitDepth).Within(0.001f));
            Assert.That(mesh.vertexCount, Is.EqualTo(definition.radialSegments + 2));
        }

        [Test]
        public void RimMeshSitsAboveLobbyFloor()
        {
            Mesh mesh = Track(VaultArchitectureMeshFactory.CreatePitRimMesh(definition));

            AssertMeshIsValid(mesh);
            Assert.That(mesh.bounds.min.y, Is.EqualTo(definition.pitRimHeight).Within(0.001f));
            Assert.That(mesh.bounds.max.y, Is.EqualTo(definition.pitRimHeight).Within(0.001f));
        }

        [Test]
        public void BannerMeshHasConfiguredHeightWidthAndClothWave()
        {
            Mesh mesh = Track(VaultArchitectureMeshFactory.CreateBannerMesh(1.2f, 3f, 0.05f));

            AssertMeshIsValid(mesh);
            Assert.That(mesh.bounds.max.x - mesh.bounds.min.x, Is.LessThanOrEqualTo(1.2f));
            Assert.That(mesh.bounds.max.y, Is.EqualTo(0f).Within(0.001f));
            Assert.That(mesh.bounds.min.y, Is.EqualTo(-3f).Within(0.001f));
            Assert.That(mesh.bounds.max.z, Is.GreaterThan(0.02f));
            Assert.That(mesh.bounds.min.z, Is.LessThan(-0.02f));
        }

        [Test]
        public void SkylightAndEmblemMeshesAreValid()
        {
            Mesh shaft = Track(VaultArchitectureMeshFactory.CreateLightShaftMesh(definition));
            Mesh emblem = Track(VaultArchitectureMeshFactory.CreateDiamondEmblemMesh(0.8f, 1.2f));

            AssertMeshIsValid(shaft);
            AssertMeshIsValid(emblem);
            Assert.That(shaft.vertexCount, Is.GreaterThan(100));
            Assert.That(shaft.triangles.Length / 3, Is.GreaterThan(100));
        }

        [Test]
        public void TryValidateMeshRejectsNullMesh()
        {
            string error;
            Assert.That(VaultArchitectureMeshFactory.TryValidateMesh(null, out error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        private Mesh Track(Mesh mesh)
        {
            ownedObjects.Add(mesh);
            return mesh;
        }

        private static void AssertMeshIsValid(Mesh mesh)
        {
            string error;
            Assert.That(VaultArchitectureMeshFactory.TryValidateMesh(mesh, out error), Is.True, error);
        }

        private static void AssertMeshTrianglesAreInRange(Mesh mesh)
        {
            int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i++)
            {
                Assert.That(triangles[i], Is.GreaterThanOrEqualTo(0));
                Assert.That(triangles[i], Is.LessThan(mesh.vertexCount));
            }
        }
    }
}
