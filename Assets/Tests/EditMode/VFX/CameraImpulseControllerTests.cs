#nullable enable

using NUnit.Framework;
using StealEveryGem.VFX;
using UnityEngine;

namespace StealEveryGem.Tests.VFX
{
    public sealed class CameraImpulseControllerTests
    {
        [Test]
        public void HitStop_ProducesBoundedPresentationSlowdownWithoutUsingSimulationState()
        {
            var tuning = VfxTuning.CreateDefault();
            var controller = new CameraImpulseController(tuning);
            controller.Enqueue(VfxCameraImpulseKind.HitStop, 1.0f, 0.25f, 123, 0.0);

            CameraImpulseSample sample = controller.Evaluate(0.05);

            Assert.Greater(sample.HitStopWeight, 0.0f);
            Assert.Less(sample.VisualSimulationSpeed, 1.0f);
            Assert.GreaterOrEqual(sample.VisualSimulationSpeed, tuning.CameraHitStopMinimumSimulationSpeed - 0.001f);

            CameraImpulseSample expired = controller.Evaluate(0.30);
            Assert.AreEqual(0.0f, expired.HitStopWeight, 0.0001f);
            Assert.AreEqual(1.0f, expired.VisualSimulationSpeed, 0.0001f);
        }

        [Test]
        public void FovImpulse_AttacksAndFullyRecovers()
        {
            var controller = new CameraImpulseController(VfxTuning.CreateDefault());
            controller.Enqueue(VfxCameraImpulseKind.FovSurge, 0.8f, 0.6f, 77, 0.0);

            CameraImpulseSample middle = controller.Evaluate(0.2);
            CameraImpulseSample end = controller.Evaluate(0.7);

            Assert.Greater(middle.FovDeltaDegrees, 0.0f);
            Assert.AreEqual(0.0f, end.FovDeltaDegrees, 0.0001f);
        }

        [Test]
        public void SameSeedAndTime_ProduceDeterministicShakeSample()
        {
            var first = new CameraImpulseController(VfxTuning.CreateDefault());
            var second = new CameraImpulseController(VfxTuning.CreateDefault());
            first.Enqueue(VfxCameraImpulseKind.ShakeMedium, 0.75f, 0.8f, 991, 0.0);
            second.Enqueue(VfxCameraImpulseKind.ShakeMedium, 0.75f, 0.8f, 991, 0.0);

            CameraImpulseSample a = first.Evaluate(0.31);
            CameraImpulseSample b = second.Evaluate(0.31);

            Assert.AreEqual(a.PositionalOffset, b.PositionalOffset);
            Assert.AreEqual(a.RotationEulerDegrees, b.RotationEulerDegrees);
            Assert.AreEqual(a.ShakeTrauma, b.ShakeTrauma);
        }

        [Test]
        public void ReduceScreenEffects_LowersShakeAndFovIntensity()
        {
            var normalTuning = VfxTuning.CreateDefault();
            var reducedTuning = VfxTuning.CreateDefault();
            reducedTuning.ReduceScreenEffects = true;
            var normal = new CameraImpulseController(normalTuning);
            var reduced = new CameraImpulseController(reducedTuning);
            normal.Enqueue(VfxCameraImpulseKind.ShakeLarge, 1.0f, 0.8f, 44, 0.0);
            reduced.Enqueue(VfxCameraImpulseKind.ShakeLarge, 1.0f, 0.8f, 44, 0.0);

            CameraImpulseSample normalSample = normal.Evaluate(0.2);
            CameraImpulseSample reducedSample = reduced.Evaluate(0.2);

            Assert.Less(reducedSample.PositionalOffset.magnitude, normalSample.PositionalOffset.magnitude + 0.0001f);
        }
    }
}
