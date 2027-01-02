#nullable enable

using System;
using System.Collections.Generic;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.PlayableCore;
using StealEveryGem.Player.Spike;
using StealEveryGem.VerticalSlice;
using StealEveryGem.World.SpikeVault;
using UnityEngine;
using DataChamberId = StealEveryGem.Data.ChamberId;
using DataToolId = StealEveryGem.Data.ToolId;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

namespace StealEveryGem.Tests.VerticalSlice
{
    public sealed class VerticalSliceIntegrationAdapterTests
    {
        [Test]
        public void RuntimeComposition_InitializesFoundationCatalogsAndVerticalSliceServices()
        {
            var simulation = new GameSimulation();
            using var composition = new VerticalSliceRuntimeComposition(simulation);

            Assert.IsTrue(composition.Runtime.IsInitialized);
            Assert.IsTrue(composition.Runtime.IsStarted);
            Assert.IsNotNull(composition.Catalogs);
            Assert.AreEqual(15, composition.Catalogs!.Gems.Gems.Count);
            Assert.AreEqual(9, composition.Catalogs.Tools.Tools.Count);
            Assert.AreSame(composition.Toolbelt, composition.Runtime.Services.Resolve<IPlayerToolbelt>());
            Assert.AreSame(composition.AudioAdapter, composition.Runtime.Services.Resolve<VerticalSliceAudioEventAdapter>());
            Assert.AreSame(composition.CameraAdapter, composition.Runtime.Services.Resolve<VerticalSliceCameraFeelAdapter>());
            Assert.AreSame(composition.HudPresenter, composition.Runtime.Services.Resolve<VerticalSliceHudPresenter>());

            long initialTick = composition.Runtime.Clock.TickIndex;
            composition.Tick(1.0 / 60.0);
            Assert.AreEqual(initialTick + 1, composition.Runtime.Clock.TickIndex);
        }

        [Test]
        public void RuntimeComposition_InitializesVerticalSliceServicesAndClock()
        {
            var simulation = new GameSimulation();
            using var composition = new VerticalSliceRuntimeComposition(simulation, includeFoundationCatalogs: false);

            Assert.IsTrue(composition.Runtime.IsInitialized);
            Assert.IsTrue(composition.Runtime.IsStarted);
            Assert.AreSame(composition.Toolbelt, composition.Runtime.Services.Resolve<IPlayerToolbelt>());
            Assert.AreSame(composition.AudioAdapter, composition.Runtime.Services.Resolve<VerticalSliceAudioEventAdapter>());
            Assert.AreSame(composition.CameraAdapter, composition.Runtime.Services.Resolve<VerticalSliceCameraFeelAdapter>());
            Assert.AreSame(composition.HudPresenter, composition.Runtime.Services.Resolve<VerticalSliceHudPresenter>());

            long initialTick = composition.Runtime.Clock.TickIndex;
            composition.Tick(1.0 / 60.0);
            Assert.AreEqual(initialTick + 1, composition.Runtime.Clock.TickIndex);
        }

        [Test]
        public void IdMap_RoundTripsAllToolsChambersAndGems()
        {
            for (int i = 0; i < EconomyCatalog.ToolCount; i++)
            {
                var playable = (PlayableToolId)i;
                DataToolId dataTool = VerticalSliceIdMap.ToDataToolId(playable);
                Assert.IsTrue(VerticalSliceIdMap.TryToPlayableToolId(dataTool, out PlayableToolId roundTripped));
                Assert.AreEqual(playable, roundTripped);

                string spikeId = VerticalSliceIdMap.ToSpikeToolId(playable);
                Assert.IsTrue(VerticalSliceIdMap.TryParseSpikeToolId(spikeId, out PlayableToolId fromSpike));
                Assert.AreEqual(playable, fromSpike);
            }

            Assert.AreEqual(DataChamberId.Vault, VerticalSliceIdMap.ToDataChamberId(PlayableChamberId.Vault));
            Assert.AreEqual(DataChamberId.Strongroom, VerticalSliceIdMap.ToDataChamberId(PlayableChamberId.Strongroom));
            Assert.AreEqual(DataChamberId.Hoard, VerticalSliceIdMap.ToDataChamberId(PlayableChamberId.Hoard));
            Assert.AreEqual(GemId.Sapphire, VerticalSliceIdMap.ToDataGemId(GemTypeId.Sapphire));
            Assert.AreEqual(GemId.RedDiamond, VerticalSliceIdMap.ToDataGemId(GemTypeId.RedDiamond));
        }

        [Test]
        public void ToolbeltAndToolUseBridge_SyncSelectionAndGateClickHoldEvents()
        {
            var simulation = new GameSimulation();
            simulation.Economy.RestoreWallet(10_000_000L, 10_000_000L);
            Assert.IsTrue(simulation.Economy.TryPurchaseTool(PlayableToolId.Bucket));

            using var composition = new VerticalSliceRuntimeComposition(simulation, includeFoundationCatalogs: false);
            var toolEvents = new List<ActiveToolChangedEvent>();
            using var sub = composition.Events.Subscribe<ActiveToolChangedEvent>(e => toolEvents.Add(e));

            bool inputAllowed = false;
            var bridge = new VerticalSliceToolUseBridge(composition.Toolbelt, () => inputAllowed);

            // TryPurchaseTool auto-equips Bucket; switch to BareHands and back to Bucket to verify ActiveToolChangedEvent.
            Assert.AreEqual(PlayableToolId.Bucket, simulation.Economy.EquippedTool);
            bridge.OnToolEquipped(SpikeToolIds.Hands);
            Assert.AreEqual(PlayableToolId.BareHands, simulation.Economy.EquippedTool);
            bridge.OnToolEquipped(SpikeToolIds.Bucket);
            Assert.AreEqual(PlayableToolId.Bucket, simulation.Economy.EquippedTool);
            Assert.AreEqual(DataToolId.Bucket, composition.Toolbelt.ActiveTool);
            Assert.AreEqual(2, toolEvents.Count);
            Assert.AreEqual(DataToolId.Bucket, toolEvents[0].PreviousTool);
            Assert.AreEqual(DataToolId.BareHands, toolEvents[0].ActiveTool);
            Assert.AreEqual(DataToolId.BareHands, toolEvents[1].PreviousTool);
            Assert.AreEqual(DataToolId.Bucket, toolEvents[1].ActiveTool);

            // Input blocked (cursor unlocked) must suppress click bursts and holds.
            bridge.OnToolUsePulsed(SpikeToolIds.Bucket);
            Assert.IsFalse(bridge.HasPendingClickBurst);
            Assert.IsFalse(bridge.ConsumeClickBurst());

            bridge.OnToolUseStarted(SpikeToolIds.GemVac);
            Assert.IsFalse(bridge.IsHoldActive);

            // Input allowed (cursor locked) must deliver click bursts once and track hold state.
            inputAllowed = true;
            bridge.OnToolUsePulsed(SpikeToolIds.Bucket);
            Assert.IsTrue(bridge.HasPendingClickBurst);
            Assert.IsTrue(bridge.ConsumeClickBurst());
            Assert.IsFalse(bridge.ConsumeClickBurst());

            bridge.OnToolUseStarted(SpikeToolIds.GemVac);
            Assert.IsTrue(bridge.IsHoldActive);
            bridge.OnToolUseHeld(SpikeToolIds.GemVac);
            Assert.IsTrue(bridge.IsHoldActive);
            bridge.OnToolUseStopped(SpikeToolIds.GemVac);
            Assert.IsFalse(bridge.IsHoldActive);

            PlayerToolbeltSnapshot snapshot = composition.Toolbelt.CaptureState();
            Assert.AreEqual(DataToolId.Bucket, snapshot.ActiveTool);
            Assert.AreEqual(2, snapshot.UnlockedTools.Length);
        }

        [Test]
        public void AudioAndCameraAdapters_RouteEventsFromCompositionToSinks()
        {
            var simulation = new GameSimulation();
            using var composition = new VerticalSliceRuntimeComposition(simulation, includeFoundationCatalogs: false);

            var audioSink = new RecordingAudioSink();
            var cameraSink = new RecordingCameraSink();
            composition.AudioAdapter.AttachSink(audioSink);
            composition.CameraAdapter.AttachSink(cameraSink);

            var vfxEvents = new List<VisualEffectRequestedEvent>();
            using var vfxSub = composition.Events.Subscribe<VisualEffectRequestedEvent>(e => vfxEvents.Add(e));

            composition.NotifyClickExtraction(toolPower: 2, extractedCount: 7UL, hitPosition: new Vector3(1f, 0f, -1f));
            Assert.AreEqual(1, audioSink.DigPitches.Count);
            Assert.AreEqual(0.82f + 2 * 0.045f, audioSink.DigPitches[0], 0.0001f);
            Assert.AreEqual(1, cameraSink.KickCount);
            Assert.AreEqual(1, vfxEvents.Count);

            composition.NotifyHoldDigAudio(toolPower: 4);
            Assert.AreEqual(2, audioSink.DigPitches.Count);

            composition.NotifyBagFull(30UL);
            Assert.AreEqual(1, audioSink.BagFullCount);

            composition.NotifyDenied();
            Assert.AreEqual(1, audioSink.DeniedCount);

            composition.NotifyPurchase("tool:Bucket", 420_000L);
            Assert.AreEqual(1, audioSink.PurchaseCount);
            Assert.AreEqual(2, cameraSink.KickCount);

            // Extract and fence through deterministic simulation, then publish fence notification.
            ulong extracted = simulation.ExtractBurst();
            Assert.AreEqual(3UL, extracted);
            SaleReceipt receipt = simulation.FenceBag();
            composition.NotifyFenced(receipt, 3UL, hatchOpened: false, PlayableChamberId.Vault);

            Assert.AreEqual(1, audioSink.FenceGemCounts.Count);
            Assert.AreEqual(1UL, audioSink.FenceGemCounts[0]);
            Assert.AreEqual(3, cameraSink.KickCount);

            composition.NotifyFacetCut("stronger_hands_1", 1UL);
            Assert.AreEqual(2, audioSink.PurchaseCount);
            Assert.AreEqual(4, cameraSink.KickCount);

            composition.NotifyDescend(PlayableChamberId.Strongroom);
            Assert.AreEqual(1, audioSink.DescendCount);
            Assert.AreEqual(5, cameraSink.KickCount);
        }

        [Test]
        public void AdaptiveAudioSink_ReceivesExactRoutingWithoutLegacyFallbackCues()
        {
            var simulation = new GameSimulation();
            using var composition = new VerticalSliceRuntimeComposition(simulation, includeFoundationCatalogs: false);
            var sink = new RecordingAdaptiveAudioSink();
            composition.AudioAdapter.AttachSink(sink);

            var audioEvents = new List<AudioCueRequestedEvent>();
            using var audioSub = composition.Events.Subscribe<AudioCueRequestedEvent>(e => audioEvents.Add(e));

            var digPosition = new Vector3(1f, 0f, -1f);
            composition.NotifySliceAudioContext(PlayableChamberId.Strongroom, PlayableToolId.GemVac, 120UL, 200UL, false, true, false);
            composition.NotifyDiggingState(true, digPosition, PlayableToolId.GemVac, 0.6f);
            composition.NotifyGemsCollected(PlayableChamberId.Strongroom, PlayableToolId.GemVac, 42UL, digPosition, Vector3.up, 0.25f, 1234);
            composition.NotifyClickExtraction(toolPower: 2, extractedCount: 7UL, hitPosition: digPosition, tool: PlayableToolId.Bucket);
            composition.NotifyHoldDigAudio(toolPower: 4, hitPosition: digPosition, tool: PlayableToolId.GemVac);

            Assert.AreEqual(1, sink.ContextCount);
            Assert.AreEqual(1, sink.DiggingStateCount);
            Assert.AreEqual(42UL, sink.LastCollectedCount);
            Assert.AreEqual(2, sink.PositionalDigCount);
            Assert.AreEqual(PlayableToolId.Bucket, sink.FirstDigTool);
            Assert.AreEqual(PlayableToolId.GemVac, sink.LastDigTool);
            Assert.AreEqual(0, sink.DigPitches.Count, "Adaptive positional dig routing should suppress the coarse legacy fallback cue.");
            Assert.AreEqual(0, audioEvents.Count);

            composition.NotifyBagFull(30UL);
            composition.NotifyPurchase("tool:Bucket", 420_000L);
            composition.NotifyFacetCut("stronger_hands_1", 1UL, 2, true);
            composition.NotifyDescend(PlayableChamberId.Hoard, digPosition);

            Assert.AreEqual(30UL, sink.LastBagCapacity);
            Assert.AreEqual("tool:Bucket", sink.LastOfferId);
            Assert.AreEqual(420_000L, sink.LastPaidCents);
            Assert.AreEqual("stronger_hands_1", sink.LastFacetId);
            Assert.AreEqual(2, sink.LastCutsInStone);
            Assert.IsTrue(sink.LastStoneComplete);
            Assert.AreEqual(PlayableChamberId.Hoard, sink.LastDescendDestination);
            Assert.IsTrue(sink.LastDescendSpatial);
            Assert.AreEqual(0, sink.PurchaseCount);
            Assert.AreEqual(0, sink.BagFullCount);
            Assert.AreEqual(0, sink.DescendCount);
            Assert.AreEqual(0, audioEvents.Count);

            Assert.AreEqual(3UL, simulation.ExtractBurst());
            SaleReceipt receipt = simulation.FenceBag();
            string saveAfterFence = SaveGameSerializer.CaptureJson(simulation);
            composition.NotifyFenced(receipt, 3UL, hatchOpened: true, PlayableChamberId.Vault, fencePosition: digPosition);

            Assert.AreSame(receipt, sink.LastReceipt);
            Assert.AreEqual(digPosition, sink.LastFencePosition);
            Assert.IsTrue(sink.LastFenceSpatial);
            Assert.AreEqual(1, sink.ChamberEmptiedCount);
            Assert.AreEqual(0, sink.FenceGemCounts.Count);
            Assert.AreEqual(0, audioEvents.Count);

            composition.NotifyDenied();
            Assert.AreEqual(1, sink.DeniedCount, "Denied still uses the legacy vertical-slice cue event path.");
            Assert.AreEqual(1, audioEvents.Count);
            Assert.AreEqual(VerticalSliceAudioCues.Denied, audioEvents[0].CueId);

            composition.NotifyAudioLifecycleReset();
            Assert.AreEqual(1, sink.ResetCount);
            Assert.AreEqual(saveAfterFence, SaveGameSerializer.CaptureJson(simulation), "Composition audio notifications must remain presentation-only.");
        }

        [Test]
        public void HudPresenter_BuildsAccurateStateAndReactsToEventBusNotifications()
        {
            var simulation = new GameSimulation();
            using var composition = new VerticalSliceRuntimeComposition(simulation, includeFoundationCatalogs: false);

            VerticalSliceHudState initial = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: false, nearMarket: false, digTargetValid: true, currentTimeSeconds: 1f));

            Assert.AreEqual("MONEY   $0.00", initial.WalletText);
            Assert.AreEqual("BAG     0 / 30", initial.BagText);
            Assert.AreEqual(0f, initial.BagFillRatio, 0.0001f);
            Assert.AreEqual("CLICK LMB — STEAL GEMS", initial.PromptText);
            Assert.IsTrue(initial.CrosshairTargetValid);
            Assert.IsFalse(initial.HasActiveStatus);

            // Bag full event automatically sets status message and updates prompt.
            for (int i = 0; i < 10; i++)
            {
                Assert.AreEqual(3UL, simulation.ExtractBurst());
                simulation.Tick(30);
            }

            composition.NotifyBagFull(simulation.Economy.BagCapacity);
            VerticalSliceHudState fullState = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: false, nearMarket: false, digTargetValid: true, currentTimeSeconds: 2f));

            Assert.IsTrue(fullState.IsBagFull);
            Assert.AreEqual(1f, fullState.BagFillRatio, 0.0001f);
            Assert.AreEqual("BAG FULL — GO TO THE GREEN FENCE MACHINE", fullState.PromptText);
            Assert.IsTrue(fullState.HasActiveStatus);
            Assert.IsTrue(fullState.StatusMessage.Contains("Bag full"));

            // Near fence shows exact count prompt.
            VerticalSliceHudState fenceState = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: true, nearMarket: false, digTargetValid: false, currentTimeSeconds: 2f));
            Assert.AreEqual("E — FENCE 30 GEMS", fenceState.PromptText);

            // Near market shows next tool and next bag.
            VerticalSliceHudState marketState = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: false, nearMarket: true, digTargetValid: false, currentTimeSeconds: 2f));
            Assert.IsTrue(marketState.PromptText.Contains("E BUY BUCKET"));
            Assert.IsTrue(marketState.PromptText.Contains("R BUY POUCH"));

            // Status message expires after duration; while bag is still full, prompt stays on fencing.
            VerticalSliceHudState expired = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: false, nearMarket: false, digTargetValid: false, currentTimeSeconds: 10f));
            Assert.IsFalse(expired.HasActiveStatus);
            Assert.AreEqual("BAG FULL — GO TO THE GREEN FENCE MACHINE", expired.PromptText);

            // After fencing, aiming away from the pit shows the aim prompt, and hold tools switch to HOLD LMB.
            simulation.Economy.RestoreWallet(100_000_000L, 100_000_000L);
            simulation.FenceBag();
            VerticalSliceHudState aimPrompt = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: false, nearMarket: false, digTargetValid: false, currentTimeSeconds: 10f));
            Assert.AreEqual("AIM INTO THE GEM PIT", aimPrompt.PromptText);
            Assert.IsTrue(simulation.Economy.TryPurchaseTool(PlayableToolId.Bucket));
            Assert.IsTrue(simulation.Economy.TryPurchaseTool(PlayableToolId.Suitcase));
            Assert.IsTrue(simulation.Economy.TryPurchaseTool(PlayableToolId.GemVac));
            Assert.IsTrue(composition.Toolbelt.TrySelectTool(DataToolId.GemVac));

            VerticalSliceHudState holdState = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: false, nearMarket: false, digTargetValid: true, currentTimeSeconds: 10f));
            Assert.AreEqual("HOLD LMB — STEAL GEMS", holdState.PromptText);

            // Facets and hatch prompts reflect authoritative carat balance and hatch state.
            VerticalSliceHudState facetsPrompt = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: false, nearMarket: false, digTargetValid: false, currentTimeSeconds: 10f, nearFacets: true));
            Assert.IsTrue(facetsPrompt.PromptText.StartsWith("E — OPEN FACETS BOARD ("));

            VerticalSliceHudState sealedHatchPrompt = composition.HudPresenter.BuildState(
                simulation,
                new VerticalSliceHudContext(nearFence: false, nearMarket: false, digTargetValid: false, currentTimeSeconds: 10f, nearHatch: true));
            Assert.IsTrue(sealedHatchPrompt.PromptText.StartsWith("DESCENT ROPE — HATCH SEALED,"));
            Assert.IsTrue(sealedHatchPrompt.PromptText.Contains("999,970 GEMS REMAIN"));
        }

        [Test]
        public void VaultLayoutAdapter_ResolvesStationMountsFromArchitectureAnchors()
        {
            var anchors = new[]
            {
                new VerticalSliceVaultAnchorRecord(VaultAnchorRole.FenceStation, new Vector3(4.8f, 0.08f, 8.9f), "FenceStation"),
                new VerticalSliceVaultAnchorRecord(VaultAnchorRole.BlackMarketWall, new Vector3(14.82f, 1.35f, 3.8f), "BlackMarketWall"),
                new VerticalSliceVaultAnchorRecord(VaultAnchorRole.FacetsBoard, new Vector3(-14.82f, 1.45f, -2.8f), "FacetsBoard"),
                new VerticalSliceVaultAnchorRecord(VaultAnchorRole.Hatch, new Vector3(1.3f, -7.15f, 0.15f), "HatchCenter")
            };

            VerticalSliceVaultLayout layout = VerticalSliceVaultLayoutAdapter.ResolveFromAnchors(
                anchors,
                pitHalfWidth: 8.6f,
                pitHalfDepth: 5.5f,
                architectureValidated: true);

            Assert.IsTrue(layout.ArchitectureValidated);
            Assert.AreEqual(4, layout.AnchorCount);
            Assert.AreEqual(4.8f, layout.FencePosition.x, 0.001f);
            Assert.AreEqual(8.9f, layout.FencePosition.z, 0.001f);
            Assert.AreEqual(14.15f, layout.MarketPosition.x, 0.001f);
            Assert.AreEqual(0.08f, layout.MarketPosition.y, 0.001f);
            Assert.AreEqual(3.8f, layout.MarketPosition.z, 0.001f);
            Assert.AreEqual(-14.15f, layout.FacetsPosition.x, 0.001f);
            Assert.AreEqual(0.08f, layout.FacetsPosition.y, 0.001f);
            Assert.AreEqual(-2.8f, layout.FacetsPosition.z, 0.001f);
            Assert.AreEqual(9.35f, layout.DescentRopePosition.x, 0.001f);
            Assert.AreEqual(0.08f, layout.DescentRopePosition.y, 0.001f);
            Assert.AreEqual(-1.6f, layout.DescentRopePosition.z, 0.001f);
            Assert.AreEqual(8.6f, layout.PitHalfWidth, 0.001f);
            Assert.AreEqual(5.5f, layout.PitHalfDepth, 0.001f);
        }

        [Test]
        public void AttachSimulation_PreservesDeterministicSaveRestoreThroughComposition()
        {
            var original = new GameSimulation();
            using var composition = new VerticalSliceRuntimeComposition(original, includeFoundationCatalogs: false);

            Assert.AreEqual(3UL, original.ExtractBurst());
            original.Tick(30);
            Assert.AreEqual(3UL, original.ExtractBurst());
            SaleReceipt receipt = original.FenceBag();
            Assert.AreEqual(6_000L, receipt.TotalCents);

            string json = SaveGameSerializer.CaptureJson(original);
            GameSimulation restored = SaveGameSerializer.RestoreJson(json);
            composition.AttachSimulation(restored);

            Assert.AreEqual(6_000L, restored.Economy.WalletCents);
            Assert.AreEqual(999_994UL, restored.Vault.Remaining(PlayableChamberId.Vault));
            Assert.AreEqual(DataToolId.BareHands, composition.Toolbelt.ActiveTool);

            VerticalSliceHudState hud = composition.HudPresenter.BuildState(
                restored,
                new VerticalSliceHudContext(false, false, false, 1f));
            Assert.AreEqual("MONEY   $60.00", hud.WalletText);
        }

        private class RecordingAudioSink : IVerticalSliceAudioSink
        {
            public List<float> DigPitches { get; } = new List<float>();
            public List<ulong> FenceGemCounts { get; } = new List<ulong>();
            public int PurchaseCount { get; private set; }
            public int DeniedCount { get; private set; }
            public int BagFullCount { get; private set; }
            public int DescendCount { get; private set; }

            public void PlayDig(float pitch) => DigPitches.Add(pitch);
            public void PlayFence(ulong gemCount) => FenceGemCounts.Add(gemCount);
            public void PlayPurchase() => PurchaseCount++;
            public void PlayDenied() => DeniedCount++;
            public void PlayBagFull() => BagFullCount++;
            public void PlayDescend() => DescendCount++;
        }

        private sealed class RecordingAdaptiveAudioSink : RecordingAudioSink, IVerticalSliceAdaptiveAudioSink
        {
            public int ContextCount { get; private set; }
            public int DiggingStateCount { get; private set; }
            public ulong LastCollectedCount { get; private set; }
            public int PositionalDigCount { get; private set; }
            public PlayableToolId FirstDigTool { get; private set; }
            public PlayableToolId LastDigTool { get; private set; }
            public SaleReceipt? LastReceipt { get; private set; }
            public Vector3 LastFencePosition { get; private set; }
            public bool LastFenceSpatial { get; private set; }
            public int ChamberEmptiedCount { get; private set; }
            public ulong LastBagCapacity { get; private set; }
            public string LastOfferId { get; private set; } = string.Empty;
            public long LastPaidCents { get; private set; }
            public string LastFacetId { get; private set; } = string.Empty;
            public int LastCutsInStone { get; private set; }
            public bool LastStoneComplete { get; private set; }
            public PlayableChamberId LastDescendDestination { get; private set; }
            public bool LastDescendSpatial { get; private set; }
            public int ResetCount { get; private set; }

            public void SetListenerTransform(Transform listener)
            {
            }

            public void UpdateSliceContext(PlayableChamberId chamber, PlayableToolId equippedTool, ulong remainingGems, ulong totalGems, bool menuOpen, bool hatchOpen, bool heistComplete)
            {
                ContextCount++;
            }

            public void SetDigging(bool digging, Vector3 position, PlayableToolId tool, float toolPower01)
            {
                DiggingStateCount++;
            }

            public void NotifyGemsCollected(PlayableChamberId chamber, PlayableToolId tool, ulong gemCount, Vector3 sourcePosition, Vector3 destinationPosition, float durationSeconds, int deterministicSeed)
            {
                LastCollectedCount = gemCount;
            }

            public void PlayDig(Vector3 position, float pitch, PlayableToolId tool, bool spatial, float volumeScale)
            {
                if (PositionalDigCount == 0)
                {
                    FirstDigTool = tool;
                }

                LastDigTool = tool;
                PositionalDigCount++;
            }

            public void PlayFence(SaleReceipt receipt, Vector3 position, bool spatial)
            {
                LastReceipt = receipt;
                LastFencePosition = position;
                LastFenceSpatial = spatial;
            }

            public void PlayChamberEmptied(PlayableChamberId chamber)
            {
                ChamberEmptiedCount++;
            }

            public void PlayPurchase(string offerId, long paidCents)
            {
                LastOfferId = offerId;
                LastPaidCents = paidCents;
            }

            public void PlayFacetCut(string facetId, int totalCutsInStone, bool stoneComplete)
            {
                LastFacetId = facetId;
                LastCutsInStone = totalCutsInStone;
                LastStoneComplete = stoneComplete;
            }

            public void PlayBagFull(ulong capacity)
            {
                LastBagCapacity = capacity;
            }

            public void PlayDescend(Vector3 ropePosition, PlayableChamberId destinationChamber, bool spatial)
            {
                LastDescendDestination = destinationChamber;
                LastDescendSpatial = spatial;
            }

            public void ResetSliceState()
            {
                ResetCount++;
            }
        }

        private sealed class RecordingCameraSink : IVerticalSliceCameraImpulseSink
        {
            public int KickCount { get; private set; }

            public void AddKick(Vector3 positionImpulse, Vector3 rotationImpulseDegreesPerSecond, float fovImpulseDegreesPerSecond)
            {
                KickCount++;
            }
        }
    }
}
