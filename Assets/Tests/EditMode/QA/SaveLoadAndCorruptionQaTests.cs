#nullable enable

using System;
using System.IO;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.PlayableCore;
using StealEveryGem.World.SpikeGemRender;
using UnityEngine;

namespace StealEveryGem.Tests.QA
{
    public sealed class SaveLoadAndCorruptionQaTests
    {
        [Test]
        public void PlayableCoreSave_FullMidHeistRoundTripIsExactAndIdempotent()
        {
            var sim = new GameSimulation();
            sim.Economy.RestoreWallet(1_000_000L, 500_000L);
            Assert.IsTrue(sim.Economy.TryPurchaseTool(ToolId.Bucket));
            Assert.IsTrue(sim.Economy.TryPurchaseNextBag());
            sim.AddDiggingCaratBonusBasisPoints(1_500);

            for (int i = 0; i < 6; i++)
            {
                Assert.Greater(sim.ExtractBurst(), 0UL);
                sim.Tick(26);
            }

            sim.FenceBag();
            Assert.Greater(sim.ExtractBurst(), 0UL);
            sim.Tick(12);

            var field = new GemDensityField(CreateVerticalSliceFieldSettings());
            field.ExcavateCircle(Vector3.zero, 1.5f, 12_345L);
            long[] visualSnapshot = field.CreateRemainingCountSnapshot();

            var transform = new PlayerSaveTransform
            {
                X = 2.25f,
                Y = 0.08f,
                Z = 8.5f,
                YawDegrees = 175.5f,
                PitchDegrees = -12.25f,
            };

            string json1 = SaveGameSerializer.CaptureJson(sim, transform, visualSnapshot);
            GameSaveData raw = JsonSerializer.Deserialize<GameSaveData>(json1)!;
            GameSimulation restored = SaveGameSerializer.Restore(raw);

            Assert.AreEqual(sim.CurrentChamber, restored.CurrentChamber);
            Assert.AreEqual(sim.ElapsedMicroseconds, restored.ElapsedMicroseconds);
            Assert.AreEqual(sim.Economy.WalletCents, restored.Economy.WalletCents);
            Assert.AreEqual(sim.Economy.LifetimeFencedCents, restored.Economy.LifetimeFencedCents);
            Assert.AreEqual(sim.LifetimeExtractedGems, restored.LifetimeExtractedGems);
            Assert.AreEqual(sim.CaratBalance, restored.CaratBalance);
            Assert.AreEqual(sim.LifetimeCaratsEarned, restored.LifetimeCaratsEarned);
            Assert.AreEqual(sim.CaratProgressGems, restored.CaratProgressGems);
            Assert.AreEqual(sim.DiggingCaratBonusBasisPoints, restored.DiggingCaratBonusBasisPoints);
            Assert.AreEqual(sim.Economy.BagIndex, restored.Economy.BagIndex);
            Assert.AreEqual(sim.Economy.EquippedTool, restored.Economy.EquippedTool);
            CollectionAssert.AreEqual(sim.Economy.BagCounts.ToArray(), restored.Economy.BagCounts.ToArray());
            CollectionAssert.AreEqual(sim.Economy.FencedCounts.ToArray(), restored.Economy.FencedCounts.ToArray());
            CollectionAssert.AreEqual(sim.Vault.Snapshot(ChamberId.Vault).ToArray(), restored.Vault.Snapshot(ChamberId.Vault).ToArray());
            CollectionAssert.AreEqual(sim.Vault.Snapshot(ChamberId.Strongroom).ToArray(), restored.Vault.Snapshot(ChamberId.Strongroom).ToArray());
            CollectionAssert.AreEqual(sim.Vault.Snapshot(ChamberId.Hoard).ToArray(), restored.Vault.Snapshot(ChamberId.Hoard).ToArray());
            CollectionAssert.AreEqual(visualSnapshot, raw.VisualCellRemaining);
            Assert.IsNotNull(raw.PlayerTransform);
            Assert.AreEqual(transform.X, raw.PlayerTransform!.X);
            Assert.AreEqual(transform.YawDegrees, raw.PlayerTransform.YawDegrees);

            // Idempotency: re-capturing restored state yields byte-identical JSON.
            string json2 = SaveGameSerializer.CaptureJson(restored, raw.PlayerTransform, raw.VisualCellRemaining);
            Assert.AreEqual(json1, json2);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("{")]
        [TestCase("{\"Version\":1")]
        [TestCase("not json at all")]
        [TestCase("null")]
        [TestCase("{}")]
        public void PlayableCoreSave_RejectsMalformedOrTruncatedJson(string payload)
        {
            Assert.Catch<Exception>(() => SaveGameSerializer.RestoreJson(payload));
        }

        [Test]
        public void PlayableCoreSave_RejectsCorruptFieldValues()
        {
            GameSaveData valid = CaptureValidData();

            Assert.Throws<ArgumentNullException>(() => SaveGameSerializer.CaptureJson(null!));
            Assert.Throws<ArgumentNullException>(() => SaveGameSerializer.Restore(null!));

            AssertInvalidMutation(valid, d => d.Version = 0);
            AssertInvalidMutation(valid, d => d.Version = 2);
            AssertInvalidMutation(valid, d => d.Version = -5);
            AssertInvalidMutation(valid, d => d.CurrentChamber = -1);
            AssertInvalidMutation(valid, d => d.CurrentChamber = 3);
            AssertInvalidMutation(valid, d => d.EquippedTool = -1);
            AssertInvalidMutation(valid, d => d.EquippedTool = EconomyCatalog.ToolCount);
            AssertInvalidMutation(valid, d => d.ElapsedMicroseconds = -1L);
            AssertInvalidMutation(valid, d => d.WalletCents = -1L);
            AssertInvalidMutation(valid, d => d.LifetimeFencedCents = -1L);
            AssertInvalidMutation(valid, d => d.BagIndex = -1);
            AssertInvalidMutation(valid, d => d.BagIndex = EconomyCatalog.BagCount);
            AssertInvalidMutation(valid, d => d.OwnedTools = new bool[EconomyCatalog.ToolCount - 1]);
            AssertInvalidMutation(valid, d => d.OwnedTools = new bool[EconomyCatalog.ToolCount + 1]);
            AssertInvalidMutation(valid, d =>
            {
                d.OwnedTools = new bool[EconomyCatalog.ToolCount];
                d.OwnedTools[0] = true;
                d.EquippedTool = (int)ToolId.LaserPointer;
            });
            AssertInvalidMutation(valid, d => d.BagCounts = new ulong[GemCatalog.GemTypeCount - 1]);
            AssertInvalidMutation(valid, d => d.FencedCounts = new ulong[GemCatalog.GemTypeCount + 1]);
            AssertInvalidMutation(valid, d => d.VaultRemaining = Array.Empty<ulong>());
            AssertInvalidMutation(valid, d => d.StrongroomRemaining = new ulong[3]);
            AssertInvalidMutation(valid, d => d.HoardRemaining = null!);
        }

        [Test]
        public void VisualDensityRestore_RejectsCorruptCountsAtomicallyWithoutMutatingField()
        {
            var field = new GemDensityField(CreateVerticalSliceFieldSettings());
            field.ExcavateCircle(Vector3.zero, 2.0f, 5_000L);
            long[] baselineSnapshot = field.CreateRemainingCountSnapshot();
            long baselineRemaining = field.RemainingCount;
            GemChunkCoord[] coords = field.GetChunkCoordsSorted();
            int[] baselineVersions = new int[coords.Length];
            for (int i = 0; i < coords.Length; i++)
            {
                field.TryGetChunk(coords[i], out GemDensityChunk chunk);
                baselineVersions[i] = chunk.Version;
            }

            // Null and wrong length rejected.
            Assert.Throws<ArgumentNullException>(() => field.RestoreRemainingCounts(null!));
            Assert.Throws<ArgumentException>(() => field.RestoreRemainingCounts(Array.Empty<long>()));
            Assert.Throws<ArgumentException>(() => field.RestoreRemainingCounts(new long[baselineSnapshot.Length - 1]));
            Assert.Throws<ArgumentException>(() => field.RestoreRemainingCounts(new long[baselineSnapshot.Length + 1]));

            // Corrupt a late cell (negative) while earlier cells are valid different numbers (0).
            long[] negativeLateCell = new long[baselineSnapshot.Length];
            negativeLateCell[negativeLateCell.Length - 1] = -1L;
            Assert.Throws<ArgumentOutOfRangeException>(() => field.RestoreRemainingCounts(negativeLateCell));

            // Corrupt a late cell (exceeds InitialCount).
            long[] overflowLateCell = (long[])baselineSnapshot.Clone();
            int lastPopulated = Array.FindLastIndex(overflowLateCell, c => c > 0L);
            Assert.GreaterOrEqual(lastPopulated, 0);
            overflowLateCell[lastPopulated] = field.InitialCount + 1L;
            Assert.Throws<ArgumentOutOfRangeException>(() => field.RestoreRemainingCounts(overflowLateCell));

            // Verify field was NOT partially mutated by either failed restore.
            Assert.AreEqual(baselineRemaining, field.RemainingCount);
            CollectionAssert.AreEqual(baselineSnapshot, field.CreateRemainingCountSnapshot());
            for (int i = 0; i < coords.Length; i++)
            {
                field.TryGetChunk(coords[i], out GemDensityChunk chunk);
                Assert.AreEqual(baselineVersions[i], chunk.Version, $"Chunk {coords[i]} version must not advance on failed restore.");
            }

            CollectionAssert.IsEmpty(GemDensityFieldValidation.Validate(field));
        }

        [Test]
        public void CoreSaveService_RejectsInvalidSlotsTamperedChecksumsAndCorruptDiskFiles()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "seg-qa-save-" + Path.GetRandomFileName());
            try
            {
                var store = new FileSaveSlotStore(tempDir);
                var serializer = new SystemTextJsonSaveSerializer();
                var registry = new ServiceRegistry();
                var section = new RecordingSectionSource("qa.state", 2, "{\"count\":42}");
                registry.RegisterSingleton<ISaveSectionSource>(section);

                var service = new JsonSaveGameService(store, serializer, registry, "qa-test");

                // Path traversal & invalid slot ids must fail cleanly.
                string[] badSlots = { "", " ", ".", "..", "../escape", "dir/slot", "dir\\slot", "slot name", new string('a', 65) };
                foreach (string badSlot in badSlots)
                {
                    Assert.IsFalse(service.Save(badSlot).Success, $"Save must reject '{badSlot}'.");
                    Assert.IsFalse(service.Load(badSlot).Success, $"Load must reject '{badSlot}'.");
                    Assert.IsFalse(service.Delete(badSlot).Success, $"Delete must reject '{badSlot}'.");
                }

                // Valid save then tamper with payload on disk -> checksum mismatch must fail without mutating state.
                Assert.IsTrue(service.Save("slot-1").Success);
                string slotPath = Path.Combine(tempDir, "slot-1.json");
                string savedJson = File.ReadAllText(slotPath);
                File.WriteAllText(slotPath, savedJson.Replace("42", "99"));

                section.RestoredPayload = "unchanged";
                SaveOperationResult tamperedLoad = service.Load("slot-1");
                Assert.IsFalse(tamperedLoad.Success);
                Assert.AreEqual("unchanged", section.RestoredPayload);

                // Truncated garbage on disk -> Load fails and ListSlots flags slot unreadable.
                File.WriteAllText(slotPath, "{truncated");
                Assert.IsFalse(service.Load("slot-1").Success);
                var summaries = service.ListSlots();
                Assert.AreEqual(1, summaries.Count);
                Assert.IsFalse(summaries[0].IsValid);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
        }

        private static GameSaveData CaptureValidData()
        {
            var sim = new GameSimulation();
            string json = SaveGameSerializer.CaptureJson(sim);
            return JsonSerializer.Deserialize<GameSaveData>(json)!;
        }

        private static void AssertInvalidMutation(GameSaveData template, Action<GameSaveData> mutate)
        {
            string json = JsonSerializer.Serialize(template);
            GameSaveData clone = JsonSerializer.Deserialize<GameSaveData>(json)!;
            mutate(clone);
            Assert.Catch<Exception>(() => SaveGameSerializer.Restore(clone));
        }

        private static GemDensityFieldSettings CreateVerticalSliceFieldSettings()
        {
            GemDensityFieldSettings density = GemDensityFieldSettings.CreateVaultSpike();
            density.ChunksX = 4;
            density.ChunksZ = 3;
            density.CellsPerChunk = 8;
            density.ChunkSize = 3.6f;
            density.ChamberRadius = 5.65f;
            density.ChamberRadiusXScale = 1.42f;
            density.ChamberRadiusZScale = 0.92f;
            density.LayerCount = 5;
            density.TotalVirtualGems = 1_000_000L;
            return density;
        }

        private sealed class SystemTextJsonSaveSerializer : ISaveJsonSerializer
        {
            private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };

            public string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

            public T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new InvalidOperationException("Deserialized null.");

            public object Deserialize(string json, Type type) => JsonSerializer.Deserialize(json, type, Options)
                ?? throw new InvalidOperationException("Deserialized null.");
        }

        private sealed class RecordingSectionSource : ISaveSectionSource
        {
            public RecordingSectionSource(string key, int version, string payload)
            {
                SaveSectionKey = key;
                SaveSectionVersion = version;
                Payload = payload;
            }

            public string SaveSectionKey { get; }
            public int SaveSectionVersion { get; }
            public string Payload { get; set; }
            public string RestoredPayload { get; set; } = string.Empty;

            public string CaptureSaveSection(ISaveJsonSerializer serializer) => Payload;

            public void RestoreSaveSection(string sectionJson, int sectionVersion, ISaveJsonSerializer serializer)
            {
                RestoredPayload = sectionJson;
            }
        }
    }
}
