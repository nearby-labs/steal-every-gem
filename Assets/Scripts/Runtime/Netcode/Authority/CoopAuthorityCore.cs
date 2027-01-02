#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Random;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    public struct CoopAuthorityCommandResult
    {
        public CoopClientCommandKind Kind;
        public bool Accepted;
        public string FailureReason;
        public bool HasExcavationEvent;
        public CoopExcavationEvent ExcavationEvent;
        public SaleResult? Sale;
        public PurchaseResult? Purchase;
        public MachineCommandResult? Machine;
        public long StateRevision;

        public static CoopAuthorityCommandResult Failure(CoopClientCommandKind kind, string reason, long revision)
        {
            return new CoopAuthorityCommandResult
            {
                Kind = kind,
                Accepted = false,
                FailureReason = reason ?? string.Empty,
                StateRevision = revision
            };
        }
    }

    /// <summary>
    /// Deterministic server-authoritative co-op core. This type contains no Unity Netcode objects; transports only
    /// carry versioned command/event bytes in and out. Exact gameplay mutation is delegated to the foundation gateway,
    /// while ordering, admission, dedupe, rate limiting, event sequencing, ownership, and consistency digests live here.
    /// </summary>
    public sealed class CoopAuthorityCore
    {
        private readonly CoopNetworkConfig _config;
        private readonly ICoopSimulationGateway _gateway;
        private readonly CoopPlayerSnapshot[] _playerSnapshotBuffer = new CoopPlayerSnapshot[CoopNetworkConstants.MaxPlayers];
        private readonly AutomationOwnershipEntry[] _ownershipSnapshotBuffer = new AutomationOwnershipEntry[64];
        private CoopDigest64 _eventDigest;
        private ulong _runEpoch;
        private uint _authorityEpoch = 1U;
        private ulong _runSeed;
        private bool _runStarted;
        private long _stateRevision;

        public CoopAuthorityCore(CoopNetworkConfig config, ICoopSimulationGateway gateway, int phantomCount = 6, int droneCount = 6)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            _config.Validate();
            Players = new CoopPlayerRegistry(_config.MaxPlayers);
            Ownership = new AutomationOwnershipRegistry();
            Journal = new CoopEventJournal(_config.EventJournalCapacity);
            Ownership.RegisterPlayerUnits(phantomCount, droneCount);
            _eventDigest = CoopDigest64.Create();
            RefreshEconomyMirror();
        }

        public CoopPlayerRegistry Players { get; }

        public AutomationOwnershipRegistry Ownership { get; }

        public CoopEventJournal Journal { get; }

        public ulong RunEpoch => _runEpoch;

        public uint AuthorityEpoch => _authorityEpoch;

        public long ServerTick { get; private set; }

        public long StateRevision => _stateRevision;

        public ulong EventStreamDigest => _eventDigest.Value;

        public CoopTeamEconomySnapshot TeamEconomy { get; private set; }

        public bool RunStarted => _runStarted;

        public void StartRun(ulong runEpoch, uint authorityEpoch, ulong runSeed, long initialServerTick = 0L)
        {
            if (runEpoch == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(runEpoch), "Run epoch zero is reserved for 'not started'.");
            }

            if (authorityEpoch == 0U)
            {
                throw new ArgumentOutOfRangeException(nameof(authorityEpoch), "Authority epoch zero is reserved for 'no authority'.");
            }

            if (_runStarted)
            {
                throw new InvalidOperationException("This authority core instance already started a run; create a new core for a new run or migration epoch.");
            }

            if (initialServerTick < 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(initialServerTick));
            }

            _runEpoch = runEpoch;
            _authorityEpoch = authorityEpoch;
            _runSeed = runSeed;
            ServerTick = initialServerTick;
            _runStarted = true;
            _eventDigest = CoopDigest64.Create();
            Journal.Clear();
            RefreshEconomyMirror();
        }

        public void Tick(long serverTick)
        {
            if (!_runStarted)
            {
                return;
            }

            if (serverTick < ServerTick)
            {
                throw new ArgumentOutOfRangeException(nameof(serverTick), "Authority server tick must be monotonic.");
            }

            ServerTick = serverTick;
            Players.ForEach(player => player.RateLimiter.Tick());
            int ownershipCount = Ownership.CopyEntries(_ownershipSnapshotBuffer);
            for (int i = 0; i < ownershipCount; i++)
            {
                AutomationOwnershipEntry entry = _ownershipSnapshotBuffer[i];
                if (entry.IsAssigned && Players.TryGet(entry.Owner, out CoopPlayerRunState? owner) && owner != null && owner.Connected)
                {
                    Ownership.RenewLease(entry.Unit, entry.Owner, serverTick, _config.AutomationLeaseTicks);
                }
            }

            Ownership.Tick(serverTick);
        }

        public CoopHelloResult Connect(in CoopHello hello)
        {
            if (!_runStarted)
            {
                return Reject(CoopJoinRejectReason.RunNotStarted, "Co-op run has not started.");
            }

            if (hello.ProtocolVersion != CoopNetworkConstants.CurrentProtocolVersion)
            {
                return Reject(CoopJoinRejectReason.ProtocolMismatch, $"Protocol {hello.ProtocolVersion} does not match required protocol {CoopNetworkConstants.CurrentProtocolVersion}.");
            }

            if (hello.GenerationVersion != CoopNetworkConstants.CurrentGenerationVersion)
            {
                return Reject(CoopJoinRejectReason.GenerationMismatch, $"Content generation {hello.GenerationVersion} does not match required generation {CoopNetworkConstants.CurrentGenerationVersion}.");
            }

            if (!Players.TryConnect(hello, ServerTick, _config.AllowLateJoin, out CoopPlayerRunState? player, out CoopJoinRejectReason reason) || player == null)
            {
                return Reject(reason, reason.ToString());
            }

            player.RateLimiter = new ActionRateLimiter(_config.MaxExcavationActionsPerSecond, _config.SimulationTickRate);
            Ownership.MarkOwnerReconnected(player.Key, _authorityEpoch, ServerTick, _config.AutomationLeaseTicks);
            return new CoopHelloResult(
                CoopJoinRejectReason.None,
                _runEpoch,
                _authorityEpoch,
                player.Slot,
                ServerTick,
                Journal.LatestSequence,
                _eventDigest.Value,
                "Accepted");
        }

        public bool Disconnect(CoopPlayerKey key)
        {
            if (!Players.MarkDisconnected(key, ServerTick))
            {
                return false;
            }

            Ownership.MarkOwnerDisconnected(key);
            return true;
        }

        public bool MarkSyncComplete(CoopPlayerKey key)
        {
            if (!Players.TryGet(key, out CoopPlayerRunState? player) || player == null || !player.Connected)
            {
                return false;
            }

            player.SyncComplete = true;
            return true;
        }

        public bool SetPlayerZone(CoopPlayerKey key, CoopZone zone)
        {
            if (!Enum.IsDefined(typeof(CoopZone), zone) || !Players.TryGet(key, out CoopPlayerRunState? player) || player == null)
            {
                return false;
            }

            player.Zone = zone;
            return true;
        }

        public CoopAuthorityCommandResult SubmitCommand(in CoopClientCommand command)
        {
            if (!_runStarted)
            {
                return CoopAuthorityCommandResult.Failure(command.Kind, "Co-op run has not started.", _stateRevision);
            }

            switch (command.Kind)
            {
                case CoopClientCommandKind.Excavation:
                    return SubmitExcavation(command.Excavation, null);
                case CoopClientCommandKind.SelectTool:
                    return SubmitSelectTool(command.Player, command.Tool);
                case CoopClientCommandKind.FenceBag:
                    return SubmitFenceBag(command.Player);
                case CoopClientCommandKind.Purchase:
                    return SubmitPurchase(command.Player, command.OfferId);
                case CoopClientCommandKind.MachineCommand:
                    return SubmitMachineCommand(command.Player, command.Machine);
                case CoopClientCommandKind.ClaimAutomation:
                    return SubmitClaimAutomation(command.Player, command.AutomationUnit);
                case CoopClientCommandKind.ReleaseAutomation:
                    return SubmitReleaseAutomation(command.Player, command.AutomationUnit);
                default:
                    return CoopAuthorityCommandResult.Failure(command.Kind, "Unknown command kind.", _stateRevision);
            }
        }

        public CoopAuthorityCommandResult SubmitAutomationExcavation(in CoopExcavationAction action, MachineInstanceId automationUnit)
        {
            if (action.SourceKind != ExcavationSourceKind.Phantom && action.SourceKind != ExcavationSourceKind.Drone && action.SourceKind != ExcavationSourceKind.Machine)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, "Automation extraction must use a phantom, drone, or machine source kind.", _stateRevision);
            }

            return SubmitExcavation(action, automationUnit);
        }

        public CoopCheckpoint CreateCheckpoint()
        {
            return new CoopCheckpoint(_runEpoch, _authorityEpoch, ServerTick, Journal.LatestSequence, _eventDigest.Value);
        }

        public int CopyMissedEvents(ulong lastKnownEventSequence, CoopExcavationEvent[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            ulong first = lastKnownEventSequence + 1UL;
            if (!Journal.Contains(first))
            {
                return 0;
            }

            return Journal.CopyRange(first, destination);
        }

        public CoopSnapshotSource CaptureSnapshotSource()
        {
            if (!_runStarted)
            {
                throw new InvalidOperationException("Cannot capture a co-op snapshot before the run starts.");
            }

            int playerCount = Players.CopySnapshots(_playerSnapshotBuffer);
            int ownershipCount = Ownership.CopyEntries(_ownershipSnapshotBuffer);
            var metadata = new CoopSnapshotMetadata(
                CoopNetworkConstants.SnapshotFormatVersion,
                CoopNetworkConstants.CurrentProtocolVersion,
                CoopNetworkConstants.CurrentGenerationVersion,
                _runEpoch,
                _authorityEpoch,
                ServerTick,
                Journal.LatestSequence,
                _eventDigest.Value);
            return new CoopSnapshotSource
            {
                Metadata = metadata,
                Players = (CoopPlayerSnapshot[])_playerSnapshotBuffer.Clone(),
                PlayerCount = playerCount,
                TeamEconomy = TeamEconomy,
                AutomationOwnership = (AutomationOwnershipEntry[])_ownershipSnapshotBuffer.Clone(),
                AutomationOwnershipCount = ownershipCount,
                Simulation = _gateway.CaptureState()
            };
        }

        private CoopAuthorityCommandResult SubmitExcavation(in CoopExcavationAction action, MachineInstanceId? automationUnit)
        {
            if (!ValidateCommonAction(action, out CoopPlayerRunState? player, out string failure) || player == null)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, failure, _stateRevision);
            }

            bool automationGenerated = automationUnit.HasValue;
            if (automationGenerated)
            {
                if (!Ownership.CanControl(automationUnit.GetValueOrDefault(), action.Actor, action.AuthorityEpoch, ServerTick))
                {
                    return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, "Automation unit is not owned by this stable player identity or its lease is expired/parked.", _stateRevision);
                }
            }
            else
            {
                if (action.SourceKind != ExcavationSourceKind.PlayerTool)
                {
                    return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, "Player-submitted extraction must use PlayerTool source kind.", _stateRevision);
                }

                if (action.Tool != player.ActiveTool)
                {
                    return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, "Excavation tool does not match the authoritative active tool.", _stateRevision);
                }
            }

            if (player.DedupeWindow.HasSeen(action.ActionId))
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, "Duplicate or replayed action id.", _stateRevision);
            }

            if (!player.RateLimiter.TryConsume())
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, "Excavation action rate limit exceeded.", _stateRevision);
            }

            if (!player.DedupeWindow.TryAccept(action.ActionId))
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, "Action id could not be accepted by the replay window.", _stateRevision);
            }

            player.LastAppliedActionId = action.ActionId;
            CoopGatewayExcavationResult gatewayResult = _gateway.ExcavateAndDeposit(action, player.Slot);
            if (!gatewayResult.Success || gatewayResult.Excavation == null)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Excavation, gatewayResult.FailureReason, _stateRevision);
            }

            GemExcavationResult excavation = gatewayResult.Excavation;
            ulong sequence = Journal.NextSequence;
            var flags = CoopExcavationEventFlags.None;
            if (excavation.FullySatisfied)
            {
                flags |= CoopExcavationEventFlags.FullySatisfied;
            }

            if (excavation.ChamberEmpty)
            {
                flags |= CoopExcavationEventFlags.ChamberEmpty;
            }

            if (excavation.LayerDepleted)
            {
                flags |= CoopExcavationEventFlags.LayerDepleted;
            }

            if (automationGenerated)
            {
                flags |= CoopExcavationEventFlags.AutomationGenerated;
            }

            uint presentationSeed = unchecked((uint)DeterministicRandomUtility.Mix64(_runSeed ^ sequence ^ (ulong)action.Center.Chamber << 32));
            var evt = new CoopExcavationEvent
            {
                RunEpoch = _runEpoch,
                AuthorityEpoch = _authorityEpoch,
                Sequence = sequence,
                ServerTick = ServerTick,
                Actor = action.Actor,
                ActionId = action.ActionId,
                Center = action.Center,
                RadiusMillimeters = action.RadiusMillimeters,
                RequestedCount = action.MaxCount,
                ExtractedTotal = excavation.ExtractedTotal,
                Extracted = CoopGemComposition.FromStacks(excavation.Extracted),
                ChamberRemaining = excavation.ChamberRemaining,
                Flags = flags,
                ExposedLayerIndex = excavation.ExposedLayerIndex < 0 ? (sbyte)-1 : unchecked((sbyte)Math.Min(127, excavation.ExposedLayerIndex)),
                Mode = action.Mode,
                SourceKind = action.SourceKind,
                Tool = action.Tool,
                PreferredGem = action.PreferredGem,
                PresentationSeed = presentationSeed
            };
            Journal.Append(evt);
            evt.WriteToDigest(ref _eventDigest);
            UpdatePlayerBag(player, gatewayResult.Bag);
            _stateRevision++;
            return new CoopAuthorityCommandResult
            {
                Kind = CoopClientCommandKind.Excavation,
                Accepted = true,
                HasExcavationEvent = true,
                ExcavationEvent = evt,
                StateRevision = _stateRevision
            };
        }

        private bool ValidateCommonAction(in CoopExcavationAction action, out CoopPlayerRunState? player, out string failure)
        {
            player = null;
            failure = string.Empty;
            if (action.RunEpoch != _runEpoch || action.AuthorityEpoch != _authorityEpoch)
            {
                failure = "Action epoch does not match the authoritative run/authority epoch.";
                return false;
            }

            if (!Players.TryGet(action.Actor, out player) || player == null)
            {
                failure = "Unknown stable player identity.";
                return false;
            }

            if (!player.Connected)
            {
                failure = "Player is disconnected.";
                return false;
            }

            if (_config.RequireSyncCompleteBeforeGameplay && !player.SyncComplete)
            {
                failure = "Player snapshot synchronization is not complete.";
                return false;
            }

            if (action.ActionId == 0UL)
            {
                failure = "Action id zero is invalid.";
                return false;
            }

            if (action.MaxCount <= 0L || action.MaxCount > _config.MaxExcavationGemsPerAction)
            {
                failure = "Excavation max count is outside configured bounds.";
                return false;
            }

            if (action.RadiusMillimeters > (uint)(_config.MaxExcavationRadiusMeters * 1000.0f))
            {
                failure = "Excavation radius is outside configured bounds.";
                return false;
            }

            if (action.Center.Chamber == ChamberId.None || !Enum.IsDefined(typeof(ExcavationMode), action.Mode) ||
                !Enum.IsDefined(typeof(ExcavationSourceKind), action.SourceKind) || !Enum.IsDefined(typeof(ToolId), action.Tool) ||
                !Enum.IsDefined(typeof(GemId), action.PreferredGem))
            {
                failure = "Excavation action contains an invalid chamber or enum value.";
                return false;
            }

            return true;
        }

        private CoopAuthorityCommandResult SubmitSelectTool(CoopPlayerKey key, ToolId tool)
        {
            if (!TryGetGameplayPlayer(key, out CoopPlayerRunState? player, out string failure) || player == null)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.SelectTool, failure, _stateRevision);
            }

            if (!Enum.IsDefined(typeof(ToolId), tool) || tool == ToolId.None)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.SelectTool, "Cannot select an undefined tool.", _stateRevision);
            }

            if (!_gateway.CanUseTool(player.Slot, tool))
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.SelectTool, "Player does not own or cannot currently use the selected tool.", _stateRevision);
            }

            player.ActiveTool = tool;
            _stateRevision++;
            return new CoopAuthorityCommandResult { Kind = CoopClientCommandKind.SelectTool, Accepted = true, StateRevision = _stateRevision };
        }

        private CoopAuthorityCommandResult SubmitFenceBag(CoopPlayerKey key)
        {
            if (!TryGetGameplayPlayer(key, out CoopPlayerRunState? player, out string failure) || player == null)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.FenceBag, failure, _stateRevision);
            }

            CoopGatewayFenceResult result = _gateway.FenceBag(player.Slot);
            if (!result.Success)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.FenceBag, result.FailureReason, _stateRevision);
            }

            UpdatePlayerBag(player, result.Bag);
            TeamEconomy = new CoopTeamEconomySnapshot { Revision = TeamEconomy.Revision + 1, DollarCents = result.DollarCents, CaratMilliUnits = result.CaratMilliUnits };
            _stateRevision++;
            return new CoopAuthorityCommandResult { Kind = CoopClientCommandKind.FenceBag, Accepted = true, Sale = result.Sale, StateRevision = _stateRevision };
        }

        private CoopAuthorityCommandResult SubmitPurchase(CoopPlayerKey key, string offerId)
        {
            if (!TryGetGameplayPlayer(key, out CoopPlayerRunState? player, out string failure) || player == null)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Purchase, failure, _stateRevision);
            }

            PurchaseResult result = _gateway.Purchase(offerId, player.Slot);
            if (!result.Completed)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.Purchase, result.FailureReason, _stateRevision);
            }

            RefreshEconomyMirror();
            _stateRevision++;
            return new CoopAuthorityCommandResult { Kind = CoopClientCommandKind.Purchase, Accepted = true, Purchase = result, StateRevision = _stateRevision };
        }

        private CoopAuthorityCommandResult SubmitMachineCommand(CoopPlayerKey key, MachineCommand? machineCommand)
        {
            if (!TryGetGameplayPlayer(key, out CoopPlayerRunState? player, out string failure) || player == null)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.MachineCommand, failure, _stateRevision);
            }

            if (machineCommand == null)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.MachineCommand, "Machine command payload is missing.", _stateRevision);
            }

            if ((machineCommand.Target.Kind == MachineKind.Phantom || machineCommand.Target.Kind == MachineKind.TransportDrone) &&
                !Ownership.CanControl(machineCommand.Target, key, _authorityEpoch, ServerTick))
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.MachineCommand, "Phantom/transport-drone command requires live stable-player ownership.", _stateRevision);
            }

            MachineCommandResult result = _gateway.ExecuteMachineCommand(machineCommand);
            if (!result.Accepted)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.MachineCommand, result.FailureReason, _stateRevision);
            }

            _stateRevision++;
            return new CoopAuthorityCommandResult { Kind = CoopClientCommandKind.MachineCommand, Accepted = true, Machine = result, StateRevision = _stateRevision };
        }

        private CoopAuthorityCommandResult SubmitClaimAutomation(CoopPlayerKey key, MachineInstanceId unit)
        {
            if (!TryGetGameplayPlayer(key, out CoopPlayerRunState? player, out string failure) || player == null)
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.ClaimAutomation, failure, _stateRevision);
            }

            if (!Ownership.TryAssign(unit, key, player.Slot, _authorityEpoch, ServerTick, _config.AutomationLeaseTicks))
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.ClaimAutomation, "Automation unit is unavailable, unregistered, or owned by another player.", _stateRevision);
            }

            _stateRevision++;
            return new CoopAuthorityCommandResult { Kind = CoopClientCommandKind.ClaimAutomation, Accepted = true, StateRevision = _stateRevision };
        }

        private CoopAuthorityCommandResult SubmitReleaseAutomation(CoopPlayerKey key, MachineInstanceId unit)
        {
            if (!TryGetGameplayPlayer(key, out _, out string failure))
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.ReleaseAutomation, failure, _stateRevision);
            }

            if (!Ownership.TryRelease(unit, key))
            {
                return CoopAuthorityCommandResult.Failure(CoopClientCommandKind.ReleaseAutomation, "Automation unit is not owned by this player.", _stateRevision);
            }

            _stateRevision++;
            return new CoopAuthorityCommandResult { Kind = CoopClientCommandKind.ReleaseAutomation, Accepted = true, StateRevision = _stateRevision };
        }

        private bool TryGetGameplayPlayer(CoopPlayerKey key, out CoopPlayerRunState? player, out string failure)
        {
            failure = string.Empty;
            if (!Players.TryGet(key, out player) || player == null)
            {
                failure = "Unknown stable player identity.";
                return false;
            }

            if (!player.Connected)
            {
                failure = "Player is disconnected.";
                return false;
            }

            if (_config.RequireSyncCompleteBeforeGameplay && !player.SyncComplete)
            {
                failure = "Player snapshot synchronization is not complete.";
                return false;
            }

            return true;
        }

        private void UpdatePlayerBag(CoopPlayerRunState player, InventoryBagSnapshot? bag)
        {
            if (bag == null)
            {
                return;
            }

            player.BagCapacity = bag.Capacity;
            player.BagContents = CoopGemComposition.FromArray(bag.Contents);
        }

        private void RefreshEconomyMirror()
        {
            CoopSimulationCapture capture = _gateway.CaptureState();
            if (capture.Economy?.Wallet != null)
            {
                TeamEconomy = new CoopTeamEconomySnapshot
                {
                    Revision = TeamEconomy.Revision,
                    DollarCents = capture.Economy.Wallet.DollarCents,
                    CaratMilliUnits = capture.Economy.Wallet.CaratMilliUnits
                };
            }
        }

        private CoopHelloResult Reject(CoopJoinRejectReason reason, string message)
        {
            return new CoopHelloResult(reason, _runEpoch, _authorityEpoch, -1, ServerTick, Journal.LatestSequence, _eventDigest.Value, message);
        }
    }
}
