#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Data;
using StealEveryGem.VFX;
using UnityEngine;

namespace StealEveryGem.Tests.VFX
{
    public sealed class VaultArchitectureTests
    {
        [Test]
        public void ChamberSpecs_AreValidAndEscalateInScale()
        {
            VaultArchitectureSpec vault = VaultArchitectureSpec.ForChamber(ChamberId.Vault);
            VaultArchitectureSpec strongroom = VaultArchitectureSpec.ForChamber(ChamberId.Strongroom);
            VaultArchitectureSpec hoard = VaultArchitectureSpec.ForChamber(ChamberId.Hoard);
            Assert.IsTrue(vault.Validate());
            Assert.IsTrue(strongroom.Validate());
            Assert.IsTrue(hoard.Validate());
            Assert.Less(vault.PitRadius, strongroom.PitRadius);
            Assert.Less(strongroom.PitRadius, hoard.PitRadius);
            Assert.AreNotEqual(vault.Seed, strongroom.Seed);
            Assert.AreNotEqual(strongroom.Seed, hoard.Seed);
        }

        [Test]
        public void ArchitectureMeshes_AreValidBoundedAndDeterministic()
        {
            VaultArchitectureSpec spec = VaultArchitectureSpec.ForChamber(ChamberId.Vault);
            VaultArchitectureMeshSet first = VaultArchitectureMeshBuilder.BuildAll(spec);
            VaultArchitectureMeshSet second = VaultArchitectureMeshBuilder.BuildAll(spec);
            try
            {
                var errors = new List<string>();
                ValidateMeshSet(first, errors);
                Assert.AreEqual(0, errors.Count, string.Join("; ", errors));

                VaultArchitectureStats stats = first.GetStats();
                Assert.AreEqual(6, stats.MeshCount);
                Assert.AreEqual(6, stats.EstimatedDrawCount);
                Assert.Less(stats.VertexCount, 120000, "Procedural architecture should remain a bounded static mesh kit.");
                Assert.AreEqual(ProceduralGemMeshFactory.ComputeMeshChecksum(first.BrassDetails), ProceduralGemMeshFactory.ComputeMeshChecksum(second.BrassDetails));
                Assert.AreEqual(ProceduralGemMeshFactory.ComputeMeshChecksum(first.EnamelWall), ProceduralGemMeshFactory.ComputeMeshChecksum(second.EnamelWall));
            }
            finally
            {
                first.Dispose();
                second.Dispose();
            }
        }

        [Test]
        public void ChamberProfiles_ProduceDistinctArchitectureTopology()
        {
            VaultArchitectureMeshSet vault = VaultArchitectureMeshBuilder.BuildAll(VaultArchitectureSpec.ForChamber(ChamberId.Vault));
            VaultArchitectureMeshSet hoard = VaultArchitectureMeshBuilder.BuildAll(VaultArchitectureSpec.ForChamber(ChamberId.Hoard));
            try
            {
                Assert.AreNotEqual(
                    ProceduralGemMeshFactory.ComputeMeshChecksum(vault.BrassDetails),
                    ProceduralGemMeshFactory.ComputeMeshChecksum(hoard.BrassDetails));
                Assert.Greater(hoard.GetStats().VertexCount, vault.GetStats().VertexCount);
            }
            finally
            {
                vault.Dispose();
                hoard.Dispose();
            }
        }

        private static void ValidateMeshSet(VaultArchitectureMeshSet meshes, List<string> errors)
        {
            GemVisualValidation.ValidateProceduralMesh(meshes.StoneFloor, 20000, errors);
            GemVisualValidation.ValidateProceduralMesh(meshes.EnamelWall, 20000, errors);
            GemVisualValidation.ValidateProceduralMesh(meshes.BrassDetails, 30000, errors);
            GemVisualValidation.ValidateProceduralMesh(meshes.BlackMetal, 30000, errors);
            GemVisualValidation.ValidateProceduralMesh(meshes.Carpet, 5000, errors);
            GemVisualValidation.ValidateProceduralMesh(meshes.LampGlass, 5000, errors);
        }
    }
}
