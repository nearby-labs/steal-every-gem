#nullable enable

using NUnit.Framework;
using StealEveryGem.Audio;
using StealEveryGem.Core.Random;

namespace StealEveryGem.Tests.Audio
{
    public sealed class AdaptiveAudioLogicTests
    {
        [Test]
        public void BusMatrixCascadesUserDynamicAndTrimGainsThroughHierarchy()
        {
            var matrix = new AudioBusMatrix();
            matrix.SetUserGain(AudioBusId.Gameplay, 0.5f);
            matrix.SetUserGain(AudioBusId.Gems, 0.5f);
            matrix.SetDynamicGain(AudioBusId.Music, 0.5f);
            matrix.SetDynamicGain(AudioBusId.Stingers, 1.08f);
            matrix.SetTrimGain(AudioBusId.MusicPulse, 0.8f);

            Assert.AreEqual(0.25f, matrix.GetEffectiveGain(AudioBusId.Gems), 0.0001f);
            Assert.AreEqual(1.08f, matrix.GetEffectiveGain(AudioBusId.Stingers), 0.0001f);
            Assert.AreEqual(0.4f, matrix.GetEffectiveGain(AudioBusId.MusicPulse), 0.0001f);
            Assert.AreEqual(1.0f, matrix.GetEffectiveGain(AudioBusId.Gems, includeUserGain: false, includeDynamicGain: false), 0.0001f);
        }

        [Test]
        public void AdaptiveMusicRespondsToCollectionAutomationFinaleAndHush()
        {
            var director = new AdaptiveMusicDirector();
            AdaptiveMusicContext quiet = AdaptiveMusicContext.CreateDefault();
            AdaptiveMusicContext dense = quiet;
            dense.CollectionRate01 = 1.0f;
            dense.Automation01 = 1.0f;
            dense.ActiveToolTier = 8;
            dense.RemainingGems01 = 0.02f;
            dense.RecentReward01 = 0.8f;

            director.ComputeTargets(quiet);
            float quietGroove = director.GetTargetGain(MusicLayerId.Groove);
            float quietMachinery = director.GetTargetGain(MusicLayerId.Machinery);
            float quietFinale = director.GetTargetGain(MusicLayerId.Finale);

            director.ComputeTargets(dense);
            Assert.Greater(director.GetTargetGain(MusicLayerId.Groove), quietGroove);
            Assert.Greater(director.GetTargetGain(MusicLayerId.Machinery), quietMachinery);
            Assert.Greater(director.GetTargetGain(MusicLayerId.Finale), quietFinale);

            AdaptiveMusicContext hush = dense;
            hush.CompletionHush = true;
            director.ComputeTargets(hush);
            for (int layer = 0; layer < AdaptiveMusicDirector.LayerCount; layer++)
            {
                Assert.AreEqual(0.0f, director.GetTargetGain((MusicLayerId)layer), 0.0001f);
            }
        }

        [Test]
        public void AdaptiveMusicMenuAndPauseUseIndependentShapes()
        {
            var director = new AdaptiveMusicDirector();
            AdaptiveMusicContext menu = AdaptiveMusicContext.CreateDefault();
            menu.IsMenu = true;
            director.ComputeTargets(menu);

            Assert.Greater(director.GetTargetGain(MusicLayerId.Pluck), director.GetTargetGain(MusicLayerId.Pulse));
            Assert.AreEqual(0.0f, director.GetTargetGain(MusicLayerId.Groove), 0.0001f);

            AdaptiveMusicContext paused = AdaptiveMusicContext.CreateDefault();
            paused.IsPaused = true;
            director.ComputeTargets(paused);
            float pausedPulse = director.GetTargetGain(MusicLayerId.Pulse);
            paused.IsPaused = false;
            director.ComputeTargets(paused);
            Assert.Less(pausedPulse, director.GetTargetGain(MusicLayerId.Pulse));
        }

        [Test]
        public void DynamicMixDucksMusicAndPreservesRewardStingerClarity()
        {
            var mix = new DynamicMixController();
            mix.NotifyReward(1.0f);
            mix.Tick(0.02f);

            Assert.Less(mix.MusicGain, 1.0f);
            Assert.Less(mix.AmbienceGain, 1.0f);
            Assert.Greater(mix.StingerGain, 1.0f);

            for (int i = 0; i < 240; i++)
            {
                mix.Tick(1.0f / 60.0f);
            }

            Assert.AreEqual(1.0f, mix.MusicGain, 0.0001f);
            Assert.AreEqual(1.0f, mix.AmbienceGain, 0.0001f);
        }

        [Test]
        public void GemAggregationCompressesHighRatesAndSupportsReducedIntensity()
        {
            var aggregator = new GemAudioAggregator();
            GemAudioPlan small = aggregator.PlanCollection(2, 1.0f, 0, 10.0);
            Assert.AreEqual(GemAudioAggregationMode.Individual, small.Mode);
            Assert.AreEqual(2, small.VoiceCount);

            GemAudioPlan cluster = aggregator.PlanCollection(30, 1.0f, 3, 11.0);
            Assert.AreEqual(GemAudioAggregationMode.Cluster, cluster.Mode);
            Assert.LessOrEqual(cluster.GainScale, 1.0f);

            GemAudioPlan stream = aggregator.PlanCollection(500, 1.0f, 6, 12.0);
            Assert.AreEqual(GemAudioAggregationMode.Stream, stream.Mode);
            Assert.AreEqual(1, stream.VoiceCount);
            Assert.Greater(stream.HighFrequencyDamping01, small.HighFrequencyDamping01);

            float activeRate = aggregator.SmoothedGemsPerSecond;
            for (int i = 0; i < 180; i++)
            {
                aggregator.Tick(1.0f / 60.0f);
            }

            Assert.Less(aggregator.SmoothedGemsPerSecond, activeRate);

            var reducedAggregator = new GemAudioAggregator();
            reducedAggregator.SetReducedIntensity(true);
            GemAudioPlan reduced = reducedAggregator.PlanCollection(20, 1.0f, 3, 13.0);
            Assert.AreEqual(GemAudioAggregationMode.Cluster, reduced.Mode);
            Assert.AreEqual(1, reduced.VoiceCount);
        }

        [Test]
        public void VariantSelectorAvoidsImmediateRepeatsAcrossShuffleBoundaries()
        {
            var random = new XorShift64Random(0xA17B39UL);
            var selector = new AudioVariantSelector();
            selector.Reset(4);
            int previous = -1;
            for (int i = 0; i < 32; i++)
            {
                int next = selector.Next(random);
                Assert.GreaterOrEqual(next, 0);
                Assert.Less(next, 4);
                Assert.AreNotEqual(previous, next);
                previous = next;
            }
        }

        [Test]
        public void AudioSettingsRoundTripClampsAndPreservesAccessibilityFlags()
        {
            var snapshot = new AudioSettingsSnapshot(1.4f, 0.25f, 0.5f, -0.2f, 0.75f, 0.8f, 0.9f, true, true, false);
            AudioSettingsSaveData data = snapshot.ToSaveData();
            AudioSettingsSnapshot roundTrip = AudioSettingsSnapshot.FromSaveData(data);

            Assert.AreEqual(1.0f, roundTrip.MasterVolume, 0.0001f);
            Assert.AreEqual(0.25f, roundTrip.MusicVolume, 0.0001f);
            Assert.AreEqual(0.0f, roundTrip.EffectsVolume, 0.0001f);
            Assert.IsTrue(roundTrip.MonoDownmix);
            Assert.IsTrue(roundTrip.ReducedAudioIntensity);
            Assert.IsFalse(roundTrip.CaptionsEnabled);
        }
    }
}
