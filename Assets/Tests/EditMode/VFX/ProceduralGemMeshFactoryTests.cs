#nullable enable

using System;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Data;
using StealEveryGem.VFX;
using UnityEngine;

namespace StealEveryGem.Tests.VFX
{
    public sealed class ProceduralGemMeshFactoryTests
    {
        [Test]
        public void AllShapeLods_AreValidAndWithinTriangleBudgets()
        {
            var errors = new List<string>();
            foreach (GemVisualShapeHint shape in GemMeshLibrary.ShapeOrder)
            {
                for (int lodIndex = 0; lodIndex < ProceduralGemMeshFactory.LodCount; lodIndex++)
                {
                    var lod = (GemVisualLod)lodIndex;
                    Mesh mesh = ProceduralGemMeshFactory.CreateMesh(shape, lod);
                    try
                    {
                        int budget = lod == GemVisualLod.Near ? 100 : lod == GemVisualLod.Mid ? 60 : 48;
                        Assert.IsTrue(GemVisualValidation.ValidateProceduralMesh(mesh, budget, errors), string.Join("; ", errors));
                        Assert.LessOrEqual(mesh.bounds.size.x, 1.35f, mesh.name);
                        Assert.LessOrEqual(mesh.bounds.size.y, 1.35f, mesh.name);
                        Assert.LessOrEqual(mesh.bounds.size.z, 1.35f, mesh.name);
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(mesh);
                    }
                }
            }

            Assert.AreEqual(0, errors.Count, string.Join("; ", errors));
        }

        [Test]
        public void Meshes_AreDeterministicForShapeAndLod()
        {
            foreach (GemVisualShapeHint shape in GemMeshLibrary.ShapeOrder)
            {
                Mesh first = ProceduralGemMeshFactory.CreateMesh(shape, GemVisualLod.Near);
                Mesh second = ProceduralGemMeshFactory.CreateMesh(shape, GemVisualLod.Near);
                try
                {
                    Assert.AreEqual(ProceduralGemMeshFactory.ComputeMeshChecksum(first), ProceduralGemMeshFactory.ComputeMeshChecksum(second), shape.ToString());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(first);
                    UnityEngine.Object.DestroyImmediate(second);
                }
            }
        }

        [Test]
        public void DifferentShapeFamilies_HaveDifferentTopology()
        {
            var checksums = new HashSet<ulong>();
            foreach (GemVisualShapeHint shape in GemMeshLibrary.ShapeOrder)
            {
                Mesh mesh = ProceduralGemMeshFactory.CreateMesh(shape, GemVisualLod.Near);
                try
                {
                    Assert.IsTrue(checksums.Add(ProceduralGemMeshFactory.ComputeMeshChecksum(mesh)), $"Duplicate mesh topology for {shape}.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }
        }

        [Test]
        public void GpuInstanceLayout_IsFortyEightBytesAndColorPackingIsStable()
        {
            Assert.AreEqual(48, System.Runtime.InteropServices.Marshal.SizeOf<GemGpuInstance>());
            Assert.AreEqual(0, 48 % 16, "GPU stride should remain 16-byte aligned.");
            uint packed = GemGpuPacking.PackColor(new Color32(1, 2, 3, 4));
            Assert.AreEqual(0x04030201u, packed);
            Assert.AreEqual((uint)GemId.Amethyst | ((uint)GemVisualShapeHint.CrystalCluster << 8), GemGpuPacking.PackGemAndShape(GemId.Amethyst, GemVisualShapeHint.CrystalCluster));
        }
    }
}
