#nullable enable

using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace StealEveryGem.Netcode
{
    /// <summary>Infrequent-transfer block compressor used for snapshots. Runtime excavation events do not use this managed stream path.</summary>
    public static class CoopBlockCompressor
    {
        public static byte[] Compress(byte[] payload, out bool compressed)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            if (payload.Length < 64)
            {
                compressed = false;
                return (byte[])payload.Clone();
            }

            byte[] compressedBytes;
            using (var output = new MemoryStream(payload.Length / 2 + 64))
            {
                using (var deflate = new DeflateStream(output, CompressionLevel.Fastest, true))
                {
                    deflate.Write(payload, 0, payload.Length);
                }

                compressedBytes = output.ToArray();
            }

            if (compressedBytes.Length >= payload.Length)
            {
                compressed = false;
                return (byte[])payload.Clone();
            }

            compressed = true;
            return compressedBytes;
        }

        public static byte[] Decompress(byte[] payload, bool compressed, int expectedUncompressedLength)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            if (!compressed)
            {
                if (payload.Length != expectedUncompressedLength)
                {
                    throw new InvalidDataException($"Raw snapshot block length {payload.Length} did not match manifest length {expectedUncompressedLength}.");
                }

                return (byte[])payload.Clone();
            }

            using (var input = new MemoryStream(payload, false))
            using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream(expectedUncompressedLength))
            {
                deflate.CopyTo(output);
                byte[] result = output.ToArray();
                if (result.Length != expectedUncompressedLength)
                {
                    throw new InvalidDataException($"Compressed snapshot block expanded to {result.Length} bytes; expected {expectedUncompressedLength}.");
                }

                return result;
            }
        }

        public static byte[] Sha256(byte[] payload)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            using (SHA256 sha = SHA256.Create())
            {
                return sha.ComputeHash(payload);
            }
        }

        public static bool HashEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            int difference = 0;
            for (int i = 0; i < left.Length; i++)
            {
                difference |= left[i] ^ right[i];
            }

            return difference == 0;
        }
    }
}
