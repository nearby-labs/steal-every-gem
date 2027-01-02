#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    [Serializable]
    public sealed class GemChunkLedgerBlock
    {
        public ChamberId Chamber;
        public int ChunkGroupIndex;
        public GemChunkLedgerState[] Chunks = Array.Empty<GemChunkLedgerState>();
    }

    public readonly struct CoopSnapshotPackageBuildResult
    {
        public CoopSnapshotPackageBuildResult(CoopSnapshotPackage package, int totalUncompressedBytes, int totalWireBytes, string warning)
        {
            Package = package;
            TotalUncompressedBytes = totalUncompressedBytes;
            TotalWireBytes = totalWireBytes;
            Warning = warning ?? string.Empty;
        }

        public CoopSnapshotPackage Package { get; }

        public int TotalUncompressedBytes { get; }

        public int TotalWireBytes { get; }

        public string Warning { get; }
    }

    /// <summary>
    /// Builds deterministic late-join and reconnect packages. Exact ledger chunks are split into independently hashed
    /// blocks so reconnects can be resynchronised by comparison rather than by resending one monolithic save payload.
    /// </summary>
    public sealed class CoopSnapshotPackageBuilder
    {
        private readonly ISaveJsonSerializer _json;
        private readonly UTF8Encoding _utf8 = new UTF8Encoding(false, true);
        private readonly List<CoopSnapshotBlock> _blocks = new List<CoopSnapshotBlock>(64);

        public CoopSnapshotPackageBuilder(ISaveJsonSerializer json)
        {
            _json = json ?? throw new ArgumentNullException(nameof(json));
        }

        public CoopSnapshotPackageBuildResult Build(CoopSnapshotSource source, CoopNetworkConfig config)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            config.Validate();
            if (source.Metadata.FormatVersion != CoopNetworkConstants.SnapshotFormatVersion ||
                source.Metadata.ProtocolVersion != CoopNetworkConstants.CurrentProtocolVersion ||
                source.Metadata.GenerationVersion != CoopNetworkConstants.CurrentGenerationVersion)
            {
                throw new InvalidOperationException("Snapshot metadata versions do not match the local protocol/generation versions.");
            }

            _blocks.Clear();
            AddBlock("run/metadata", CoopSnapshotBlockKind.RunMetadata, ChamberId.None, CoopInterestPriority.Critical, CoopSnapshotPayloadCodec.EncodeMetadata(source.Metadata), config);
            AddBlock("players/roster", CoopSnapshotBlockKind.Players, ChamberId.None, CoopInterestPriority.Critical, CoopSnapshotPayloadCodec.EncodePlayers(source.Players, source.PlayerCount), config);
            AddBlock("economy/team", CoopSnapshotBlockKind.TeamEconomy, ChamberId.None, CoopInterestPriority.Critical, CoopSnapshotPayloadCodec.EncodeTeamEconomy(source.TeamEconomy), config);
            if (source.AutomationOwnershipCount > 0)
            {
                AddBlock("automation/ownership", CoopSnapshotBlockKind.AutomationOwnership, ChamberId.None, CoopInterestPriority.High, CoopSnapshotPayloadCodec.EncodeOwnership(source.AutomationOwnership, source.AutomationOwnershipCount), config);
            }

            CoopSimulationCapture? simulation = source.Simulation;
            if (simulation != null)
            {
                if (simulation.Inventory != null)
                {
                    AddJsonBlock("inventory/bags", CoopSnapshotBlockKind.Inventory, ChamberId.None, CoopInterestPriority.Critical, simulation.Inventory, config);
                }

                if (simulation.Economy != null)
                {
                    AddJsonBlock("economy/service", CoopSnapshotBlockKind.EconomyService, ChamberId.None, CoopInterestPriority.Critical, simulation.Economy, config);
                }

                if (simulation.Machines != null)
                {
                    AddJsonBlock("machines/automation", CoopSnapshotBlockKind.MachineAutomation, ChamberId.None, CoopInterestPriority.High, simulation.Machines, config);
                }

                if (simulation.GemLedger != null)
                {
                    AddGemLedgerBlocks(simulation.GemLedger, config);
                }
            }

            if (_blocks.Count > 255)
            {
                throw new InvalidOperationException($"Snapshot block count {_blocks.Count} exceeds the one-byte manifest limit.");
            }

            int totalUncompressed = 0;
            int totalWire = 0;
            var digest = new CoopDigest64();
            var manifests = new CoopSnapshotBlockManifest[_blocks.Count];
            for (int i = 0; i < _blocks.Count; i++)
            {
                CoopSnapshotBlock block = _blocks[i];
                totalUncompressed += block.UncompressedPayload.Length;
                totalWire += block.WirePayload.Length;
                for (int h = 0; h < block.Hash.Length; h++)
                {
                    digest.WriteByte(block.Hash[h]);
                }

                int fragmentCount = Math.Max(1, (block.WirePayload.Length + config.SnapshotFragmentPayloadBytes - 1) / config.SnapshotFragmentPayloadBytes);
                manifests[i] = new CoopSnapshotBlockManifest
                {
                    BlockIndex = block.BlockIndex,
                    Key = block.Key,
                    Kind = block.Kind,
                    Chamber = block.Chamber,
                    Priority = block.Priority,
                    UncompressedLength = block.UncompressedPayload.Length,
                    WireLength = block.WirePayload.Length,
                    Compressed = block.Compressed,
                    FragmentCount = fragmentCount,
                    Hash = (byte[])block.Hash.Clone()
                };
            }

            if (totalWire > config.MigrationCompressedBudgetBytes)
            {
                throw new InvalidOperationException($"Snapshot package wire size {totalWire} bytes exceeds migration compressed budget {config.MigrationCompressedBudgetBytes} bytes.");
            }

            string warning = totalWire > config.MigrationWarningBudgetBytes
                ? $"Snapshot package wire size {totalWire} bytes is above warning budget {config.MigrationWarningBudgetBytes} bytes."
                : string.Empty;

            var manifest = new CoopSnapshotManifest
            {
                FormatVersion = source.Metadata.FormatVersion,
                ProtocolVersion = source.Metadata.ProtocolVersion,
                GenerationVersion = source.Metadata.GenerationVersion,
                RunEpoch = source.Metadata.RunEpoch,
                AuthorityEpoch = source.Metadata.AuthorityEpoch,
                ServerTick = source.Metadata.ServerTick,
                EventHighWatermark = source.Metadata.EventHighWatermark,
                EventStreamDigest = source.Metadata.EventStreamDigest,
                SnapshotDigest = digest.Value,
                Blocks = manifests
            };

            return new CoopSnapshotPackageBuildResult(new CoopSnapshotPackage(manifest, _blocks.ToArray()), totalUncompressed, totalWire, warning);
        }

        private void AddGemLedgerBlocks(GemLedgerSnapshot ledger, CoopNetworkConfig config)
        {
            ChamberLedgerSnapshot[] chambers = ledger.Chambers ?? Array.Empty<ChamberLedgerSnapshot>();
            for (int chamberIndex = 0; chamberIndex < chambers.Length; chamberIndex++)
            {
                ChamberLedgerSnapshot chamber = chambers[chamberIndex];
                var summary = new ChamberLedgerSnapshot
                {
                    Chamber = chamber.Chamber,
                    OriginalCount = chamber.OriginalCount,
                    RemainingCount = chamber.RemainingCount,
                    RemainingByGem = chamber.RemainingByGem != null ? (GemStack[])chamber.RemainingByGem.Clone() : Array.Empty<GemStack>(),
                    Chunks = Array.Empty<GemChunkLedgerState>()
                };

                string chamberPrefix = "ledger/chamber/" + unchecked((int)chamber.Chamber).ToString("D2");
                AddJsonBlock(chamberPrefix + "/summary", CoopSnapshotBlockKind.GemLedgerSummary, chamber.Chamber, CoopInterestPriority.Critical, summary, config);

                GemChunkLedgerState[] chunks = chamber.Chunks ?? Array.Empty<GemChunkLedgerState>();
                int groupSize = Math.Max(1, config.LedgerChunksPerSnapshotBlock);
                int groupCount = (chunks.Length + groupSize - 1) / groupSize;
                for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
                {
                    int start = groupIndex * groupSize;
                    int length = Math.Min(groupSize, chunks.Length - start);
                    var groupChunks = new GemChunkLedgerState[length];
                    Array.Copy(chunks, start, groupChunks, 0, length);
                    var block = new GemChunkLedgerBlock
                    {
                        Chamber = chamber.Chamber,
                        ChunkGroupIndex = groupIndex,
                        Chunks = groupChunks
                    };

                    AddJsonBlock(chamberPrefix + "/chunks/" + groupIndex.ToString("D4"), CoopSnapshotBlockKind.GemLedgerChunks, chamber.Chamber, CoopInterestPriority.Medium, block, config);
                }
            }
        }

        private void AddJsonBlock<T>(string key, CoopSnapshotBlockKind kind, ChamberId chamber, CoopInterestPriority priority, T payload, CoopNetworkConfig config)
        {
            string json = _json.Serialize(payload);
            AddBlock(key, kind, chamber, priority, _utf8.GetBytes(json), config);
        }

        private void AddBlock(string key, CoopSnapshotBlockKind kind, ChamberId chamber, CoopInterestPriority priority, byte[] uncompressed, CoopNetworkConfig config)
        {
            byte[] wire = CoopBlockCompressor.Compress(uncompressed, out bool compressed);
            byte[] hash = CoopBlockCompressor.Sha256(uncompressed);
            _blocks.Add(new CoopSnapshotBlock(_blocks.Count, key, kind, chamber, priority, uncompressed, wire, compressed, hash));
        }
    }
}
