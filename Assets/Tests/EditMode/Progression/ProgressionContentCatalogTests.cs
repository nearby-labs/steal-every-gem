#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;

namespace StealEveryGem.Tests.Progression
{
    public sealed class ProgressionContentCatalogTests
    {
        [Test]
        public void DefaultCatalog_ValidatesAndMatchesCanonicalCounts()
        {
            ProgressionContentCatalog catalog = ProgressionContentCatalog.CreateDefault();
            var errors = new List<string>();

            Assert.IsTrue(catalog.Validate(errors), string.Join("\n", errors));
            Assert.AreEqual(ProgressionContentCatalog.ExpectedAchievementCount, catalog.Achievements.Count);
            Assert.AreEqual(ProgressionContentCatalog.ExpectedFacetStoneCount, catalog.FacetStones.Count);
            Assert.AreEqual(ProgressionContentCatalog.ExpectedRareGemCount, catalog.RareGems.Count);
            Assert.AreEqual(4, catalog.GeodeTypes.Count);

            int vaultStones = 0;
            int strongroomStones = 0;
            int hoardStones = 0;
            int facets = 0;
            for (int i = 0; i < catalog.FacetStones.Count; i++)
            {
                FacetStoneDefinition stone = catalog.FacetStones[i];
                facets += stone.Facets.Length;
                if (stone.BoardChamber == ChamberId.Vault) vaultStones++;
                if (stone.BoardChamber == ChamberId.Strongroom) strongroomStones++;
                if (stone.BoardChamber == ChamberId.Hoard) hoardStones++;
            }

            Assert.AreEqual(10, vaultStones);
            Assert.AreEqual(6, strongroomStones);
            Assert.AreEqual(4, hoardStones);
            Assert.AreEqual(ProgressionContentCatalog.ExpectedFacetCount, facets);
        }

        [Test]
        public void FacetChains_ContributeDeltasNotAbsoluteValues()
        {
            ProgressionContentCatalog catalog = ProgressionContentCatalog.CreateDefault();
            Assert.IsTrue(catalog.TryGetFacet("facet.hands.palm_training.01", out FacetDefinition first));
            Assert.IsTrue(catalog.TryGetFacet("facet.hands.palm_training.02", out FacetDefinition second));
            Assert.AreEqual(1.0, first.Effect.Value, 0.0001, "First additive cut contributes base 3 -> target 4 as +1.");
            Assert.AreEqual(1.0, second.Effect.Value, 0.0001, "Second additive cut contributes target 4 -> target 5 as +1.");
            Assert.AreEqual(first.FacetId, second.PrerequisiteFacetId);
        }

        [Test]
        public void RareGems_AreOriginalNineUniqueCaseEntries()
        {
            ProgressionContentCatalog catalog = ProgressionContentCatalog.CreateDefault();
            var names = new HashSet<string>();
            var cases = new HashSet<int>();
            for (int i = 0; i < catalog.RareGems.Count; i++)
            {
                Assert.IsTrue(names.Add(catalog.RareGems[i].DisplayName));
                Assert.IsTrue(cases.Add(catalog.RareGems[i].DisplayCaseIndex));
                Assert.IsFalse(string.IsNullOrWhiteSpace(catalog.RareGems[i].BonusText));
            }

            Assert.AreEqual(9, cases.Count);
        }
    }
}
