#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    /// <summary>Splits already compressed snapshot blocks into small application-owned fragments.</summary>
    public sealed class CoopSnapshotFragmenter
    {
        private readonly int _payloadBytes;

        public CoopSnapshotFragmenter(int payloadBytes)
        {
            if (payloadBytes < 128 || payloadBytes > 1400)
            {
                throw new ArgumentOutOfRangeException(nameof(payloadBytes), "Snapshot fragment payload should stay inside conservative internet-sized messages.");
            }

            _payloadBytes = payloadBytes;
        }

        public int FragmentCount(CoopSnapshotBlock block)
        {
            if (block == null)
            {
                throw new ArgumentNullException(nameof(block));
            }

            return Math.Max(1, (block.WirePayload.Length + _payloadBytes - 1) / _payloadBytes);
        }

        public CoopSnapshotFragment CreateFragment(CoopSnapshotManifest manifest, CoopSnapshotBlock block, int fragmentIndex)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            if (block == null)
            {
                throw new ArgumentNullException(nameof(block));
            }

            int count = FragmentCount(block);
            if (fragmentIndex < 0 || fragmentIndex >= count)
            {
                throw new ArgumentOutOfRangeException(nameof(fragmentIndex));
            }

            int offset = fragmentIndex * _payloadBytes;
            int length = Math.Min(_payloadBytes, block.WirePayload.Length - offset);
            var payload = new byte[length];
            Buffer.BlockCopy(block.WirePayload, offset, payload, 0, length);
            return new CoopSnapshotFragment
            {
                RunEpoch = manifest.RunEpoch,
                AuthorityEpoch = manifest.AuthorityEpoch,
                BlockIndex = block.BlockIndex,
                FragmentIndex = fragmentIndex,
                FragmentCount = count,
                Payload = payload
            };
        }
    }

    /// <summary>Binary codec for snapshot fragments. CRC corruption protection is provided by the codec wrapper.</summary>
    public sealed class CoopSnapshotFragmentCodec
    {
        private const uint Magic = 0x31475246U; // "FRG1"
        private const int MaxFragmentPayloadBytes = 1400;

        public byte[] Encode(in CoopSnapshotFragment fragment)
        {
            byte[] destination = new byte[MaxFragmentPayloadBytes + 128];
            int count = Encode(fragment, destination);
            var result = new byte[count];
            Buffer.BlockCopy(destination, 0, result, 0, count);
            return result;
        }

        public int Encode(in CoopSnapshotFragment fragment, byte[] destination)
        {
            if (fragment.Payload == null || fragment.Payload.Length == 0 || fragment.Payload.Length > MaxFragmentPayloadBytes)
            {
                throw new ArgumentException("Snapshot fragment payload must contain 1..1400 bytes.", nameof(fragment));
            }

            var writer = new CoopBinaryWriter();
            writer.Reset(destination);
            writer.WriteUInt32(Magic);
            writer.WriteByte((byte)CoopNetworkConstants.SnapshotFormatVersion);
            writer.WriteVarUInt64(fragment.RunEpoch);
            writer.WriteVarUInt32(fragment.AuthorityEpoch);
            writer.WriteVarInt32(fragment.BlockIndex);
            writer.WriteVarInt32(fragment.FragmentIndex);
            writer.WriteVarInt32(fragment.FragmentCount);
            writer.WriteVarInt32(fragment.Payload.Length);
            writer.WriteBytes(fragment.Payload, 0, fragment.Payload.Length);
            return CoopCodecUtil.FinalizeWithCrc(writer, Magic, (byte)CoopNetworkConstants.SnapshotFormatVersion);
        }

        public bool TryDecode(byte[] payload, out CoopSnapshotFragment fragment)
        {
            return TryDecode(payload, payload?.Length ?? 0, out fragment);
        }

        public bool TryDecode(byte[] payload, int count, out CoopSnapshotFragment fragment)
        {
            fragment = default;
            if (!CoopCodecUtil.TryValidateHeaderAndCrc(payload, count, Magic, (byte)CoopNetworkConstants.SnapshotFormatVersion, out int bodyLength))
            {
                return false;
            }

            var reader = new CoopBinaryReader(payload, CoopCodecUtil.HeaderBytes, bodyLength);
            if (!reader.ReadVarUInt64(out ulong runEpoch) ||
                !reader.ReadVarUInt32(out uint authorityEpoch) ||
                !reader.ReadVarInt32(out int blockIndex) ||
                !reader.ReadVarInt32(out int fragmentIndex) ||
                !reader.ReadVarInt32(out int fragmentCount) ||
                !reader.ReadVarInt32(out int length) ||
                length <= 0 || length > MaxFragmentPayloadBytes || blockIndex < 0 || fragmentIndex < 0 || fragmentCount <= 0 || fragmentIndex >= fragmentCount)
            {
                return false;
            }

            byte[] bytes = new byte[length];
            if (!reader.ReadBytes(bytes, length) || !reader.ConsumeExactly())
            {
                return false;
            }

            fragment = new CoopSnapshotFragment
            {
                RunEpoch = runEpoch,
                AuthorityEpoch = authorityEpoch,
                BlockIndex = blockIndex,
                FragmentIndex = fragmentIndex,
                FragmentCount = fragmentCount,
                Payload = bytes
            };
            return true;
        }
    }
}
