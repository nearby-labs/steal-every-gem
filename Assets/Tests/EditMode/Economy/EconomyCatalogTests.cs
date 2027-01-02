#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Economy;

namespace StealEveryGem.Tests.Economy
{
    public sealed class EconomyCatalogTests : EconomyTestFixture
    {
        [Test]
        public void DefaultEconomyCatalog_PassesStaticValidation()
        {
            var errors = new List<string>();
            Assert.IsTrue(EconomyValidationUtility.ValidateEconomyCatalog(EconomyCatalog, Catalogs, errors), string.Join("\n", errors));
            Assert.AreEqual(119, EconomyCatalog.Offers.Count);
            Assert.AreEqual(44, EconomyCatalog.BagUpgrades.Count);
        }

        [Test]
        public void Catalog_PreservesVerifiedPriceAndCountAnchors()
        {
            AssertCost("shop.tool.bucket", 420000L);
            AssertCost("shop.tool.net-launcher", 16000000000L);
            AssertCost("shop.tool.tube-lance", 68000000000L);
            AssertCost("shop.tool.laser-pointer", 190000000000L);
            AssertCost("shop.machine.drone.1", 130000000L);
            AssertCost("shop.machine.drone.2", 400000000L);
            AssertCost("shop.machine.drone.5", 8800000000L);
            AssertCost("shop.machine.drone.6", 20000000000L);
            AssertCost("shop.machine.intake-bell.01", 960000000L);
            AssertCost("shop.machine.intake-bell.10", 7400000000L);
            AssertCost("shop.machine.chute-row.1", 680000000000L);
            AssertCost("shop.machine.chute-row.8", 6800000000000L);
            AssertCost("shop.machine.bag-tube", 830000000000L);
            AssertCost("shop.machine.swarm.2", 1500000000000L);
            AssertCost("shop.repair.floor-fence.1", 2200000L);
            AssertCost("shop.repair.floor-fence.2", 32000000L);
            AssertCost("shop.repair.floor-fence.4", 250000000L);
            AssertCost("shop.repair.cargo-lift", 12000000L);
        }

        [Test]
        public void Catalog_EnforcesSequentialMachineAndBagRows()
        {
            AssertPrerequisite("shop.bag.02.belt-pouch", "shop.bag.01.pouch");
            AssertPrerequisite("shop.machine.phantom.2", "shop.machine.phantom.1");
            AssertPrerequisite("shop.machine.drone.6", "shop.machine.drone.5");
            AssertPrerequisite("shop.machine.tube-port.2", "shop.machine.tube-port.1");
            AssertPrerequisite("shop.machine.intake-bell.10", "shop.machine.intake-bell.09");
            AssertPrerequisite("shop.machine.chute-row.8", "shop.machine.chute-row.7");
            AssertPrerequisite("shop.machine.bag-tube", "shop.machine.tube-port.1");
            AssertPrerequisite("shop.machine.swarm.2", "shop.tool.laser-pointer");
        }

        [Test]
        public void Catalog_BagLadderAndGrossVaultValueRemainAuditable()
        {
            Assert.AreEqual(30L, Catalogs.VaultComplex.StartingBagCapacity);
            Assert.AreEqual(80L, EconomyCatalog.BagUpgrades[0].Capacity);
            Assert.AreEqual(6220000L, EconomyCatalog.BagUpgrades[43].Capacity);
            Assert.AreEqual(11200000000000L, EconomyCatalog.BagUpgrades[43].CostCents);
            Assert.AreEqual(82025925000000L, EconomyValidationUtility.CalculateGrossSaleValueCents(Catalogs.Gems, Catalogs.VaultComplex));
        }

        [Test]
        public void Catalog_SwarmUpgradeLevelsMapToExactDroneCounts()
        {
            Assert.AreEqual(32, EconomyValidationUtility.GetSwarmDroneCountForUpgradeLevel(0));
            Assert.AreEqual(64, EconomyValidationUtility.GetSwarmDroneCountForUpgradeLevel(1));
            Assert.AreEqual(128, EconomyValidationUtility.GetSwarmDroneCountForUpgradeLevel(2));
            Assert.AreEqual(256, EconomyValidationUtility.GetSwarmDroneCountForUpgradeLevel(3));
        }

        private void AssertCost(string offerId, long cents)
        {
            EconomyOfferDefinition offer;
            Assert.IsTrue(EconomyCatalog.TryGetOffer(offerId, out offer), offerId + " missing");
            Assert.AreEqual(cents, offer.CostCents, offerId + " cost");
        }

        private void AssertPrerequisite(string offerId, string prerequisite)
        {
            EconomyOfferDefinition offer;
            Assert.IsTrue(EconomyCatalog.TryGetOffer(offerId, out offer), offerId + " missing");
            Assert.AreEqual(prerequisite, offer.PrerequisiteOfferId, offerId + " prerequisite");
        }
    }
}
