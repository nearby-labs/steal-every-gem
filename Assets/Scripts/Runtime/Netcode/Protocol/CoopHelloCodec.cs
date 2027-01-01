#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    /// <summary>Versioned compact codec for hello and admission-control messages.</summary>
    public static class CoopHelloCodec
    {
        private const uint HelloMagic = 0x31484C47U; // GLH1 little endian marker value
        private const uint ResultMagic = 0x31524847U; // GHR1 little endian marker value
        private const byte Version = 1;

        public static int EncodeHello(in CoopHello hello, byte[] destination)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(destination);
            writer.WriteUInt32(HelloMagic);
            writer.WriteByte(Version);
            writer.WriteVarInt32(hello.ProtocolVersion);
            writer.WriteVarInt32(hello.GenerationVersion);
            writer.WriteString(hello.PlayerKey.Value, CoopNetworkConstants.MaxStableKeyLength);
            writer.WriteString(hello.DisplayName, CoopNetworkConstants.MaxDisplayNameLength);
            writer.WriteVarUInt64(hello.LastKnownEventSequence);
            writer.WriteUInt32(hello.ClientNonce);
            return CoopCodecUtil.FinishWithCrc(writer);
        }

        public static bool TryDecodeHello(byte[] data, int count, out CoopHello hello)
        {
            hello = default;
            if (!CoopCodecUtil.HasValidCrc(data, 0, count, 8))
            {
                return false;
            }

            var reader = new CoopBinaryReader(data, 0, count - 4);
            if (!CoopCodecUtil.ReadMagicAndVersion(ref reader, HelloMagic, Version) ||
                !reader.ReadVarInt32(out int protocolVersion) ||
                !reader.ReadVarInt32(out int generationVersion) ||
                !reader.ReadString(out string key, CoopNetworkConstants.MaxStableKeyLength) ||
                !reader.ReadString(out string displayName, CoopNetworkConstants.MaxDisplayNameLength) ||
                !reader.ReadVarUInt64(out ulong lastKnownEvent) ||
                !reader.ReadUInt32(out uint clientNonce) ||
                !CoopPlayerKey.IsValidValue(key))
            {
                return false;
            }

            if (!reader.ConsumeExactly())
            {
                return false;
            }

            hello = new CoopHello(protocolVersion, generationVersion, new CoopPlayerKey(key), displayName, lastKnownEvent, clientNonce);
            return true;
        }

        public static int EncodeResult(in CoopHelloResult result, byte[] destination)
        {
            var writer = new CoopBinaryWriter();
            writer.Reset(destination);
            writer.WriteUInt32(ResultMagic);
            writer.WriteByte(Version);
            writer.WriteByte((byte)result.RejectReason);
            writer.WriteVarUInt64(result.RunEpoch);
            writer.WriteVarUInt32(result.AuthorityEpoch);
            writer.WriteVarInt32(result.PlayerSlot);
            writer.WriteVarInt64(result.ServerTick);
            writer.WriteVarUInt64(result.EventHighWatermark);
            writer.WriteUInt64(result.EventStreamDigest);
            writer.WriteString(result.Message, 128);
            return CoopCodecUtil.FinishWithCrc(writer);
        }

        public static bool TryDecodeResult(byte[] data, int count, out CoopHelloResult result)
        {
            result = default;
            if (!CoopCodecUtil.HasValidCrc(data, 0, count, 8))
            {
                return false;
            }

            var reader = new CoopBinaryReader(data, 0, count - 4);
            if (!CoopCodecUtil.ReadMagicAndVersion(ref reader, ResultMagic, Version) ||
                !reader.ReadByte(out byte reject) ||
                !reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadVarInt32(out int playerSlot) ||
                !reader.ReadVarInt64(out long serverTick) ||
                !reader.ReadVarUInt64(out ulong eventHighWatermark) ||
                !reader.ReadUInt64(out ulong eventDigest) ||
                !reader.ReadString(out string message, 128))
            {
                return false;
            }

            if (!reader.ConsumeExactly())
            {
                return false;
            }

            result = new CoopHelloResult((CoopJoinRejectReason)reject, runEpoch, authorityEpoch, playerSlot, serverTick, eventHighWatermark, eventDigest, message);
            return true;
        }
    }
}
