#nullable enable

using System.IO;
using NUnit.Framework;
using StealEveryGem.Core.Save;

namespace StealEveryGem.Tests.Core
{
    public sealed class SaveSlotStoreTests
    {
        [Test]
        public void InMemoryStore_NormalizesSlotCase()
        {
            var store = new InMemorySaveSlotStore();
            store.Write("MixedCase", "one");

            Assert.IsTrue(store.Exists("mixedcase"));
            Assert.AreEqual("one", store.Read("MIXEDCASE"));
            Assert.AreEqual(1, store.ListSlots().Count);
            Assert.AreEqual("mixedcase", store.ListSlots()[0]);
        }

        [Test]
        public void FileStore_ReadsLegacyMixedCaseFiles()
        {
            string directory = Path.Combine(Path.GetTempPath(), "steal-every-gem-save-tests-" + Path.GetRandomFileName());
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "LegacyCase.json"), "legacy");
                var store = new FileSaveSlotStore(directory);

                Assert.IsTrue(store.Exists("legacycase"));
                Assert.AreEqual("legacy", store.Read("LEGACYCASE"));
                Assert.AreEqual(1, store.ListSlots().Count);
                Assert.AreEqual("legacycase", store.ListSlots()[0]);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }


        [Test]
        public void FileStore_MigratesCaseCollidingLegacyFilesAsDistinctSlots()
        {
            string directory = Path.Combine(Path.GetTempPath(), "steal-every-gem-save-tests-" + Path.GetRandomFileName());
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "legacycase.json"), "canonical");
                File.WriteAllText(Path.Combine(directory, "LegacyCase.json"), "legacy");
                var store = new FileSaveSlotStore(directory);

                var slots = store.ListSlots();

                Assert.AreEqual(2, slots.Count);
                Assert.AreEqual("legacycase", slots[0]);
                Assert.AreEqual("canonical", store.Read("legacycase"));
                string migrated = slots[1];
                Assert.AreEqual("legacy", store.Read(migrated));

                store.Delete("legacycase");
                Assert.IsFalse(store.Exists("legacycase"));
                Assert.IsTrue(store.Exists(migrated));
                Assert.AreEqual("legacy", store.Read(migrated));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Test]
        public void FileStore_MigrationDoesNotReuseCaseInsensitiveSlotNames()
        {
            string directory = Path.Combine(Path.GetTempPath(), "steal-every-gem-save-tests-" + Path.GetRandomFileName());
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "legacycase.json"), "canonical");
                File.WriteAllText(Path.Combine(directory, "LegacyCase.json"), "legacy");
                File.WriteAllText(Path.Combine(directory, "LegacyCase-Legacy-1.json"), "unrelated");
                var store = new FileSaveSlotStore(directory);

                var slots = store.ListSlots();

                Assert.AreEqual(3, slots.Count);
                Assert.IsTrue(store.Exists("legacycase-legacy-1"));
                Assert.AreEqual("unrelated", store.Read("legacycase-legacy-1"));
                Assert.IsTrue(store.Exists("legacycase-legacy-2"));
                Assert.AreEqual("legacy", store.Read("legacycase-legacy-2"));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Test]
        public void FileStore_NormalizesSlotCaseAndOverwritesCleanly()
        {
            string directory = Path.Combine(Path.GetTempPath(), "steal-every-gem-save-tests-" + Path.GetRandomFileName());
            try
            {
                var store = new FileSaveSlotStore(directory);
                store.Write("MixedCase", "one");
                store.Write("MIXEDCASE", "two");

                Assert.IsTrue(store.Exists("mixedcase"));
                Assert.AreEqual("two", store.Read("mixedcase"));
                Assert.AreEqual(1, store.ListSlots().Count);
                Assert.AreEqual("mixedcase", store.ListSlots()[0]);
                Assert.IsFalse(File.Exists(Path.Combine(directory, "mixedcase.json.tmp")));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }
    }
}
