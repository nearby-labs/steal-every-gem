#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    public sealed class CoopSnapshotApplyResult
    {
        public CoopSnapshotMetadata Metadata;
        public CoopPlayerSnapshot[] Players = Array.Empty<CoopPlayerSnapshot>();
        public int PlayerCount;
        public CoopTeamEconomySnapshot TeamEconomy;
        public AutomationOwnershipEntry[] AutomationOwnership = Array.Empty<AutomationOwnershipEntry>();
        public int AutomationOwnershipCount;
    }

    /// <summary>
    /// Validates and applies a complete reassembled snapshot. Parsing and consistency checks finish before any
    /// foundation service is restored, avoiding partial application of malformed packages.
    /// </summary>
    public sealed class CoopSnapshotApplier
    {
        private sealed class ChunkGroup
        {
            public int Index;
            public GemChunkLedgerState[] Chunks = Array.Empty<GemChunkLedgerState>();
        }

        private readonly ISaveJsonSerializer _json;
        private readonly ICoopSimulationGateway _gateway;
        private readonly UTF8Encoding _utf8 = new UTF8Encoding(false, true);
        private readonly CoopPlayerSnapshot[] _players = new CoopPlayerSnapshot[CoopNetworkConstants.MaxPlayers];
        private readonly AutomationOwnershipEntry[] _ownership = new AutomationOwnershipEntry[64];

        public CoopSnapshotApplier(ISaveJsonSerializer json, ICoopSimulationGateway gateway)
        {
            _json = json ?? throw new ArgumentNullException(nameof(json));
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        }

        public CoopSnapshotApplyResult Apply(CoopSnapshotManifest manifest, CoopReassembledBlock[] blocks, int blockCount)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            if (blocks == null)
            {
                throw new ArgumentNullException(nameof(blocks));
            }

            if (manifest.Blocks == null || blockCount != manifest.Blocks.Length || blockCount > blocks.Length)
            {
                throw new ArgumentException("Received block count must exactly match the manifest.", nameof(blocks));
            }

            if (manifest.FormatVersion != CoopNetworkConstants.SnapshotFormatVersion ||
                manifest.ProtocolVersion != CoopNetworkConstants.CurrentProtocolVersion ||
                manifest.GenerationVersion != CoopNetworkConstants.CurrentGenerationVersion)
            {
                throw new InvalidOperationException("Snapshot manifest protocol/generation versions are incompatible with this client.");
            }

            var byIndex = new CoopReassembledBlock?[manifest.Blocks.Length];
            var digest = new CoopDigest64();
            for (int i = 0; i < blockCount; i++)
            {
                CoopReassembledBlock block = blocks[i];
                if (block.BlockIndex < 0 || block.BlockIndex >= byIndex.Length || byIndex[block.BlockIndex] != null)
                {
                    throw new InvalidOperationException("Snapshot contains duplicate or out-of-range block indexes.");
                }

                CoopSnapshotBlockManifest blockManifest = manifest.Blocks[block.BlockIndex];
                if (block.Key != blockManifest.Key || !CoopBlockCompressor.HashEquals(block.Hash, blockManifest.Hash))
                {
                    throw new InvalidOperationException("Snapshot block key/hash does not match the manifest.");
                }

                for (int h = 0; h < block.Hash.Length; h++)
                {
                    digest.WriteByte(block.Hash[h]);
                }

                byIndex[block.BlockIndex] = block;
            }

            if (digest.Value != manifest.SnapshotDigest)
            {
                throw new InvalidOperationException("Snapshot block hash digest does not match the manifest.");
            }

            CoopSnapshotMetadata metadata = default;
            CoopTeamEconomySnapshot teamEconomy = default;
            int playerCount = 0;
            int ownershipCount = 0;
            InventoryServiceSnapshot? inventory = null;
            EconomySnapshot? economy = null;
            MachineAutomationSnapshot? machines = null;
            var chamberSummaries = new Dictionary<ChamberId, ChamberLedgerSnapshot>();
            var chamberChunks = new Dictionary<ChamberId, List<ChunkGroup>>();

            for (int i = 0; i < byIndex.Length; i++)
            {
                CoopReassembledBlock? block = byIndex[i];
                if (block == null)
                {
                    throw new InvalidOperationException("Snapshot is incomplete; every manifest block must be present.");
                }

                CoopSnapshotBlockManifest blockManifest = manifest.Blocks[i];
                switch (blockManifest.Kind)
                {
                    case CoopSnapshotBlockKind.RunMetadata:
                        if (!CoopSnapshotPayloadCodec.TryDecodeMetadata(block.UncompressedPayload, out metadata))
                        {
                            throw new InvalidOperationException("Run metadata snapshot block is malformed.");
                        }
                        break;
                    case CoopSnapshotBlockKind.Players:
                        if (!CoopSnapshotPayloadCodec.TryDecodePlayers(block.UncompressedPayload, _players, out playerCount))
                        {
                            throw new InvalidOperationException("Player roster snapshot block is malformed.");
                        }
                        break;
                    case CoopSnapshotBlockKind.TeamEconomy:
                        if (!CoopSnapshotPayloadCodec.TryDecodeTeamEconomy(block.UncompressedPayload, out teamEconomy))
                        {
                            throw new InvalidOperationException("Team economy mirror snapshot block is malformed.");
                        }
                        break;
                    case CoopSnapshotBlockKind.AutomationOwnership:
                        if (!CoopSnapshotPayloadCodec.TryDecodeOwnership(block.UncompressedPayload, _ownership, out ownershipCount))
                        {
                            throw new InvalidOperationException("Automation ownership snapshot block is malformed.");
                        }
                        break;
                    case CoopSnapshotBlockKind.Inventory:
                        inventory = DeserializeJson<InventoryServiceSnapshot>(block.UncompressedPayload);
                        break;
                    case CoopSnapshotBlockKind.EconomyService:
                        economy = DeserializeJson<EconomySnapshot>(block.UncompressedPayload);
                        break;
                    case CoopSnapshotBlockKind.MachineAutomation:
                        machines = DeserializeJson<MachineAutomationSnapshot>(block.UncompressedPayload);
                        break;
                    case CoopSnapshotBlockKind.GemLedgerSummary:
                        ChamberLedgerSnapshot summary = DeserializeJson<ChamberLedgerSnapshot>(block.UncompressedPayload);
                        if (chamberSummaries.ContainsKey(summary.Chamber))
                        {
                            throw new InvalidOperationException("Snapshot contains duplicate chamber ledger summaries.");
                        }

                        chamberSummaries.Add(summary.Chamber, summary);
                        break;
                    case CoopSnapshotBlockKind.GemLedgerChunks:
                        GemChunkLedgerBlock chunkBlock = DeserializeJson<GemChunkLedgerBlock>(block.UncompressedPayload);
                        if (!chamberChunks.TryGetValue(chunkBlock.Chamber, out List<ChunkGroup>? groups))
                        {
                            groups = new List<ChunkGroup>();
                            chamberChunks.Add(chunkBlock.Chamber, groups);
                        }

                        groups.Add(new ChunkGroup { Index = chunkBlock.ChunkGroupIndex, Chunks = chunkBlock.Chunks ?? Array.Empty<GemChunkLedgerState>() });
                        break;
                    default:
                        throw new InvalidOperationException("Unknown snapshot block kind " + blockManifest.Kind + ".");
                }
            }

            if (metadata.RunEpoch != manifest.RunEpoch || metadata.AuthorityEpoch != manifest.AuthorityEpoch ||
                metadata.EventHighWatermark != manifest.EventHighWatermark || metadata.EventStreamDigest != manifest.EventStreamDigest)
            {
                throw new InvalidOperationException("Run metadata block does not match the snapshot manifest.");
            }

            GemLedgerSnapshot? ledger = null;
            if (chamberSummaries.Count != 0)
            {
                ledger = BuildLedgerSnapshot(chamberSummaries, chamberChunks);
            }
            else if (chamberChunks.Count != 0)
            {
                throw new InvalidOperationException("Snapshot contains ledger chunk blocks without chamber summaries.");
            }

            var capture = new CoopSimulationCapture
            {
                Inventory = inventory,
                Economy = economy,
                Machines = machines,
                GemLedger = ledger
            };
            _gateway.RestoreState(capture);

            var result = new CoopSnapshotApplyResult
            {
                Metadata = metadata,
                PlayerCount = playerCount,
                TeamEconomy = teamEconomy,
                AutomationOwnershipCount = ownershipCount,
                Players = new CoopPlayerSnapshot[playerCount],
                AutomationOwnership = new AutomationOwnershipEntry[ownershipCount]
            };
            Array.Copy(_players, result.Players, playerCount);
            Array.Copy(_ownership, result.AutomationOwnership, ownershipCount);
            return result;
        }

        private T DeserializeJson<T>(byte[] payload)
        {
            string json = _utf8.GetString(payload, 0, payload.Length);
            return _json.Deserialize<T>(json);
        }

        private static GemLedgerSnapshot BuildLedgerSnapshot(Dictionary<ChamberId, ChamberLedgerSnapshot> summaries, Dictionary<ChamberId, List<ChunkGroup>> chunkGroups)
        {
            var chambers = new List<ChamberLedgerSnapshot>(summaries.Values);
            chambers.Sort((left, right) => ((int)left.Chamber).CompareTo((int)right.Chamber));
            for (int i = 0; i < chambers.Count; i++)
            {
                ChamberLedgerSnapshot summary = chambers[i];
                if (!chunkGroups.TryGetValue(summary.Chamber, out List<ChunkGroup>? groups))
                {
                    summary.Chunks = Array.Empty<GemChunkLedgerState>();
                    continue;
                }

                groups.Sort((left, right) => left.Index.CompareTo(right.Index));
                int totalChunks = 0;
                for (int g = 0; g < groups.Count; g++)
                {
                    if (groups[g].Index != g)
                    {
                        throw new InvalidOperationException("Ledger chunk groups for chamber " + summary.Chamber + " are missing or duplicated.");
                    }

                    totalChunks += groups[g].Chunks.Length;
                }

                var chunks = new GemChunkLedgerState[totalChunks];
                int offset = 0;
                for (int g = 0; g < groups.Count; g++)
                {
                    Array.Copy(groups[g].Chunks, 0, chunks, offset, groups[g].Chunks.Length);
                    offset += groups[g].Chunks.Length;
                }

                summary.Chunks = chunks;
            }

            return new GemLedgerSnapshot { Chambers = chambers.ToArray() };
        }
    }
}
