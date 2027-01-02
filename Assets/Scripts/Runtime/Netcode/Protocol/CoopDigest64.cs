#nullable enable

using System;
using System.Text;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Deterministic incremental FNV-1a 64-bit digest. This is a consistency digest, not a security signature;
    /// integrity of transport payloads is additionally protected by CRCs and authoritative validation.
    /// </summary>
    public struct CoopDigest64
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private ulong _hash;

        public static CoopDigest64 Create()
        {
            return new CoopDigest64 { _hash = OffsetBasis };
        }

        public ulong Value => _hash == 0UL ? OffsetBasis : _hash;

        public void Reset()
        {
            _hash = OffsetBasis;
        }

        /// <summary>Seeds the rolling state from an authoritative snapshot continuation value.</summary>
        public void SetContinuationValue(ulong value)
        {
            _hash = value == 0UL ? OffsetBasis : value;
        }

        public void WriteByte(byte value)
        {
            unchecked
            {
                if (_hash == 0UL)
                {
                    _hash = OffsetBasis;
                }

                _hash ^= value;
                _hash *= Prime;
            }
        }

        public void WriteBytes(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            for (int i = 0; i < data.Length; i++)
            {
                WriteByte(data[i]);
            }
        }

        public void WriteUInt16(ushort value)
        {
            WriteByte((byte)(value & 0xFFU));
            WriteByte((byte)(value >> 8));
        }

        public void WriteUInt32(uint value)
        {
            WriteByte((byte)(value & 0xFFU));
            WriteByte((byte)((value >> 8) & 0xFFU));
            WriteByte((byte)((value >> 16) & 0xFFU));
            WriteByte((byte)(value >> 24));
        }

        public void WriteUInt64(ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                WriteByte((byte)((value >> (i * 8)) & 0xFFUL));
            }
        }

        public void WriteInt32(int value)
        {
            WriteUInt32(unchecked((uint)value));
        }

        public void WriteInt64(long value)
        {
            WriteUInt64(unchecked((ulong)value));
        }

        public void WriteString(string value)
        {
            value ??= string.Empty;
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            WriteUInt32(unchecked((uint)bytes.Length));
            WriteBytes(bytes);
        }

        /// <summary>Allocation-free digest writer for stable-key ASCII subsets.</summary>
        public void WriteAsciiString(string value)
        {
            value ??= string.Empty;
            WriteUInt32(unchecked((uint)value.Length));
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                WriteByte(c <= 0x7F ? unchecked((byte)c) : (byte)'?');
            }
        }

        public void WriteComposition(in CoopGemComposition composition)
        {
            WriteUInt16(composition.BuildNonZeroMask());
            for (int i = 1; i <= CoopNetworkConstants.MaxGemTypes; i++)
            {
                long count = composition.GetCount((StealEveryGem.Data.GemId)i);
                if (count != 0)
                {
                    WriteInt64(count);
                }
            }
        }
    }
}
