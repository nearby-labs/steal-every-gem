#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    /// <summary>CRC-32/IEEE checksum used as a corruption check for compact protocol payloads.</summary>
    public static class Crc32
    {
        private const uint Polynomial = 0xEDB88320U;

        public static uint Compute(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            return Compute(data, 0, data.Length);
        }

        public static uint Compute(byte[] data, int offset, int count)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (offset < 0 || count < 0 || offset + count > data.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "CRC range is outside the supplied buffer.");
            }

            unchecked
            {
                uint crc = 0xFFFFFFFFU;
                int end = offset + count;
                for (int i = offset; i < end; i++)
                {
                    crc ^= data[i];
                    for (int bit = 0; bit < 8; bit++)
                    {
                        crc = (crc & 1U) != 0U ? (crc >> 1) ^ Polynomial : crc >> 1;
                    }
                }

                return crc ^ 0xFFFFFFFFU;
            }
        }
    }
}
