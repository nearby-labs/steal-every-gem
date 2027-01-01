#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    public static class CoopCodecUtil
    {
        public const int HeaderBytes = 5;

        /// <summary>Finishes a payload whose magic/version header has already been written by the caller.</summary>
        public static int FinalizeWithCrc(CoopBinaryWriter writer, uint magic, byte version)
        {
            return FinishWithCrc(writer);
        }

        public static byte[] CopyWrittenBytes(CoopBinaryWriter writer)
        {
            ArraySegment<byte> written = writer.WrittenSegment();
            var result = new byte[written.Count];
            if (written.Array != null && written.Count > 0)
            {
                Buffer.BlockCopy(written.Array, written.Offset, result, 0, written.Count);
            }

            return result;
        }

        public static bool TryValidateHeaderAndCrc(byte[] payload, uint expectedMagic, byte expectedVersion, out int bodyLength)
        {
            return TryValidateHeaderAndCrc(payload, payload?.Length ?? 0, expectedMagic, expectedVersion, out bodyLength);
        }

        public static bool TryValidateHeaderAndCrc(byte[] payload, int count, uint expectedMagic, byte expectedVersion, out int bodyLength)
        {
            bodyLength = 0;
            if (payload == null || count < HeaderBytes + 4 || count > payload.Length || !HasValidCrc(payload, 0, count, HeaderBytes))
            {
                return false;
            }

            uint magic = (uint)(payload[0] | (payload[1] << 8) | (payload[2] << 16) | (payload[3] << 24));
            if (magic != expectedMagic || payload[4] != expectedVersion)
            {
                return false;
            }

            bodyLength = count - HeaderBytes - 4;
            return bodyLength >= 0;
        }

        public static int FinishWithCrc(CoopBinaryWriter writer)
        {
            if (writer == null)
            {
                throw new ArgumentNullException(nameof(writer));
            }

            ArraySegment<byte> written = writer.WrittenSegment();
            if (written.Array == null)
            {
                throw new InvalidOperationException("Writer has no backing array.");
            }

            uint crc = Crc32.Compute(written.Array, written.Offset, written.Count);
            writer.WriteUInt32(crc);
            return writer.Position;
        }

        public static bool HasValidCrc(byte[] data, int offset, int count, int minimumPayloadBytes)
        {
            if (data == null || count < minimumPayloadBytes + 4 || offset < 0 || offset + count > data.Length)
            {
                return false;
            }

            int crcOffset = offset + count - 4;
            uint expected = (uint)(data[crcOffset] |
                                   (data[crcOffset + 1] << 8) |
                                   (data[crcOffset + 2] << 16) |
                                   (data[crcOffset + 3] << 24));
            uint actual = Crc32.Compute(data, offset, count - 4);
            return expected == actual;
        }

        public static bool ReadMagicAndVersion(ref CoopBinaryReader reader, uint expectedMagic, byte expectedVersion)
        {
            return reader.ReadUInt32(out uint magic) && magic == expectedMagic &&
                   reader.ReadByte(out byte version) && version == expectedVersion;
        }
    }
}
