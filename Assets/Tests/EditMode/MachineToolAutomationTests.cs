#nullable enable

using System.Linq;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Machines;
using StealEveryGem.Machines.Automation;

namespace StealEveryGem.Tests.Machines
{
    [TestFixture]
    public sealed class MachineToolAutomationTests
    {
        private static readonly GemChunkCoordinate VaultTarget = new GemChunkCoordinate(ChamberId.Vault, 0, 0, 0);

        [Test]
        public void CargoNetExcavatesOneExactBurstAndHaulsItIntoBag()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 5000L);
                harness.Tools.SetPlayerActiveTool(0, ToolId.CargoNet);
                MachineOperationResult started = harness.Tools.BeginCargoNetThrow(0, VaultTarget);
                Assert.IsTrue(started.Completed, started.FailureReason);

                harness.Tick(5.2);

                Assert.AreEqual(2150L, bag.CountGem(GemId.Sapphire));
                Assert.IsTrue(harness.Ledger.Requests.Any(request =>
                    request.SourceKind == ExcavationSourceKind.PlayerTool &&
                    request.Tool == ToolId.CargoNet &&
                    request.MaxCount == 2150L));

                NetToolStateSnapshot state;
                Assert.IsTrue(harness.Tools.TryGetNetToolState(0, ToolId.CargoNet, out state));
                Assert.AreEqual(NetAutomationStage.Cooldown, state.Stage);
                Assert.AreEqual(0L, state.CarriedGemCount);
            }
        }

        [Test]
        public void NetLauncherUsesRapidBurstCycleAndRejectsOverlap()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 5000L);
                harness.Tools.SetPlayerActiveTool(0, ToolId.NetLauncher);
                Assert.IsTrue(harness.Tools.FireNetLauncher(0, VaultTarget).Completed);
                Assert.IsFalse(harness.Tools.FireNetLauncher(0, VaultTarget).Completed);

                harness.Tick(1.2);

                Assert.AreEqual(1450L, bag.CountGem(GemId.Sapphire));
                NetToolStateSnapshot state;
                Assert.IsTrue(harness.Tools.TryGetNetToolState(0, ToolId.NetLauncher, out state));
                Assert.AreEqual(NetAutomationStage.Cooldown, state.Stage);
            }
        }

        [Test]
        public void TubeLanceUnpluggedExtractsIntoBag()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 10000L);
                harness.Tools.SetPlayerActiveTool(0, ToolId.TubeLance);
                Assert.IsTrue(harness.Tools.SetTubeLanceTarget(0, VaultTarget).Completed);
                Assert.IsTrue(harness.Tools.SetTubeLanceExtractionHeld(0, true).Completed);

                harness.Tick(1.0);

                Assert.Greater(bag.CountGem(GemId.Sapphire), 500L);
                Assert.Less(bag.CountGem(GemId.Sapphire), 900L);
                Assert.AreEqual(0, harness.Economy.Sales.Count);
            }
        }

        [Test]
        public void TubeLancePluggedIntoPortBypassesBagAndStreamsPayloadToSale()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                harness.Inventory.GetFakeBag(0, 10L);
                harness.Tools.SetPlayerActiveTool(0, ToolId.TubeLance);
                MachineInstanceId port = MachineAutomationTuning.CreateTubePortId(0);
                Assert.IsTrue(harness.Tools.TryConnectTubeLance(0, port, 10.0f).Completed);
                Assert.IsTrue(harness.Tools.SetTubeLanceTarget(0, VaultTarget).Completed);
                Assert.IsTrue(harness.Tools.SetTubeLanceExtractionHeld(0, true).Completed);

                harness.Tick(1.55);

                Assert.Greater(harness.Economy.Sales.Count, 0);
                long sold = FakeEconomyService.CountAll(harness.Economy.Sales.SelectMany(x => x));
                Assert.Greater(sold, 2000L);
                Assert.AreEqual(0L, harness.Inventory.GetFakeBag(0).UsedCapacity);

                TubeLanceStateSnapshot state;
                Assert.IsTrue(harness.Tools.TryGetTubeLanceState(0, out state));
                Assert.IsTrue(state.IsConnected);
                Assert.GreaterOrEqual(state.NominalGemsPerSecond, 3900.0);
            }
        }

        [Test]
        public void LaserSwarmExtractsPaintedTargetAsDronesAndRoutesDirectlyToCounting()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                harness.Tools.SetPlayerActiveTool(0, ToolId.LaserPointer);
                Assert.IsTrue(harness.Tools.PaintLaserTarget(0, VaultTarget, 6.0f).Completed);

                harness.Tick(1.4);

                Assert.IsTrue(harness.Ledger.Requests.Any(request =>
                    request.SourceKind == ExcavationSourceKind.Drone &&
                    request.Tool == ToolId.LaserPointer));
                Assert.Greater(harness.Economy.Sales.Count, 0);
                Assert.Greater(FakeEconomyService.CountAll(harness.Economy.Sales.SelectMany(x => x)), 1000L);
            }
        }

        [Test]
        public void LaserLingerFinishesQueuedZoneAfterPlayerStopsPainting()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                harness.Tools.SetPlayerActiveTool(0, ToolId.LaserPointer);
                Assert.IsTrue(harness.Tools.PaintLaserTarget(0, VaultTarget, 6.0f).Completed);
                harness.Tick(0.2);

                harness.Tools.SetPlayerActiveTool(0, ToolId.BareHands);
                harness.Tick(1.4);

                Assert.Greater(harness.Economy.Sales.Count, 0);
                LaserSwarmStateSnapshot state;
                Assert.IsTrue(harness.Tools.TryGetLaserSwarmState(0, out state));
                Assert.IsFalse(state.IsActivelyPainted);
            }
        }

        [Test]
        public void SwarmExpansionIsSequentialAndDoublesDroneCount()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                SwarmExpansionQuote quote = harness.Tools.GetSwarmExpansionQuote();
                Assert.AreEqual(1, quote.CurrentTier);
                Assert.AreEqual(2, quote.TargetTier);
                Assert.AreEqual(64, quote.TargetDroneCount);

                Assert.IsFalse(harness.Tools.ApplyPurchasedSwarmExpansion(4).Completed);
                Assert.IsTrue(harness.Tools.ApplyPurchasedSwarmExpansion(2).Completed);
                Assert.IsTrue(harness.Tools.ApplyPurchasedSwarmExpansion(3).Completed);
                Assert.IsTrue(harness.Tools.ApplyPurchasedSwarmExpansion(4).Completed);

                LaserSwarmStateSnapshot state;
                Assert.IsTrue(harness.Tools.TryGetLaserSwarmState(0, out state));
                Assert.AreEqual(4, state.SwarmTier);
                Assert.AreEqual(256, state.DroneCount);
                Assert.IsTrue(harness.Tools.GetSwarmExpansionQuote().IsAtMaximum);
            }
        }

        [Test]
        public void ToolAutomationSaveRoundTripPreservesTubeLanceConnectionAndPendingStream()
        {
            string json;
            using (MachineTestHarness source = MachineTestHarness.Create())
            {
                source.Tools.SetPlayerActiveTool(0, ToolId.TubeLance);
                Assert.IsTrue(source.Tools.TryConnectTubeLance(0, MachineAutomationTuning.CreateTubePortId(0), 10.0f).Completed);
                Assert.IsTrue(source.Tools.SetTubeLanceTarget(0, VaultTarget).Completed);
                Assert.IsTrue(source.Tools.SetTubeLanceExtractionHeld(0, true).Completed);
                source.Tick(0.3);
                json = source.Tools.CaptureSaveSection(new UnityJsonSaveSerializer());
            }

            using (MachineTestHarness restored = MachineTestHarness.Create())
            {
                restored.Tools.RestoreSaveSection(json, restored.Tools.SaveSectionVersion, new UnityJsonSaveSerializer());
                TubeLanceStateSnapshot state;
                Assert.IsTrue(restored.Tools.TryGetTubeLanceState(0, out state));
                Assert.IsTrue(state.IsConnected);
                Assert.IsTrue(state.IsExtractionHeld);

                restored.Tick(1.5);
                Assert.Greater(restored.Economy.Sales.Count, 0);
            }
        }

        [Test]
        public void CargoNetPayloadWaitsWhenBagIsFullInsteadOfVanishing()
        {
            using (MachineTestHarness harness = MachineTestHarness.Create())
            {
                FakeInventoryBag bag = harness.Inventory.GetFakeBag(0, 100L);
                bag.Add(new GemStack(GemId.Topaz, 100L), BagChangeReason.Restore);
                harness.Tools.SetPlayerActiveTool(0, ToolId.CargoNet);

                MachineOperationResult started = harness.Tools.BeginCargoNetThrow(0, VaultTarget);
                Assert.IsFalse(started.Completed);

                bag.Remove(new GemStack(GemId.Topaz, 50L), BagChangeReason.Restore);
                Assert.IsTrue(harness.Tools.BeginCargoNetThrow(0, VaultTarget).Completed);
                harness.Tick(5.2);

                Assert.AreEqual(50L, bag.CountGem(GemId.Sapphire));
                NetToolStateSnapshot state;
                Assert.IsTrue(harness.Tools.TryGetNetToolState(0, ToolId.CargoNet, out state));
                Assert.AreEqual(0L, state.CarriedGemCount);
            }
        }
    }
}
