using System.Linq;
using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class GemCatalogTests
    {
        [Test]
        public void DefinesFifteenGemsInContiguousProgressionOrder()
        {
            Assert.AreEqual(15, GemCatalog.All.Count);
            for (int i = 0; i < GemCatalog.All.Count; i++)
            {
                Assert.AreEqual((GemType)i, GemCatalog.All[i].GemType);
                Assert.AreEqual(i, GemCatalog.GetIndex(GemCatalog.All[i].GemType));
            }
        }

        [Test]
        public void DefinesFiveLayersPerChamber()
        {
            Assert.AreEqual(5, GemCatalog.All.Count(gem => gem.Chamber == VaultChamber.Vault));
            Assert.AreEqual(5, GemCatalog.All.Count(gem => gem.Chamber == VaultChamber.Strongroom));
            Assert.AreEqual(5, GemCatalog.All.Count(gem => gem.Chamber == VaultChamber.Hoard));

            foreach (VaultChamber chamber in System.Enum.GetValues(typeof(VaultChamber)))
            {
                var layerIndexes = GemCatalog.All
                    .Where(gem => gem.Chamber == chamber)
                    .Select(gem => gem.LayerIndex)
                    .OrderBy(index => index)
                    .ToArray();
                CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, layerIndexes);
            }
        }

        [Test]
        public void UsesReferenceAnchoredAndEscalatingUnitValues()
        {
            Assert.AreEqual(Money.FromWholeDollars(10L), GemCatalog.Get(GemType.Sapphire).BaseUnitValue);
            Assert.AreEqual(Money.FromWholeDollars(100L), GemCatalog.Get(GemType.Ruby).BaseUnitValue);
            Assert.AreEqual(Money.FromWholeDollars(160L), GemCatalog.Get(GemType.Diamond).BaseUnitValue);
            Assert.AreEqual(Money.FromWholeDollars(250L), GemCatalog.Get(GemType.Topaz).BaseUnitValue);
            Assert.AreEqual(Money.FromWholeDollars(1600L), GemCatalog.Get(GemType.Alexandrite).BaseUnitValue);
            Assert.AreEqual(Money.FromWholeDollars(2500L), GemCatalog.Get(GemType.Peridot).BaseUnitValue);
            Assert.AreEqual(Money.FromWholeDollars(16000L), GemCatalog.Get(GemType.RedDiamond).BaseUnitValue);

            for (int i = 1; i < GemCatalog.All.Count; i++)
            {
                Assert.Greater(
                    GemCatalog.All[i].BaseUnitValue.Cents,
                    GemCatalog.All[i - 1].BaseUnitValue.Cents,
                    "Gem unit values should escalate across the full progression.");
            }
        }
    }
}
