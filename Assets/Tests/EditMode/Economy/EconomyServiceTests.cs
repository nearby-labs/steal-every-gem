#nullable enable

using System;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Economy;

namespace StealEveryGem.Tests.Economy
{
    public sealed class EconomyServiceTests : EconomyTestFixture
    {
        [Test]
        public void FenceBag_WithdrawsCanonicalCompositionAndDepositsIntegerSale()
        {
            int fencedEvents = 0;
            Events.Subscribe<GemsFencedEvent>(_ => fencedEvents++);
            Economy.EnsurePlayer(0);
            IInventoryBag bag = GetBag(0);
            bag.Add(new GemStack(GemId.Emerald, 3L), BagChangeReason.ExcavationDeposit);
            bag.Add(new GemStack(GemId.Sapphire, 2L), BagChangeReason.ExcavationDeposit);

            SaleResult result = Economy.FenceBag(0);

            Assert.IsTrue(result.Completed, result.FailureReason);
            Assert.AreEqual(7700L, result.Quote.TotalCents);
            Assert.AreEqual(5L, result.Quote.TotalGemCount);
            Assert.AreEqual(2, result.Quote.Lines.Count);
            Assert.AreEqual(GemId.Sapphire, result.Quote.Lines[0].Gems.Gem);
            Assert.AreEqual(2000L, result.Quote.Lines[0].SubtotalCents);
            Assert.AreEqual(GemId.Emerald, result.Quote.Lines[1].Gems.Gem);
            Assert.AreEqual(5700L, result.Quote.Lines[1].SubtotalCents);
            Assert.AreEqual(7700L, Wallet.GetBalance(CurrencyKind.Dollars));
            Assert.AreEqual(0L, bag.UsedCapacity);
            Assert.AreEqual(1, fencedEvents);
        }

        [Test]
        public void FenceGems_RejectsMissingCompositionWithoutMutatingBagOrWallet()
        {
            Economy.EnsurePlayer(0);
            IInventoryBag bag = GetBag(0);
            bag.Add(new GemStack(GemId.Sapphire, 5L), BagChangeReason.ExcavationDeposit);

            SaleResult result = Economy.FenceGems(0, new[]
            {
                new GemStack(GemId.Sapphire, 3L),
                new GemStack(GemId.Emerald, 1L)
            });

            Assert.IsFalse(result.Completed);
            StringAssert.Contains("does not contain", result.FailureReason);
            Assert.AreEqual(5L, bag.UsedCapacity);
            Assert.AreEqual(1, bag.Contents.Count);
            Assert.AreEqual(0L, Wallet.GetBalance(CurrencyKind.Dollars));
        }

        [Test]
        public void FenceGems_WithdrawsRequestedPartialCompositionExactly()
        {
            Economy.EnsurePlayer(0);
            IInventoryBag bag = GetBag(0);
            bag.Add(new GemStack(GemId.Sapphire, 5L), BagChangeReason.ExcavationDeposit);
            bag.Add(new GemStack(GemId.Emerald, 4L), BagChangeReason.ExcavationDeposit);

            SaleResult result = Economy.FenceGems(0, new[] { new GemStack(GemId.Sapphire, 3L) });

            Assert.IsTrue(result.Completed, result.FailureReason);
            Assert.AreEqual(3000L, result.Quote.TotalCents);
            Assert.AreEqual(6L, bag.UsedCapacity);
            Assert.AreEqual(2L, CountOf(bag, GemId.Sapphire));
            Assert.AreEqual(4L, CountOf(bag, GemId.Emerald));
        }

        [Test]
        public void GemPriceModifiers_AreAdditiveCappedAndIntegerRounded()
        {
            Assert.AreEqual(1000L, Economy.GetCurrentUnitPriceCents(GemId.Sapphire));
            Assert.IsTrue(Economy.TryAddGemValueFacet(GemId.Sapphire));
            Assert.IsTrue(Economy.TryAddGemValueFacet(GemId.Sapphire));
            Assert.IsTrue(Economy.TryAddGemValueFacet(GemId.Sapphire));
            Assert.IsFalse(Economy.TryAddGemValueFacet(GemId.Sapphire));
            Assert.AreEqual(3, Economy.GetGemValueFacetLevel(GemId.Sapphire));
            Assert.AreEqual(1450L, Economy.GetCurrentUnitPriceCents(GemId.Sapphire));

            Economy.AddGlobalSaleBonusBasisPoints(1500);
            Assert.AreEqual(1600L, Economy.GetCurrentUnitPriceCents(GemId.Sapphire));
            Economy.AddGlobalSaleBonusBasisPoints(1000);
            Assert.AreEqual(2000, Economy.GlobalSaleBonusBasisPoints);
            Assert.AreEqual(1650L, Economy.GetCurrentUnitPriceCents(GemId.Sapphire));
            Assert.AreEqual(3960L, Economy.GetCurrentUnitPriceCents(GemId.Amethyst));
        }

        [Test]
        public void BagPurchases_AreSequentialPerPlayerAndPreserveContents()
        {
            DepositDollars(10000000L);
            Economy.EnsurePlayer(0);
            IInventoryBag bag = GetBag(0);
            bag.Add(new GemStack(GemId.Sapphire, 20L), BagChangeReason.ExcavationDeposit);

            PurchaseResult skippedTier = Economy.TryPurchase("shop.bag.02.belt-pouch", 0);
            Assert.IsFalse(skippedTier.Completed);
            StringAssert.Contains("Requires", skippedTier.FailureReason);

            PurchaseResult first = Economy.TryPurchase("shop.bag.01.pouch", 0);
            Assert.IsTrue(first.Completed, first.FailureReason);
            Assert.AreEqual(150000L, first.PaidCents);
            Assert.AreEqual(1, Economy.GetHighestOwnedBagTier(0));
            Assert.AreEqual(80L, bag.Capacity);
            Assert.AreEqual(20L, bag.UsedCapacity);

            PurchaseResult duplicate = Economy.TryPurchase("shop.bag.01.pouch", 0);
            Assert.IsFalse(duplicate.Completed);
            StringAssert.Contains("Already purchased", duplicate.FailureReason);

            PurchaseResult second = Economy.TryPurchase("shop.bag.02.belt-pouch", 0);
            Assert.IsTrue(second.Completed, second.FailureReason);
            Assert.AreEqual(600000L, second.PaidCents);
            Assert.AreEqual(150L, bag.Capacity);
            Assert.AreEqual(20L, bag.UsedCapacity);
        }

        [Test]
        public void ToolPurchases_UnlockPersonalCopiesAndApplySquadCopyDiscount()
        {
            DepositDollars(1000000L);

            PurchaseResult first = Economy.TryPurchase("shop.tool.bucket", 0);
            Assert.IsTrue(first.Completed, first.FailureReason);
            Assert.AreEqual(420000L, first.PaidCents);
            Assert.IsTrue(Economy.IsToolUnlocked(0, ToolId.Bucket));
            Assert.IsFalse(Economy.IsToolUnlocked(1, ToolId.Bucket));

            EconomyOfferState secondState;
            Assert.IsTrue(Economy.TryGetOfferState("shop.tool.bucket", 1, out secondState));
            Assert.AreEqual(147000L, secondState.CurrentCostCents);
            Assert.IsTrue(secondState.CanPurchase, secondState.UnavailableReason);

            PurchaseResult second = Economy.TryPurchase("shop.tool.bucket", 1);
            Assert.IsTrue(second.Completed, second.FailureReason);
            Assert.AreEqual(147000L, second.PaidCents);
            Assert.IsTrue(Economy.IsToolUnlocked(1, ToolId.Bucket));
            Assert.AreEqual(433000L, Wallet.GetBalance(CurrencyKind.Dollars));
        }

        [Test]
        public void MachinePurchases_EnforceSequenceAndExposeEntitlementsAndUpgradeLevels()
        {
            PurchaseResult skippedDrone = Economy.TryPurchase("shop.machine.drone.2", 0);
            Assert.IsFalse(skippedDrone.Completed);
            StringAssert.Contains("Requires", skippedDrone.FailureReason);

            PurchaseResult port = Economy.TryPurchase("shop.machine.tube-port.1", 0);
            Assert.IsTrue(port.Completed, port.FailureReason);
            Assert.AreEqual(0L, port.PaidCents);
            Assert.IsTrue(Economy.IsMachineEntitled(new MachineInstanceId(MachineKind.TubePort, ChamberId.Strongroom, 0)));

            DepositDollars(1000000000L);
            PurchaseResult skippedUpgrade = Economy.TryPurchase("shop.upgrade.drone-payload.1", 0);
            Assert.IsFalse(skippedUpgrade.Completed);
            StringAssert.Contains("Requires", skippedUpgrade.FailureReason);

            PurchaseResult drone = Economy.TryPurchase("shop.machine.drone.1", 0);
            Assert.IsTrue(drone.Completed, drone.FailureReason);
            Assert.IsTrue(Economy.IsMachineEntitled(new MachineInstanceId(MachineKind.TransportDrone, ChamberId.None, 0)));

            PurchaseResult payload = Economy.TryPurchase("shop.upgrade.drone-payload.1", 0);
            Assert.IsTrue(payload.Completed, payload.FailureReason);
            Assert.AreEqual(1, Economy.GetMachineUpgradeLevel("upgrade.drone.payload"));

            PurchaseResult repeated = Economy.TryPurchase("shop.upgrade.drone-payload.1", 0);
            Assert.IsFalse(repeated.Completed);
            StringAssert.Contains("Already purchased", repeated.FailureReason);
        }

        [Test]
        public void SharedMachinePrerequisite_CanBeSatisfiedByAnotherPlayersTool()
        {
            DepositDollars(2000000000000L);
            PurchaseResult laser = Economy.TryPurchase("shop.tool.laser-pointer", 0);
            Assert.IsTrue(laser.Completed, laser.FailureReason);

            PurchaseResult swarm = Economy.TryPurchase("shop.machine.swarm.2", 1);
            Assert.IsTrue(swarm.Completed, swarm.FailureReason);
            Assert.AreEqual(1, Economy.GetMachineUpgradeLevel("upgrade.swarm.count"));
            Assert.AreEqual(64, EconomyValidationUtility.GetSwarmDroneCountForUpgradeLevel(Economy.GetMachineUpgradeLevel("upgrade.swarm.count")));
        }

        [Test]
        public void TubePortShipping_WithdrawalAndCompletionPreserveBatchThenPayOnceAtCompletion()
        {
            int shippedEvents = 0;
            Events.Subscribe<TubePortBagShippedEvent>(_ => shippedEvents++);
            MachineInstanceId port = new MachineInstanceId(MachineKind.TubePort, ChamberId.Strongroom, 0);
            Economy.EnsurePlayer(0);
            IInventoryBag bag = GetBag(0);
            bag.Add(new GemStack(GemId.Sapphire, 4L), BagChangeReason.ExcavationDeposit);
            bag.Add(new GemStack(GemId.Emerald, 2L), BagChangeReason.ExcavationDeposit);

            SaleResult locked = TubeShipping.ShipBagImmediately(0, port);
            Assert.IsFalse(locked.Completed);
            Assert.AreEqual(6L, bag.UsedCapacity);

            Assert.IsTrue(Economy.TryPurchase("shop.machine.tube-port.1", 0).Completed);
            TubePortWithdrawalResult withdrawal = TubeShipping.WithdrawBagForShipment(0, port);
            Assert.IsTrue(withdrawal.Completed, withdrawal.FailureReason);
            Assert.AreEqual(7800L, withdrawal.Quote.TotalCents);
            Assert.AreEqual(6L, withdrawal.Quote.TotalGemCount);
            Assert.AreEqual(0L, bag.UsedCapacity);
            Assert.AreEqual(0L, Wallet.GetBalance(CurrencyKind.Dollars));

            SaleResult completion = TubeShipping.CompleteShipment(0, port, withdrawal.Contents);
            Assert.IsTrue(completion.Completed, completion.FailureReason);
            Assert.AreEqual(7800L, completion.Quote.TotalCents);
            Assert.AreEqual(7800L, Wallet.GetBalance(CurrencyKind.Dollars));
            Assert.AreEqual(1, shippedEvents);
        }

        [Test]
        public void AutomaticBagTube_RequiresFeatureAndFullBagThenShipsComposition()
        {
            MachineInstanceId port = new MachineInstanceId(MachineKind.TubePort, ChamberId.Strongroom, 0);
            Economy.EnsurePlayer(0);
            IInventoryBag bag = GetBag(0);
            bag.Add(new GemStack(GemId.Sapphire, 29L), BagChangeReason.ExcavationDeposit);
            Assert.IsTrue(Economy.TryPurchase("shop.machine.tube-port.1", 0).Completed);

            SaleResult featureLocked = TubeShipping.ShipFullBagAutomatically(0, port);
            Assert.IsFalse(featureLocked.Completed);
            StringAssert.Contains("Bag Tube automation is locked", featureLocked.FailureReason);

            DepositDollars(1000000000000L);
            PurchaseResult bagTube = Economy.TryPurchase("shop.machine.bag-tube", 0);
            Assert.IsTrue(bagTube.Completed, bagTube.FailureReason);

            SaleResult notFull = TubeShipping.ShipFullBagAutomatically(0, port);
            Assert.IsFalse(notFull.Completed);
            StringAssert.Contains("requires a full bag", notFull.FailureReason);
            Assert.AreEqual(29L, bag.UsedCapacity);

            bag.Add(new GemStack(GemId.Sapphire, 1L), BagChangeReason.ExcavationDeposit);
            SaleResult shipped = TubeShipping.ShipFullBagAutomatically(0, port);
            Assert.IsTrue(shipped.Completed, shipped.FailureReason);
            Assert.AreEqual(30000L, shipped.Quote.TotalCents);
            Assert.AreEqual(0L, bag.UsedCapacity);
        }

        [Test]
        public void ShopSaveSection_RoundTripsPurchaseUpgradeAndModifierState()
        {
            var serializer = new UnityJsonSaveSerializer();
            DepositDollars(2000000000L);
            Economy.EnsurePlayer(0);
            Assert.IsTrue(Economy.TryPurchase("shop.bag.01.pouch", 0).Completed);
            Assert.IsTrue(Economy.TryPurchase("shop.tool.bucket", 0).Completed);
            Assert.IsTrue(Economy.TryPurchase("shop.machine.tube-port.1", 0).Completed);
            Assert.IsTrue(Economy.TryPurchase("shop.machine.drone.1", 0).Completed);
            Assert.IsTrue(Economy.TryPurchase("shop.upgrade.drone-payload.1", 0).Completed);
            Assert.IsTrue(Economy.TryAddGemValueFacet(GemId.Sapphire));
            Economy.AddGlobalSaleBonusBasisPoints(1000);
            Economy.AddBagCapacityFlatBonus(0, 20L);
            Economy.AddBagCapacityBonusBasisPoints(0, 1000);

            string json = Economy.CaptureSaveSection(serializer);
            Assert.IsTrue(Economy.TryPurchase("shop.bag.02.belt-pouch", 0).Completed);
            Assert.IsTrue(Economy.TryAddGemValueFacet(GemId.Sapphire));
            int restoreEvents = 0;
            Events.Subscribe<EconomyStateRestoredEvent>(_ => restoreEvents++);

            Economy.RestoreSaveSection(json, 1, serializer);

            Assert.AreEqual(1, Economy.GetHighestOwnedBagTier(0));
            Assert.AreEqual(110L, Economy.GetEffectiveBagCapacity(0));
            Assert.AreEqual(1, Economy.GetGemValueFacetLevel(GemId.Sapphire));
            Assert.AreEqual(1000, Economy.GlobalSaleBonusBasisPoints);
            Assert.AreEqual(1, Economy.GetMachineUpgradeLevel("upgrade.drone.payload"));
            Assert.IsTrue(Economy.IsToolUnlocked(0, ToolId.Bucket));
            Assert.IsTrue(Economy.IsMachineEntitled(new MachineInstanceId(MachineKind.TubePort, ChamberId.Strongroom, 0)));
            Assert.AreEqual(1, restoreEvents);
        }

        [Test]
        public void ShopSaveSection_RejectsPurchaseWithoutPrerequisite()
        {
            var serializer = new UnityJsonSaveSerializer();
            string json = serializer.Serialize(new EconomyShopSaveState
            {
                SharedPurchasedOfferIds = new[] { "shop.machine.drone.2" },
                Players = Array.Empty<EconomyPlayerSaveState>(),
                GemPriceModifiers = Array.Empty<GemPriceModifierSaveState>(),
                GlobalSaleBonusBasisPoints = 0
            });

            Assert.Throws<InvalidOperationException>(() => Economy.RestoreSaveSection(json, 1, serializer));
        }

        private IInventoryBag GetBag(int playerIndex)
        {
            IInventoryBag bag;
            Assert.IsTrue(Inventory.TryGetBag(playerIndex, out bag), "Bag missing");
            return bag;
        }

        private static long CountOf(IInventoryBag bag, GemId gem)
        {
            for (int i = 0; i < bag.Contents.Count; i++)
            {
                if (bag.Contents[i].Gem == gem)
                {
                    return bag.Contents[i].Count;
                }
            }

            return 0L;
        }
    }
}
