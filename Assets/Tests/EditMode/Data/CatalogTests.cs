#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Tests.Data
{
    public sealed class CatalogTests
    {
        [Test]
        public void DefaultCatalogs_ValidateWithoutErrors()
        {
            GameCatalogSet catalogs = GameCatalogSet.CreateDefault();
            try
            {
                var errors = new List<string>();
                Assert.IsTrue(catalogs.Validate(errors), string.Join("\n", errors));
                Assert.AreEqual(15, catalogs.Gems.Gems.Count);
                Assert.AreEqual(9, catalogs.Tools.Tools.Count);
                Assert.AreEqual(3, catalogs.VaultComplex.Chambers.Count);
            }
            finally
            {
                Destroy(catalogs);
            }
        }

        [Test]
        public void GemCatalog_HasVerifiedGemOrderAndValueAnchors()
        {
            GemCatalog gems = GemCatalog.CreateDefault();
            try
            {
                Assert.AreEqual(GemId.Sapphire, GemCatalog.GetCanonicalGemId(0));
                Assert.AreEqual(GemId.Diamond, GemCatalog.GetCanonicalGemId(4));
                Assert.AreEqual(GemId.Topaz, GemCatalog.GetCanonicalGemId(5));
                Assert.AreEqual(GemId.Alexandrite, GemCatalog.GetCanonicalGemId(9));
                Assert.AreEqual(GemId.Peridot, GemCatalog.GetCanonicalGemId(10));
                Assert.AreEqual(GemId.RedDiamond, GemCatalog.GetCanonicalGemId(14));

                AssertValue(gems, GemId.Sapphire, 1000);
                AssertValue(gems, GemId.Emerald, 1900);
                AssertValue(gems, GemId.Amethyst, 3300);
                AssertValue(gems, GemId.Diamond, 9000);
                AssertValue(gems, GemId.Alexandrite, 126000);
                AssertValue(gems, GemId.RedDiamond, 2772000);
            }
            finally
            {
                Object.DestroyImmediate(gems);
            }
        }

        [Test]
        public void ToolCatalog_HasVerifiedEscalationOrderAndPriceAnchors()
        {
            ToolCatalog tools = ToolCatalog.CreateDefault();
            try
            {
                ToolId[] expected =
                {
                    ToolId.BareHands, ToolId.Bucket, ToolId.Suitcase, ToolId.GemVac, ToolId.BackpackVac,
                    ToolId.CargoNet, ToolId.NetLauncher, ToolId.TubeLance, ToolId.LaserPointer
                };

                for (int i = 0; i < expected.Length; i++)
                {
                    Assert.AreEqual(expected[i], tools.Tools[i].Id);
                    Assert.AreEqual(i, tools.Tools[i].Tier);
                }

                AssertPrice(tools, ToolId.Bucket, 420000);
                AssertPrice(tools, ToolId.Suitcase, 1900000);
                AssertPrice(tools, ToolId.GemVac, 19000000);
                AssertPrice(tools, ToolId.BackpackVac, 100000000);
                AssertPrice(tools, ToolId.CargoNet, 700000000);
                AssertPrice(tools, ToolId.NetLauncher, 16000000000L);
                AssertPrice(tools, ToolId.TubeLance, 68000000000L);
                AssertPrice(tools, ToolId.LaserPointer, 190000000000L);
            }
            finally
            {
                Object.DestroyImmediate(tools);
            }
        }

        [Test]
        public void VaultComplex_HasExactTotalsAndRecommendedLayerShares()
        {
            VaultComplexDefinition vault = VaultComplexDefinition.CreateDefault();
            try
            {
                long[] expectedShares = { 30L, 25L, 20L, 15L, 10L };
                AssertTotal(vault, ChamberId.Vault, 1000000L, expectedShares);
                AssertTotal(vault, ChamberId.Strongroom, 10000000L, expectedShares);
                AssertTotal(vault, ChamberId.Hoard, 100000000L, expectedShares);
                Assert.AreEqual(111000000L, 1000000L + 10000000L + 100000000L);
                Assert.AreEqual(30, vault.StartingBagCapacity);
                Assert.AreEqual(44, vault.LootBagUpgradeCount);
                Assert.AreEqual(16, vault.IntakeBellCount);
                Assert.AreEqual(64, vault.FloorChuteCount);
                Assert.AreEqual(3, vault.FacetBoardCount);
                Assert.AreEqual(20, vault.TotalFacetStoneCount);
                Assert.AreEqual(10, vault.FacetStonesByBoard[0]);
                Assert.AreEqual(6, vault.FacetStonesByBoard[1]);
                Assert.AreEqual(4, vault.FacetStonesByBoard[2]);
                Assert.AreEqual(416, vault.FacetCutTargetCount);
            }
            finally
            {
                Object.DestroyImmediate(vault);
            }
        }

        private static void AssertValue(GemCatalog catalog, GemId id, long cents)
        {
            GemDefinition gem;
            Assert.IsTrue(catalog.TryGet(id, out gem), id + " missing");
            Assert.AreEqual(cents, gem.BaseFenceValueCents, id + " base value");
        }

        private static void AssertPrice(ToolCatalog catalog, ToolId id, long cents)
        {
            ToolDefinition tool;
            Assert.IsTrue(catalog.TryGet(id, out tool), id + " missing");
            Assert.AreEqual(cents, tool.UnlockCostCents, id + " price");
        }

        private static void AssertTotal(VaultComplexDefinition vault, ChamberId id, long total, long[] shares)
        {
            ChamberDefinition chamber;
            Assert.IsTrue(vault.TryGetChamber(id, out chamber), id + " missing");
            Assert.AreEqual(total, chamber.TotalGemCount);
            long sum = 0L;
            for (int i = 0; i < 5; i++)
            {
                long expected = total * shares[i] / 100L;
                Assert.AreEqual(expected, chamber.Layers[i].GemCount, id + " layer " + i);
                sum += chamber.Layers[i].GemCount;
            }

            Assert.AreEqual(total, sum);
        }

        private static void Destroy(GameCatalogSet catalogs)
        {
            Object.DestroyImmediate(catalogs.Gems);
            Object.DestroyImmediate(catalogs.Tools);
            Object.DestroyImmediate(catalogs.VaultComplex);
        }
    }
}
