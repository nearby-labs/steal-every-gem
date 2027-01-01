using System;
using NUnit.Framework;
using StealEveryGem.World.SpikeVault;
using UnityEngine;

namespace StealEveryGem.Tests.SpikeVault
{
    public sealed class VaultPitGeometryTests
    {
        [Test]
        public void EllipticalRadiusMatchesSemiAxesAtCardinalAngles()
        {
            const float semiWidth = 8.6f;
            const float semiDepth = 5.4f;

            Assert.That(
                VaultPitGeometry.EvaluatePlanRadius(0f, semiWidth, semiDepth, VaultPitPlan.Elliptical),
                Is.EqualTo(semiWidth).Within(0.0001f));
            Assert.That(
                VaultPitGeometry.EvaluatePlanRadius(Mathf.PI * 0.5f, semiWidth, semiDepth, VaultPitPlan.Elliptical),
                Is.EqualTo(semiDepth).Within(0.0001f));
            Assert.That(
                VaultPitGeometry.EvaluatePlanRadius(Mathf.PI, semiWidth, semiDepth, VaultPitPlan.Elliptical),
                Is.EqualTo(semiWidth).Within(0.0001f));
        }

        [Test]
        public void CircularEllipseHasConstantRadius()
        {
            for (int i = 0; i < 32; i++)
            {
                float theta = i / 32f * Mathf.PI * 2f;
                Assert.That(
                    VaultPitGeometry.EvaluatePlanRadius(theta, 7f, 7f, VaultPitPlan.Elliptical),
                    Is.EqualTo(7f).Within(0.0001f),
                    "theta " + theta);
            }
        }

        [Test]
        public void RectilinearPlanExtendsFartherIntoDiagonalThanEllipse()
        {
            float theta = Mathf.PI * 0.25f;
            float elliptical = VaultPitGeometry.EvaluatePlanRadius(theta, 8f, 5f, VaultPitPlan.Elliptical);
            float rectilinear = VaultPitGeometry.EvaluatePlanRadius(theta, 8f, 5f, VaultPitPlan.Rectilinear);

            Assert.That(rectilinear, Is.GreaterThan(elliptical));
            Assert.That(rectilinear, Is.LessThan(8f));
        }

        [Test]
        public void RectangleRadiusReachesAxesAndDiagonalsCorrectly()
        {
            Assert.That(
                VaultPitGeometry.EvaluateRectangleRadius(0f, 15f, 12f),
                Is.EqualTo(15f).Within(0.0001f));
            Assert.That(
                VaultPitGeometry.EvaluateRectangleRadius(Mathf.PI * 0.5f, 15f, 12f),
                Is.EqualTo(12f).Within(0.0001f));

            float diagonal = VaultPitGeometry.EvaluateRectangleRadius(Mathf.PI * 0.25f, 15f, 12f);
            Assert.That(diagonal, Is.EqualTo(12f / Mathf.Sin(Mathf.PI * 0.25f)).Within(0.0001f));
        }

        [Test]
        public void ContainsPlanPositionClassifiesInsideBoundaryAndOutside()
        {
            Assert.That(VaultPitGeometry.ContainsPlanPosition(0f, 0f, 8f, 5f, VaultPitPlan.Elliptical), Is.True);
            Assert.That(VaultPitGeometry.ContainsPlanPosition(8f, 0f, 8f, 5f, VaultPitPlan.Elliptical), Is.True);
            Assert.That(VaultPitGeometry.ContainsPlanPosition(8.1f, 0f, 8f, 5f, VaultPitPlan.Elliptical), Is.False);
            Assert.That(VaultPitGeometry.ContainsPlanPosition(8.1f, 0f, 8f, 5f, VaultPitPlan.Elliptical, 1.1f), Is.True);
        }

        [Test]
        public void EvaluatePlanPositionIsDeterministic()
        {
            Vector3 first = VaultPitGeometry.EvaluatePlanPosition(1.234f, 8f, 5f, VaultPitPlan.Elliptical, 2f, 0.4f);
            Vector3 second = VaultPitGeometry.EvaluatePlanPosition(1.234f, 8f, 5f, VaultPitPlan.Elliptical, 2f, 0.4f);

            Assert.That(first, Is.EqualTo(second));
            Assert.That(first.y, Is.EqualTo(2f).Within(0.0001f));
        }

        [Test]
        public void InvalidSemiAxesThrow()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                VaultPitGeometry.EvaluatePlanRadius(0f, 0f, 5f, VaultPitPlan.Elliptical));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                VaultPitGeometry.ContainsPlanPosition(0f, 0f, 8f, -1f, VaultPitPlan.Elliptical));
        }
    }
}
