#nullable enable

using System;
using System.Text.Json;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using StealEveryGem.Machines;
using StealEveryGem.PlayableCore;
using StealEveryGem.VerticalSlice;
using UnityEngine;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableGemCatalog = StealEveryGem.PlayableCore.GemCatalog;
using PlayableGemTypeId = StealEveryGem.PlayableCore.GemTypeId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.Tests.Machines
{
    [TestFixture]
    public sealed class PlayableMachineAutomationBridgeTests
    {
        [Test]
        public void BridgeTopologyAndWorldAdaptersAreDeterministic()
        {
            var simulation = new GameSimulation();
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                Assert.AreEqual(113, bridge.Machines.MachineCount);
                Assert.AreEqual(4, bridge.Machines.GetStates(MachineKind.TubePort).Count);
                Assert.AreEqual(16, bridge.Machines.GetStates(MachineKind.IntakeBell).Count);
                Assert.AreEqual(64, bridge.Machines.GetStates(MachineKind.FloorChute).Count);
                Assert.AreEqual(6, bridge.Machines.GetStates(MachineKind.TransportDrone).Count);

                MachineStateSnapshot firstPort;
                MachineStateSnapshot firstDrone;
                Assert.IsTrue(bridge.Machines.TryGetState(MachineAutomationTuning.CreateTubePortId(0), out firstPort));
                Assert.IsTrue(bridge.Machines.TryGetState(MachineAutomationTuning.CreateTransportDroneId(0), out firstDrone));
                Assert.AreEqual(MachineOperationalState.Idle, firstPort.OperationalState);
                Assert.AreEqual(MachineOperationalState.Locked, firstDrone.OperationalState);

                var secondAdapter = new VerticalSliceMachineWorldAdapter();
                Vector3 firstAnchor;
                Vector3 secondAnchor;
                Assert.IsTrue(bridge.WorldAdapter.TryGetMachineAnchor(MachineAutomationTuning.CreateTubePortId(0), out firstAnchor));
                Assert.IsTrue(secondAdapter.TryGetMachineAnchor(MachineAutomationTuning.CreateTubePortId(0), out secondAnchor));
                Assert.AreEqual(firstAnchor, secondAnchor);
                Assert.AreEqual(-8.15f, firstAnchor.x, 0.0001f);
                Assert.AreEqual(0.08f, firstAnchor.y, 0.0001f);
                Assert.AreEqual(-4.8f, firstAnchor.z, 0.0001f);

                GemChunkCoordinate bellTarget;
                GemChunkCoordinate chuteTarget;
                float bellRadius;
                float chuteRadius;
                Assert.IsTrue(bridge.WorldAdapter.TryResolveMachineTarget(MachineAutomationTuning.CreateIntakeBellId(0), out bellTarget, out bellRadius));
                Assert.IsTrue(bridge.WorldAdapter.TryResolveMachineTarget(MachineAutomationTuning.CreateFloorChuteId(63), out chuteTarget, out chuteRadius));
                Assert.AreEqual(StealEveryGem.Data.ChamberId.Strongroom, bellTarget.Chamber);
                Assert.AreEqual(0, bellTarget.X);
                Assert.AreEqual(0, bellTarget.Z);
                Assert.AreEqual(1.5f, bellRadius, 0.0001f);
                Assert.AreEqual(StealEveryGem.Data.ChamberId.Hoard, chuteTarget.Chamber);
                Assert.AreEqual(7, chuteTarget.X);
                Assert.AreEqual(7, chuteTarget.Z);
                Assert.AreEqual(1.75f, chuteRadius, 0.0001f);

                bridge.ValidateExactConservation();
            }
        }

        [Test]
        public void TubePortDepositRoutesExactBagSaleAfterTransferDelay()
        {
            var simulation = new GameSimulation();
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                MoveVaultToBag(simulation, 20UL);
                MachineOperationResult offline = bridge.TryDepositBagAtTubePort(VerticalSliceMachineLayout.LocalPlayerIndex, 0);
                Assert.IsFalse(offline.Completed);
                StringAssert.Contains("offline", offline.FailureReason);
                Assert.AreEqual(20UL, simulation.Economy.BagTotal, "Rejected chamber-gated deposits must leave the bag unchanged.");

                simulation.Economy.FenceBag();
                FenceRemainingCurrentChamberAndDescend(simulation);
                ulong bagCount = MoveVaultToBag(simulation, 20UL);
                GemCountSet bagComposition = simulation.Economy.BagCounts.Clone();
                GemCountSet expectedFenced = simulation.Economy.FencedCounts.Clone();
                expectedFenced.Add(bagComposition);
                bridge.ValidateExactConservation();

                MachineOperationResult accepted = bridge.TryDepositBagAtTubePort(VerticalSliceMachineLayout.LocalPlayerIndex, 0);
                Assert.IsTrue(accepted.Completed, accepted.FailureReason);
                Assert.AreEqual(0UL, simulation.Economy.BagTotal);
                AssertGemCountSetsEqual(bagComposition, bridge.GetMachinePayloadComposition(), "deposited tube-port payload");

                TickTicks(bridge, SecondsToTicks(4.9), true);
                Assert.AreEqual(bagCount, bridge.GetMachinePayloadGemCount());
                Assert.AreEqual(expectedFenced.Total - bagCount, simulation.Economy.FencedCounts.Total);

                TickTicks(bridge, SecondsToTicks(0.4), true);
                Assert.AreEqual(0UL, bridge.GetMachinePayloadGemCount());
                AssertGemCountSetsEqual(expectedFenced, simulation.Economy.FencedCounts, "fenced tube-port payload");
                Assert.Greater(simulation.Economy.WalletCents, 0L);
                bridge.ValidateExactConservation();
            }
        }

        [Test]
        public void TransportDronePurchaseIsGatedAndFerryTimingIsDeterministic()
        {
            var simulation = new GameSimulation();
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                MachineOperationResult insufficient = bridge.TryPurchaseNextTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex);
                Assert.IsFalse(insufficient.Completed);
                StringAssert.Contains("Insufficient funds", insufficient.FailureReason);

                long cost = MachineAutomationTuning.TransportDroneUnlockCostCents[0];
                simulation.Economy.RestoreWallet(cost, simulation.Economy.LifetimeFencedCents);
                MachineOperationResult purchased = bridge.TryPurchaseNextTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex);
                Assert.IsTrue(purchased.Completed, purchased.FailureReason);
                Assert.AreEqual(0L, simulation.Economy.WalletCents);
                Assert.AreEqual(1, bridge.GetAssignedTransportDroneCount(VerticalSliceMachineLayout.LocalPlayerIndex));

                ulong bagCount = MoveVaultToBag(simulation, 20UL);
                ulong lifetimeBeforeFerry = simulation.LifetimeExtractedGems;
                MachineOperationResult dispatch = bridge.TryDispatchTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex);
                Assert.IsTrue(dispatch.Completed, dispatch.FailureReason);
                Assert.AreEqual(bagCount, simulation.Economy.BagTotal);

                TickTicks(bridge, 1, true);
                const ulong expectedCargo = 13UL;
                Assert.AreEqual(expectedCargo, bridge.GetMachinePayloadGemCount());
                Assert.AreEqual(bagCount - expectedCargo, simulation.Economy.BagTotal);

                TickTicks(bridge, 480, true);
                Assert.AreEqual(expectedCargo, bridge.GetMachinePayloadGemCount());
                Assert.AreEqual(0UL, simulation.Economy.FencedCounts.Total);

                TickTicks(bridge, 2, true);
                Assert.AreEqual(0UL, bridge.GetMachinePayloadGemCount());
                Assert.AreEqual(expectedCargo, simulation.Economy.FencedCounts.Total);

                TickTicks(bridge, 481, true);
                Assert.AreEqual(1, bridge.Machines.GetAvailableDroneCount(VerticalSliceMachineLayout.LocalPlayerIndex));
                Assert.AreEqual(lifetimeBeforeFerry, simulation.LifetimeExtractedGems, "Transport drones must ferry bag cargo without mining new gems.");
                bridge.ValidateExactConservation();
            }
        }

        [Test]
        public void TransportDroneAutomaticallyFerriesFullBagWithoutManualDispatch()
        {
            var simulation = new GameSimulation();
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                long cost = MachineAutomationTuning.TransportDroneUnlockCostCents[0];
                simulation.Economy.RestoreWallet(cost, simulation.Economy.LifetimeFencedCents);
                Assert.IsTrue(bridge.TryPurchaseNextTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex).Completed);
                MoveVaultToBag(simulation, simulation.Economy.BagCapacity);
                Assert.IsTrue(simulation.Economy.IsBagFull);
                ulong lifetimeBeforeFerry = simulation.LifetimeExtractedGems;

                TickTicks(bridge, 1, true);

                Assert.AreEqual(13UL, bridge.GetMachinePayloadGemCount());
                Assert.AreEqual(simulation.Economy.BagCapacity - 13UL, simulation.Economy.BagTotal);
                Assert.AreEqual(lifetimeBeforeFerry, simulation.LifetimeExtractedGems, "Automatic drone ferrying must not mine new gems.");
                bridge.ValidateExactConservation();
            }
        }

        [Test]
        public void TransportDroneSaleOverflowRetriesWithoutLosingCargo()
        {
            var simulation = new GameSimulation();
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                long cost = MachineAutomationTuning.TransportDroneUnlockCostCents[0];
                simulation.Economy.RestoreWallet(cost, simulation.Economy.LifetimeFencedCents);
                Assert.IsTrue(bridge.TryPurchaseNextTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex).Completed);
                MoveVaultToBag(simulation, 20UL);
                Assert.IsTrue(bridge.TryDispatchTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex).Completed);

                TickTicks(bridge, 482, true);
                const ulong cargoCount = 13UL;
                Assert.AreEqual(cargoCount, bridge.GetMachinePayloadGemCount());

                simulation.Economy.RestoreWallet(long.MaxValue - 1L, simulation.Economy.LifetimeFencedCents);
                int attemptsBeforeOverflow = bridge.MachineSaleAttempts;
                TickTicks(bridge, 1, true);
                Assert.AreEqual(attemptsBeforeOverflow + 1, bridge.MachineSaleAttempts, "The overflowing sale must actually be attempted.");
                Assert.AreEqual(cargoCount, bridge.GetMachinePayloadGemCount());
                Assert.AreEqual(0UL, simulation.Economy.FencedCounts.Total);

                simulation.Economy.RestoreWallet(0L, simulation.Economy.LifetimeFencedCents);
                TickTicks(bridge, 32, true);
                Assert.AreEqual(attemptsBeforeOverflow + 2, bridge.MachineSaleAttempts, "The retained cargo must be retried exactly once more.");
                Assert.AreEqual(0UL, bridge.GetMachinePayloadGemCount());
                Assert.AreEqual(cargoCount, simulation.Economy.FencedCounts.Total);
                Assert.Greater(simulation.Economy.WalletCents, 0L);
                bridge.ValidateExactConservation();
            }
        }

        [Test]
        public void SaveLoadRoundTripRestoresInFlightDroneCargoExactly()
        {
            var simulation = new GameSimulation();
            string saveJson;
            ulong cargoCount;
            GemCountSet cargoComposition;
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                long cost = MachineAutomationTuning.TransportDroneUnlockCostCents[0];
                simulation.Economy.RestoreWallet(cost, simulation.Economy.LifetimeFencedCents);
                Assert.IsTrue(bridge.TryPurchaseNextTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex).Completed);
                MoveVaultToBag(simulation, 20UL);
                Assert.IsTrue(bridge.TryDispatchTransportDrone(VerticalSliceMachineLayout.LocalPlayerIndex).Completed);
                TickTicks(bridge, 1, true);

                string machineJson;
                string toolJson;
                bridge.CaptureSaveJson(out machineJson, out toolJson);
                cargoComposition = bridge.GetMachinePayloadComposition();
                cargoCount = cargoComposition.Total;
                Assert.Greater(cargoCount, 0UL);
                saveJson = SaveGameSerializer.CaptureJson(simulation, null, null, machineJson, toolJson);
            }

            GameSaveData saveData = JsonSerializer.Deserialize<GameSaveData>(saveJson) ?? throw new InvalidOperationException("Save data is empty.");
            GameSimulation restoredSimulation = SaveGameSerializer.Restore(saveData);
            using (var restoredBridge = new PlayableMachineAutomationBridge(restoredSimulation))
            {
                restoredBridge.RestoreFromSave(saveData.MachineAutomationJson, saveData.MachineToolAutomationJson);
                restoredBridge.ValidateExactConservation();
                AssertGemCountSetsEqual(cargoComposition, restoredBridge.GetMachinePayloadComposition(), "restored in-flight drone cargo");
                Assert.AreEqual(cargoCount, restoredBridge.GetMachinePayloadGemCount());

                TickTicks(restoredBridge, SecondsToTicks(8.1), true);
                Assert.AreEqual(0UL, restoredBridge.GetMachinePayloadGemCount());
                AssertGemCountSetsEqual(cargoComposition, restoredSimulation.Economy.FencedCounts, "post-restore delivered cargo");
                restoredBridge.ValidateExactConservation();
            }
        }

        [Test]
        public void TubePortSaveLoadRoundTripRestoresQueuedBatchExactly()
        {
            var simulation = new GameSimulation();
            string saveJson;
            GemCountSet cargoComposition;
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                FenceRemainingCurrentChamberAndDescend(simulation);
                MoveVaultToBag(simulation, 20UL);
                Assert.IsTrue(bridge.TryDepositBagAtTubePort(VerticalSliceMachineLayout.LocalPlayerIndex, 0).Completed);
                TickTicks(bridge, SecondsToTicks(1.0), true);

                string machineJson;
                string toolJson;
                bridge.CaptureSaveJson(out machineJson, out toolJson);
                cargoComposition = bridge.GetMachinePayloadComposition();
                Assert.Greater(cargoComposition.Total, 0UL);
                saveJson = SaveGameSerializer.CaptureJson(simulation, null, null, machineJson, toolJson);
            }

            GameSaveData saveData = JsonSerializer.Deserialize<GameSaveData>(saveJson) ?? throw new InvalidOperationException("Save data is empty.");
            GameSimulation restoredSimulation = SaveGameSerializer.Restore(saveData);
            using (var restoredBridge = new PlayableMachineAutomationBridge(restoredSimulation))
            {
                restoredBridge.RestoreFromSave(saveData.MachineAutomationJson, saveData.MachineToolAutomationJson);
                restoredBridge.ValidateExactConservation();
                AssertGemCountSetsEqual(cargoComposition, restoredBridge.GetMachinePayloadComposition(), "restored tube-port batch");
                GemCountSet expectedFenced = restoredSimulation.Economy.FencedCounts.Clone();
                expectedFenced.Add(cargoComposition);

                TickTicks(restoredBridge, SecondsToTicks(4.4), true);
                Assert.AreEqual(0UL, restoredBridge.GetMachinePayloadGemCount());
                AssertGemCountSetsEqual(expectedFenced, restoredSimulation.Economy.FencedCounts, "post-restore tube-port sale");
                restoredBridge.ValidateExactConservation();
            }
        }

        [Test]
        public void CorruptMachineRestoreIsRejectedWithoutChangingExistingCargo()
        {
            var simulation = new GameSimulation();
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                FenceRemainingCurrentChamberAndDescend(simulation);
                MoveVaultToBag(simulation, 20UL);
                Assert.IsTrue(bridge.TryDepositBagAtTubePort(VerticalSliceMachineLayout.LocalPlayerIndex, 0).Completed);
                string machineJson;
                string toolJson;
                bridge.CaptureSaveJson(out machineJson, out toolJson);
                GemCountSet before = bridge.GetMachinePayloadComposition();
                Assert.Greater(before.Total, 0UL);

                Assert.Catch(() => bridge.RestoreFromSave("not-json", toolJson));

                string afterMachineJson;
                string afterToolJson;
                bridge.CaptureSaveJson(out afterMachineJson, out afterToolJson);
                Assert.AreEqual(machineJson, afterMachineJson);
                AssertGemCountSetsEqual(before, bridge.GetMachinePayloadComposition(), "cargo after rejected restore");
                bridge.ValidateExactConservation();
            }
        }

        [Test]
        public void ConnectedTubeLanceBypassesBagAndRoutesExtractionToSaleExactly()
        {
            var simulation = new GameSimulation();
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                bool[] ownership = new bool[EconomyCatalog.ToolCount];
                ownership[(int)PlayableToolId.BareHands] = true;
                ownership[(int)PlayableToolId.TubeLance] = true;
                simulation.Economy.RestoreProgress(0, ownership, PlayableToolId.TubeLance);
                bridge.SyncActiveTool(PlayableToolId.TubeLance);
                MachineOperationResult offlineConnect = bridge.TryConnectTubeLance(Vector3.zero, Vector3.zero);
                Assert.IsFalse(offlineConnect.Completed);
                StringAssert.Contains("offline", offlineConnect.FailureReason);

                FenceRemainingCurrentChamberAndDescend(simulation);
                ulong lifetimeBeforeConnection = simulation.LifetimeExtractedGems;
                ulong fencedBeforeConnection = simulation.Economy.FencedCounts.Total;

                ulong visualEventCount = 0UL;
                int visualEvents = 0;
                bridge.MachineExtractionOccurred += extraction =>
                {
                    visualEvents++;
                    visualEventCount += extraction.Count;
                };

                bridge.UpdateTubeLanceExtraction(true, true, true, Vector3.zero);
                TickTicks(bridge, SecondsToTicks(0.5), true);
                Assert.AreEqual(lifetimeBeforeConnection, simulation.LifetimeExtractedGems, "Disconnected tube-lance input must remain owned by the manual simulation path.");

                MachineOperationResult connected = bridge.TryConnectTubeLance(Vector3.zero, Vector3.zero);
                Assert.IsTrue(connected.Completed, connected.FailureReason);
                Assert.IsTrue(bridge.IsTubeLanceConnected);
                bridge.UpdateTubeLanceExtraction(true, true, true, Vector3.zero);

                TickTicks(bridge, SecondsToTicks(1.55), true);

                Assert.Greater(simulation.LifetimeExtractedGems, lifetimeBeforeConnection);
                Assert.AreEqual(0UL, simulation.Economy.BagTotal);
                Assert.Greater(simulation.Economy.FencedCounts.Total, 0UL);
                Assert.Greater(visualEvents, 0);
                ulong connectedExtraction = simulation.LifetimeExtractedGems - lifetimeBeforeConnection;
                Assert.AreEqual(connectedExtraction, visualEventCount);
                ulong accountedExtraction = simulation.Economy.BagTotal + bridge.GetMachinePayloadGemCount() +
                    (simulation.Economy.FencedCounts.Total - fencedBeforeConnection);
                Assert.AreEqual(connectedExtraction, accountedExtraction);
                bridge.ValidateExactConservation();
            }
        }

        [Test]
        public void TubeLanceConnectionDisconnectsWhenCurrentChamberLeavesStrongroom()
        {
            var simulation = new GameSimulation();
            using (var bridge = new PlayableMachineAutomationBridge(simulation))
            {
                bool[] ownership = new bool[EconomyCatalog.ToolCount];
                ownership[(int)PlayableToolId.BareHands] = true;
                ownership[(int)PlayableToolId.TubeLance] = true;
                simulation.Economy.RestoreProgress(0, ownership, PlayableToolId.TubeLance);
                FenceRemainingCurrentChamberAndDescend(simulation);
                bridge.SyncActiveTool(PlayableToolId.TubeLance);
                Assert.IsTrue(bridge.TryConnectTubeLance(Vector3.zero, Vector3.zero).Completed);
                Assert.IsTrue(bridge.IsTubeLanceConnected);

                int ticks = 0;
                while (!simulation.IsHatchOpen(PlayableChamberId.Strongroom) && ticks < 200_000)
                {
                    bridge.UpdateTubeLanceExtraction(true, true, true, Vector3.zero);
                    bridge.FixedTickOnce();
                    ticks++;
                }

                Assert.IsTrue(simulation.IsHatchOpen(PlayableChamberId.Strongroom), "Connected tube-lance automation did not clear and fence the Strongroom within the deterministic tick budget.");
                Assert.IsTrue(simulation.TryDescend());
                bridge.SyncActiveTool(PlayableToolId.TubeLance);

                Assert.IsFalse(bridge.IsTubeLanceConnected);
                bridge.ValidateExactConservation();
            }
        }

        private static ulong MoveVaultToBag(GameSimulation simulation, ulong count)
        {
            var extracted = new GemCountSet();
            ulong removed = simulation.Vault.ExtractInto(simulation.CurrentChamber, count, extracted);
            ulong accepted = simulation.Economy.AddToBag(extracted);
            Assert.AreEqual(removed, accepted);
            Assert.AreEqual(0UL, extracted.Total);
            return accepted;
        }

        private static void FenceRemainingCurrentChamberAndDescend(GameSimulation simulation)
        {
            var extracted = new GemCountSet();
            ulong removed = simulation.Vault.ExtractInto(
                simulation.CurrentChamber,
                simulation.Vault.Remaining(simulation.CurrentChamber),
                extracted);
            Assert.AreEqual(simulation.Vault.Remaining(simulation.CurrentChamber), 0UL);
            simulation.Economy.FenceExact(extracted);
            Assert.Greater(removed, 0UL);
            Assert.IsTrue(simulation.TryDescend());
        }

        private static int SecondsToTicks(double seconds)
        {
            return Math.Max(1, (int)Math.Ceiling(seconds * GameSimulation.FixedTicksPerSecond - 0.0000001));
        }

        private static void TickTicks(PlayableMachineAutomationBridge bridge, int ticks, bool validateConservation)
        {
            for (int i = 0; i < ticks; i++)
            {
                bridge.FixedTickOnce();
                if (validateConservation)
                {
                    bridge.ValidateExactConservation();
                }
            }
        }

        private static void AssertGemCountSetsEqual(GemCountSet expected, GemCountSet actual, string label)
        {
            for (int i = 0; i < PlayableGemCatalog.GemTypeCount; i++)
            {
                var type = (PlayableGemTypeId)i;
                Assert.AreEqual(expected[type], actual[type], label + " mismatch for " + type);
            }
        }
    }
}
