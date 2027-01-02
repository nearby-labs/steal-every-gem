#nullable enable

using System.Reflection;
using NUnit.Framework;
using StealEveryGem.Audio;
using StealEveryGem.PlayableCore;
using StealEveryGem.VerticalSlice;
using DataChamberId = StealEveryGem.Data.ChamberId;
using DataGemId = StealEveryGem.Data.GemId;
using DataToolId = StealEveryGem.Data.ToolId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.Tests.Audio
{
    public sealed class VerticalSliceAudioIntegrationLogicTests
    {
        [Test]
        public void PlayableSliceMappingsUseTheDataCatalogOffset()
        {
            Assert.AreEqual(DataChamberId.Vault, VerticalSliceAudioLogic.MapChamber(PlayableChamberId.Vault));
            Assert.AreEqual(DataChamberId.Strongroom, VerticalSliceAudioLogic.MapChamber(PlayableChamberId.Strongroom));
            Assert.AreEqual(DataChamberId.Hoard, VerticalSliceAudioLogic.MapChamber(PlayableChamberId.Hoard));

            for (int i = 0; i < EconomyCatalog.ToolCount; i++)
            {
                Assert.AreEqual(i + 1, (int)VerticalSliceAudioLogic.MapTool((PlayableToolId)i));
            }

            Assert.AreEqual(DataToolId.BareHands, VerticalSliceAudioLogic.MapTool((PlayableToolId)(-4)));
            Assert.AreEqual(DataToolId.LaserPointer, VerticalSliceAudioLogic.MapTool((PlayableToolId)99));

            for (int i = 0; i < GemCatalog.GemTypeCount; i++)
            {
                Assert.AreEqual(i + 1, (int)VerticalSliceAudioLogic.MapGem((GemTypeId)i));
            }

            Assert.AreEqual(DataGemId.Sapphire, VerticalSliceAudioLogic.MapGem((GemTypeId)(-1)));
            Assert.AreEqual(DataGemId.RedDiamond, VerticalSliceAudioLogic.MapGem((GemTypeId)99));
        }

        [Test]
        public void IntegratedSliceCueCatalogIsCompleteBoundedAndSpatialWhereMeaningful()
        {
            for (int i = 0; i < EconomyCatalog.ToolCount; i++)
            {
                DataToolId tool = VerticalSliceAudioLogic.MapTool((PlayableToolId)i);
                string useCueId = AudioCueIds.GetToolUseCue(tool);
                string loopCueId = AudioCueIds.GetToolLoopCue(tool);

                Assert.IsTrue(AudioCueLibrary.TryGet(useCueId, out AudioCueDefinition useCue), useCueId);
                Assert.IsFalse(useCue.IsLoop, useCueId);
                Assert.GreaterOrEqual(useCue.VariantCount, 2, useCueId);
                Assert.GreaterOrEqual(useCue.MaxInstances, 1, useCueId);
                Assert.LessOrEqual(useCue.MaxInstances, 4, useCueId);
                Assert.AreEqual(AudioBusId.ToolsPlayer, useCue.Bus, useCueId);
                Assert.Greater(useCue.SpatialSettings.SpatialBlend, 0.0f, useCueId);

                Assert.IsTrue(AudioCueLibrary.TryGet(loopCueId, out AudioCueDefinition loopCue), loopCueId);
                Assert.IsTrue(loopCue.IsLoop, loopCueId);
                Assert.GreaterOrEqual(loopCue.VariantCount, 1, loopCueId);
                Assert.LessOrEqual(loopCue.VariantCount, 8, loopCueId);
                Assert.Greater(loopCue.PitchVariationCents + loopCue.VolumeVariationDb, 0.0f, loopCueId);
                Assert.AreEqual(AudioBusId.ToolsPlayer, loopCue.Bus, loopCueId);
                Assert.Greater(loopCue.SpatialSettings.SpatialBlend, 0.0f, loopCueId);
            }

            string[] oneShotCueIds =
            {
                AudioCueIds.GetMachineOneShotCue(StealEveryGem.Core.Contracts.MachineKind.FloorFence),
                AudioCueIds.GetMachineOneShotCue(StealEveryGem.Core.Contracts.MachineKind.CargoLift),
                AudioCueIds.PlayerDenied,
                AudioCueIds.BagFilled,
                AudioCueIds.UiPurchase,
                AudioCueIds.UiConfirm,
                AudioCueIds.UiAchievement,
                AudioCueIds.StingerSale,
                AudioCueIds.StingerFirstSale,
                AudioCueIds.StingerHatch,
                AudioCueIds.StingerVaultCompletion,
                AudioCueIds.StingerFinalCompletion
            };

            var matrix = new AudioBusMatrix();
            for (int i = 0; i < oneShotCueIds.Length; i++)
            {
                Assert.IsTrue(AudioCueLibrary.TryGet(oneShotCueIds[i], out AudioCueDefinition cue), oneShotCueIds[i]);
                Assert.IsFalse(cue.IsLoop, oneShotCueIds[i]);
                Assert.GreaterOrEqual(cue.VariantCount, 1, oneShotCueIds[i]);
                Assert.LessOrEqual(cue.VariantCount, 8, oneShotCueIds[i]);
                Assert.Greater(cue.DurationSeconds, 0.0f, oneShotCueIds[i]);
                float effectiveGain = matrix.GetEffectiveGain(cue.Bus);
                Assert.Greater(effectiveGain, 0.0f, oneShotCueIds[i]);
                Assert.LessOrEqual(effectiveGain, 1.0f, oneShotCueIds[i]);
            }
        }

        [Test]
        public void SliceIntensityCalculationsDriveAdaptiveMusicTransitions()
        {
            float collection01 = VerticalSliceAudioLogic.ComputeCollectionRate01(160UL, 1.0f);
            float reward01 = VerticalSliceAudioLogic.ComputeSaleReward01(1_000_000L);
            float remaining01 = VerticalSliceAudioLogic.ComputeRemaining01(20UL, 2_000UL);

            Assert.AreEqual(1.0f, collection01, 0.0001f);
            Assert.AreEqual(1.0f, reward01, 0.0001f);
            Assert.AreEqual(0.01f, remaining01, 0.0001f);

            var director = new AdaptiveMusicDirector();
            AdaptiveMusicContext quiet = AdaptiveMusicContext.CreateDefault();
            director.ComputeTargets(quiet);
            float quietGroove = director.GetTargetGain(MusicLayerId.Groove);
            float quietFinale = director.GetTargetGain(MusicLayerId.Finale);

            AdaptiveMusicContext intense = quiet;
            intense.Chamber = DataChamberId.Hoard;
            intense.CollectionRate01 = collection01;
            intense.RecentReward01 = reward01;
            intense.RemainingGems01 = remaining01;
            intense.ActiveToolTier = (int)PlayableToolId.LaserPointer;
            director.ComputeTargets(intense);

            Assert.Greater(director.GetTargetGain(MusicLayerId.Groove), quietGroove);
            Assert.Greater(director.GetTargetGain(MusicLayerId.Finale), quietFinale);

            intense.CompletionHush = true;
            director.ComputeTargets(intense);
            Assert.AreEqual(0.0f, director.GetTargetGain(MusicLayerId.Groove), 0.0001f);
            Assert.AreEqual(0.0f, director.GetTargetGain(MusicLayerId.Finale), 0.0001f);
        }

        [Test]
        public void SliceDepthDrivesAmbienceLayerWeightsAndHatchOcclusion()
        {
            var weights = new float[AmbienceDirector.ZoneCount];
            AmbienceContext context = AmbienceContext.CreateDefault();
            context.Chamber = DataChamberId.Hoard;
            context.DescendDepth01 = 1.0f;
            AmbienceDirector.ComputeDesiredWeights(context, weights);
            Assert.Greater(weights[(int)AmbienceZoneId.Hoard], weights[(int)AmbienceZoneId.Strongroom]);
            Assert.AreEqual(0.0f, weights[(int)AmbienceZoneId.Lobby], 0.0001f);

            context.IsMenu = true;
            AmbienceDirector.ComputeDesiredWeights(context, weights);
            Assert.Greater(weights[(int)AmbienceZoneId.Lobby], weights[(int)AmbienceZoneId.Hoard]);

            context.IsMenu = false;
            context.HatchOpen = false;
            var director = new AmbienceDirector();
            director.Update(context, 1.0f);
            float closedOcclusion = director.HatchOcclusion01;
            context.HatchOpen = true;
            director.Update(context, 1.0f);
            Assert.Greater(closedOcclusion, director.HatchOcclusion01);
        }

        [Test]
        public void CachedCueRecipesAvoidRepeatedHotPathKeyStrings()
        {
            for (int i = 0; i < AudioCueLibrary.Count; i++)
            {
                AudioCueDefinition definition = AudioCueLibrary.All[i];
                for (int variant = 0; variant < definition.VariantCount; variant++)
                {
                    Assert.AreSame(
                        definition.CreateRecipe(variant).CacheKey,
                        definition.CreateRecipe(variant).CacheKey,
                        definition.CueId);
                }
            }
        }

        [Test]
        public void AdapterCompositionHasNoGameplaySimulationReference()
        {
            FieldInfo[] fields = typeof(VerticalSliceAudio).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < fields.Length; i++)
            {
                Assert.AreNotEqual(typeof(GameSimulation), fields[i].FieldType, fields[i].Name);
            }

            PropertyInfo[] properties = typeof(VerticalSliceAudio).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < properties.Length; i++)
            {
                Assert.AreNotEqual(typeof(GameSimulation), properties[i].PropertyType, properties[i].Name);
            }
        }

        [Test]
        public void AudioPresentationLogicLeavesPlayableSaveBytesUnchanged()
        {
            var simulation = new GameSimulation();
            string before = SaveGameSerializer.CaptureJson(simulation);

            float remaining = VerticalSliceAudioLogic.ComputeRemaining01(120UL, 240UL);
            float collection = VerticalSliceAudioLogic.ComputeCollectionRate01(32UL, 0.5f);
            float reward = VerticalSliceAudioLogic.ComputeSaleReward01(12_000L);
            bool degraded = VerticalSliceAudioLogic.EvaluatePerformanceDegraded(false, 0.05f);
            DataChamberId chamber = VerticalSliceAudioLogic.MapChamber(PlayableChamberId.Strongroom);
            DataToolId tool = VerticalSliceAudioLogic.MapTool(PlayableToolId.GemVac);

            Assert.AreEqual(DataChamberId.Strongroom, chamber);
            Assert.AreEqual(DataToolId.GemVac, tool);
            Assert.Greater(remaining + collection + reward, 0.0f);
            Assert.IsTrue(degraded);
            Assert.AreEqual(before, SaveGameSerializer.CaptureJson(simulation));
        }

        [Test]
        public void PerformanceDegradationUsesHysteresisAndClampedIntensityHelpers()
        {
            AudioRuntimeOptions softwareOptions = AudioRuntimeOptions.CreateSoftwareRenderer();
            Assert.LessOrEqual(softwareOptions.VoiceCount, AudioPlaybackEngine.DefaultVoiceCount);
            Assert.LessOrEqual(softwareOptions.LoopCount, AudioLoopController.DefaultLoopCount);
            Assert.IsFalse(softwareOptions.EnableAmbientOneShots);
            Assert.AreEqual(1, softwareOptions.PrewarmVariantLimit);
            Assert.GreaterOrEqual(softwareOptions.MinimumPrewarmPriority, 55);

            Assert.IsTrue(VerticalSliceAudioLogic.EvaluatePerformanceDegraded(false, 0.046f));
            Assert.IsFalse(VerticalSliceAudioLogic.EvaluatePerformanceDegraded(false, 0.044f));
            Assert.IsTrue(VerticalSliceAudioLogic.EvaluatePerformanceDegraded(true, 0.030f));
            Assert.IsFalse(VerticalSliceAudioLogic.EvaluatePerformanceDegraded(true, 0.020f));

            Assert.AreEqual(0.0f, VerticalSliceAudioLogic.ComputeCollectionRate01(0UL, 1.0f), 0.0001f);
            Assert.AreEqual(1.0f, VerticalSliceAudioLogic.ComputeCollectionRate01(ulong.MaxValue, 0.0f), 0.0001f);
            Assert.AreEqual(1.0f, VerticalSliceAudioLogic.ComputeRemaining01(10UL, 0UL), 0.0001f);
            Assert.AreEqual(0.0f, VerticalSliceAudioLogic.ComputeRemaining01(0UL, 10UL), 0.0001f);
            Assert.AreEqual(0.32f, VerticalSliceAudioLogic.ComputeSaleReward01(0L), 0.0001f);
            Assert.AreEqual(1.0f, VerticalSliceAudioLogic.ComputeSaleReward01(long.MaxValue), 0.0001f);
        }
    }
}
