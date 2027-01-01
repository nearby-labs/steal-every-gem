#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.VFX;

namespace StealEveryGem.Tests.VFX
{
    public sealed class VfxValidationTests
    {
        [Test]
        public void DefaultTuningAndContracts_PassValidation()
        {
            var errors = new List<string>();
            bool valid = VfxValidationUtility.Validate(VfxTuning.CreateDefault(), errors);
            Assert.IsTrue(valid, string.Join("; ", errors));
        }

        [Test]
        public void StreamDensity_IsPositiveBoundedAndMonotonic()
        {
            int cap = VfxTuning.CreateDefault().MaxStreamGemInstances;
            int one = VfxMath.EstimateStreamInstanceCount(1L, 0.2f, cap);
            int thousand = VfxMath.EstimateStreamInstanceCount(1000L, 0.6f, cap);
            int hundredMillion = VfxMath.EstimateStreamInstanceCount(100000000L, 1.0f, cap);

            Assert.Greater(one, 0);
            Assert.Greater(thousand, one);
            Assert.Greater(hundredMillion, thousand);
            Assert.LessOrEqual(hundredMillion, cap);
        }

        [Test]
        public void EffectIdTables_AreStableUniqueAndRecognized()
        {
            for (int i = 0; i < VfxEffectIds.AllEffectIds.Length; i++)
            {
                Assert.IsTrue(VfxEffectIds.IsKnownEffectId(VfxEffectIds.AllEffectIds[i]));
                Assert.AreNotEqual(0, VfxEffectIds.StableTextHash32(VfxEffectIds.AllEffectIds[i]));
            }

            for (int i = 0; i < VfxEffectIds.AllCameraImpulseIds.Length; i++)
            {
                Assert.IsTrue(VfxEffectIds.IsKnownCameraImpulseId(VfxEffectIds.AllCameraImpulseIds[i]));
            }
        }
    }
}
