#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Save;
using Unity.Netcode;
using UnityEngine;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Operational co-op session shell. Direct UDP host/server/client and loopback logic are real; social identity,
    /// lobby, invite, presence, and relay features are delegated to explicit platform-service implementations and are
    /// unavailable rather than faked when Steam/UGS dependencies are absent.
    /// Simulation ticks are deliberately supplied by the integration-owned deterministic game clock through TickAuthority.
    /// </summary>
    public sealed class CoopSessionShell : MonoBehaviour
    {
        private sealed class ServerClientLink
        {
            public ulong ClientId;
            public CoopPlayerKey Player;
            public CoopSnapshotPackage Package = null!;
            public CoopSnapshotSendState SendState = null!;
        }

        [SerializeField] private CoopNetcodeTransportAdapter? _adapter;
        [SerializeField] private CoopNetworkConfig _config = CoopNetworkConfig.CreateDefault();
        [SerializeField] private string _configuredStableKey = "dev-local-player";
        [SerializeField] private string _displayName = "Local Thief";
        [SerializeField] private ushort _defaultPort = 7777;

        private readonly Dictionary<ulong, ServerClientLink> _serverClients = new Dictionary<ulong, ServerClientLink>();
        private readonly CompressedExcavationBatchCodec _batchCodec = new CompressedExcavationBatchCodec();
        private readonly CoopSnapshotManifestCodec _manifestCodec = new CoopSnapshotManifestCodec();
        private readonly CoopSnapshotFragmentCodec _fragmentCodec = new CoopSnapshotFragmentCodec();
        private readonly CoopSnapshotAckCodec _ackCodec = new CoopSnapshotAckCodec();
        private readonly CoopExcavationEvent[] _eventDecodeBuffer = new CoopExcavationEvent[CoopNetworkConstants.MaxBatchEvents];
        private readonly CoopReassembledBlock[] _snapshotBlocks = new CoopReassembledBlock[255];
        private readonly int[] _snapshotOrder = new int[255];
        private readonly CoopPlayerSnapshot[] _playerStateBuffer = new CoopPlayerSnapshot[CoopNetworkConstants.MaxPlayers];
        private readonly AutomationOwnershipEntry[] _ownershipStateBuffer = new AutomationOwnershipEntry[64];
        private readonly CoopStateUpdate _outgoingStateUpdate = new CoopStateUpdate();
        private readonly CoopStateUpdate _incomingStateUpdate = new CoopStateUpdate();

        private ICoopSimulationGateway? _serverGateway;
        private ICoopSimulationGateway? _clientGateway;
        private ICoopPlatformServices? _platform;
        private ISaveJsonSerializer? _json;
        private CoopSnapshotPackageBuilder? _packageBuilder;
        private CoopSnapshotApplier? _snapshotApplier;
        private CoopEventBroadcastPlanner? _broadcaster;
        private CoopInterestManager? _interest;
        private CoopSnapshotReassembler? _clientReassembler;
        private CoopSnapshotFragmenter? _snapshotFragmenter;
        private CoopSnapshotAckTracker? _clientAckTracker;
        private CoopSnapshotManifest? _clientManifest;
        private byte[] _eventBuffer = Array.Empty<byte>();
        private byte[] _smallBuffer = Array.Empty<byte>();
        private byte[] _stateBuffer = Array.Empty<byte>();
        private ulong _nextLocalActionId = 1UL;
        private long _lastBroadcastRevision = -1L;
        private long _networkTickIndex;
        private bool _eventsWired;

        public event Action<CoopStateUpdate>? StateUpdated;

        public event Action<CoopCommandResponse>? CommandResponseReceived;

        public event Action<string>? SessionFaulted;

        public CoopAuthorityCore? Authority { get; private set; }

        public CoopReplicationClient? Client { get; private set; }

        public CoopSessionRole Role { get; private set; } = CoopSessionRole.Offline;

        public CoopSessionState State { get; private set; } = CoopSessionState.Offline;

        public CoopPlayerKey LocalPlayerKey { get; private set; }

        public string LastFault { get; private set; } = string.Empty;

        public string PlatformConstraints => (_platform ?? CreateDefaultPlatform()).DescribeConstraints();

        private void Awake()
        {
            if (_adapter == null)
            {
                _adapter = GetComponent<CoopNetcodeTransportAdapter>();
            }

            if (_adapter == null)
            {
                _adapter = gameObject.AddComponent<CoopNetcodeTransportAdapter>();
            }

            WireAdapter();
        }

        private void OnDestroy()
        {
            if (_adapter != null && _eventsWired)
            {
                _adapter.MessageReceived -= HandleMessage;
                _adapter.ClientConnected -= HandleClientConnected;
                _adapter.ClientDisconnected -= HandleClientDisconnected;
                _eventsWired = false;
            }
        }

        /// <summary>Integration hook. Call before starting a session; gateways are supplied by world/inventory/economy/machine lanes.</summary>
        public void Configure(
            ICoopSimulationGateway? serverGateway,
            ICoopSimulationGateway? clientGateway,
            ICoopPlatformServices? platform,
            ISaveJsonSerializer? json,
            ICoopEventProjection? projection)
        {
            if (State != CoopSessionState.Offline && State != CoopSessionState.Configuring)
            {
                throw new InvalidOperationException("CoopSessionShell.Configure must be called before starting a network session.");
            }

            _serverGateway = serverGateway ?? new FoundationCoopSimulationGateway(null, null, null, null);
            _clientGateway = clientGateway ?? new FoundationCoopSimulationGateway(null, null, null, null);
            _platform = platform;
            _json = json ?? new UnityJsonSaveSerializer();
            _packageBuilder = new CoopSnapshotPackageBuilder(_json);
            _snapshotApplier = new CoopSnapshotApplier(_json, _clientGateway);
            Client = new CoopReplicationClient(projection, CoopNetworkConstants.MaxBufferedClientEvents * 8);
            State = CoopSessionState.Configuring;
        }

        public bool HostDirect(ulong runEpoch, ulong runSeed, ushort port = 0, uint authorityEpoch = 1U)
        {
            EnsureConfigured();
            if (!TryResolveLocalKey(out CoopPlayerKey key, out string error))
            {
                Fault(error);
                return false;
            }

            if (_adapter == null || !_adapter.StartHostDirect(port == 0 ? _defaultPort : port))
            {
                Fault("Unity Netcode host transport failed to start. Check port availability and UnityTransport configuration.");
                return false;
            }

            if (!StartAuthority(runEpoch, authorityEpoch, runSeed))
            {
                return false;
            }

            Role = CoopSessionRole.Host;
            State = CoopSessionState.InGame;
            LocalPlayerKey = key;
            CoopHelloResult hello = Authority!.Connect(new CoopHello(CoopNetworkConstants.CurrentProtocolVersion, CoopNetworkConstants.CurrentGenerationVersion, key, _displayName, 0UL, 1U));
            if (!hello.Accepted)
            {
                Fault("Local host admission failed: " + hello.Message);
                return false;
            }

            Authority.MarkSyncComplete(key);
            Client!.Reset(hello.RunEpoch, hello.AuthorityEpoch, hello.EventHighWatermark, hello.EventStreamDigest, synchronized: true);
            return true;
        }

        public bool StartDedicatedServer(ulong runEpoch, ulong runSeed, ushort port = 0, uint authorityEpoch = 1U)
        {
            EnsureConfigured();
            if (_adapter == null || !_adapter.StartServerDirect(port == 0 ? _defaultPort : port))
            {
                Fault("Unity Netcode dedicated-server transport failed to start. Check port availability and UnityTransport configuration.");
                return false;
            }

            if (!StartAuthority(runEpoch, authorityEpoch, runSeed))
            {
                return false;
            }

            Role = CoopSessionRole.Server;
            State = CoopSessionState.InGame;
            LocalPlayerKey = CoopPlayerKey.Invalid;
            return true;
        }

        public bool ConnectDirect(string address, ushort port = 0)
        {
            EnsureConfigured();
            if (!TryResolveLocalKey(out CoopPlayerKey key, out string error))
            {
                Fault(error);
                return false;
            }

            if (_adapter == null || !_adapter.StartClientDirect(address, port == 0 ? _defaultPort : port))
            {
                Fault("Unity Netcode client transport failed to start.");
                return false;
            }

            Role = CoopSessionRole.Client;
            State = CoopSessionState.StartingTransport;
            LocalPlayerKey = key;
            return true;
        }

        public void Leave()
        {
            _adapter?.Shutdown();
            _serverClients.Clear();
            Authority = null;
            _broadcaster = null;
            _clientReassembler = null;
            _clientAckTracker = null;
            _clientManifest = null;
            Role = CoopSessionRole.Offline;
            State = CoopSessionState.Offline;
        }

        /// <summary>Server-side interest-management integration hook supplied by player/world movement lanes.</summary>
        public bool SetAuthorityPlayerZone(CoopPlayerKey player, CoopZone zone)
        {
            if (Authority == null || !Authority.SetPlayerZone(player, zone))
            {
                return false;
            }

            if (_interest != null && Authority.Players.TryGet(player, out CoopPlayerRunState? state) && state != null)
            {
                _interest.SetPlayerZone(state.Slot, zone, Authority.ServerTick);
            }

            return true;
        }

        /// <summary>Deterministic clock integration hook. The shell never uses wall-clock time for simulation state.</summary>
        public void TickAuthority(long serverTick)
        {
            if (Authority == null)
            {
                return;
            }

            Authority.Tick(serverTick);
            int networkStride = Math.Max(1, (_config.SimulationTickRate + _config.NetworkTickRate - 1) / _config.NetworkTickRate);
            if (serverTick % networkStride != 0L)
            {
                return;
            }

            _networkTickIndex++;
            int batchStride = Math.Max(1, (_config.NetworkTickRate + _config.ExcavationBatchRateHz - 1) / _config.ExcavationBatchRateHz);
            if (_networkTickIndex % batchStride == 0L)
            {
                PumpEvents();
            }

            PumpSnapshotTransfers();
            if (_networkTickIndex % _config.CheckpointIntervalTicks == 0L)
            {
                SendCheckpoint();
            }

            if (Authority.StateRevision != _lastBroadcastRevision && _networkTickIndex % _config.StateUpdateIntervalTicks == 0L)
            {
                BroadcastStateUpdate();
            }
        }

        public bool TryCreateExcavationCommand(
            StealEveryGem.Core.Contracts.GemChunkCoordinate center,
            uint radiusMillimeters,
            long maxCount,
            StealEveryGem.Core.Contracts.ExcavationMode mode,
            StealEveryGem.Data.ToolId tool,
            StealEveryGem.Data.GemId preferredGem,
            out CoopClientCommand command)
        {
            command = default;
            if (Authority == null && (Client == null || !Client.HasRunContext))
            {
                return false;
            }

            ulong runEpoch = Authority?.RunEpoch ?? Client!.RunEpoch;
            uint authorityEpoch = Authority?.AuthorityEpoch ?? Client!.AuthorityEpoch;
            command = new CoopClientCommand
            {
                Kind = CoopClientCommandKind.Excavation,
                Excavation = new CoopExcavationAction(
                    runEpoch,
                    authorityEpoch,
                    LocalPlayerKey,
                    _nextLocalActionId++,
                    center,
                    radiusMillimeters,
                    maxCount,
                    mode,
                    StealEveryGem.Core.Contracts.ExcavationSourceKind.PlayerTool,
                    tool,
                    preferredGem)
            };
            return true;
        }

        public bool SubmitCommand(in CoopClientCommand command, out CoopAuthorityCommandResult result, out string error)
        {
            result = default;
            error = string.Empty;
            if (Role == CoopSessionRole.Host || Role == CoopSessionRole.Server)
            {
                if (Authority == null)
                {
                    error = "Authority is not running.";
                    return false;
                }

                result = Authority.SubmitCommand(command);
                if (!result.Accepted)
                {
                    error = result.FailureReason;
                }

                return result.Accepted;
            }

            if (Role != CoopSessionRole.Client || _adapter == null || State != CoopSessionState.InGame)
            {
                error = "Client is not in game.";
                return false;
            }

            int count = CoopClientCommandCodec.Encode(command, _smallBuffer);
            _adapter.SendToServer(CoopNetworkConstants.ClientCommandMessageName, _smallBuffer, count);
            return true;
        }

        private bool StartAuthority(ulong runEpoch, uint authorityEpoch, ulong runSeed)
        {
            try
            {
                _config.Validate();
                Authority = new CoopAuthorityCore(_config, _serverGateway!);
                Authority.StartRun(runEpoch, authorityEpoch, runSeed);
                _interest = new CoopInterestManager(CoopNetworkConstants.MaxPlayers, _config.InterestHysteresisTicks);
                _broadcaster = new CoopEventBroadcastPlanner(Authority.Journal, _batchCodec);
                _snapshotFragmenter = new CoopSnapshotFragmenter(_config.SnapshotFragmentPayloadBytes);
                _eventBuffer = new byte[_config.EventPayloadBudgetBytes];
                _smallBuffer = new byte[2048];
                _stateBuffer = new byte[8192];
                _lastBroadcastRevision = -1L;
                _networkTickIndex = 0L;
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
            {
                Fault("Failed to start co-op authority: " + exception.Message);
                return false;
            }
        }

        private void EnsureConfigured()
        {
            if (State == CoopSessionState.Offline)
            {
                Configure(null, null, null, null, null);
            }

            if (_smallBuffer.Length == 0)
            {
                _smallBuffer = new byte[2048];
                _stateBuffer = new byte[8192];
                _eventBuffer = new byte[_config.EventPayloadBudgetBytes];
            }
        }

        private ICoopPlatformServices CreateDefaultPlatform()
        {
            if (CoopPlayerKey.IsValidValue(_configuredStableKey))
            {
                return new ConfiguredLocalCoopPlatformServices(new CoopPlayerKey(_configuredStableKey));
            }

            return CoopPlatformUnavailableProviders.CreateSteamUnavailable();
        }

        private bool TryResolveLocalKey(out CoopPlayerKey key, out string error)
        {
            ICoopPlatformServices platform = _platform ?? CreateDefaultPlatform();
            if (platform.TryGetLocalStablePlayerKey(out key))
            {
                error = string.Empty;
                return true;
            }

            error = platform.GetCapabilityStatus(CoopPlatformFeature.StableIdentity).Reason;
            if (string.IsNullOrEmpty(error))
            {
                error = "No stable co-op identity is available.";
            }

            return false;
        }

        private void WireAdapter()
        {
            if (_adapter == null || _eventsWired)
            {
                return;
            }

            _adapter.MessageReceived += HandleMessage;
            _adapter.ClientConnected += HandleClientConnected;
            _adapter.ClientDisconnected += HandleClientDisconnected;
            _eventsWired = true;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (Role != CoopSessionRole.Client || _adapter == null || clientId != _adapter.LocalClientId)
            {
                return;
            }

            var hello = new CoopHello(CoopNetworkConstants.CurrentProtocolVersion, CoopNetworkConstants.CurrentGenerationVersion, LocalPlayerKey, _displayName, 0UL, 1U);
            int count = CoopHelloCodec.EncodeHello(hello, _smallBuffer);
            _adapter.SendToServer(CoopNetworkConstants.HelloMessageName, _smallBuffer, count);
            State = CoopSessionState.WaitingForHello;
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if ((Role == CoopSessionRole.Host || Role == CoopSessionRole.Server) && _serverClients.TryGetValue(clientId, out ServerClientLink? link))
            {
                Authority?.Disconnect(link.Player);
                _serverClients.Remove(clientId);
            }

            if (Role == CoopSessionRole.Client && _adapter != null && clientId == _adapter.LocalClientId)
            {
                State = CoopSessionState.Offline;
                Role = CoopSessionRole.Offline;
            }
        }

        private void HandleMessage(ulong sender, string name, byte[] payload, int count)
        {
            if (name == CoopNetworkConstants.HelloMessageName)
            {
                HandleHello(sender, payload, count);
            }
            else if (name == CoopNetworkConstants.HelloResultMessageName)
            {
                HandleHelloResult(payload, count);
            }
            else if (name == CoopNetworkConstants.ClientCommandMessageName)
            {
                HandleClientCommand(sender, payload, count);
            }
            else if (name == CoopNetworkConstants.CommandResponseMessageName)
            {
                HandleCommandResponse(payload, count);
            }
            else if (name == CoopNetworkConstants.ExcavationBatchMessageName)
            {
                HandleExcavationBatch(payload, count);
            }
            else if (name == CoopNetworkConstants.SnapshotManifestMessageName)
            {
                HandleSnapshotManifest(payload, count);
            }
            else if (name == CoopNetworkConstants.SnapshotFragmentMessageName)
            {
                HandleSnapshotFragment(payload, count);
            }
            else if (name == CoopNetworkConstants.SnapshotAckMessageName)
            {
                HandleSnapshotAck(sender, payload, count);
            }
            else if (name == CoopNetworkConstants.SyncCompleteMessageName)
            {
                HandleSyncComplete(sender, payload, count);
            }
            else if (name == CoopNetworkConstants.CheckpointMessageName)
            {
                HandleCheckpoint(payload, count);
            }
            else if (name == CoopNetworkConstants.StateUpdateMessageName)
            {
                HandleStateUpdate(payload, count);
            }
        }

        private void HandleHello(ulong sender, byte[] payload, int count)
        {
            if (Authority == null || !CoopHelloCodec.TryDecodeHello(payload, count, out CoopHello hello))
            {
                return;
            }

            CoopHelloResult result = Authority.Connect(hello);
            int resultBytes = CoopHelloCodec.EncodeResult(result, _smallBuffer);
            _adapter?.SendToClient(sender, CoopNetworkConstants.HelloResultMessageName, _smallBuffer, resultBytes);
            if (!result.Accepted || sender == _adapter?.LocalClientId)
            {
                return;
            }

            try
            {
                CoopSnapshotSource source = Authority.CaptureSnapshotSource();
                CoopSnapshotPackageBuildResult build = _packageBuilder!.Build(source, _config);
                int orderCount = CoopSnapshotSendPlanner.BuildOrder(build.Package, _interest ?? new CoopInterestManager(), result.PlayerSlot, Authority.ServerTick, _snapshotOrder);
                var link = new ServerClientLink
                {
                    ClientId = sender,
                    Player = hello.PlayerKey,
                    Package = build.Package,
                    SendState = new CoopSnapshotSendState(build.Package, _snapshotOrder, orderCount, _config.SnapshotMaxInFlightFragments)
                };
                _serverClients[sender] = link;
                byte[] manifestPayload = _manifestCodec.Encode(build.Package.Manifest);
                _adapter?.SendToClient(sender, CoopNetworkConstants.SnapshotManifestMessageName, manifestPayload, manifestPayload.Length, NetworkDelivery.ReliableFragmentedSequenced);
            }
            catch (Exception exception) when (exception is InvalidOperationException || exception is ArgumentException || exception is SaveSerializationException)
            {
                Fault("Failed to build joining snapshot: " + exception.Message);
            }
        }

        private void HandleHelloResult(byte[] payload, int count)
        {
            if (Role != CoopSessionRole.Client || !CoopHelloCodec.TryDecodeResult(payload, count, out CoopHelloResult result))
            {
                return;
            }

            if (!result.Accepted)
            {
                Fault("Co-op join rejected: " + result.Message);
                return;
            }

            Client?.Reset(result.RunEpoch, result.AuthorityEpoch, result.EventHighWatermark, result.EventStreamDigest, synchronized: false);
            State = CoopSessionState.Synchronizing;
        }

        private void HandleClientCommand(ulong sender, byte[] payload, int count)
        {
            if (Authority == null || !CoopClientCommandCodec.TryDecode(payload, count, out CoopClientCommand command) || !IsCommandSenderAuthorized(sender, command))
            {
                return;
            }

            CoopAuthorityCommandResult result = Authority.SubmitCommand(command);
            var response = CoopCommandResponseCodec.FromAuthorityResult(Authority.RunEpoch, Authority.AuthorityEpoch, command, result);
            int responseBytes = CoopCommandResponseCodec.Encode(response, _smallBuffer);
            _adapter?.SendToClient(sender, CoopNetworkConstants.CommandResponseMessageName, _smallBuffer, responseBytes);
        }

        private void HandleCommandResponse(byte[] payload, int count)
        {
            if (Role == CoopSessionRole.Client && Client != null && CoopCommandResponseCodec.TryDecode(payload, count, out CoopCommandResponse response) &&
                response.RunEpoch == Client.RunEpoch && response.AuthorityEpoch == Client.AuthorityEpoch)
            {
                CommandResponseReceived?.Invoke(response);
            }
        }

        private bool IsCommandSenderAuthorized(ulong sender, in CoopClientCommand command)
        {
            // The transport connection is only an admission channel; it never becomes persistent identity. It is
            // still authoritative anti-spoofing evidence for this message: a connected client may act only through
            // the stable player key admitted on that same connection.
            if (!_serverClients.TryGetValue(sender, out ServerClientLink? link))
            {
                return false;
            }

            CoopPlayerKey actor = command.Kind == CoopClientCommandKind.Excavation ? command.Excavation.Actor : command.Player;
            return actor.IsValid && actor == link.Player;
        }

        private void HandleExcavationBatch(byte[] payload, int count)
        {
            if (Client == null || !_batchCodec.TryDecode(payload, count, _eventDecodeBuffer, out int eventCount, out _))
            {
                return;
            }

            Client.AcceptBatch(_eventDecodeBuffer, eventCount);
        }

        private void HandleSnapshotManifest(byte[] payload, int count)
        {
            if (Role != CoopSessionRole.Client || !_manifestCodec.TryDecode(payload, out CoopSnapshotManifest manifest))
            {
                return;
            }

            if (Client == null || !Client.HasRunContext || manifest.RunEpoch != Client.RunEpoch || manifest.AuthorityEpoch != Client.AuthorityEpoch)
            {
                Fault("Snapshot manifest epoch does not match the admitted co-op run.");
                return;
            }

            try
            {
                _clientManifest = manifest;
                _clientReassembler = new CoopSnapshotReassembler(manifest, _config.MigrationCompressedBudgetBytes);
                _clientAckTracker = new CoopSnapshotAckTracker(manifest);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
            {
                Fault("Snapshot manifest rejected: " + exception.Message);
            }
        }

        private void HandleSnapshotFragment(byte[] payload, int count)
        {
            if (_clientReassembler == null || _clientAckTracker == null || !_fragmentCodec.TryDecode(payload, count, out CoopSnapshotFragment fragment))
            {
                return;
            }

            if (!_clientReassembler.Accept(fragment, out _, out string error))
            {
                Fault("Snapshot fragment rejected: " + error);
                return;
            }

            _clientAckTracker.MarkReceived(fragment);
            if (_clientAckTracker.TryCreateAckForFragment(fragment, out CoopSnapshotAck ack))
            {
                byte[] encoded = _ackCodec.Encode(ack);
                _adapter?.SendToServer(CoopNetworkConstants.SnapshotAckMessageName, encoded, encoded.Length);
            }

            if (!_clientReassembler.IsComplete || _clientManifest == null)
            {
                return;
            }

            try
            {
                int completed = _clientReassembler.CopyCompleted(_snapshotBlocks);
                CoopSnapshotApplyResult applied = _snapshotApplier!.Apply(_clientManifest, _snapshotBlocks, completed);
                Client?.NotifySnapshotApplied(applied);
                AdoptRosterActionWatermark(applied);
                int syncBytes = CoopCheckpointCodec.EncodeSyncComplete(_clientManifest.RunEpoch, _clientManifest.AuthorityEpoch, LocalPlayerKey, _clientManifest.EventHighWatermark, _clientManifest.SnapshotDigest, _smallBuffer);
                _adapter?.SendToServer(CoopNetworkConstants.SyncCompleteMessageName, _smallBuffer, syncBytes);
                State = CoopSessionState.InGame;
            }
            catch (Exception exception) when (exception is InvalidOperationException || exception is ArgumentException || exception is SaveSerializationException)
            {
                Fault("Snapshot apply failed: " + exception.Message);
            }
        }

        private void HandleSnapshotAck(ulong sender, byte[] payload, int count)
        {
            if (!_ackCodec.TryDecode(payload, count, out CoopSnapshotAck ack) || !_serverClients.TryGetValue(sender, out ServerClientLink? link))
            {
                return;
            }

            link.SendState.AcceptAck(ack);
        }

        private void HandleSyncComplete(ulong sender, byte[] payload, int count)
        {
            if (!CoopCheckpointCodec.TryDecodeSyncComplete(payload, count, out _, out _, out CoopPlayerKey player, out _, out ulong snapshotDigest))
            {
                return;
            }

            if (!_serverClients.TryGetValue(sender, out ServerClientLink? link) || player != link.Player || snapshotDigest != link.Package.Manifest.SnapshotDigest)
            {
                return;
            }

            Authority?.MarkSyncComplete(player);
        }

        private void HandleCheckpoint(byte[] payload, int count)
        {
            if (Client != null && CoopCheckpointCodec.TryDecodeCheckpoint(payload, count, out CoopCheckpoint checkpoint))
            {
                Client.ValidateCheckpoint(checkpoint);
            }
        }

        private void HandleStateUpdate(byte[] payload, int count)
        {
            if (!CoopStateUpdateCodec.TryDecode(payload, count, _incomingStateUpdate))
            {
                return;
            }

            StateUpdated?.Invoke(_incomingStateUpdate);
        }

        private void PumpEvents()
        {
            if (_broadcaster == null || _adapter == null)
            {
                return;
            }

            while (_broadcaster.TryBuildNextBatch(_eventBuffer, out int bytes, out _, out _))
            {
                _adapter.SendToAllClients(CoopNetworkConstants.ExcavationBatchMessageName, _eventBuffer, bytes);
                if (Role == CoopSessionRole.Host)
                {
                    HandleExcavationBatch(_eventBuffer, bytes);
                }
            }
        }

        private void PumpSnapshotTransfers()
        {
            if (_adapter == null)
            {
                return;
            }

            if (_snapshotFragmenter == null)
            {
                return;
            }

            foreach (ServerClientLink link in _serverClients.Values)
            {
                if (link.SendState.InitialPassComplete && !link.SendState.IsCompleteAcked && Authority != null && Authority.ServerTick % 30L != 0L)
                {
                    continue;
                }

                int sent = 0;
                while (sent < _config.SnapshotFragmentsPerTick && link.SendState.TryCreateNextFragment(_snapshotFragmenter, out CoopSnapshotFragment fragment))
                {
                    int encodedBytes = _fragmentCodec.Encode(fragment, _smallBuffer);
                    _adapter.SendToClient(link.ClientId, CoopNetworkConstants.SnapshotFragmentMessageName, _smallBuffer, encodedBytes);
                    sent++;
                    if (link.SendState.InitialPassComplete)
                    {
                        break;
                    }
                }
            }
        }

        private void SendCheckpoint()
        {
            if (Authority == null || _adapter == null)
            {
                return;
            }

            int count = CoopCheckpointCodec.EncodeCheckpoint(Authority.CreateCheckpoint(), _smallBuffer);
            _adapter.SendToAllClients(CoopNetworkConstants.CheckpointMessageName, _smallBuffer, count);
        }

        private void BroadcastStateUpdate()
        {
            if (Authority == null || _adapter == null)
            {
                return;
            }

            int playerCount = Authority.Players.CopySnapshots(_playerStateBuffer);
            int ownershipCount = Authority.Ownership.CopyEntries(_ownershipStateBuffer);
            _outgoingStateUpdate.RunEpoch = Authority.RunEpoch;
            _outgoingStateUpdate.AuthorityEpoch = Authority.AuthorityEpoch;
            _outgoingStateUpdate.ServerTick = Authority.ServerTick;
            _outgoingStateUpdate.Revision = Authority.StateRevision;
            _outgoingStateUpdate.TeamEconomy = Authority.TeamEconomy;
            _outgoingStateUpdate.Players = _playerStateBuffer;
            _outgoingStateUpdate.PlayerCount = playerCount;
            _outgoingStateUpdate.AutomationOwnership = _ownershipStateBuffer;
            _outgoingStateUpdate.AutomationOwnershipCount = ownershipCount;
            int bytes = CoopStateUpdateCodec.Encode(_outgoingStateUpdate, _stateBuffer);
            _adapter.SendToAllClients(CoopNetworkConstants.StateUpdateMessageName, _stateBuffer, bytes, NetworkDelivery.ReliableFragmentedSequenced);
            if (Role == CoopSessionRole.Host)
            {
                HandleStateUpdate(_stateBuffer, bytes);
            }

            _lastBroadcastRevision = Authority.StateRevision;
        }

        private void AdoptRosterActionWatermark(CoopSnapshotApplyResult snapshot)
        {
            for (int i = 0; i < snapshot.PlayerCount; i++)
            {
                if (snapshot.Players[i].Key == LocalPlayerKey)
                {
                    _nextLocalActionId = Math.Max(_nextLocalActionId, snapshot.Players[i].LastAppliedActionId + 1UL);
                    return;
                }
            }
        }

        private void Fault(string message)
        {
            LastFault = message ?? string.Empty;
            State = CoopSessionState.Faulted;
            SessionFaulted?.Invoke(LastFault);
        }
    }
}
