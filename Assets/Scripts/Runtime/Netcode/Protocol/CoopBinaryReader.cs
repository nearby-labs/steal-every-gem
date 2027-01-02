#nullable enable

using System;
using System.Text;

namespace StealEveryGem.Netcode
{
    /// <summary>Bounded reader counterpart to CoopBinaryWriter. Malformed/truncated input returns false instead of throwing.</summary>
    public struct CoopBinaryReader
    {
        private readonly byte[] _buffer;
        private readonly int _end;
        private readonly int _length;

        public CoopBinaryReader(byte[] buffer, int offset, int count)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (offset < 0 || count < 0 || offset + count > buffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Reader range is outside the supplied buffer.");
            }

            _buffer = buffer;
            Position = offset;
            _end = offset + count;
            _length = count;
            IsValid = true;
        }

        public int Position { get; private set; }

        public int Length => _length;

        public int Remaining => _end - Position;

        public bool IsValid { get; private set; }

        public bool ReadByte(out byte value)
        {
            if (Remaining < 1)
            {
                value = 0;
                IsValid = false;
                return false;
            }

            value = _buffer[Position++];
            return true;
        }

        public bool ReadBool(out bool value)
        {
            if (!ReadByte(out byte raw) || raw > 1)
            {
                value = false;
                IsValid = false;
                return false;
            }

            value = raw != 0;
            return true;
        }

        public bool ReadBytes(byte[] destination, int count)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (count < 0 || count > destination.Length || Remaining < count)
            {
                IsValid = false;
                return false;
            }

            Buffer.BlockCopy(_buffer, Position, destination, 0, count);
            Position += count;
            return true;
        }

        public byte[] ReadBytes(int count)
        {
            if (count < 0 || Remaining < count)
            {
                IsValid = false;
                return Array.Empty<byte>();
            }

            var result = new byte[count];
            Buffer.BlockCopy(_buffer, Position, result, 0, count);
            Position += count;
            return result;
        }

        public bool ReadUInt16(out ushort value)
        {
            value = 0;
            if (!ReadByte(out byte low) || !ReadByte(out byte high))
            {
                return false;
            }

            value = (ushort)(low | (high << 8));
            return true;
        }

        public bool ReadUInt32(out uint value)
        {
            value = 0;
            if (Remaining < 4)
            {
                IsValid = false;
                return false;
            }

            value = (uint)(_buffer[Position] |
                            (_buffer[Position + 1] << 8) |
                            (_buffer[Position + 2] << 16) |
                            (_buffer[Position + 3] << 24));
            Position += 4;
            return true;
        }

        public bool ReadUInt64(out ulong value)
        {
            value = 0UL;
            if (Remaining < 8)
            {
                IsValid = false;
                return false;
            }

            for (int i = 0; i < 8; i++)
            {
                value |= (ulong)_buffer[Position + i] << (i * 8);
            }

            Position += 8;
            return true;
        }

        public bool ReadVarUInt32(out uint value)
        {
            if (!ReadVarUInt64(out ulong wide) || wide > uint.MaxValue)
            {
                value = 0;
                IsValid = false;
                return false;
            }

            value = (uint)wide;
            return true;
        }

        public bool ReadVarUInt64(out ulong value)
        {
            value = 0UL;
            int shift = 0;
            while (shift < 64)
            {
                if (!ReadByte(out byte current))
                {
                    return false;
                }

                value |= (ulong)(current & 0x7F) << shift;
                if ((current & 0x80) == 0)
                {
                    return true;
                }

                shift += 7;
            }

            IsValid = false;
            return false;
        }

        public bool ReadVarInt32(out int value)
        {
            if (!ReadVarUInt32(out uint zigzag))
            {
                value = 0;
                return false;
            }

            value = unchecked((int)((zigzag >> 1) ^ (uint)-(int)(zigzag & 1U)));
            return true;
        }

        public bool ReadVarInt64(out long value)
        {
            if (!ReadVarUInt64(out ulong zigzag))
            {
                value = 0;
                return false;
            }

            value = unchecked((long)((zigzag >> 1) ^ (ulong)-(long)(zigzag & 1UL)));
            return true;
        }

        public bool ReadString(out string value, int maxBytes)
        {
            value = string.Empty;
            if (!ReadVarUInt32(out uint length) || length > maxBytes || length > Remaining)
            {
                IsValid = false;
                return false;
            }

            if (length == 0)
            {
                return true;
            }

            try
            {
                value = Encoding.UTF8.GetString(_buffer, Position, unchecked((int)length));
                Position += unchecked((int)length);
                return true;
            }
            catch (DecoderFallbackException)
            {
                IsValid = false;
                return false;
            }
        }

        public bool ConsumeExactly()
        {
            if (!IsValid || Remaining != 0)
            {
                IsValid = false;
                return false;
            }

            return true;
        }
    }
}
