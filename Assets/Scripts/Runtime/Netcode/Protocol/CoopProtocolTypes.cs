#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    public enum CoopSessionRole
    {
        Offline = 0,
        Host = 1,
        Server = 2,
        Client = 3
    }

    public enum CoopSessionState
    {
        Offline = 0,
        Configuring = 1,
        StartingTransport = 2,
        WaitingForHello = 3,
        Synchronizing = 4,
        InGame = 5,
        Leaving = 6,
        Faulted = 7
    }

    public enum CoopJoinRejectReason
    {
        None = 0,
        ProtocolMismatch = 1,
        GenerationMismatch = 2,
        SessionFull = 3,
        DuplicateStableKey = 4,
        LateJoinDisabled = 5,
        InvalidIdentity = 6,
        RunNotStarted = 7,
        HostMigrating = 8
    }

    public enum CoopZone : byte
    {
        Lobby = 0,
        UpperShaft = 1,
        Vault = 2,
        Strongroom = 3,
        Hoard = 4,
        MachineDeck = 5
    }

    public enum CoopInterestPriority : byte
    {
        Background = 0,
        Low = 1,
        Medium = 2,
        High = 3,
        Critical = 4
    }

    public enum CoopClientCommandKind : byte
    {
        Excavation = 1,
        SelectTool = 2,
        FenceBag = 3,
        Purchase = 4,
        MachineCommand = 5,
        ClaimAutomation = 6,
        ReleaseAutomation = 7
    }

    public readonly struct CoopHello
    {
        public CoopHello(int protocolVersion, int generationVersion, CoopPlayerKey playerKey, string displayName, ulong lastKnownEventSequence, uint clientNonce)
        {
            ProtocolVersion = protocolVersion;
            GenerationVersion = generationVersion;
            PlayerKey = playerKey;
            DisplayName = displayName ?? string.Empty;
            LastKnownEventSequence = lastKnownEventSequence;
            ClientNonce = clientNonce;
        }

        public int ProtocolVersion { get; }

        public int GenerationVersion { get; }

        public CoopPlayerKey PlayerKey { get; }

        public string DisplayName { get; }

        public ulong LastKnownEventSequence { get; }

        public uint ClientNonce { get; }
    }

    public readonly struct CoopHelloResult
    {
        public CoopHelloResult(
            CoopJoinRejectReason rejectReason,
            ulong runEpoch,
            uint authorityEpoch,
            int playerSlot,
            long serverTick,
            ulong eventHighWatermark,
            ulong eventStreamDigest,
            string message)
        {
            RejectReason = rejectReason;
            RunEpoch = runEpoch;
            AuthorityEpoch = authorityEpoch;
            PlayerSlot = playerSlot;
            ServerTick = serverTick;
            EventHighWatermark = eventHighWatermark;
            EventStreamDigest = eventStreamDigest;
            Message = message ?? string.Empty;
        }

        public CoopJoinRejectReason RejectReason { get; }

        public ulong RunEpoch { get; }

        public uint AuthorityEpoch { get; }

        public int PlayerSlot { get; }

        public long ServerTick { get; }

        public ulong EventHighWatermark { get; }

        public ulong EventStreamDigest { get; }

        public string Message { get; }

        public bool Accepted => RejectReason == CoopJoinRejectReason.None;
    }

    /// <summary>
    /// Quantized client extraction intent. Radius is integer millimeters so network replay never depends on float text,
    /// endian-dependent serialization, or client-specific rounding.
    /// </summary>
    public readonly struct CoopExcavationAction
    {
        public CoopExcavationAction(
            ulong runEpoch,
            uint authorityEpoch,
            CoopPlayerKey actor,
            ulong actionId,
            GemChunkCoordinate center,
            uint radiusMillimeters,
            long maxCount,
            ExcavationMode mode,
            ExcavationSourceKind sourceKind,
            ToolId tool,
            GemId preferredGem)
        {
            RunEpoch = runEpoch;
            AuthorityEpoch = authorityEpoch;
            Actor = actor;
            ActionId = actionId;
            Center = center;
            RadiusMillimeters = radiusMillimeters;
            MaxCount = maxCount;
            Mode = mode;
            SourceKind = sourceKind;
            Tool = tool;
            PreferredGem = preferredGem;
        }

        public ulong RunEpoch { get; }

        public uint AuthorityEpoch { get; }

        public CoopPlayerKey Actor { get; }

        public ulong ActionId { get; }

        public GemChunkCoordinate Center { get; }

        public uint RadiusMillimeters { get; }

        public long MaxCount { get; }

        public ExcavationMode Mode { get; }

        public ExcavationSourceKind SourceKind { get; }

        public ToolId Tool { get; }

        public GemId PreferredGem { get; }

        public float RadiusMeters => RadiusMillimeters / 1000.0f;

        public GemExcavationRequest ToFoundationRequest(int playerIndex)
        {
            return new GemExcavationRequest(
                Center,
                RadiusMeters,
                MaxCount,
                Mode,
                SourceKind,
                playerIndex,
                Tool,
                PreferredGem);
        }
    }

    [Flags]
    public enum CoopExcavationEventFlags : byte
    {
        None = 0,
        FullySatisfied = 1 << 0,
        ChamberEmpty = 1 << 1,
        LayerDepleted = 1 << 2,
        AutomationGenerated = 1 << 3
    }

    /// <summary>
    /// Exact authoritative extraction fact. It is value-type except for the immutable stable-key string,
    /// making journal copies and batch processing allocation-light.
    /// </summary>
    public struct CoopExcavationEvent
    {
        public ulong RunEpoch;
        public uint AuthorityEpoch;
        public ulong Sequence;
        public long ServerTick;
        public CoopPlayerKey Actor;
        public ulong ActionId;
        public GemChunkCoordinate Center;
        public uint RadiusMillimeters;
        public long RequestedCount;
        public long ExtractedTotal;
        public CoopGemComposition Extracted;
        public long ChamberRemaining;
        public CoopExcavationEventFlags Flags;
        public sbyte ExposedLayerIndex;
        public ExcavationMode Mode;
        public ExcavationSourceKind SourceKind;
        public ToolId Tool;
        public GemId PreferredGem;
        public uint PresentationSeed;

        public void WriteToDigest(ref CoopDigest64 digest)
        {
            digest.WriteUInt64(RunEpoch);
            digest.WriteUInt32(AuthorityEpoch);
            digest.WriteUInt64(Sequence);
            digest.WriteInt64(ServerTick);
            digest.WriteAsciiString(Actor.Value ?? string.Empty);
            digest.WriteUInt64(ActionId);
            digest.WriteInt32((int)Center.Chamber);
            digest.WriteInt32(Center.X);
            digest.WriteInt32(Center.Y);
            digest.WriteInt32(Center.Z);
            digest.WriteUInt32(RadiusMillimeters);
            digest.WriteInt64(RequestedCount);
            digest.WriteInt64(ExtractedTotal);
            digest.WriteComposition(Extracted);
            digest.WriteInt64(ChamberRemaining);
            digest.WriteByte((byte)Flags);
            digest.WriteByte(unchecked((byte)ExposedLayerIndex));
            digest.WriteByte((byte)Mode);
            digest.WriteByte((byte)SourceKind);
            digest.WriteByte((byte)Tool);
            digest.WriteByte((byte)PreferredGem);
            digest.WriteUInt32(PresentationSeed);
        }
    }

    public readonly struct CoopCheckpoint
    {
        public CoopCheckpoint(ulong runEpoch, uint authorityEpoch, long serverTick, ulong eventHighWatermark, ulong eventStreamDigest)
        {
            RunEpoch = runEpoch;
            AuthorityEpoch = authorityEpoch;
            ServerTick = serverTick;
            EventHighWatermark = eventHighWatermark;
            EventStreamDigest = eventStreamDigest;
        }

        public ulong RunEpoch { get; }

        public uint AuthorityEpoch { get; }

        public long ServerTick { get; }

        public ulong EventHighWatermark { get; }

        public ulong EventStreamDigest { get; }
    }

    public struct CoopClientCommand
    {
        public CoopClientCommandKind Kind;
        public CoopExcavationAction Excavation;
        public CoopPlayerKey Player;
        public ToolId Tool;
        public string OfferId;
        public MachineCommand? Machine;
        public MachineInstanceId AutomationUnit;
    }
}
