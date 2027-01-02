#nullable enable

namespace StealEveryGem.Netcode
{
    /// <summary>Codec for periodic consistency checkpoints and compact sync-complete notifications.</summary>
    public static class CoopCheckpointCodec
    {
        private const uint CheckpointMagic = 0x314B4347U; // GCK1 marker value
        private const uint SyncMagic = 0x31435347U; // GSC1 marker value
        private const byte Version = 1;

        public static int EncodeCheckpoint(in CoopCheckpoint checkpoint, byte[] destination)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(destination);
            writer.WriteUInt32(CheckpointMagic);
            writer.WriteByte(Version);
            writer.WriteVarUInt64(checkpoint.RunEpoch);
            writer.WriteVarUInt32(checkpoint.AuthorityEpoch);
            writer.WriteVarInt64(checkpoint.ServerTick);
            writer.WriteVarUInt64(checkpoint.EventHighWatermark);
            writer.WriteUInt64(checkpoint.EventStreamDigest);
            return CoopCodecUtil.FinishWithCrc(writer);
        }

        public static bool TryDecodeCheckpoint(byte[] data, int count, out CoopCheckpoint checkpoint)
        {
            checkpoint = default;
            if (!CoopCodecUtil.HasValidCrc(data, 0, count, 8))
            {
                return false;
            }

            var reader = new CoopBinaryReader(data, 0, count - 4);
            if (!CoopCodecUtil.ReadMagicAndVersion(ref reader, CheckpointMagic, Version) ||
                !reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadVarInt64(out long serverTick) ||
                !reader.ReadVarUInt64(out ulong highWatermark) ||
                !reader.ReadUInt64(out ulong digest) ||
                !reader.ConsumeExactly())
            {
                return false;
            }

            checkpoint = new CoopCheckpoint(runEpoch, authorityEpoch, serverTick, highWatermark, digest);
            return true;
        }

        public static int EncodeSyncComplete(ulong runEpoch, uint authorityEpoch, CoopPlayerKey player, ulong eventHighWatermark, ulong snapshotDigest, byte[] destination)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(destination);
            writer.WriteUInt32(SyncMagic);
            writer.WriteByte(Version);
            writer.WriteVarUInt64(runEpoch);
            writer.WriteVarUInt32(authorityEpoch);
            writer.WriteString(player.Value, CoopNetworkConstants.MaxStableKeyLength);
            writer.WriteVarUInt64(eventHighWatermark);
            writer.WriteUInt64(snapshotDigest);
            return CoopCodecUtil.FinishWithCrc(writer);
        }

        public static bool TryDecodeSyncComplete(byte[] data, int count, out ulong runEpoch, out uint authorityEpoch, out CoopPlayerKey player, out ulong eventHighWatermark, out ulong snapshotDigest)
        {
            runEpoch = 0UL;
            authorityEpoch = 0U;
            player = default;
            eventHighWatermark = 0UL;
            snapshotDigest = 0UL;
            if (!CoopCodecUtil.HasValidCrc(data, 0, count, 8))
            {
                return false;
            }

            var reader = new CoopBinaryReader(data, 0, count - 4);
            if (!CoopCodecUtil.ReadMagicAndVersion(ref reader, SyncMagic, Version) ||
                !reader.ReadVarUInt64(out runEpoch) ||
                !reader.ReadVarUInt32(out authorityEpoch) ||
                !reader.ReadString(out string key, CoopNetworkConstants.MaxStableKeyLength) ||
                !CoopPlayerKey.IsValidValue(key) ||
                !reader.ReadVarUInt64(out eventHighWatermark) ||
                !reader.ReadUInt64(out snapshotDigest) ||
                !reader.ConsumeExactly())
            {
                return false;
            }

            player = new CoopPlayerKey(key);
            return true;
        }
    }
}
