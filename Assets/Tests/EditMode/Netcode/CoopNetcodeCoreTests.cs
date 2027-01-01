#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;
using NUnit.Framework;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Netcode;

namespace StealEveryGem.Tests.Netcode
{
    public sealed class CoopNetcodeCoreTests
    {
        [Test]
        public void CompressedExcavationBatch_RoundTripsExactEvents_AndRejectsCorruption()
        {
            var codec = new CompressedExcavationBatchCodec();
            var actor = new CoopPlayerKey("player.one");
            var events = new[]
            {
                CreateEvent(actor, 1UL, 10L, GemId.Sapphire, 12L),
                CreateEvent(actor, 2UL, 11L, GemId.Ruby, 3L),
                CreateEvent(actor, 3UL, 12L, GemId.Diamond, 1L)
            };
            byte[] buffer = new byte[512];
            int encoded = codec.Encode(events, events.Length, 3UL, buffer);
            var decoded = new CoopExcavationEvent[4];
            Assert.IsTrue(codec.TryDecode(buffer, encoded, decoded, out int count, out ulong highWatermark));
            Assert.AreEqual(events.Length, count);
            Assert.AreEqual(3UL, highWatermark);
            for (int i = 0; i < events.Length; i++)
            {
                Assert.AreEqual(events[i].Sequence, decoded[i].Sequence);
                Assert.AreEqual(events[i].ServerTick, decoded[i].ServerTick);
                Assert.AreEqual(events[i].Actor, decoded[i].Actor);
                Assert.AreEqual(events[i].ActionId, decoded[i].ActionId);
                Assert.AreEqual(events[i].ExtractedTotal, decoded[i].ExtractedTotal);
                Assert.AreEqual(events[i].Extracted, decoded[i].Extracted);
                Assert.AreEqual(events[i].PresentationSeed, decoded[i].PresentationSeed);
            }

            buffer[Math.Min(20, encoded - 5)] ^= 0x5A;
            Assert.IsFalse(codec.TryDecode(buffer, encoded, decoded, out _, out _));
        }

        [Test]
        public void ActionDedupeWindow_AcceptsInWindowOutOfOrderIds_WithoutLosingNewest()
        {
            var window = new ActionDedupeWindow();
            Assert.IsTrue(window.TryAccept(10UL));
            Assert.IsTrue(window.TryAccept(7UL));
            Assert.AreEqual(10UL, window.NewestActionId);
            Assert.IsTrue(window.HasSeen(7UL));
            Assert.IsFalse(window.TryAccept(7UL));
            Assert.IsTrue(window.TryAccept(11UL));
            Assert.IsTrue(window.HasSeen(10UL));
            Assert.IsFalse(window.TryAccept(0UL));
        }

        [Test]
        public void PlayerRegistry_ReconnectAdoptsStableKey_AndDoesNotDuplicateSlotOrBag()
        {
            var registry = new CoopPlayerRegistry();
            var key = new CoopPlayerKey("stable.alice");
            var hello = new CoopHello(1, 1, key, "Alice", 0UL, 1U);
            Assert.IsTrue(registry.TryConnect(hello, 10L, true, out CoopPlayerRunState? initial, out _));
            Assert.NotNull(initial);
            CoopGemComposition bag = initial!.BagContents;
            bag.SetCount(GemId.Sapphire, 9L);
            initial.BagContents = bag;
            initial.LastAppliedActionId = 44UL;
            int slot = initial.Slot;
            Assert.IsTrue(registry.MarkDisconnected(key, 20L));
            Assert.IsTrue(registry.TryConnect(hello, 30L, true, out CoopPlayerRunState? adopted, out _));
            Assert.NotNull(adopted);
            Assert.AreEqual(slot, adopted!.Slot);
            Assert.AreEqual(1, registry.RegisteredCount);
            Assert.AreEqual(9L, adopted.BagContents.GetCount(GemId.Sapphire));
            Assert.AreEqual(44UL, adopted.LastAppliedActionId);
        }

        [Test]
        public void AutomationOwnership_DisconnectParksAndReconnectRestoresStableOwner()
        {
            var ownership = new AutomationOwnershipRegistry();
            ownership.RegisterPlayerUnits(1, 1);
            var unit = new MachineInstanceId(MachineKind.Phantom, ChamberId.None, 0);
            var key = new CoopPlayerKey("stable.owner");
            Assert.IsTrue(ownership.TryAssign(unit, key, 0, 1U, 10L, 100L));
            Assert.IsTrue(ownership.CanControl(unit, key, 1U, 20L));
            ownership.MarkOwnerDisconnected(key);
            Assert.IsFalse(ownership.CanControl(unit, key, 1U, 20L));
            ownership.MarkOwnerReconnected(key, 1U, 30L, 100L);
            Assert.IsTrue(ownership.CanControl(unit, key, 1U, 31L));
            ownership.Tick(132L);
            Assert.IsFalse(ownership.CanControl(unit, key, 1U, 132L));
        }

        [Test]
        public void LoopbackHarness_ExtractsThroughAuthority_CompressesEvent_AndCheckpointDigestMatches()
        {
            var config = CoopNetworkConfig.CreateDefault();
            var serverLedger = new TestGemLedger();
            var serverInventory = new TestInventoryService();
            var clientLedger = new TestGemLedger();
            var clientInventory = new TestInventoryService();
            var serverGateway = new FoundationCoopSimulationGateway(serverLedger, serverInventory, null, null);
            var clientGateway = new FoundationCoopSimulationGateway(clientLedger, clientInventory, null, null);
            var harness = new CoopLoopbackHarness(config, serverGateway, clientGateway, new ManagedJsonSerializer());
            harness.Authority.StartRun(77UL, 1U, 123456UL);
            var key = new CoopPlayerKey("loop.player");
            CoopHelloResult hello = harness.ConnectLocalPlayer(key, "Loop");
            Assert.IsTrue(hello.Accepted, hello.Message);

            var command = new CoopClientCommand
            {
                Kind = CoopClientCommandKind.Excavation,
                Excavation = new CoopExcavationAction(
                    hello.RunEpoch,
                    hello.AuthorityEpoch,
                    key,
                    1UL,
                    new GemChunkCoordinate(ChamberId.Vault, 0, 0, 0),
                    1000U,
                    5L,
                    ExcavationMode.Volume,
                    ExcavationSourceKind.PlayerTool,
                    ToolId.BareHands,
                    GemId.None)
            };
            CoopAuthorityCommandResult result = harness.SubmitThroughCommandCodec(command);
            Assert.IsTrue(result.Accepted, result.FailureReason);
            Assert.IsTrue(result.HasExcavationEvent);
            Assert.AreEqual(5L, result.ExcavationEvent.ExtractedTotal);
            Assert.AreEqual(1, harness.PumpEventBatches());
            Assert.AreEqual(1UL, harness.Client.LastContiguousSequence);
            Assert.AreEqual(CoopCheckpointValidation.Match, harness.ValidateCheckpointRoundTrip());
            Assert.AreEqual(95L, serverLedger.Remaining);
            Assert.AreEqual(5L, serverInventory.GetOrCreateBag(0, 30L).UsedCapacity);
        }

        [Test]
        public void LoopbackHarness_SnapshotRoundTrip_ReassemblesAcknowledgesAndAppliesExactLedgerState()
        {
            var config = CoopNetworkConfig.CreateDefault();
            var serverLedger = new TestGemLedger();
            var serverInventory = new TestInventoryService();
            var clientLedger = new TestGemLedger();
            var clientInventory = new TestInventoryService();
            var serverGateway = new FoundationCoopSimulationGateway(serverLedger, serverInventory, null, null);
            var clientGateway = new FoundationCoopSimulationGateway(clientLedger, clientInventory, null, null);
            var harness = new CoopLoopbackHarness(config, serverGateway, clientGateway, new ManagedJsonSerializer());
            harness.Authority.StartRun(78UL, 1U, 99UL);
            var key = new CoopPlayerKey("snapshot.player");
            CoopHelloResult hello = harness.ConnectLocalPlayer(key, "Snapshot");
            Assert.IsTrue(hello.Accepted, hello.Message);

            serverLedger.Remaining = 91L;
            serverLedger.RemainingSapphires = 91L;
            CoopLoopbackSnapshotResult snapshot = harness.RunSnapshotRoundTrip(key);
            Assert.IsTrue(snapshot.Success, snapshot.Error);
            Assert.Greater(snapshot.BlockCount, 0);
            Assert.Greater(snapshot.FragmentCount, 0);
            Assert.Greater(snapshot.AckCount, 0);
            Assert.AreEqual(91L, clientLedger.Remaining);
            Assert.AreEqual(91L, clientLedger.RemainingSapphires);
        }

        [Test]
        public void Authority_RejectsUnownedToolSelection_AndAllowsProgressionProviderApproval()
        {
            var config = CoopNetworkConfig.CreateDefault();
            var serverLedger = new TestGemLedger();
            var serverInventory = new TestInventoryService();
            var serverGateway = new FoundationCoopSimulationGateway(serverLedger, serverInventory, null, null);
            var harness = new CoopLoopbackHarness(config, serverGateway, serverGateway, new ManagedJsonSerializer());
            harness.Authority.StartRun(91UL, 1U, 55UL);
            var key = new CoopPlayerKey("tool.player");
            Assert.IsTrue(harness.ConnectLocalPlayer(key, "Tools").Accepted);
            var selectBucket = new CoopClientCommand { Kind = CoopClientCommandKind.SelectTool, Player = key, Tool = ToolId.Bucket };
            Assert.IsFalse(harness.SubmitThroughCommandCodec(selectBucket).Accepted);

            var ownedGateway = new FoundationCoopSimulationGateway(serverLedger, serverInventory, null, null, 30L, new TestToolOwnership());
            var ownedHarness = new CoopLoopbackHarness(config, ownedGateway, ownedGateway, new ManagedJsonSerializer());
            ownedHarness.Authority.StartRun(91UL, 1U, 55UL);
            Assert.IsTrue(ownedHarness.ConnectLocalPlayer(key, "Tools").Accepted);
            Assert.IsTrue(ownedHarness.SubmitThroughCommandCodec(selectBucket).Accepted);
        }

        [Test]
        public void CommandResponseCodec_RoundTripsAuthoritativeAcceptanceAndRejectsCorruption()
        {
            var response = new CoopCommandResponse
            {
                RunEpoch = 9UL,
                AuthorityEpoch = 1U,
                Kind = CoopClientCommandKind.Purchase,
                Accepted = false,
                StateRevision = 44L,
                FailureReason = "not enough shared wallet funds"
            };
            byte[] buffer = new byte[512];
            int count = CoopCommandResponseCodec.Encode(response, buffer);
            Assert.IsTrue(CoopCommandResponseCodec.TryDecode(buffer, count, out CoopCommandResponse decoded));
            Assert.AreEqual(response.Kind, decoded.Kind);
            Assert.AreEqual(response.Accepted, decoded.Accepted);
            Assert.AreEqual(response.StateRevision, decoded.StateRevision);
            Assert.AreEqual(response.FailureReason, decoded.FailureReason);
            buffer[count - 6] ^= 0x33;
            Assert.IsFalse(CoopCommandResponseCodec.TryDecode(buffer, count, out _));
        }

        [Test]
        public void ReplicationClient_HoldsPostSnapshotEventsUntilSnapshotApplied_ThenReplaysInOrder()
        {
            var projection = new RecordingProjection();
            var client = new CoopReplicationClient(projection, 16);
            client.Reset(9UL, 1U, 1UL, 123UL, synchronized: false);
            CoopExcavationEvent postSnapshot = CreateEvent(new CoopPlayerKey("replay.player"), 2UL, 20L, GemId.Sapphire, 4L);
            Assert.AreEqual(CoopEventApplyStatus.BufferedOutOfOrder, client.Accept(postSnapshot));
            Assert.AreEqual(0, projection.ExcavationCount);

            var snapshot = new CoopSnapshotApplyResult
            {
                Metadata = new CoopSnapshotMetadata(
                    CoopNetworkConstants.SnapshotFormatVersion,
                    CoopNetworkConstants.CurrentProtocolVersion,
                    CoopNetworkConstants.CurrentGenerationVersion,
                    9UL,
                    1U,
                    20L,
                    1UL,
                    123UL)
            };
            client.NotifySnapshotApplied(snapshot);
            Assert.AreEqual(2UL, client.LastContiguousSequence);
            Assert.AreEqual(1, projection.ExcavationCount);
            Assert.AreEqual(1, projection.SnapshotCount);
        }

        [Test]
        public void SnapshotSendPlanner_OrdersCriticalThenInterestedChamberBlocks()
        {
            byte[] payload = { 1 };
            byte[] hash = new byte[CoopNetworkConstants.SnapshotBlockHashBytes];
            var blocks = new[]
            {
                new CoopSnapshotBlock(0, "vault-chunks", CoopSnapshotBlockKind.GemLedgerChunks, ChamberId.Vault, CoopInterestPriority.Medium, payload, payload, false, hash),
                new CoopSnapshotBlock(1, "metadata", CoopSnapshotBlockKind.RunMetadata, ChamberId.None, CoopInterestPriority.Critical, payload, payload, false, hash),
                new CoopSnapshotBlock(2, "hoard-chunks", CoopSnapshotBlockKind.GemLedgerChunks, ChamberId.Hoard, CoopInterestPriority.Medium, payload, payload, false, hash)
            };
            var package = new CoopSnapshotPackage(new CoopSnapshotManifest(), blocks);
            var interest = new CoopInterestManager();
            interest.SetPlayerZone(0, CoopZone.Hoard, 10L);
            int[] order = new int[3];
            int count = CoopSnapshotSendPlanner.BuildOrder(package, interest, 0, 20L, order);
            Assert.AreEqual(3, count);
            Assert.AreEqual(1, order[0]);
            Assert.AreEqual(2, order[1]);
            Assert.AreEqual(0, order[2]);
        }

        private static CoopExcavationEvent CreateEvent(CoopPlayerKey actor, ulong sequence, long tick, GemId gem, long count)
        {
            var composition = default(CoopGemComposition);
            composition.SetCount(gem, count);
            return new CoopExcavationEvent
            {
                RunEpoch = 9UL,
                AuthorityEpoch = 1U,
                Sequence = sequence,
                ServerTick = tick,
                Actor = actor,
                ActionId = sequence,
                Center = new GemChunkCoordinate(ChamberId.Vault, 1, 2, 3),
                RadiusMillimeters = 1500U,
                RequestedCount = count,
                ExtractedTotal = count,
                Extracted = composition,
                ChamberRemaining = 1000L - count,
                Flags = CoopExcavationEventFlags.FullySatisfied,
                ExposedLayerIndex = -1,
                Mode = ExcavationMode.Volume,
                SourceKind = ExcavationSourceKind.PlayerTool,
                Tool = ToolId.BareHands,
                PreferredGem = GemId.None,
                PresentationSeed = unchecked((uint)(1000 + sequence))
            };
        }


        private sealed class TestToolOwnership : ICoopToolOwnershipProvider
        {
            public bool CanUseTool(int playerIndex, ToolId tool)
            {
                return tool == ToolId.Bucket;
            }
        }

        private sealed class RecordingProjection : ICoopEventProjection
        {
            public int ExcavationCount;
            public int SnapshotCount;

            public void ApplyExcavationEvent(in CoopExcavationEvent evt)
            {
                ExcavationCount++;
            }

            public void ApplyCheckpoint(in CoopCheckpoint checkpoint, CoopCheckpointValidation validation)
            {
            }

            public void ApplySnapshot(CoopSnapshotApplyResult snapshot)
            {
                SnapshotCount++;
            }
        }

        /// <summary>Managed binary roundtrip serializer used only so license-free external validation does not enter Unity native JsonUtility.</summary>
        private sealed class ManagedJsonSerializer : ISaveJsonSerializer
        {
            public string Serialize<T>(T value)
            {
                using (var stream = new MemoryStream())
                {
#pragma warning disable SYSLIB0011
                    new BinaryFormatter().Serialize(stream, value);
#pragma warning restore SYSLIB0011
                    return Convert.ToBase64String(stream.ToArray());
                }
            }

            public T Deserialize<T>(string json)
            {
                return (T)Deserialize(json, typeof(T));
            }

            public object Deserialize(string json, Type type)
            {
                using (var stream = new MemoryStream(Convert.FromBase64String(json)))
                {
#pragma warning disable SYSLIB0011
                    return new BinaryFormatter().Deserialize(stream);
#pragma warning restore SYSLIB0011
                }
            }
        }

        private sealed class TestGemLedger : IGemLedger
        {
            public long Original = 100L;
            public long Remaining = 100L;
            public long RemainingSapphires = 100L;

            public long GetOriginalCount(ChamberId chamber) => chamber == ChamberId.Vault ? Original : 0L;

            public long GetRemainingCount(ChamberId chamber) => chamber == ChamberId.Vault ? Remaining : 0L;

            public long GetRemainingCount(ChamberId chamber, GemId gem) => chamber == ChamberId.Vault && gem == GemId.Sapphire ? RemainingSapphires : 0L;

            public IReadOnlyList<GemStack> GetRemainingByGem(ChamberId chamber)
            {
                return chamber == ChamberId.Vault ? new[] { new GemStack(GemId.Sapphire, RemainingSapphires) } : Array.Empty<GemStack>();
            }

            public bool IsChamberEmpty(ChamberId chamber) => GetRemainingCount(chamber) == 0L;

            public GemExcavationResult Excavate(GemExcavationRequest request)
            {
                long count = Math.Min(request.MaxCount, Remaining);
                Remaining -= count;
                RemainingSapphires -= count;
                var extracted = new[] { new GemStack(GemId.Sapphire, count) };
                return new GemExcavationResult(request, extracted, Remaining, Remaining == 0L, false, -1);
            }

            public GemLedgerSnapshot CaptureState()
            {
                return new GemLedgerSnapshot
                {
                    Chambers = new[]
                    {
                        new ChamberLedgerSnapshot
                        {
                            Chamber = ChamberId.Vault,
                            OriginalCount = Original,
                            RemainingCount = Remaining,
                            RemainingByGem = new[] { new GemStack(GemId.Sapphire, RemainingSapphires) },
                            Chunks = new[]
                            {
                                new GemChunkLedgerState
                                {
                                    Coordinate = new GemChunkCoordinate(ChamberId.Vault, 0, 0, 0),
                                    OriginalCount = Original,
                                    RemainingCount = Remaining,
                                    RemainingByGem = new[] { new GemStack(GemId.Sapphire, RemainingSapphires) }
                                }
                            }
                        }
                    }
                };
            }

            public void RestoreState(GemLedgerSnapshot state)
            {
                ChamberLedgerSnapshot chamber = state.Chambers[0];
                Original = chamber.OriginalCount;
                Remaining = chamber.RemainingCount;
                RemainingSapphires = chamber.RemainingByGem[0].Count;
            }
        }

        private sealed class TestInventoryService : IInventoryService
        {
            private readonly Dictionary<int, TestBag> _bags = new Dictionary<int, TestBag>();

            public IReadOnlyList<int> PlayerIndices
            {
                get
                {
                    var keys = new List<int>(_bags.Keys);
                    keys.Sort();
                    return keys;
                }
            }

            public bool TryGetBag(int playerIndex, out IInventoryBag bag)
            {
                if (_bags.TryGetValue(playerIndex, out TestBag? found))
                {
                    bag = found;
                    return true;
                }

                bag = null!;
                return false;
            }

            public IInventoryBag GetOrCreateBag(int playerIndex, long initialCapacity)
            {
                if (!_bags.TryGetValue(playerIndex, out TestBag? bag))
                {
                    bag = new TestBag(playerIndex, initialCapacity);
                    _bags.Add(playerIndex, bag);
                }

                return bag;
            }

            public InventoryServiceSnapshot CaptureState()
            {
                var bags = new List<InventoryBagSnapshot>();
                foreach (TestBag bag in _bags.Values)
                {
                    bags.Add(bag.CaptureState());
                }

                return new InventoryServiceSnapshot { Bags = bags.ToArray() };
            }

            public void RestoreState(InventoryServiceSnapshot state)
            {
                _bags.Clear();
                for (int i = 0; i < state.Bags.Length; i++)
                {
                    var bag = new TestBag(state.Bags[i].PlayerIndex, state.Bags[i].Capacity);
                    bag.RestoreState(state.Bags[i]);
                    _bags.Add(bag.PlayerIndex, bag);
                }
            }
        }

        private sealed class TestBag : IInventoryBag
        {
            private readonly List<GemStack> _contents = new List<GemStack>();

            public TestBag(int playerIndex, long capacity)
            {
                PlayerIndex = playerIndex;
                Capacity = capacity;
            }

            public int PlayerIndex { get; }

            public long Capacity { get; private set; }

            public long UsedCapacity
            {
                get
                {
                    long total = 0L;
                    for (int i = 0; i < _contents.Count; i++)
                    {
                        total += _contents[i].Count;
                    }

                    return total;
                }
            }

            public long FreeCapacity => Capacity - UsedCapacity;

            public bool IsFull => FreeCapacity == 0L;

            public IReadOnlyList<GemStack> Contents => _contents;

            public void SetCapacity(long capacity)
            {
                Capacity = capacity;
            }

            public GemTransferResult Add(GemStack requested, BagChangeReason reason)
            {
                long accepted = Math.Min(requested.Count, FreeCapacity);
                if (accepted > 0L)
                {
                    _contents.Add(new GemStack(requested.Gem, accepted));
                }

                return new GemTransferResult(requested, accepted);
            }

            public GemTransferResult Remove(GemStack requested, BagChangeReason reason)
            {
                long available = 0L;
                for (int i = 0; i < _contents.Count; i++)
                {
                    if (_contents[i].Gem == requested.Gem)
                    {
                        available += _contents[i].Count;
                    }
                }

                long removed = Math.Min(available, requested.Count);
                long left = removed;
                for (int i = _contents.Count - 1; i >= 0 && left > 0L; i--)
                {
                    if (_contents[i].Gem != requested.Gem)
                    {
                        continue;
                    }

                    long take = Math.Min(left, _contents[i].Count);
                    long remaining = _contents[i].Count - take;
                    left -= take;
                    if (remaining == 0L)
                    {
                        _contents.RemoveAt(i);
                    }
                    else
                    {
                        _contents[i] = new GemStack(_contents[i].Gem, remaining);
                    }
                }

                return new GemTransferResult(requested, removed);
            }

            public GemStack[] Empty(BagChangeReason reason)
            {
                GemStack[] copy = _contents.ToArray();
                _contents.Clear();
                return copy;
            }

            public InventoryBagSnapshot CaptureState()
            {
                return new InventoryBagSnapshot { PlayerIndex = PlayerIndex, Capacity = Capacity, Contents = _contents.ToArray() };
            }

            public void RestoreState(InventoryBagSnapshot state)
            {
                Capacity = state.Capacity;
                _contents.Clear();
                _contents.AddRange(state.Contents);
            }
        }
    }
}
