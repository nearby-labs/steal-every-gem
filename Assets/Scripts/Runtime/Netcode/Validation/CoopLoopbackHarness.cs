#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Netcode
{
    public readonly struct CoopLoopbackSnapshotResult
    {
        public CoopLoopbackSnapshotResult(bool success, string error, int blockCount, int fragmentCount, int ackCount, int totalWireBytes)
        {
            Success = success;
            Error = error ?? string.Empty;
            BlockCount = blockCount;
            FragmentCount = fragmentCount;
            AckCount = ackCount;
            TotalWireBytes = totalWireBytes;
        }

        public bool Success { get; }
        public string Error { get; }
        public int BlockCount { get; }
        public int FragmentCount { get; }
        public int AckCount { get; }
        public int TotalWireBytes { get; }
    }

    /// <summary>
    /// Deterministic in-process loopback validation path. It exercises the same versioned codecs, authority,
    /// snapshot fragmentation/reassembly/ack flow, event compression, and client digest logic without requiring
    /// Unity licensing, sockets, Steam, or Unity Gaming Services.
    /// </summary>
    public sealed class CoopLoopbackHarness
    {
        private readonly CoopNetworkConfig _config;
        private readonly CompressedExcavationBatchCodec _batchCodec = new CompressedExcavationBatchCodec();
        private readonly CoopSnapshotManifestCodec _manifestCodec = new CoopSnapshotManifestCodec();
        private readonly CoopSnapshotFragmentCodec _fragmentCodec = new CoopSnapshotFragmentCodec();
        private readonly CoopSnapshotAckCodec _ackCodec = new CoopSnapshotAckCodec();
        private readonly CoopSnapshotPackageBuilder _packageBuilder;
        private readonly CoopSnapshotApplier _snapshotApplier;
        private readonly CoopInterestManager _interest = new CoopInterestManager();
        private readonly CoopExcavationEvent[] _decodeEvents = new CoopExcavationEvent[CoopNetworkConstants.MaxBatchEvents];
        private readonly byte[] _eventBuffer;
        private readonly int[] _snapshotOrder;
        private readonly CoopReassembledBlock[] _blocks = new CoopReassembledBlock[255];
        private readonly CoopSnapshotAck[] _acks = new CoopSnapshotAck[1024];

        public CoopLoopbackHarness(
            CoopNetworkConfig config,
            ICoopSimulationGateway serverGateway,
            ICoopSimulationGateway clientGateway,
            StealEveryGem.Core.Save.ISaveJsonSerializer json,
            ICoopEventProjection? projection = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            if (serverGateway == null)
            {
                throw new ArgumentNullException(nameof(serverGateway));
            }

            if (clientGateway == null)
            {
                throw new ArgumentNullException(nameof(clientGateway));
            }

            if (json == null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            _config.Validate();
            Authority = new CoopAuthorityCore(_config, serverGateway);
            Client = new CoopReplicationClient(projection, CoopNetworkConstants.MaxBufferedClientEvents * 8);
            Broadcaster = new CoopEventBroadcastPlanner(Authority.Journal, _batchCodec);
            _packageBuilder = new CoopSnapshotPackageBuilder(json);
            _snapshotApplier = new CoopSnapshotApplier(json, clientGateway);
            _eventBuffer = new byte[_config.EventPayloadBudgetBytes];
            _snapshotOrder = new int[255];
        }

        public CoopAuthorityCore Authority { get; }

        public CoopReplicationClient Client { get; }

        public CoopEventBroadcastPlanner Broadcaster { get; }

        public CoopHelloResult ConnectLocalPlayer(CoopPlayerKey key, string displayName, bool markSynchronized = true)
        {
            var hello = new CoopHello(
                CoopNetworkConstants.CurrentProtocolVersion,
                CoopNetworkConstants.CurrentGenerationVersion,
                key,
                displayName,
                0UL,
                1U);
            CoopHelloResult result = Authority.Connect(hello);
            if (result.Accepted)
            {
                Client.Reset(result.RunEpoch, result.AuthorityEpoch, result.EventHighWatermark, result.EventStreamDigest);
                if (markSynchronized)
                {
                    Authority.MarkSyncComplete(key);
                }
            }

            return result;
        }

        public CoopAuthorityCommandResult SubmitThroughCommandCodec(in CoopClientCommand command)
        {
            byte[] encoded = new byte[512];
            int count = CoopClientCommandCodec.Encode(command, encoded);
            if (!CoopClientCommandCodec.TryDecode(encoded, count, out CoopClientCommand decoded))
            {
                return CoopAuthorityCommandResult.Failure(command.Kind, "Loopback command codec failed to decode its own payload.", Authority.StateRevision);
            }

            return Authority.SubmitCommand(decoded);
        }

        public int PumpEventBatches()
        {
            int accepted = 0;
            while (Broadcaster.TryBuildNextBatch(_eventBuffer, out int bytes, out int encodedCount, out _))
            {
                if (!_batchCodec.TryDecode(_eventBuffer, bytes, _decodeEvents, out int decodedCount, out _) || decodedCount != encodedCount)
                {
                    throw new InvalidOperationException("Loopback excavation batch codec failed to decode its own payload.");
                }

                for (int i = 0; i < decodedCount; i++)
                {
                    CoopEventApplyStatus status = Client.Accept(_decodeEvents[i]);
                    if (status != CoopEventApplyStatus.Applied && status != CoopEventApplyStatus.DuplicateIgnored)
                    {
                        throw new InvalidOperationException("Loopback replication client rejected a contiguous authoritative event with status " + status + ".");
                    }

                    if (status == CoopEventApplyStatus.Applied)
                    {
                        accepted++;
                    }
                }
            }

            return accepted;
        }

        public CoopLoopbackSnapshotResult RunSnapshotRoundTrip(CoopPlayerKey joiningPlayer)
        {
            try
            {
                CoopSnapshotSource source = Authority.CaptureSnapshotSource();
                CoopSnapshotPackageBuildResult build = _packageBuilder.Build(source, _config);
                byte[] manifestPayload = _manifestCodec.Encode(build.Package.Manifest);
                if (!_manifestCodec.TryDecode(manifestPayload, out CoopSnapshotManifest manifest))
                {
                    return new CoopLoopbackSnapshotResult(false, "Snapshot manifest codec roundtrip failed.", 0, 0, 0, 0);
                }

                int orderCount = CoopSnapshotSendPlanner.BuildOrder(build.Package, _interest, 0, Authority.ServerTick, _snapshotOrder);
                var sendState = new CoopSnapshotSendState(build.Package, _snapshotOrder, orderCount, _config.SnapshotMaxInFlightFragments);
                var fragmenter = new CoopSnapshotFragmenter(_config.SnapshotFragmentPayloadBytes);
                var reassembler = new CoopSnapshotReassembler(manifest, _config.MigrationCompressedBudgetBytes);
                var ackTracker = new CoopSnapshotAckTracker(manifest);
                int fragmentCount = 0;
                int ackCount = 0;

                while (!sendState.InitialPassComplete && sendState.TryCreateNextFragment(fragmenter, out CoopSnapshotFragment fragment))
                {
                    fragmentCount++;
                    byte[] fragmentPayload = _fragmentCodec.Encode(fragment);
                    if (!_fragmentCodec.TryDecode(fragmentPayload, out CoopSnapshotFragment decodedFragment))
                    {
                        return new CoopLoopbackSnapshotResult(false, "Snapshot fragment codec roundtrip failed.", 0, fragmentCount, ackCount, build.TotalWireBytes);
                    }

                    if (!reassembler.Accept(decodedFragment, out CoopReassembledBlock? completed, out string error))
                    {
                        return new CoopLoopbackSnapshotResult(false, error, 0, fragmentCount, ackCount, build.TotalWireBytes);
                    }

                    ackTracker.MarkReceived(decodedFragment);
                    if (ackTracker.TryCreateAckForFragment(decodedFragment, out CoopSnapshotAck immediateAck))
                    {
                        byte[] immediateAckPayload = _ackCodec.Encode(immediateAck);
                        if (!_ackCodec.TryDecode(immediateAckPayload, out CoopSnapshotAck decodedImmediateAck))
                        {
                            return new CoopLoopbackSnapshotResult(false, "Snapshot immediate ack codec roundtrip failed.", 0, fragmentCount, ackCount, build.TotalWireBytes);
                        }

                        sendState.AcceptAck(decodedImmediateAck);
                        ackCount++;
                    }
                }

                if (!reassembler.IsComplete)
                {
                    return new CoopLoopbackSnapshotResult(false, "Snapshot reassembly did not complete after the ordered pass.", 0, fragmentCount, ackCount, build.TotalWireBytes);
                }

                int finalAckWindowCount = ackTracker.WriteAcks(_acks);
                if (finalAckWindowCount <= 0)
                {
                    return new CoopLoopbackSnapshotResult(false, "Snapshot acknowledgement tracker produced no final windows.", 0, fragmentCount, ackCount, build.TotalWireBytes);
                }

                if (!sendState.IsCompleteAcked)
                {
                    return new CoopLoopbackSnapshotResult(false, "Snapshot acknowledgement bitmaps did not cover every fragment.", 0, fragmentCount, ackCount, build.TotalWireBytes);
                }

                int completedCount = reassembler.CopyCompleted(_blocks);
                if (completedCount != manifest.Blocks.Length)
                {
                    return new CoopLoopbackSnapshotResult(false, "Completed block count did not match the manifest.", completedCount, fragmentCount, ackCount, build.TotalWireBytes);
                }

                CoopSnapshotApplyResult applied = _snapshotApplier.Apply(manifest, _blocks, completedCount);
                Client.NotifySnapshotApplied(applied);
                Authority.MarkSyncComplete(joiningPlayer);
                return new CoopLoopbackSnapshotResult(true, string.Empty, completedCount, fragmentCount, ackCount, build.TotalWireBytes);
            }
            catch (Exception exception) when (exception is InvalidOperationException || exception is ArgumentException || exception is System.IO.InvalidDataException || exception is StealEveryGem.Core.Save.SaveSerializationException)
            {
                return new CoopLoopbackSnapshotResult(false, exception.Message, 0, 0, 0, 0);
            }
        }

        public CoopCheckpointValidation ValidateCheckpointRoundTrip()
        {
            byte[] encoded = new byte[96];
            int count = CoopCheckpointCodec.EncodeCheckpoint(Authority.CreateCheckpoint(), encoded);
            if (!CoopCheckpointCodec.TryDecodeCheckpoint(encoded, count, out CoopCheckpoint checkpoint))
            {
                return CoopCheckpointValidation.EpochMismatch;
            }

            return Client.ValidateCheckpoint(checkpoint);
        }
    }
}
