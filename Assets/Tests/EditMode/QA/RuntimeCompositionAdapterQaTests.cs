#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.PlayableCore;
using StealEveryGem.Player.Spike;
using StealEveryGem.VerticalSlice;
using UnityEngine;
using DataChamberId = StealEveryGem.Data.ChamberId;
using DataToolId = StealEveryGem.Data.ToolId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.Tests.QA
{
    public sealed class RuntimeCompositionAdapterQaTests
    {
        [Test]
        public void ToolUseBridge_EnforcesClickVsHoldModesAndPreventsDoubleCountOrStaleCrossToolEvents()
        {
            var sim = new GameSimulation();
            sim.Economy.RestoreWallet(50_000_000L, 50_000_000L);
            Assert.IsTrue(sim.Economy.TryPurchaseTool(PlayableToolId.Bucket));
            Assert.IsTrue(sim.Economy.TryPurchaseTool(PlayableToolId.Suitcase));
            Assert.IsTrue(sim.Economy.TryPurchaseTool(PlayableToolId.GemVac));

            using var composition = new VerticalSliceRuntimeComposition(sim, includeFoundationCatalogs: false);
            bool inputAllowed = true;
            var bridge = new VerticalSliceToolUseBridge(composition.Toolbelt, () => inputAllowed);

            // Equip click tool (Bucket): hold events for Bucket must NOT activate hold streaming.
            bridge.OnToolEquipped(SpikeToolIds.Bucket);
            Assert.AreEqual(PlayableToolId.Bucket, sim.Economy.EquippedTool);
            bridge.OnToolUseStarted(SpikeToolIds.Bucket);
            bridge.OnToolUseHeld(SpikeToolIds.Bucket);
            Assert.IsFalse(bridge.IsHoldActive, "Click tool must never activate hold streaming.");

            // Stale pulse for another click tool (Hands) while Bucket is equipped must be ignored.
            bridge.OnToolUsePulsed(SpikeToolIds.Hands);
            Assert.IsFalse(bridge.HasPendingClickBurst);
            Assert.AreEqual(0, bridge.ClickPulseCount);

            // Valid click pulse for Bucket is consumed exactly once (no double count).
            bridge.OnToolUsePulsed(SpikeToolIds.Bucket);
            Assert.AreEqual(1, bridge.ClickPulseCount);
            Assert.IsTrue(bridge.HasPendingClickBurst);
            Assert.IsTrue(bridge.ConsumeClickBurst());
            Assert.IsFalse(bridge.ConsumeClickBurst());
            Assert.IsFalse(bridge.HasPendingClickBurst);

            // Switch to hold tool (GemVac): pending click burst is cleared; click pulse for GemVac is rejected.
            bridge.OnToolUsePulsed(SpikeToolIds.Bucket);
            Assert.IsTrue(bridge.HasPendingClickBurst);
            bridge.OnToolEquipped(SpikeToolIds.GemVac);
            Assert.IsFalse(bridge.HasPendingClickBurst, "Equipping a new tool must clear any pending click burst.");
            bridge.OnToolUsePulsed(SpikeToolIds.GemVac);
            Assert.IsFalse(bridge.HasPendingClickBurst, "Hold tool must never queue a click burst.");

            // Hold streaming starts, continues, and stops cleanly.
            bridge.OnToolUseStarted(SpikeToolIds.GemVac);
            Assert.IsTrue(bridge.IsHoldActive);
            bridge.OnToolUseHeld(SpikeToolIds.GemVac);
            Assert.IsTrue(bridge.IsHoldActive);

            // Switching back to Bucket while holding cancels hold immediately.
            bridge.OnToolEquipped(SpikeToolIds.Bucket);
            Assert.IsFalse(bridge.IsHoldActive);
        }

        [Test]
        public void ToolUseBridge_CursorUnlockAndMenuTransitionNeverResumeStaleHoldOrClick()
        {
            var sim = new GameSimulation();
            sim.Economy.RestoreWallet(50_000_000L, 50_000_000L);
            Assert.IsTrue(sim.Economy.TryPurchaseTool(PlayableToolId.Bucket));
            Assert.IsTrue(sim.Economy.TryPurchaseTool(PlayableToolId.Suitcase));
            Assert.IsTrue(sim.Economy.TryPurchaseTool(PlayableToolId.GemVac));

            using var composition = new VerticalSliceRuntimeComposition(sim, includeFoundationCatalogs: false);
            bool inputAllowed = true;
            var bridge = new VerticalSliceToolUseBridge(composition.Toolbelt, () => inputAllowed);

            // Start hold with GemVac, then unlock cursor (e.g. ESC/Alt-Tab) WITHOUT OnToolUseStopped.
            bridge.OnToolEquipped(SpikeToolIds.GemVac);
            bridge.OnToolUseStarted(SpikeToolIds.GemVac);
            Assert.IsTrue(bridge.IsHoldActive);

            inputAllowed = false;
            Assert.IsFalse(bridge.IsHoldActive);

            // Re-lock cursor without pressing LMB: stale hold must NOT resume!
            inputAllowed = true;
            Assert.IsFalse(bridge.IsHoldActive, "Stale hold must not resume after cursor unlock/relock.");

            // Queue click burst with Bucket, unlock cursor before consumption, then relock: stale click must NOT fire!
            bridge.OnToolEquipped(SpikeToolIds.Bucket);
            bridge.OnToolUsePulsed(SpikeToolIds.Bucket);
            Assert.IsTrue(bridge.HasPendingClickBurst);

            inputAllowed = false;
            Assert.IsFalse(bridge.ConsumeClickBurst());

            inputAllowed = true;
            Assert.IsFalse(bridge.HasPendingClickBurst);
            Assert.IsFalse(bridge.ConsumeClickBurst());
        }

        [Test]
        public void RuntimeComposition_HoardHatchDestinationIsNoneAndDisposedCompositionSuppressesEvents()
        {
            var sim = new GameSimulation();
            using var composition = new VerticalSliceRuntimeComposition(sim, includeFoundationCatalogs: false);

            var hatchEvents = new List<HatchOpenedEvent>();
            var vfxEvents = new List<VisualEffectRequestedEvent>();
            var audioEvents = new List<AudioCueRequestedEvent>();
            using var hatchSub = composition.Events.Subscribe<HatchOpenedEvent>(e => hatchEvents.Add(e));
            using var vfxSub = composition.Events.Subscribe<VisualEffectRequestedEvent>(e => vfxEvents.Add(e));
            using var audioSub = composition.Events.Subscribe<AudioCueRequestedEvent>(e => audioEvents.Add(e));

            // NaN hitPosition must not publish non-finite VFX event.
            composition.NotifyClickExtraction(1, 3UL, new Vector3(float.NaN, 0f, float.PositiveInfinity));
            Assert.AreEqual(0, vfxEvents.Count);
            Assert.AreEqual(1, audioEvents.Count);

            // Hoard completion HatchOpenedEvent must have DestinationChamber == DataChamberId.None (not Hoard -> Hoard).
            var emptyReceipt = new SaleReceipt(new List<StealEveryGem.PlayableCore.SaleLine>(), 0L);
            composition.NotifyFenced(emptyReceipt, 1UL, hatchOpened: true, PlayableChamberId.Hoard);
            Assert.AreEqual(1, hatchEvents.Count);
            Assert.AreEqual(DataChamberId.Hoard, hatchEvents[0].Chamber);
            Assert.AreEqual(DataChamberId.None, hatchEvents[0].DestinationChamber);

            // After Dispose(), notifications and Tick() must be silent no-ops (no stale event leaks or crashes).
            int audioBeforeDispose = audioEvents.Count;
            composition.Dispose();
            composition.Dispose(); // idempotent
            composition.Tick(1.0 / 60.0);
            composition.NotifyClickExtraction(1, 5UL, Vector3.zero);
            composition.NotifyDenied();
            composition.NotifyDescend(PlayableChamberId.Strongroom);
            composition.NotifyPurchase("tool:Bucket", 100L);
            composition.NotifyBagFull(30UL);
            composition.NotifyFenced(emptyReceipt, 1UL, hatchOpened: false, PlayableChamberId.Vault);
            Assert.AreEqual(audioBeforeDispose, audioEvents.Count);
        }

        [Test]
        public void RuntimeComposition_AttachSimulationOnLoadAndNewGameLeavesNoStaleReferencesOrDuplicateEvents()
        {
            var sim1 = new GameSimulation();
            sim1.Economy.RestoreWallet(1_000_000L, 1_000_000L);
            Assert.IsTrue(sim1.Economy.TryPurchaseTool(PlayableToolId.Bucket));

            using var composition = new VerticalSliceRuntimeComposition(sim1, includeFoundationCatalogs: false);
            var toolEvents = new List<ActiveToolChangedEvent>();
            using var sub = composition.Events.Subscribe<ActiveToolChangedEvent>(e => toolEvents.Add(e));

            Assert.AreEqual(DataToolId.Bucket, composition.Toolbelt.ActiveTool);

            // Simulate New Game: attach fresh GameSimulation (only BareHands owned).
            var sim2 = new GameSimulation();
            composition.AttachSimulation(sim2);
            Assert.AreEqual(DataToolId.BareHands, composition.Toolbelt.ActiveTool);
            Assert.IsFalse(composition.Toolbelt.IsToolUnlocked(DataToolId.Bucket));
            Assert.IsFalse(composition.Toolbelt.TrySelectTool(DataToolId.Bucket));

            // Mutating sim1 must NOT affect composition.Toolbelt.
            Assert.IsTrue(sim1.Economy.TryEquip(PlayableToolId.BareHands));
            Assert.AreEqual(DataToolId.BareHands, composition.Toolbelt.ActiveTool);

            // Re-attaching a simulation with Bucket owned publishes exactly 1 ActiveToolChangedEvent on switch.
            var sim3 = new GameSimulation();
            sim3.Economy.RestoreWallet(1_000_000L, 1_000_000L);
            Assert.IsTrue(sim3.Economy.TryPurchaseTool(PlayableToolId.Bucket));
            composition.AttachSimulation(sim3);
            Assert.IsTrue(composition.Toolbelt.TrySelectTool(DataToolId.BareHands));
            Assert.AreEqual(1, toolEvents.Count);
            Assert.AreEqual(DataToolId.Bucket, toolEvents[0].PreviousTool);
            Assert.AreEqual(DataToolId.BareHands, toolEvents[0].ActiveTool);
        }
    }
}
