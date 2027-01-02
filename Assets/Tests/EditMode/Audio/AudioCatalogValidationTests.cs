#nullable enable

using NUnit.Framework;
using StealEveryGem.Audio;
using StealEveryGem.Audio.Validation;
using StealEveryGem.Data;

namespace StealEveryGem.Tests.Audio
{
    public sealed class AudioCatalogValidationTests
    {
        [Test]
        public void StructuralCatalogValidationHasNoErrors()
        {
            AudioValidationReport report = AudioCatalogValidator.ValidateCatalog(renderAudio: false, includeMusicStems: false, validateDeterminism: false);

            Assert.IsTrue(report.IsSuccess, report.ToDetailedString());
            Assert.GreaterOrEqual(report.CueCount, 120, "The lane should provide broad gem/tool/machine/UI/ambience/music coverage.");
            Assert.GreaterOrEqual(report.RecipeCount, 250, "Random variation should produce multiple recipes where applicable.");
        }

        [Test]
        public void PlayerLanePresentationCueIdsAreCovered()
        {
            string[] cueIds =
            {
                AudioCueIds.PlayerGrab,
                AudioCueIds.PlayerScoop,
                AudioCueIds.PlayerVacuum,
                AudioCueIds.PlayerNetThrow,
                AudioCueIds.PlayerNetFill,
                AudioCueIds.PlayerLance,
                AudioCueIds.PlayerPointer,
                AudioCueIds.PlayerBagFull,
                AudioCueIds.PlayerLand,
                AudioCueIds.PlayerJump,
                AudioCueIds.PlayerDenied
            };

            for (int i = 0; i < cueIds.Length; i++)
            {
                Assert.IsTrue(AudioCueLibrary.TryGet(cueIds[i], out AudioCueDefinition definition), cueIds[i]);
                Assert.AreEqual(cueIds[i], definition.CueId);
            }
        }

        [Test]
        public void RepresentativeProceduralRenderingIsDeterministicFiniteAndNonSilent()
        {
            Assert.IsTrue(AudioCueLibrary.TryGet(AudioCueIds.GetGemPickupCue(GemId.Ruby), out AudioCueDefinition gem));
            Assert.IsTrue(AudioCueLibrary.TryGet(AudioCueIds.GetToolLoopCue(ToolId.BackpackVac), out AudioCueDefinition toolLoop));

            ValidateRender(gem.CreateRecipe(0));
            ValidateRender(gem.CreateRecipe(1));
            ValidateRender(toolLoop.CreateRecipe(0));
        }

        [Test]
        public void ChamberMusicArrangementsRemainSampleSynchronizedButDistinct()
        {
            Assert.IsTrue(AudioCueLibrary.TryGet(AudioCueIds.GetMusicStemCue(MusicLayerId.Pulse), out AudioCueDefinition pulse));
            PcmBuffer vault = ProceduralSoundRenderer.Render(pulse.CreateRecipe(0));
            PcmBuffer strongroom = ProceduralSoundRenderer.Render(pulse.CreateRecipe(1));
            PcmBuffer hoard = ProceduralSoundRenderer.Render(pulse.CreateRecipe(2));

            Assert.AreEqual(vault.Frames, strongroom.Frames);
            Assert.AreEqual(vault.Frames, hoard.Frames);
            Assert.AreEqual(vault.SampleRate, strongroom.SampleRate);
            Assert.AreEqual(vault.SampleRate, hoard.SampleRate);
            Assert.AreNotEqual(vault.ComputeStableHash(), strongroom.ComputeStableHash());
            Assert.AreNotEqual(vault.ComputeStableHash(), hoard.ComputeStableHash());
        }

        private static void ValidateRender(ProceduralSoundRecipe recipe)
        {
            PcmBuffer first = ProceduralSoundRenderer.Render(recipe);
            PcmBuffer second = ProceduralSoundRenderer.Render(recipe);

            Assert.AreEqual(first.ComputeStableHash(), second.ComputeStableHash(), recipe.CacheKey);
            Assert.LessOrEqual(first.MeasurePeak(), 0.825f, recipe.CacheKey);
            Assert.Greater(first.MeasureRms(), 0.00025, recipe.CacheKey);
            bool finite = true;
            for (int i = 0; i < first.Samples.Length; i++)
            {
                finite &= !float.IsNaN(first.Samples[i]) && !float.IsInfinity(first.Samples[i]);
            }

            Assert.IsTrue(finite, recipe.CacheKey);
        }
    }
}
