#nullable enable

using System.Linq;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Machines;
using StealEveryGem.Machines.Automation;
using StealEveryGem.Machines.Interaction;

namespace StealEveryGem.Tests.Machines
{
    [TestFixture]
    public sealed class MachineAutomationTests
    {
        [Test]
        public void TopologyContainsAllAutomationMachinesWithExpectedInitialStates()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                Assert.AreEqual(113, harness.Machines.MachineCount);
                Assert.AreEqual(4, harness.Machines.GetStates(MachineKind.TubePort).Count);
                Assert.AreEqual(16, harness.Machines.GetStates(MachineKind.IntakeBell).Count);
                Assert.AreEqual(64, harness.Machines.GetStates(MachineKind.FloorChute).Count);
                Assert.AreEqual(6, harness.Machines.GetStates(MachineKind.TransportDrone).Count);
                Assert.AreEqual(6, harness.Machines.GetStates(MachineKind.Phantom).Count);
                Assert.AreEqual(4, harness.Machines.GetStates(MachineKind.FloorFence).Count);
                Assert.AreEqual(1, harness.Machines.GetStates(MachineKind.CargoLift).Count);
                Assert.AreEqual(12, harness.Machines.GetStates(MachineKind.TeleportButton).Count);

                MachineStateSnapshot firstPort;
                MachineStateSnapshot secondPort;
                Assert.IsTrue(harness.Machines.TryGetState(MachineAutomationTuning.CreateTubePortId(0), out firstPort));
                Assert.IsTrue(harness.Machines.TryGetState(MachineAutomationTuning.CreateTubePortId(1), out secondPort));
                Assert.AreEqual(MachineOperationalState.Idle, firstPort.OperationalState);
                Assert.AreEqual(MachineOperationalState.Locked, secondPort.OperationalState);

                MachineStateSnapshot fence;
                MachineStateSnapshot lift;
                Assert.IsTrue(harness.Machines.TryGetState(MachineAutomationTuning.CreateFloorFenceId(0), out fence));
                Assert.IsTrue(harness.Machines.TryGetState(MachineAutomationTuning.CreateCargoLiftId(), out lift));
                Assert.AreEqual(MachineOperationalState.Broken, fence.OperationalState);
                Assert.AreEqual(MachineOperationalState.Broken, lift.OperationalState);
            }
        }

        [Test]
        public void TubePortDepositPreservesMixedBagCompositionThroughDelivery()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 100L);
                bag.Add(new GemStack(GemId.Sapphire, 30L), BagChangeReason.Restore);
                bag.Add(new GemStack(GemId.Topaz, 20L), BagChangeReason.Restore);

                MachineOperationResult accepted = harness.Machines.TryDepositBag(0, MachineAutomationTuning.CreateTubePortId(0));
                Assert.IsTrue(accepted.Completed, accepted.FailureReason);
                Assert.AreEqual(0L, bag.UsedCapacity);

                harness.Tick(5.3);

                Assert.AreEqual(1, harness.Economy.Sales.Count);
                GemStack[] sale = harness.Economy.Sales[0];
                Assert.AreEqual(30L, FakeEconomyService.CountGem(sale, GemId.Sapphire));
                Assert.AreEqual(20L, FakeEconomyService.CountGem(sale, GemId.Topaz));
                Assert.AreEqual(0, harness.Economy.SalePlayers[0]);

                MachineStateSnapshot port;
                Assert.IsTrue(harness.Machines.TryGetState(MachineAutomationTuning.CreateTubePortId(0), out port));
                Assert.AreEqual(MachineOperationalState.Idle, port.OperationalState);
                Assert.AreEqual(0L, port.QueuedGemCount);
            }
        }

        [Test]
        public void TubePortSaleRetryDoesNotLosePayload()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 100L);
                bag.Add(new GemStack(GemId.Sapphire, 25L), BagChangeReason.Restore);
                Assert.IsTrue(harness.Machines.TryDepositBag(0, MachineAutomationTuning.CreateTubePortId(0)).Completed);
                harness.Economy.FailNextSale = true;

                harness.Tick(5.3);
                Assert.AreEqual(0, harness.Economy.Sales.Count);
                Assert.GreaterOrEqual(harness.Economy.SaleAttempts, 1);

                harness.Tick(0.7);
                Assert.AreEqual(1, harness.Economy.Sales.Count);
                Assert.AreEqual(25L, FakeEconomyService.CountAll(harness.Economy.Sales[0]));
            }
        }

        [Test]
        public void TransportDroneAutomaticallyHaulsFullBagWithProportionalComposition()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                MachineInstanceId droneId = MachineAutomationTuning.CreateTransportDroneId(0);
                Assert.IsTrue(harness.Machines.Execute(new MachineCommand(droneId, MachineCommandType.Unlock)).Accepted);
                Assert.IsTrue(harness.Machines.Execute(new MachineCommand(droneId, MachineCommandType.AssignPlayer, 0)).Accepted);

                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 100L);
                bag.Add(new GemStack(GemId.Sapphire, 60L), BagChangeReason.Restore);
                bag.Add(new GemStack(GemId.Topaz, 40L), BagChangeReason.Restore);
                Assert.IsTrue(bag.IsFull);

                harness.Tick(0.1);
                Assert.AreEqual(33L, bag.CountGem(GemId.Sapphire));
                Assert.AreEqual(22L, bag.CountGem(GemId.Topaz));

                harness.Tick(8.4);
                Assert.AreEqual(1, harness.Economy.Sales.Count);
                GemStack[] sale = harness.Economy.Sales[0];
                Assert.AreEqual(27L, FakeEconomyService.CountGem(sale, GemId.Sapphire));
                Assert.AreEqual(18L, FakeEconomyService.CountGem(sale, GemId.Topaz));
            }
        }

        [Test]
        public void PhantomCopiesActiveToolAtCrewFocusAndDepositsIntoAssignedBag()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                MachineInstanceId phantomId = MachineAutomationTuning.CreatePhantomId(0);
                Assert.IsTrue(harness.Machines.Execute(new MachineCommand(phantomId, MachineCommandType.Unlock)).Accepted);
                Assert.IsTrue(harness.Machines.Execute(new MachineCommand(phantomId, MachineCommandType.AssignPlayer, 0)).Accepted);
                harness.Inventory.GetFakeBag(0, 100L);
                harness.Machines.SetPlayerActiveTool(0, ToolId.Bucket);
                harness.Machines.SetCrewFocus(0, new GemChunkCoordinate(ChamberId.Vault, 0, 0, 0), 2.0f);

                harness.Tick(2.1);

                Assert.IsTrue(harness.Ledger.Requests.Any(request =>
                    request.SourceKind == ExcavationSourceKind.Phantom &&
                    request.Tool == ToolId.Bucket &&
                    request.PlayerIndex == 0));
                Assert.Greater(harness.Inventory.GetFakeBag(0).CountGem(GemId.Sapphire), 0L);
            }
        }

        [Test]
        public void IntakeBellPurchaseHangsCellExtractsAndSellsWithoutPerGemObjects()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                harness.Economy.AddOffer(MachineOfferIds.UnlockIntakeBell(0), MachineAutomationTuning.GetIntakeBellUnlockCost(0));
                MachineOperationResult result = harness.Machines.TryPurchaseAndHangBell(0, 0);
                Assert.IsTrue(result.Completed, result.FailureReason);
                Assert.AreEqual(1, harness.Machines.GetHungBellCount());

                harness.Tick(4.5);

                Assert.IsTrue(harness.Ledger.Requests.Any(request =>
                    request.SourceKind == ExcavationSourceKind.Machine &&
                    request.Center.Chamber == ChamberId.Strongroom));
                Assert.Greater(harness.Economy.Sales.Count, 0);
                Assert.Greater(FakeEconomyService.CountGem(harness.Economy.Sales.SelectMany(x => x), GemId.Topaz), 0L);
            }
        }

        [Test]
        public void SluiceBoardPurchaseOpensEightChutesInOneRow()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                harness.Economy.AddOffer(MachineOfferIds.UnlockFloorChuteRow(0), MachineAutomationTuning.GetFloorChuteRowUnlockCost(0));
                MachineOperationResult result = harness.Machines.TryPurchaseAndOpenRow(0, 0);
                Assert.IsTrue(result.Completed, result.FailureReason);
                Assert.AreEqual(8, harness.Machines.GetOpenChuteCount());

                for (int i = 0; i < 8; i++)
                {
                    MachineStateSnapshot chute;
                    Assert.IsTrue(harness.Machines.TryGetState(MachineAutomationTuning.CreateFloorChuteId(i), out chute));
                    Assert.AreEqual(MachineOperationalState.Active, chute.OperationalState);
                }

                harness.Tick(4.5);
                Assert.Greater(harness.Economy.Sales.Count, 0);
                Assert.Greater(FakeEconomyService.CountGem(harness.Economy.Sales.SelectMany(x => x), GemId.Peridot), 0L);
            }
        }

        [Test]
        public void FloorFenceRepairThenFencesBagImmediately()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                MachineInstanceId fenceId = MachineAutomationTuning.CreateFloorFenceId(0);
                harness.Economy.AddOffer(MachineOfferIds.RepairFloorFence(0), MachineAutomationTuning.FloorFenceRepairCostCents[0], ShopOfferKind.Repair);
                Assert.IsTrue(harness.Machines.TryPurchaseAndRepair(fenceId, 0).Completed);

                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 100L);
                bag.Add(new GemStack(GemId.Sapphire, 12L), BagChangeReason.Restore);
                MachineOperationResult sale = harness.Machines.TryFenceBagAtFloorFence(0, fenceId);

                Assert.IsTrue(sale.Completed, sale.FailureReason);
                Assert.AreEqual(0L, bag.UsedCapacity);
                Assert.AreEqual(1, harness.Economy.Sales.Count);
                Assert.AreEqual(12L, FakeEconomyService.CountGem(harness.Economy.Sales[0], GemId.Sapphire));
            }
        }

        [Test]
        public void CargoLiftRepairAcceptsBagAndDeliversAfterTravel()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                harness.Economy.AddOffer(MachineOfferIds.RepairCargoLift(), MachineAutomationTuning.CargoLiftRepairCostCents, ShopOfferKind.Repair);
                Assert.IsTrue(harness.Machines.TryPurchaseAndRepair(MachineAutomationTuning.CreateCargoLiftId(), 0).Completed);

                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 100L);
                bag.Add(new GemStack(GemId.Sapphire, 33L), BagChangeReason.Restore);
                Assert.IsTrue(harness.Machines.TryLoadBagOnCargoLift(0).Completed);
                Assert.AreEqual(0L, bag.UsedCapacity);

                harness.Tick(8.4);
                Assert.AreEqual(1, harness.Economy.Sales.Count);
                Assert.AreEqual(33L, FakeEconomyService.CountGem(harness.Economy.Sales[0], GemId.Sapphire));
            }
        }

        [Test]
        public void TeleportButtonPublishesDeterministicTeleportRequest()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                bool received = false;
                ChamberId source = ChamberId.None;
                int player = -1;
                harness.Events.Subscribe<TeleportRequestedEvent>(eventData =>
                {
                    received = true;
                    source = eventData.OriginChamber;
                    player = eventData.PlayerIndex;
                });

                MachineInstanceId button = MachineAutomationTuning.CreateTeleportButtonId(ChamberId.Strongroom, 2);
                MachineOperationResult result = harness.Machines.TryUseTeleportButton(1, button);

                Assert.IsTrue(result.Completed, result.FailureReason);
                Assert.IsTrue(received);
                Assert.AreEqual(ChamberId.Strongroom, source);
                Assert.AreEqual(1, player);
            }
        }

        [Test]
        public void UpgradeApplicationIsSequentialAndPurchaseUsesStableOfferId()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                MachineInstanceId port = MachineAutomationTuning.CreateTubePortId(0);
                MachineUpgradeQuote firstQuote;
                Assert.IsTrue(harness.Machines.TryGetUpgradeQuote(port, out firstQuote));
                Assert.AreEqual(0, firstQuote.CurrentLevel);
                Assert.AreEqual(1, firstQuote.TargetLevel);

                Assert.IsFalse(harness.Machines.ApplyPurchasedUpgrade(port, 2).Completed);
                Assert.IsTrue(harness.Machines.ApplyPurchasedUpgrade(port, 1).Completed);

                MachineUpgradeQuote secondQuote;
                Assert.IsTrue(harness.Machines.TryGetUpgradeQuote(port, out secondQuote));
                harness.Economy.AddOffer(secondQuote.OfferId, secondQuote.CostCents, ShopOfferKind.MachineUpgrade);
                MachineOperationResult purchased = harness.Machines.TryPurchaseUpgrade(port, 0);
                Assert.IsTrue(purchased.Completed, purchased.FailureReason);

                MachineStateSnapshot state;
                Assert.IsTrue(harness.Machines.TryGetState(port, out state));
                Assert.AreEqual(2, state.UpgradeLevel);
                Assert.AreEqual(secondQuote.OfferId, harness.Economy.PurchasedOffers[0]);
            }
        }

        [Test]
        public void MachineSaveRoundTripPreservesInFlightPayloadAndOwner()
        {
            string json;
            using (MachineTestHarness source = MachineTestHarness.Create())
            {
                FakeInventoryBag bag = source.Inventory.GetFakeBag(2, 100L);
                bag.Add(new GemStack(GemId.Sapphire, 17L), BagChangeReason.Restore);
                bag.Add(new GemStack(GemId.Topaz, 11L), BagChangeReason.Restore);
                Assert.IsTrue(source.Machines.TryDepositBag(2, MachineAutomationTuning.CreateTubePortId(0)).Completed);
                source.Tick(1.0);
                json = source.Machines.CaptureSaveSection(new UnityJsonSaveSerializer());
            }

            using (MachineTestHarness restored = MachineTestHarness.Create())
            {
                restored.Machines.RestoreSaveSection(json, restored.Machines.SaveSectionVersion, new UnityJsonSaveSerializer());
                restored.Tick(4.5);

                Assert.AreEqual(1, restored.Economy.Sales.Count);
                Assert.AreEqual(17L, FakeEconomyService.CountGem(restored.Economy.Sales[0], GemId.Sapphire));
                Assert.AreEqual(11L, FakeEconomyService.CountGem(restored.Economy.Sales[0], GemId.Topaz));
                Assert.AreEqual(2, restored.Economy.SalePlayers[0]);
            }
        }

        [Test]
        public void InteractionCatalogExposesMachineAndBoardTargetsWithoutDuplicatingRules()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                var catalog = new MachineInteractionCatalog(
                    harness.Machines,
                    harness.Machines,
                    harness.Machines,
                    harness.Machines,
                    harness.Machines,
                    harness.Machines,
                    harness.Machines);

                Assert.AreEqual(harness.Machines.MachineCount + 2, catalog.Targets.Count);
                IInteractionTarget target;
                Assert.IsTrue(catalog.TryGetTarget("machine.Strongroom.TubePort.0", out target));

                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 100L);
                bag.Add(new GemStack(GemId.Sapphire, 8L), BagChangeReason.Restore);
                InteractionResult result = target.Interact(new PlayerInteractionContext(0, ToolId.BareHands, UnityEngine.Vector3.zero, UnityEngine.Vector3.up, 2.0f));
                Assert.IsTrue(result.Performed, result.FeedbackText);
                Assert.AreEqual(0L, bag.UsedCapacity);
            }
        }

        [Test]
        public void AutomatedTubePortExtractionSinkExcavatesAndRoutesExactPayload()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                long before = harness.Ledger.GetRemainingCount(ChamberId.Vault);
                MachineAutomatedExtractionResult result = harness.Machines.ExtractRoutedToTubePort(
                    MachineAutomationTuning.CreateTubePortId(0),
                    1,
                    new GemChunkCoordinate(ChamberId.Vault, 0, 0, 0),
                    3.0f,
                    500L,
                    ToolId.TubeLance);

                Assert.IsTrue(result.Completed, result.FailureReason);
                Assert.AreEqual(500L, result.ExtractedCount);
                Assert.AreEqual(before - 500L, harness.Ledger.GetRemainingCount(ChamberId.Vault));
                Assert.AreEqual(ExcavationSourceKind.PlayerTool, harness.Ledger.Requests[0].SourceKind);
                Assert.AreEqual(ExcavationMode.Volume, harness.Ledger.Requests[0].Mode);

                harness.Tick(1.3);
                Assert.AreEqual(1, harness.Economy.Sales.Count);
                Assert.AreEqual(500L, FakeEconomyService.CountGem(harness.Economy.Sales[0], GemId.Sapphire));
            }
        }

        [Test]
        public void TubeLanceConnectionSearchUsesWorldAnchorsAndUpgradeRange()
        {
            var anchors = new FakeMachineWorldAnchorResolver();
            using (MachineTestHarness harness = MachineTestHarness.Create(null, registry => registry.RegisterSingleton<IMachineWorldAnchorResolver>(anchors)))
            {
                MachineInstanceId port;
                UnityEngine.Vector3 position;
                float range;
                Assert.IsTrue(harness.Machines.TryFindTubeLanceConnection(
                    0,
                    new UnityEngine.Vector3(1.0f, 0.0f, 0.0f),
                    new UnityEngine.Vector3(2.0f, 0.0f, 0.0f),
                    out port,
                    out position,
                    out range));
                Assert.AreEqual(MachineAutomationTuning.CreateTubePortId(0), port);
                Assert.AreEqual(42.0f, range, 0.001f);

                Assert.IsFalse(harness.Machines.TryFindTubeLanceConnection(
                    0,
                    new UnityEngine.Vector3(100.0f, 0.0f, 0.0f),
                    new UnityEngine.Vector3(100.0f, 0.0f, 0.0f),
                    out port,
                    out position,
                    out range));
            }
        }

        [Test]
        public void MachineOfferManifestIsUniqueAndIncludesRequiredAutomationOffers()
        {
            ShopOffer[] offers = MachineOfferCatalog.CreateOffers();
            string error;
            Assert.IsTrue(MachineOfferCatalog.ValidateOffers(offers, out error), error);
            Assert.AreEqual(298, offers.Length);
            Assert.IsTrue(offers.Any(offer => offer.OfferId == MachineOfferIds.UnlockTransportDrone(5) && offer.CostCents == MachineAutomationTuning.TransportDroneUnlockCostCents[5]));
            Assert.IsTrue(offers.Any(offer => offer.OfferId == MachineOfferIds.UnlockIntakeBell(0) && offer.CostCents == MachineAutomationTuning.GetIntakeBellUnlockCost(0)));
            Assert.IsTrue(offers.Any(offer => offer.OfferId == MachineOfferIds.UnlockFloorChuteRow(7) && offer.CostCents == MachineAutomationTuning.GetFloorChuteRowUnlockCost(7)));
            Assert.IsTrue(offers.Any(offer => offer.OfferId == MachineOfferIds.SwarmExpansion(4) && offer.CostCents == MachineAutomationTuning.SwarmExpansionCostCents[3]));
        }

        [Test]
        public void RepeatedFixedTickSequencesAreDeterministic()
        {
            long firstTotal;
            long secondTotal;
            using (MachineTestHarness first = MachineTestHarness.Create())
            {
                first.Economy.AddOffer(MachineOfferIds.UnlockIntakeBell(0));
                Assert.IsTrue(first.Machines.TryPurchaseAndHangBell(0, 0).Completed);
                first.Tick(6.0);
                firstTotal = FakeEconomyService.CountAll(first.Economy.Sales.SelectMany(x => x));
            }

            using (MachineTestHarness second = MachineTestHarness.Create())
            {
                second.Economy.AddOffer(MachineOfferIds.UnlockIntakeBell(0));
                Assert.IsTrue(second.Machines.TryPurchaseAndHangBell(0, 0).Completed);
                second.Tick(6.0);
                secondTotal = FakeEconomyService.CountAll(second.Economy.Sales.SelectMany(x => x));
            }

            Assert.AreEqual(firstTotal, secondTotal);
            Assert.Greater(firstTotal, 0L);
        }

        private sealed class FakeMachineWorldAnchorResolver : IMachineWorldAnchorResolver
        {
            public bool TryGetMachineAnchor(MachineInstanceId machine, out UnityEngine.Vector3 worldPosition)
            {
                if (machine.Kind == MachineKind.TubePort && machine.Index == 0)
                {
                    worldPosition = UnityEngine.Vector3.zero;
                    return true;
                }

                worldPosition = UnityEngine.Vector3.zero;
                return false;
            }
        }
    }
}
