#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Services;

namespace StealEveryGem.Tests.Progression
{
    public sealed class RareGemAndGeodeTests
    {
        [Test]
        public void RareGemSpawnPlan_IsDeterministicAndComplete()
        {
            var first = new RareGemCollectionTracker(ProgressionRareGemContent.CreateDefault(), 123456UL);
            var second = new RareGemCollectionTracker(ProgressionRareGemContent.CreateDefault(), 123456UL);

            Assert.AreEqual(9, first.GetSpawnPlan().Count);
            RareGemDefinition[] definitions = ProgressionRareGemContent.CreateDefault();
            for (int i = 0; i < first.GetSpawnPlan().Count; i++)
            {
                Assert.AreEqual(first.GetSpawnPlan()[i].RareGemId, second.GetSpawnPlan()[i].RareGemId);
                Assert.AreEqual(first.GetSpawnPlan()[i].DeterministicSeed, second.GetSpawnPlan()[i].DeterministicSeed);
                Assert.AreEqual(first.GetSpawnPlan()[i].Depth01, second.GetSpawnPlan()[i].Depth01);
                Assert.AreEqual(definitions[i].HostLayerIndex, first.GetSpawnPlan()[i].HostLayerIndex);
            }
        }

        [Test]
        public void RareCollection_IsIdempotentAndCompletesCase()
        {
            var tracker = new RareGemCollectionTracker(ProgressionRareGemContent.CreateDefault(), 99UL);
            string id = tracker.GetSpawnPlan()[0].RareGemId;
            var coordinate = new GemChunkCoordinate(ChamberId.Vault, 0, 0, 0);

            Assert.IsTrue(tracker.TryCollectRareGem(id, 0, coordinate, out _));
            Assert.IsFalse(tracker.TryCollectRareGem(id, 0, coordinate, out _));
            Assert.AreEqual(1, tracker.CollectedRareGemCount);
            Assert.IsFalse(tracker.IsCaseComplete);
        }

        [Test]
        public void GeodeGeneration_IsDeterministicAndMatchesNaturalCounts()
        {
            var first = new GeodeProgressionTracker(ProgressionGeodeContent.CreateDefault(), 123456UL, 120, 80);
            var second = new GeodeProgressionTracker(ProgressionGeodeContent.CreateDefault(), 123456UL, 120, 80);

            Assert.AreEqual(200, first.GetSpawnDirectives().Count);
            Assert.AreEqual(120, first.GetUncrackedCount(ChamberId.Strongroom));
            Assert.AreEqual(80, first.GetUncrackedCount(ChamberId.Hoard));
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(first.GetSpawnDirectives()[i].GeodeId, second.GetSpawnDirectives()[i].GeodeId);
                Assert.AreEqual(first.GetSpawnDirectives()[i].GeodeType, second.GetSpawnDirectives()[i].GeodeType);
                Assert.AreEqual(first.GetSpawnDirectives()[i].DeterministicSeed, second.GetSpawnDirectives()[i].DeterministicSeed);
            }
        }

        [Test]
        public void GeodeStrikeSequence_RequiresSeamThenCracks()
        {
            var tracker = new GeodeProgressionTracker(ProgressionGeodeContent.CreateDefault(), 123456UL, 1, 0);
            string id = tracker.GetSpawnDirectives()[0].GeodeId;
            var coordinate = new GemChunkCoordinate(ChamberId.Strongroom, 1, 2, 3);

            Assert.IsFalse(tracker.TryStrikeGeode(id, coordinate, 0.0).Accepted);
            Assert.IsTrue(tracker.TryExposeGeode(id, coordinate, out _));
            GeodeStrikeTransition firstStrike = tracker.TryStrikeGeode(id, coordinate, 0.0);
            Assert.IsTrue(firstStrike.Accepted);
            Assert.AreEqual(GeodeInstanceState.SeamStruck, firstStrike.State);
            GeodeStrikeTransition secondStrike = tracker.TryStrikeGeode(id, coordinate, 0.0);
            Assert.IsTrue(secondStrike.BecameCracked);
            Assert.AreEqual(1L, tracker.TotalCracked);
        }
    }
}
