using System;
using NUnit.Framework;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.EditMode.SpikeGemRender
{
    public sealed class ProceduralGemMeshBakerTests
    {
        [Test]
        public void Bake_EveryShape_ProducesValidFacetedMesh()
        {
            foreach (GemVisualShape shape in Enum.GetValues(typeof(GemVisualShape)))
            {
                var mesh = ProceduralGemMeshBaker.Bake(shape, seed: 101, radialSegments: 8);
                Assert.That(mesh.TryValidate(out var error), Is.True, $"{shape}: {error}");
                Assert.That(mesh.TriangleCount, Is.GreaterThanOrEqualTo(16), shape.ToString());
                Assert.That(mesh.Vertices.Length, Is.LessThanOrEqualTo(1200), "Meshes should stay low-poly enough for massive instancing.");
                Assert.That(mesh.Bounds.extents.y, Is.GreaterThan(0.35f), shape.ToString());
            }
        }

        [Test]
        public void Bake_SameShapeAndSeed_IsDeterministic()
        {
            var first = ProceduralGemMeshBaker.Bake(GemVisualShape.CrystalShard, seed: 77, radialSegments: 8);
            var second = ProceduralGemMeshBaker.Bake(GemVisualShape.CrystalShard, seed: 77, radialSegments: 8);

            CollectionAssert.AreEqual(first.Vertices, second.Vertices);
            CollectionAssert.AreEqual(first.Normals, second.Normals);
            CollectionAssert.AreEqual(first.Triangles, second.Triangles);
        }

        [Test]
        public void Bake_DifferentSeed_ChangesFacetGeometryWithoutChangingTopology()
        {
            var first = ProceduralGemMeshBaker.Bake(GemVisualShape.FacetedOval, seed: 1, radialSegments: 8);
            var second = ProceduralGemMeshBaker.Bake(GemVisualShape.FacetedOval, seed: 2, radialSegments: 8);

            Assert.That(first.Vertices.Length, Is.EqualTo(second.Vertices.Length));
            Assert.That(first.Triangles.Length, Is.EqualTo(second.Triangles.Length));

            var anyDifferent = false;
            for (var i = 0; i < first.Vertices.Length; i++)
            {
                if ((first.Vertices[i] - second.Vertices[i]).sqrMagnitude > 0.000001f)
                {
                    anyDifferent = true;
                    break;
                }
            }

            Assert.That(anyDifferent, Is.True);
        }

        [Test]
        public void Bake_NormalsPointOutwardFromConvexHull()
        {
            foreach (GemVisualShape shape in Enum.GetValues(typeof(GemVisualShape)))
            {
                var mesh = ProceduralGemMeshBaker.Bake(shape, seed: 309, radialSegments: 8);
                for (var triangle = 0; triangle < mesh.TriangleCount; triangle++)
                {
                    var i0 = mesh.Triangles[triangle * 3];
                    var i1 = mesh.Triangles[triangle * 3 + 1];
                    var i2 = mesh.Triangles[triangle * 3 + 2];
                    var faceCenter = (mesh.Vertices[i0] + mesh.Vertices[i1] + mesh.Vertices[i2]) / 3f;
                    var normal = mesh.Normals[i0];
                    Assert.That(Vector3.Dot(normal, faceCenter), Is.GreaterThan(0.0001f), $"{shape} triangle {triangle} points inward.");
                }
            }
        }

        [Test]
        public void Bake_BoundsContainEveryVertex()
        {
            var mesh = ProceduralGemMeshBaker.Bake(GemVisualShape.EmeraldCut, seed: 55, radialSegments: 8);
            var min = mesh.Bounds.center - mesh.Bounds.extents;
            var max = mesh.Bounds.center + mesh.Bounds.extents;
            for (var i = 0; i < mesh.Vertices.Length; i++)
            {
                var vertex = mesh.Vertices[i];
                Assert.That(vertex.x, Is.GreaterThanOrEqualTo(min.x - 0.0001f), $"Vertex {i} x is outside baked bounds.");
                Assert.That(vertex.y, Is.GreaterThanOrEqualTo(min.y - 0.0001f), $"Vertex {i} y is outside baked bounds.");
                Assert.That(vertex.z, Is.GreaterThanOrEqualTo(min.z - 0.0001f), $"Vertex {i} z is outside baked bounds.");
                Assert.That(vertex.x, Is.LessThanOrEqualTo(max.x + 0.0001f), $"Vertex {i} x is outside baked bounds.");
                Assert.That(vertex.y, Is.LessThanOrEqualTo(max.y + 0.0001f), $"Vertex {i} y is outside baked bounds.");
                Assert.That(vertex.z, Is.LessThanOrEqualTo(max.z + 0.0001f), $"Vertex {i} z is outside baked bounds.");
            }
        }
    }
}
