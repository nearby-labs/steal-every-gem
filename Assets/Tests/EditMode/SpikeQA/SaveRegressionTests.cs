using System;
using NUnit.Framework;
using StealEveryGem.Testing.SpikeQA;

namespace StealEveryGem.Tests.SpikeQA
{
    [TestFixture]
    public sealed class SaveRegressionTests
    {
        [Test]
        public void EnvelopeRoundTripsAndSerializesCanonically()
        {
            var envelope = new SaveEnvelope("SpikeQA.Heist", 3, "alpha\nbeta=unicode-π");
            string serialized = SaveEnvelopeCodec.Serialize(envelope);
            SaveValidationResult result = SaveEnvelopeCodec.DecodeAndValidate(serialized, "SpikeQA.Heist");

            Assert.That(result.IsValid, Is.True, result.Error);
            Assert.That(result.Envelope.SchemaId, Is.EqualTo(envelope.SchemaId));
            Assert.That(result.Envelope.DataVersion, Is.EqualTo(envelope.DataVersion));
            Assert.That(result.Envelope.Payload, Is.EqualTo(envelope.Payload));
            Assert.That(SaveEnvelopeCodec.Serialize(result.Envelope), Is.EqualTo(serialized));
        }

        [Test]
        public void CorruptedPayloadFailsIntegrityValidation()
        {
            var envelope = new SaveEnvelope("SpikeQA.Heist", 1, "important payload");
            string serialized = SaveEnvelopeCodec.Serialize(envelope);
            int payloadLine = serialized.IndexOf("payload-base64=", StringComparison.Ordinal);
            int payloadStart = payloadLine + "payload-base64=".Length;
            char replacement = serialized[payloadStart] == 'A' ? 'B' : 'A';
            string corrupted = serialized.Substring(0, payloadStart) + replacement + serialized.Substring(payloadStart + 1);

            SaveValidationResult result = SaveEnvelopeCodec.DecodeAndValidate(corrupted, "SpikeQA.Heist");
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Error, Does.Contain("checksum").Or.Contain("base64"));
        }

        [Test]
        public void CorruptedChecksumAndWrongSchemaAreRejected()
        {
            var envelope = new SaveEnvelope("SpikeQA.Heist", 1, "payload");
            string serialized = SaveEnvelopeCodec.Serialize(envelope);
            const string checksumKey = "payload-sha256=";
            int checksumStart = serialized.IndexOf(checksumKey, StringComparison.Ordinal) + checksumKey.Length;
            char replacement = serialized[checksumStart] == '0' ? '1' : '0';
            string corruptedChecksum = serialized.Substring(0, checksumStart) + replacement + serialized.Substring(checksumStart + 1);

            Assert.That(SaveEnvelopeCodec.DecodeAndValidate(corruptedChecksum, "SpikeQA.Heist").IsValid, Is.False);
            Assert.That(SaveEnvelopeCodec.DecodeAndValidate(serialized, "Other.Schema").IsValid, Is.False);
        }

        [Test]
        public void HeistSnapshotEnvelopeDetectsByteLevelRegressionAndRestoresExactly()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 2027U);
            var simulation = new ReferenceHeistSimulation(config);
            var commands = new BufferedSimulationCommandSource(new[]
            {
                new SimulationCommand(0, ReferenceHeistVerbs.Collect, 1.0, "save-test"),
                new SimulationCommand(1, ReferenceHeistVerbs.Collect, 1.0, "save-test"),
                new SimulationCommand(2, ReferenceHeistVerbs.FenceBag, 0.0, "save-test")
            });
            DeterministicFastForward.Run(simulation, commands, new FastForwardSettings(3));

            string canonicalPayload = simulation.SerializeState();
            var envelope = new SaveEnvelope("SpikeQA.HeistSnapshot", 1, canonicalPayload);
            string serializedEnvelope = SaveEnvelopeCodec.Serialize(envelope);
            SaveValidationResult decoded = SaveEnvelopeCodec.DecodeAndValidate(serializedEnvelope, "SpikeQA.HeistSnapshot");

            Assert.That(decoded.IsValid, Is.True, decoded.Error);
            Assert.That(decoded.Envelope.Payload, Is.EqualTo(canonicalPayload));
            Assert.That(RegressionTextComparer.Compare(canonicalPayload, decoded.Envelope.Payload).Matches, Is.True);

            simulation.RestoreState(decoded.Envelope.Payload);
            Assert.That(simulation.SerializeState(), Is.EqualTo(canonicalPayload));
        }

        [Test]
        public void OversizedSerializedGemCountsFailAsFormatCorruption()
        {
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 2028U);
            var simulation = new ReferenceHeistSimulation(config);
            string canonicalPayload = simulation.SerializeState();
            const string key = "layer-remaining=";
            int valueStart = canonicalPayload.IndexOf(key, StringComparison.Ordinal) + key.Length;
            int valueEnd = canonicalPayload.IndexOf(',', valueStart);
            string corrupted = canonicalPayload.Substring(0, valueStart)
                + long.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + canonicalPayload.Substring(valueEnd);

            Assert.Throws<FormatException>(() => simulation.RestoreState(corrupted));

            const string rngKey = "rng-state=";
            int rngStart = canonicalPayload.IndexOf(rngKey, StringComparison.Ordinal);
            int rngLineEnd = canonicalPayload.IndexOf('\n', rngStart);
            string zeroRngState = canonicalPayload.Substring(0, rngStart)
                + rngKey + "00000000,00000000,00000000,00000000"
                + canonicalPayload.Substring(rngLineEnd);
            Assert.Throws<FormatException>(() => simulation.RestoreState(zeroRngState));
        }

        [Test]
        public void RegressionComparerReportsFirstLineDifferences()
        {
            RegressionComparison clean = RegressionTextComparer.Compare("a\nb\nc", "a\nb\nc");
            RegressionComparison different = RegressionTextComparer.Compare("a\nb\nc", "a\nB\nc\nextra");

            Assert.That(clean.Matches, Is.True);
            Assert.That(different.Matches, Is.False);
            Assert.That(different.Differences[0].LineNumber, Is.EqualTo(2));
            Assert.That(different.Differences[0].Expected, Is.EqualTo("b"));
            Assert.That(different.Differences[0].Actual, Is.EqualTo("B"));
        }

        [Test]
        public void MigrationChainAppliesSequentialMigrationsAndRejectsGaps()
        {
            var migrations = new SaveMigrationChain();
            migrations.RegisterMigration(0, payload => payload + ";v1");
            migrations.RegisterMigration(1, payload => payload + ";v2");

            SaveEnvelope migrated = migrations.Migrate(new SaveEnvelope("SpikeQA.Save", 0, "base"), 2);
            Assert.That(migrated.DataVersion, Is.EqualTo(2));
            Assert.That(migrated.Payload, Is.EqualTo("base;v1;v2"));

            var broken = new SaveMigrationChain();
            broken.RegisterMigration(1, payload => payload);
            Assert.Throws<InvalidOperationException>(() => broken.Migrate(new SaveEnvelope("SpikeQA.Save", 0, "base"), 2));
        }
    }
}
