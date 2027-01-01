using System;
using NUnit.Framework;
using StealEveryGem.Testing.SpikeQA;

namespace StealEveryGem.Tests.SpikeQA
{
    [TestFixture]
    public sealed class BotInputRecordingTests
    {
        [Test]
        public void RecordingRoundTripsByteForByte()
        {
            BotInputRecording recording = CreateRecording();
            string serialized = BotInputRecordingCodec.Serialize(recording);
            BotInputRecording parsed = BotInputRecordingCodec.Parse(serialized);

            Assert.That(parsed.Seed, Is.EqualTo(recording.Seed));
            Assert.That(parsed.TicksPerSecond, Is.EqualTo(recording.TicksPerSecond));
            Assert.That(parsed.Samples, Is.EqualTo(recording.Samples));
            Assert.That(BotInputRecordingCodec.Serialize(parsed), Is.EqualTo(serialized));
            Assert.That(parsed.ComputeCanonicalHash(), Is.EqualTo(recording.ComputeCanonicalHash()));
        }

        [Test]
        public void SparsePlaybackHoldsInputStateUntilTheNextSample()
        {
            BotInputRecording recording = CreateRecording();
            var playback = new BotInputPlayback(recording, new ReferenceHeistBotCommandMapper());

            Assert.That(playback.GetCommandsForTick(0), Has.Count.EqualTo(1));
            Assert.That(playback.GetCommandsForTick(1), Has.Count.EqualTo(1));
            Assert.That(playback.GetCommandsForTick(29), Has.Count.EqualTo(1));
            Assert.That(playback.GetCommandsForTick(30), Has.Count.EqualTo(1));
            Assert.That(playback.GetCommandsForTick(31), Is.Empty);

            Assert.That(playback.GetCommandsForTick(0)[0].Verb, Is.EqualTo(ReferenceHeistVerbs.Collect));
            Assert.That(playback.GetCommandsForTick(30)[0].Verb, Is.EqualTo(ReferenceHeistVerbs.FenceBag));
        }

        [Test]
        public void ToolSelectionIsEdgeTriggeredRatherThanRepeatedForever()
        {
            var recorder = new BotInputRecorder(5U, 30);
            recorder.Record(new BotInputSample(0, 0, 0, 0, 0, BotInputButtons.None, 2));
            var playback = new BotInputPlayback(recorder.Complete(), new ReferenceHeistBotCommandMapper());

            Assert.That(playback.GetCommandsForTick(0), Has.Count.EqualTo(1));
            Assert.That(playback.GetCommandsForTick(0)[0].Verb, Is.EqualTo(ReferenceHeistVerbs.EquipTool));
            Assert.That(playback.GetCommandsForTick(1), Is.Empty);
        }

        [Test]
        public void LookDeltasAreEdgeTriggeredRatherThanHeldForever()
        {
            var recorder = new BotInputRecorder(6U, 30);
            recorder.Record(new BotInputSample(0, 0, 0, 250, -100, BotInputButtons.None, BotInputSample.NoToolChange));
            BotInputSample[] mappedSamples = new BotInputSample[2];
            var playback = new BotInputPlayback(
                recorder.Complete(),
                new DelegateBotInputCommandMapper((tick, sample) =>
                {
                    mappedSamples[tick] = sample;
                    return null;
                }));

            playback.GetCommandsForTick(0);
            playback.GetCommandsForTick(1);

            Assert.That(mappedSamples[0].LookYawMilliDegrees, Is.EqualTo(250));
            Assert.That(mappedSamples[0].LookPitchMilliDegrees, Is.EqualTo(-100));
            Assert.That(mappedSamples[1].LookYawMilliDegrees, Is.EqualTo(0));
            Assert.That(mappedSamples[1].LookPitchMilliDegrees, Is.EqualTo(0));
        }

        [Test]
        public void PlaybackDrivesReferenceSimulationDeterministically()
        {
            BotInputRecording recording = CreateRecording();
            ReferenceHeistConfig config = ReferenceHeistConfig.CreateBaseline(ticksPerSecond: 30, seed: 1001U);
            var simulation = new ReferenceHeistSimulation(config);

            DeterminismVerificationReport report = DeterministicFastForward.VerifyReplayDeterminism(
                simulation,
                () => new BotInputPlayback(recording, new ReferenceHeistBotCommandMapper()),
                new FastForwardSettings(90, checkpointInterval: 10));

            Assert.That(report.IsDeterministic, Is.True);
            Assert.That(report.FirstRun.CommandsConsumed, Is.GreaterThan(0L));
        }

        [Test]
        public void RecorderRejectsOutOfOrderSamples()
        {
            var recorder = new BotInputRecorder(9U, 30);
            recorder.Record(new BotInputSample(10, 0, 0, 0, 0, BotInputButtons.None, BotInputSample.NoToolChange));
            Assert.Throws<InvalidOperationException>(() =>
                recorder.Record(new BotInputSample(10, 0, 0, 0, 0, BotInputButtons.None, BotInputSample.NoToolChange)));
        }

        [Test]
        public void CodecRejectsMalformedSampleCountAndOutOfRangeAxes()
        {
            BotInputRecording recording = CreateRecording();
            string malformedCount = BotInputRecordingCodec.Serialize(recording).Replace("sample-count=3", "sample-count=4");
            Assert.Throws<FormatException>(() => BotInputRecordingCodec.Parse(malformedCount));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new BotInputSample(0, 1001, 0, 0, 0, BotInputButtons.None, BotInputSample.NoToolChange));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new BotInputSample(0, 0, 0, 0, 0, (BotInputButtons)128, BotInputSample.NoToolChange));
        }

        private static BotInputRecording CreateRecording()
        {
            var recorder = new BotInputRecorder(12345U, 30);
            recorder.Record(new BotInputSample(
                0,
                moveForwardMilli: 1000,
                moveRightMilli: 0,
                lookYawMilliDegrees: 0,
                lookPitchMilliDegrees: 0,
                buttons: BotInputButtons.Primary,
                toolIndex: BotInputSample.NoToolChange));
            recorder.Record(new BotInputSample(
                30,
                moveForwardMilli: 0,
                moveRightMilli: 0,
                lookYawMilliDegrees: 250,
                lookPitchMilliDegrees: -100,
                buttons: BotInputButtons.Interact,
                toolIndex: BotInputSample.NoToolChange));
            recorder.Record(new BotInputSample(
                31,
                moveForwardMilli: 0,
                moveRightMilli: 0,
                lookYawMilliDegrees: 0,
                lookPitchMilliDegrees: 0,
                buttons: BotInputButtons.None,
                toolIndex: BotInputSample.NoToolChange));
            return recorder.Complete();
        }
    }
}
