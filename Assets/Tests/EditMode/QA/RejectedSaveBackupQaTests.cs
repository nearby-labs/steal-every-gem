#nullable enable

using System;
using System.IO;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.VerticalSlice;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.QA
{
    public sealed class RejectedSaveBackupQaTests
    {
        private string _directory = null!;
        private string _path = null!;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "seg-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "save.json");
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_directory, true);
        }

        [Test]
        public void MissingSave_CreatesNothing()
        {
            Assert.AreEqual(SaveLoadStatus.Missing, LoadProduction(new SaveFileStore(_path)).Status);
            CollectionAssert.IsEmpty(Directory.GetFileSystemEntries(_directory));
        }

        [Test]
        public void ValidSave_LoadsExactlyAndIsNeverBackedUp()
        {
            GameSimulation simulation = CreateDugSimulation(out long[] cells);
            File.WriteAllText(_path, SaveGameSerializer.CaptureJson(simulation, null, cells));
            var store = new SaveFileStore(_path);
            GameSimulation? restored = null;
            GameSaveData? data = null;

            SaveLoadResult result = store.Load(json => restored = VerticalSliceGameController.ParseSave(json, out data));

            Assert.AreEqual(SaveLoadStatus.Loaded, result.Status);
            Assert.AreEqual(simulation.Vault.Remaining(ChamberId.Vault), restored!.Vault.Remaining(ChamberId.Vault));
            CollectionAssert.AreEqual(cells, data!.VisualCellRemaining);
            store.Write(SaveGameSerializer.CaptureJson(simulation, null, cells));
            CollectionAssert.AreEqual(new[] { _path }, Directory.GetFileSystemEntries(_directory));
        }

        [Test]
        public void EmptyVisualCells_LoadWithoutBackupAndReDigToTheExactLedgerTotal()
        {
            GameSimulation simulation = CreateDugSimulation(out _);
            File.WriteAllText(_path, SaveGameSerializer.CaptureJson(simulation, null, null));
            GameSimulation? restored = null;

            SaveLoadResult result = new SaveFileStore(_path).Load(json => restored = VerticalSliceGameController.ParseSave(json, out _));

            Assert.AreEqual(SaveLoadStatus.Loaded, result.Status);
            var field = new GemDensityField(VerticalSliceGameController.CreateDensitySettings(ChamberId.Vault));
            ulong remaining = restored!.Vault.Remaining(ChamberId.Vault);
            field.ExcavateExact(new Vector3(0f, 0f, 0f), 30f, GemCatalog.GetChamber(ChamberId.Vault).TotalGems - remaining);
            Assert.AreEqual((long)remaining, field.RemainingCount);
            CollectionAssert.AreEqual(new[] { _path }, Directory.GetFileSystemEntries(_directory));
        }

        [TestCase("{ \"Version\": 1, \"Wallet")]
        [TestCase("")]
        [TestCase("null")]
        [TestCase("not json \u2014 caf\u00e9")]
        public void CorruptJson_IsBackedUpByteForByteBeforeOverwrite(string contents)
        {
            AssertRejectedAndPreserved(Encoding.UTF8.GetBytes(contents));
        }

        [Test]
        public void InvalidUtf8_IsBackedUpByteForByte()
        {
            AssertRejectedAndPreserved(new byte[] { 0xFF, 0x00, 0xC3, 0x28, 0x7B, 0x0D, 0x0A });
        }

        [Test]
        public void StrictLedgerMismatch_IsBackedUp()
        {
            AssertRejectedAndPreserved(CreateChangedSave(data => data.LifetimeExtractedGems += 1UL));
        }

        [Test]
        public void VisualTotalMismatch_IsBackedUp()
        {
            AssertRejectedAndPreserved(CreateChangedSave(data => data.VisualCellRemaining[FirstFilled(data.VisualCellRemaining, 0)] -= 1L));
        }

        [Test]
        public void LegacyVisualMismatchWithoutMetadata_IsBackedUp()
        {
            AssertRejectedAndPreserved(CreateChangedSave(data =>
            {
                data.VisualCellChamber = -1;
                data.VisualCellTotalVirtualGems = 0UL;
                data.VisualCellRemaining[FirstFilled(data.VisualCellRemaining, 0)] -= 1L;
            }));
        }

        [Test]
        public void VisualCellsFromAnotherLayout_AreBackedUpEvenWhenTheTotalMatches()
        {
            AssertRejectedAndPreserved(CreateChangedSave(data =>
            {
                long total = 0L;
                foreach (long count in data.VisualCellRemaining)
                {
                    total += count;
                }

                data.VisualCellRemaining = new[] { total };
            }));
        }

        [Test]
        public void RepeatedRejection_ReusesIdenticalBackupAndNumbersNewOnes()
        {
            File.WriteAllText(_path, "first");
            string first = LoadProduction(new SaveFileStore(_path)).BackupPath!;
            Assert.AreEqual(first, LoadProduction(new SaveFileStore(_path)).BackupPath);
            File.WriteAllText(_path, "second");
            string second = LoadProduction(new SaveFileStore(_path)).BackupPath!;

            Assert.AreEqual(_path + ".rejected-0001", first);
            Assert.AreEqual(_path + ".rejected-0002", second);
            Assert.AreEqual("first", File.ReadAllText(first));
            Assert.AreEqual("second", File.ReadAllText(second));
            Assert.AreEqual(3, Directory.GetFileSystemEntries(_directory).Length);
        }

        [Test]
        public void BackupFailure_BlocksWriteAndDeleteUntilABackupSucceeds()
        {
            const string rejected = "rejected production save";
            File.WriteAllText(_path, rejected);
            string obstacle = _path + ".rejected-0001.tmp";
            Directory.CreateDirectory(obstacle);
            var store = new SaveFileStore(_path);

            SaveLoadResult result = LoadProduction(store);

            Assert.AreEqual(SaveLoadStatus.RejectedBackupFailed, result.Status);
            Assert.IsNotNull(result.Rejection);
            Assert.IsInstanceOf<RejectedSaveBackupException>(result.BackupFailure);
            Assert.IsNull(result.BackupPath);
            Assert.IsTrue(store.IsOverwriteBlocked);
            Assert.Throws<RejectedSaveBackupException>(() => store.Write("new heist"));
            Assert.Throws<RejectedSaveBackupException>(() => store.Delete());
            Assert.AreEqual(rejected, File.ReadAllText(_path));

            Directory.Delete(obstacle);
            store.Write("new heist");
            Assert.IsFalse(store.IsOverwriteBlocked);
            Assert.AreEqual("new heist", File.ReadAllText(_path));
            Assert.AreEqual(rejected, File.ReadAllText(_path + ".rejected-0001"));
        }

        [Test]
        public void DeletingARejectedSave_KeepsItsBackup()
        {
            File.WriteAllText(_path, "rejected");
            var store = new SaveFileStore(_path);
            string backup = LoadProduction(store).BackupPath!;
            store.Delete();
            Assert.IsFalse(File.Exists(_path));
            Assert.AreEqual("rejected", File.ReadAllText(backup));
        }

        private void AssertRejectedAndPreserved(byte[] original)
        {
            File.WriteAllBytes(_path, original);
            var store = new SaveFileStore(_path);

            SaveLoadResult result = LoadProduction(store);

            Assert.AreEqual(SaveLoadStatus.RejectedAndBackedUp, result.Status);
            Assert.IsNotNull(result.Rejection);
            Assert.AreEqual(_path + ".rejected-0001", result.BackupPath);
            CollectionAssert.AreEqual(original, File.ReadAllBytes(_path), "Rejecting a save must leave the original in place.");
            store.Write("new heist");
            Assert.AreEqual("new heist", File.ReadAllText(_path));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(result.BackupPath!));
            Assert.AreEqual(2, Directory.GetFileSystemEntries(_directory).Length, "No temporary files may remain.");
        }

        private static SaveLoadResult LoadProduction(SaveFileStore store)
        {
            return store.Load(json => VerticalSliceGameController.ParseSave(json, out _));
        }

        private static byte[] CreateChangedSave(Action<GameSaveData> change)
        {
            GameSimulation simulation = CreateDugSimulation(out long[] cells);
            string json = SaveGameSerializer.CaptureJson(simulation, null, cells);
            Assert.DoesNotThrow(() => VerticalSliceGameController.ParseSave(json, out _), "The unchanged save must be valid.");
            GameSaveData data = JsonSerializer.Deserialize<GameSaveData>(json)!;
            change(data);
            return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data));
        }

        private static GameSimulation CreateDugSimulation(out long[] cells)
        {
            var simulation = new GameSimulation();
            ulong extracted = simulation.ExtractBurst();
            Assert.Greater(extracted, 0UL);
            var field = new GemDensityField(VerticalSliceGameController.CreateDensitySettings(ChamberId.Vault));
            field.ExcavateExact(new Vector3(0f, 0f, 0f), 0.8f, extracted);
            cells = field.CreateRemainingCountSnapshot();
            return simulation;
        }

        private static int FirstFilled(long[] cells, int start)
        {
            return Array.FindIndex(cells, start, count => count > 0L);
        }
    }
}
