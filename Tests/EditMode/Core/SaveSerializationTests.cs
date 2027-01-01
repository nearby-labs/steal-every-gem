#nullable enable

using System;
using NUnit.Framework;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Tests.Core
{
    public sealed class SaveSerializationTests
    {
        [Test]
        public void Envelope_RoundTripsThroughJsonSerializer()
        {
            var serializer = new UnityJsonSaveSerializer();
            const string payload = "{\"Value\":17,\"Text\":\"vault\"}";
            var envelope = new SaveEnvelope
            {
                FormatVersion = SaveEnvelope.CurrentFormatVersion,
                Metadata = new SaveMetadata
                {
                    SaveId = "slot-a",
                    DisplayName = "Slot A",
                    GameVersion = "test",
                    CreatedUtcTicks = 10,
                    ModifiedUtcTicks = 20
                },
                Sections = new[]
                {
                    new SaveSection
                    {
                        Key = "test.section",
                        Version = 1,
                        Json = payload,
                        Checksum = SaveIntegrity.ComputeSectionChecksum("test.section", 1, payload)
                    }
                }
            };

            string json = serializer.Serialize(envelope);
            SaveEnvelope copy = serializer.Deserialize<SaveEnvelope>(json);

            Assert.AreEqual(SaveEnvelope.CurrentFormatVersion, copy.FormatVersion);
            Assert.AreEqual("slot-a", copy.Metadata.SaveId);
            Assert.AreEqual(1, copy.Sections.Length);
            Assert.AreEqual("test.section", copy.Sections[0].Key);
            Assert.AreEqual(payload, copy.Sections[0].Json);
            Assert.IsTrue(SaveIntegrity.VerifySection(copy.Sections[0]));
        }

        [Test]
        public void SaveService_CapturesAndRestoresVersionedSections()
        {
            var store = new InMemorySaveSlotStore();
            var serializer = new UnityJsonSaveSerializer();
            var registry = new ServiceRegistry();
            var source = new ExampleSectionSource();
            registry.RegisterSingleton<ISaveSectionSource>(source);
            var service = new JsonSaveGameService(store, serializer, registry, "test-version", () => new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));

            source.Value = 123;
            source.Text = "before";
            SaveOperationResult save = service.Save("main-slot", "Main Slot");
            Assert.IsTrue(save.Success, save.ErrorMessage);

            source.Value = 999;
            source.Text = "corrupted";
            SaveOperationResult load = service.Load("main-slot");

            Assert.IsTrue(load.Success, load.ErrorMessage);
            Assert.AreEqual(123, source.Value);
            Assert.AreEqual("before", source.Text);
        }

        [Test]
        public void SaveService_RejectsTamperedSectionChecksum()
        {
            var store = new InMemorySaveSlotStore();
            var serializer = new UnityJsonSaveSerializer();
            var registry = new ServiceRegistry();
            registry.RegisterSingleton<ISaveSectionSource>(new ExampleSectionSource());
            var service = new JsonSaveGameService(store, serializer, registry, "test-version", () => DateTimeOffset.UnixEpoch);
            Assert.IsTrue(service.Save("secure").Success);

            SaveEnvelope envelope = serializer.Deserialize<SaveEnvelope>(store.Read("secure"));
            envelope.Sections[0].Json = envelope.Sections[0].Json.Replace("\"Value\":0", "\"Value\":1");
            store.Write("secure", serializer.Serialize(envelope));
            SaveOperationResult load = service.Load("secure");

            Assert.IsFalse(load.Success);
            StringAssert.Contains("checksum", load.ErrorMessage);
        }

        [Serializable]
        private sealed class ExampleState
        {
            public int Value;
            public string Text = string.Empty;
        }

        private sealed class ExampleSectionSource : ISaveSectionSource
        {
            public int Value;
            public string Text = string.Empty;

            public string SaveSectionKey => "test.section";

            public int SaveSectionVersion => 1;

            public string CaptureSaveSection(ISaveJsonSerializer serializer)
            {
                return serializer.Serialize(new ExampleState { Value = Value, Text = Text });
            }

            public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
            {
                ExampleState state = serializer.Deserialize<ExampleState>(json);
                Value = state.Value;
                Text = state.Text;
            }
        }
    }
}
