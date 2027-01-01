#nullable enable

using System;
using System.Text;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Caller-buffer-backed compact binary writer. It supports unsigned varints, zig-zag signed integers,
    /// bounded strings, and raw bytes without allocating during encoding.
    /// </summary>
    public sealed class CoopBinaryWriter
    {
        private byte[] _buffer = Array.Empty<byte>();
        private byte[]? _stringScratch;

        public int Position { get; private set; }

        public int Capacity => _buffer.Length;

        public void Reset(byte[] buffer)
        {
            _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
            Position = 0;
        }

        public ArraySegment<byte> WrittenSegment()
        {
            return new ArraySegment<byte>(_buffer, 0, Position);
        }

        public void WriteByte(byte value)
        {
            Ensure(1);
            _buffer[Position++] = value;
        }

        public void WriteBool(bool value)
        {
            WriteByte(value ? (byte)1 : (byte)0);
        }

        public void WriteBytes(byte[] value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            WriteBytes(value, 0, value.Length);
        }

        public void WriteBytes(byte[] value, int offset, int count)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (offset < 0 || count < 0 || offset + count > value.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), "Byte range is outside the supplied buffer.");
            }

            Ensure(count);
            Buffer.BlockCopy(value, offset, _buffer, Position, count);
            Position += count;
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

        public void WriteVarUInt32(uint value)
        {
            WriteVarUInt64(value);
        }

        public void WriteVarUInt64(ulong value)
        {
            while (value >= 0x80UL)
            {
                WriteByte((byte)((value & 0x7FUL) | 0x80UL));
                value >>= 7;
            }

            WriteByte((byte)value);
        }

        public void WriteVarInt32(int value)
        {
            uint zigzag = unchecked((uint)((value << 1) ^ (value >> 31)));
            WriteVarUInt32(zigzag);
        }

        public void WriteVarInt64(long value)
        {
            ulong zigzag = unchecked((ulong)((value << 1) ^ (value >> 63)));
            WriteVarUInt64(zigzag);
        }

        public void WriteString(string value, int maxBytes)
        {
            value ??= string.Empty;
            int byteCount = Encoding.UTF8.GetByteCount(value);
            if (byteCount > maxBytes)
            {
                throw new ArgumentException($"String is {byteCount} bytes; maximum is {maxBytes}.", nameof(value));
            }

            if (byteCount == 0)
            {
                WriteVarUInt32(0U);
                return;
            }

            if (byteCount <= 128)
            {
                _stringScratch ??= new byte[128];
                Encoding.UTF8.GetBytes(value, 0, value.Length, _stringScratch, 0);
                WriteVarUInt32(unchecked((uint)byteCount));
                WriteBytes(_stringScratch, 0, byteCount);
                return;
            }

            byte[] bytes = Encoding.UTF8.GetBytes(value);
            WriteVarUInt32(unchecked((uint)bytes.Length));
            WriteBytes(bytes);
        }

        private void Ensure(int count)
        {
            if (count < 0 || Position + count > _buffer.Length)
            {
                throw new InvalidOperationException("Binary writer capacity exceeded.");
            }
        }
    }
}
