#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    public enum CoopSnapshotBlockKind : byte
    {
        RunMetadata = 1,
        Players = 2,
        TeamEconomy = 3,
        Inventory = 4,
        GemLedgerSummary = 5,
        GemLedgerChunks = 6,
        MachineAutomation = 7,
        AutomationOwnership = 8,
        EconomyService = 9
    }

    public readonly struct CoopSnapshotMetadata
    {
        public CoopSnapshotMetadata(
            int formatVersion,
            int protocolVersion,
            int generationVersion,
            ulong runEpoch,
            uint authorityEpoch,
            long serverTick,
            ulong eventHighWatermark,
            ulong eventStreamDigest)
        {
            FormatVersion = formatVersion;
            ProtocolVersion = protocolVersion;
            GenerationVersion = generationVersion;
            RunEpoch = runEpoch;
            AuthorityEpoch = authorityEpoch;
            ServerTick = serverTick;
            EventHighWatermark = eventHighWatermark;
            EventStreamDigest = eventStreamDigest;
        }

        public int FormatVersion { get; }
        public int ProtocolVersion { get; }
        public int GenerationVersion { get; }
        public ulong RunEpoch { get; }
        public uint AuthorityEpoch { get; }
        public long ServerTick { get; }
        public ulong EventHighWatermark { get; }
        public ulong EventStreamDigest { get; }
    }

    public struct CoopTeamEconomySnapshot
    {
        public long Revision;
        public long DollarCents;
        public long CaratMilliUnits;
    }

    /// <summary>Input gathered by the authority when creating a late-join/reconnect package.</summary>
    public sealed class CoopSnapshotSource
    {
        public CoopSnapshotMetadata Metadata;
        public CoopPlayerSnapshot[] Players = Array.Empty<CoopPlayerSnapshot>();
        public int PlayerCount;
        public CoopTeamEconomySnapshot TeamEconomy;
        public AutomationOwnershipEntry[] AutomationOwnership = Array.Empty<AutomationOwnershipEntry>();
        public int AutomationOwnershipCount;
        public CoopSimulationCapture? Simulation;
    }

    public sealed class CoopSnapshotBlock
    {
        public CoopSnapshotBlock(
            int blockIndex,
            string key,
            CoopSnapshotBlockKind kind,
            ChamberId chamber,
            CoopInterestPriority priority,
            byte[] uncompressedPayload,
            byte[] wirePayload,
            bool compressed,
            byte[] hash)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Snapshot block key is required.", nameof(key));
            }

            BlockIndex = blockIndex;
            Key = key;
            Kind = kind;
            Chamber = chamber;
            Priority = priority;
            UncompressedPayload = uncompressedPayload ?? throw new ArgumentNullException(nameof(uncompressedPayload));
            WirePayload = wirePayload ?? throw new ArgumentNullException(nameof(wirePayload));
            Compressed = compressed;
            Hash = hash ?? throw new ArgumentNullException(nameof(hash));
            if (hash.Length != CoopNetworkConstants.SnapshotBlockHashBytes)
            {
                throw new ArgumentException("Snapshot block hash must be SHA-256 length.", nameof(hash));
            }
        }

        public int BlockIndex { get; }
        public string Key { get; }
        public CoopSnapshotBlockKind Kind { get; }
        public ChamberId Chamber { get; }
        public CoopInterestPriority Priority { get; }
        public byte[] UncompressedPayload { get; }
        public byte[] WirePayload { get; }
        public bool Compressed { get; }
        public byte[] Hash { get; }
    }

    public struct CoopSnapshotBlockManifest
    {
        public int BlockIndex;
        public string Key;
        public CoopSnapshotBlockKind Kind;
        public ChamberId Chamber;
        public CoopInterestPriority Priority;
        public int UncompressedLength;
        public int WireLength;
        public bool Compressed;
        public int FragmentCount;
        public byte[] Hash;
    }

    public sealed class CoopSnapshotManifest
    {
        public int FormatVersion;
        public int ProtocolVersion;
        public int GenerationVersion;
        public ulong RunEpoch;
        public uint AuthorityEpoch;
        public long ServerTick;
        public ulong EventHighWatermark;
        public ulong EventStreamDigest;
        public ulong SnapshotDigest;
        public CoopSnapshotBlockManifest[] Blocks = Array.Empty<CoopSnapshotBlockManifest>();
    }

    public sealed class CoopSnapshotPackage
    {
        public CoopSnapshotPackage(CoopSnapshotManifest manifest, CoopSnapshotBlock[] blocks)
        {
            Manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            Blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
        }

        public CoopSnapshotManifest Manifest { get; }

        public CoopSnapshotBlock[] Blocks { get; }
    }

    public struct CoopSnapshotFragment
    {
        public ulong RunEpoch;
        public uint AuthorityEpoch;
        public int BlockIndex;
        public int FragmentIndex;
        public int FragmentCount;
        public byte[] Payload;
    }
}
