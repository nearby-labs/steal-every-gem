#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.World;
using UnityEngine;

namespace StealEveryGem.Tests.World
{
    public sealed class WorldSnapshotTests
    {
        private const ulong Seed = 123456789123456789UL;

        [Test]
        public void RichSnapshot_RestoresExactStateAndDigest()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var center = ledger.GetFirstActiveChunkCoordinate(ChamberId.Vault, 0);
                ledger.Excavate(new GemExcavationRequest(center, 2.0f, 250, ExcavationMode.Surface, ExcavationSourceKind.PlayerTool, 0, ToolId.GemVac));
                ledger.RemoveExact(ChamberId.Vault, GemId.Emerald, 17, ExcavationSourceKind.SimulationCommand);

                WorldLedgerSnapshot snapshot = ledger.CaptureWorldState();
                string digest = ledger.ComputeDeterministicDigest();
                ledger.ExcavateBulk(ChamberId.Vault, 1000, ExcavationSourceKind.SimulationCommand, ToolId.None, -1);
                Assert.AreNotEqual(digest, ledger.ComputeDeterministicDigest());

                ledger.RestoreWorldState(snapshot);
                Assert.AreEqual(digest, ledger.ComputeDeterministicDigest());
                Assert.IsTrue(ledger.Validate().IsValid);
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [Test]
        public void FoundationSnapshot_RestoresExactChunkCounts()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var center = ledger.GetFirstActiveChunkCoordinate(ChamberId.Strongroom, 0);
                ledger.Excavate(new GemExcavationRequest(center, 3.0f, 5000, ExcavationMode.Volume, ExcavationSourceKind.Machine, -1, ToolId.TubeLance));

                GemLedgerSnapshot snapshot = ledger.CaptureState();
                long remaining = ledger.GetRemainingCount(ChamberId.Strongroom);
                ledger.ExcavateBulk(ChamberId.Strongroom, 10000, ExcavationSourceKind.SimulationCommand, ToolId.None, -1);
                ledger.RestoreState(snapshot);

                Assert.AreEqual(remaining, ledger.GetRemainingCount(ChamberId.Strongroom));
                Assert.IsTrue(ledger.Validate().IsValid);
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [Test]
        public void SaveSection_RoundTripsThroughUnityJsonSerializer()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                var center = ledger.GetFirstActiveChunkCoordinate(ChamberId.Hoard, 0);
                ledger.Excavate(new GemExcavationRequest(center, 2.0f, 10000, ExcavationMode.Volume, ExcavationSourceKind.Machine, -1, ToolId.TubeLance));
                string digest = ledger.ComputeDeterministicDigest();

                var serializer = new UnityJsonSaveSerializer();
                string json = ledger.CaptureSaveSection(serializer);
                ledger.ExcavateBulk(ChamberId.Hoard, 10000, ExcavationSourceKind.SimulationCommand, ToolId.None, -1);
                ledger.RestoreSaveSection(json, GemWorldLedger.CurrentSaveVersion, serializer);

                Assert.AreEqual(digest, ledger.ComputeDeterministicDigest());
                Assert.IsTrue(ledger.Validate().IsValid);
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        [Test]
        public void RestoreWorldState_RejectsCorruptCounts()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                var ledger = new GemWorldLedger(vault, WorldGenerationSettings.CreateDefault(Seed));
                WorldLedgerSnapshot snapshot = ledger.CaptureWorldState();
                snapshot.Chambers[0].RemainingByColumnLayer[0] = -1;
                Assert.Throws<System.ArgumentException>(() => ledger.RestoreWorldState(snapshot));
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }
    }
}
