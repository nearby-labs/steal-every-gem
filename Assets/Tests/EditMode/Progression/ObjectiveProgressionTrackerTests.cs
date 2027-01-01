#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Services;

namespace StealEveryGem.Tests.Progression
{
    public sealed class ObjectiveProgressionTrackerTests
    {
        [Test]
        public void FirstObjective_CompletesAndPromotesNextPrerequisite()
        {
            var tracker = new ObjectiveProgressionTracker(ProgressionObjectiveContent.CreateDefault());
            Assert.IsTrue(tracker.TryGetSnapshot("objective.first_handful", out ObjectiveSnapshot first));
            Assert.AreEqual(ObjectiveStatus.Active, first.Status);

            var deltas = new List<ObjectiveProgressDelta>();
            tracker.ApplyProgress(ObjectiveMeasureKind.ExcavationCount, string.Empty, 1L, false, deltas);

            Assert.IsTrue(tracker.TryGetSnapshot("objective.first_handful", out first));
            Assert.AreEqual(ObjectiveStatus.Completed, first.Status);
            Assert.IsTrue(tracker.TryGetSnapshot("objective.fill_bag", out ObjectiveSnapshot fillBag));
            Assert.AreEqual(ObjectiveStatus.Active, fillBag.Status);
            Assert.IsTrue(deltas.Count >= 2, "Completion and dependent activation should both be reported.");
        }

        [Test]
        public void HiddenObjectives_DoNotAccrueProgressBeforePrerequisites()
        {
            var tracker = new ObjectiveProgressionTracker(ProgressionObjectiveContent.CreateDefault());
            var deltas = new List<ObjectiveProgressDelta>();
            tracker.ApplyProgress(ObjectiveMeasureKind.GeodeCrackedCount, string.Empty, 100L, true, deltas);

            Assert.IsTrue(tracker.TryGetSnapshot("objective.crack_hundred_geodes", out ObjectiveSnapshot snapshot));
            Assert.AreEqual(ObjectiveStatus.Hidden, snapshot.Status);
            Assert.AreEqual(0L, snapshot.Progress);
        }

        [Test]
        public void Restore_PreservesProgressAndReevaluatesVisibility()
        {
            var tracker = new ObjectiveProgressionTracker(ProgressionObjectiveContent.CreateDefault());
            var deltas = new List<ObjectiveProgressDelta>();
            tracker.ApplyProgress(ObjectiveMeasureKind.ExcavationCount, string.Empty, 1L, false, deltas);
            var saved = tracker.CaptureSaveStates();

            var restored = new ObjectiveProgressionTracker(ProgressionObjectiveContent.CreateDefault());
            deltas.Clear();
            restored.RestoreSaveStates(saved, deltas);

            Assert.IsTrue(restored.TryGetSnapshot("objective.first_handful", out ObjectiveSnapshot first));
            Assert.AreEqual(ObjectiveStatus.Completed, first.Status);
            Assert.IsTrue(restored.TryGetSnapshot("objective.fill_bag", out ObjectiveSnapshot fillBag));
            Assert.AreNotEqual(ObjectiveStatus.Hidden, fillBag.Status);
        }
    }
}
