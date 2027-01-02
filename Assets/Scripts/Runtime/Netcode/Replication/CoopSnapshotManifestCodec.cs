#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    /// <summary>Versioned compact wire codec for snapshot manifests. The manifest is small control data and is CRC-protected.</summary>
    public sealed class CoopSnapshotManifestCodec
    {
        private const uint Magic = 0x314E414DU; // "MAN1"
        private const int MaxKeyLength = 128;
        private const int MaxBlocks = 255;

        public byte[] Encode(CoopSnapshotManifest manifest)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            if (manifest.Blocks == null || manifest.Blocks.Length == 0 || manifest.Blocks.Length > MaxBlocks)
            {
                throw new ArgumentException("Snapshot manifest must contain between one and 255 blocks.", nameof(manifest));
            }

            var writer = new CoopBinaryWriter();
            writer.Reset(new byte[65536]);
            writer.WriteUInt32(Magic);
            writer.WriteByte((byte)CoopNetworkConstants.SnapshotFormatVersion);
            writer.WriteVarInt32(manifest.FormatVersion);
            writer.WriteVarInt32(manifest.ProtocolVersion);
            writer.WriteVarInt32(manifest.GenerationVersion);
            writer.WriteVarUInt64(manifest.RunEpoch);
            writer.WriteVarUInt32(manifest.AuthorityEpoch);
            writer.WriteVarInt64(manifest.ServerTick);
            writer.WriteVarUInt64(manifest.EventHighWatermark);
            writer.WriteUInt64(manifest.EventStreamDigest);
            writer.WriteUInt64(manifest.SnapshotDigest);
            writer.WriteVarUInt32(unchecked((uint)manifest.Blocks.Length));

            for (int i = 0; i < manifest.Blocks.Length; i++)
            {
                CoopSnapshotBlockManifest block = manifest.Blocks[i];
                writer.WriteVarInt32(block.BlockIndex);
                writer.WriteString(block.Key ?? string.Empty, MaxKeyLength);
                writer.WriteByte((byte)block.Kind);
                writer.WriteByte((byte)block.Chamber);
                writer.WriteByte((byte)block.Priority);
                writer.WriteVarInt32(block.UncompressedLength);
                writer.WriteVarInt32(block.WireLength);
                writer.WriteBool(block.Compressed);
                writer.WriteVarInt32(block.FragmentCount);
                if (block.Hash == null || block.Hash.Length != CoopNetworkConstants.SnapshotBlockHashBytes)
                {
                    throw new InvalidOperationException("Every manifest block requires a 32-byte SHA-256 hash.");
                }

                writer.WriteBytes(block.Hash, 0, block.Hash.Length);
            }

            CoopCodecUtil.FinalizeWithCrc(writer, Magic, (byte)CoopNetworkConstants.SnapshotFormatVersion);
            return CoopCodecUtil.CopyWrittenBytes(writer);
        }

        public bool TryDecode(byte[] payload, out CoopSnapshotManifest manifest)
        {
            return TryDecode(payload, payload?.Length ?? 0, out manifest);
        }

        public bool TryDecode(byte[] payload, int count, out CoopSnapshotManifest manifest)
        {
            manifest = new CoopSnapshotManifest();
            if (!CoopCodecUtil.TryValidateHeaderAndCrc(payload, count, Magic, (byte)CoopNetworkConstants.SnapshotFormatVersion, out int bodyLength))
            {
                return false;
            }

            var reader = new CoopBinaryReader(payload, CoopCodecUtil.HeaderBytes, bodyLength);
            if (!reader.ReadVarInt32(out int formatVersion) ||
                !reader.ReadVarInt32(out int protocolVersion) ||
                !reader.ReadVarInt32(out int generationVersion) ||
                !reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadVarInt64(out long serverTick) ||
                !reader.ReadVarUInt64(out ulong eventHighWatermark) ||
                !reader.ReadUInt64(out ulong eventDigest) ||
                !reader.ReadUInt64(out ulong snapshotDigest) ||
                !reader.ReadVarUInt32(out uint blockCount) ||
                blockCount == 0 || blockCount > MaxBlocks)
            {
                return false;
            }

            var blocks = new CoopSnapshotBlockManifest[unchecked((int)blockCount)];
            for (int i = 0; i < blocks.Length; i++)
            {
                byte[] hash = new byte[CoopNetworkConstants.SnapshotBlockHashBytes];
                int blockIndex;
                string key;
                byte kind;
                byte chamber;
                byte priority;
                int uncompressedLength;
                int wireLength;
                bool compressed;
                int fragmentCount;
                if (!reader.ReadVarInt32(out blockIndex) ||
                    !reader.ReadString(out key, MaxKeyLength) ||
                    !reader.ReadByte(out kind) ||
                    !reader.ReadByte(out chamber) ||
                    !reader.ReadByte(out priority) ||
                    !reader.ReadVarInt32(out uncompressedLength) ||
                    !reader.ReadVarInt32(out wireLength) ||
                    !reader.ReadBool(out compressed) ||
                    !reader.ReadVarInt32(out fragmentCount) ||
                    !reader.ReadBytes(hash, hash.Length))
                {
                    return false;
                }

                if (blockIndex != i || string.IsNullOrEmpty(key) || !Enum.IsDefined(typeof(CoopSnapshotBlockKind), kind) ||
                    chamber > (byte)ChamberId.Hoard || !Enum.IsDefined(typeof(CoopInterestPriority), priority) ||
                    uncompressedLength < 0 || wireLength < 0 || fragmentCount <= 0 || wireLength > uncompressedLength * 2 + 1024)
                {
                    return false;
                }

                blocks[i] = new CoopSnapshotBlockManifest
                {
                    BlockIndex = blockIndex,
                    Key = key,
                    Kind = (CoopSnapshotBlockKind)kind,
                    Chamber = (ChamberId)chamber,
                    Priority = (CoopInterestPriority)priority,
                    UncompressedLength = uncompressedLength,
                    WireLength = wireLength,
                    Compressed = compressed,
                    FragmentCount = fragmentCount,
                    Hash = hash
                };
            }

            if (!reader.ConsumeExactly())
            {
                return false;
            }

            manifest = new CoopSnapshotManifest
            {
                FormatVersion = formatVersion,
                ProtocolVersion = protocolVersion,
                GenerationVersion = generationVersion,
                RunEpoch = runEpoch,
                AuthorityEpoch = authorityEpoch,
                ServerTick = serverTick,
                EventHighWatermark = eventHighWatermark,
                EventStreamDigest = eventDigest,
                SnapshotDigest = snapshotDigest,
                Blocks = blocks
            };
            return true;
        }
    }
}
