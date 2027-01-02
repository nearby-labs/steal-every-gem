#nullable enable

using NUnit.Framework;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Services;

namespace StealEveryGem.Tests.Progression
{
    public sealed class FacetProgressionTrackerTests
    {
        [Test]
        public void PassiveCarats_FirstCaratArrivesAfterHundredRecoveredGems()
        {
            var tracker = new FacetProgressionTracker(ProgressionFacetContent.CreateDefault(), null);
            CaratAccrualResult almost = tracker.AccruePassiveCarats(99L, 0.0);
            Assert.AreEqual(0L, almost.CaratMilliUnitsAwarded);
            CaratAccrualResult result = tracker.AccruePassiveCarats(1L, 0.0);

            Assert.AreEqual(1000L, result.CaratMilliUnitsAwarded);
            Assert.AreEqual(1000L, tracker.SpendableCaratMilliUnits);
            Assert.AreEqual(2L, tracker.NextCaratIndex);
            Assert.AreEqual(135000L, tracker.CaratTargetMilliUnits);
        }

        [Test]
        public void FirstFacet_CanBeCutWithFirstCaratAndConsumesIt()
        {
            var tracker = new FacetProgressionTracker(ProgressionFacetContent.CreateDefault(), null);
            tracker.AccruePassiveCarats(100L, 0.0);

            FacetCutEvaluation evaluation = tracker.EvaluateCut("facet.hands.palm_training.01");
            Assert.AreEqual(FacetCutStatus.Cuttable, evaluation.Status);
            Assert.IsTrue(tracker.TryCutFacet("facet.hands.palm_training.01", out FacetCutOutcome outcome, out evaluation));
            Assert.AreEqual("direct.grab_count_flat", outcome.Definition.Effect.Key);
            Assert.AreEqual(0L, tracker.SpendableCaratMilliUnits);
            Assert.AreEqual(FacetCutStatus.AlreadyCut, tracker.EvaluateCut("facet.hands.palm_training.01").Status);
        }

        [Test]
        public void LockedSystemsAndBoards_BlockCutsWithExplicitReasons()
        {
            var tracker = new FacetProgressionTracker(ProgressionFacetContent.CreateDefault(), null);
            tracker.AccruePassiveCarats(100L, 0.0);

            Assert.AreEqual(FacetCutStatus.SystemLocked, tracker.EvaluateCut("facet.bucket.deep_lip.01").Status);
            Assert.AreEqual(FacetCutStatus.BoardLocked, tracker.EvaluateCut("facet.launcher.dense_payload.01").Status);

            tracker.NotifySystemUnlocked("tool.bucket", "test");
            Assert.AreEqual(FacetCutStatus.Cuttable, tracker.EvaluateCut("facet.bucket.deep_lip.01").Status);
        }

        [Test]
        public void SaveRestore_PreservesCutsCaratsAndUnlocks()
        {
            var tracker = new FacetProgressionTracker(ProgressionFacetContent.CreateDefault(), null);
            tracker.AccruePassiveCarats(100L, 0.0);
            Assert.IsTrue(tracker.TryCutFacet("facet.hands.palm_training.01", out _, out _));
            tracker.NotifySystemUnlocked("tool.bucket", "test");
            var save = tracker.CaptureSaveState();

            var restored = new FacetProgressionTracker(ProgressionFacetContent.CreateDefault(), null);
            restored.RestoreSaveState(save);

            Assert.IsTrue(restored.IsFacetCut("facet.hands.palm_training.01"));
            Assert.IsTrue(restored.IsSystemUnlocked("tool.bucket"));
            Assert.AreEqual(tracker.SpendableCaratMilliUnits, restored.SpendableCaratMilliUnits);
            Assert.AreEqual(tracker.NextCaratIndex, restored.NextCaratIndex);
        }
    }
}
