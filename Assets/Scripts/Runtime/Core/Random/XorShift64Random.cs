#nullable enable

using System;

namespace StealEveryGem.Core.Random
{
    /// <summary>
    /// XorShift64* random stream with serializable state and unbiased bounded integer generation.
    /// State zero is invalid because xorshift cannot leave the all-zero state.
    /// </summary>
    public sealed class XorShift64Random : IRandomSource
    {
        private const ulong Multiplier = 2685821657736338717UL;
        private ulong _state;

        public XorShift64Random(ulong seed)
        {
            SetState(seed);
        }

        public ulong State => _state;

        public void SetState(ulong state)
        {
            if (state == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(state), "XorShift state must be non-zero.");
            }

            _state = state;
        }

        public ulong NextUInt64()
        {
            unchecked
            {
                ulong x = _state;
                x ^= x >> 12;
                x ^= x << 25;
                x ^= x >> 27;
                _state = x;
                return x * Multiplier;
            }
        }

        public uint NextUInt32()
        {
            return (uint)(NextUInt64() >> 32);
        }

        public int NextInt32()
        {
            return (int)(NextUInt32() >> 1);
        }

        public int NextInt32(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Maximum must be greater than minimum.");
            }

            uint range = unchecked((uint)maxExclusive - (uint)minInclusive);
            uint offset = NextBelow(range);
            return unchecked((int)((uint)minInclusive + offset));
        }

        public long NextInt64(long minInclusive, long maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Maximum must be greater than minimum.");
            }

            ulong range = unchecked((ulong)maxExclusive - (ulong)minInclusive);
            ulong offset = NextBelow(range);
            return unchecked((long)((ulong)minInclusive + offset));
        }

        public float NextSingle()
        {
            return (NextUInt32() >> 8) * (1.0f / 16777216.0f);
        }

        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
        }

        public bool NextBool()
        {
            return (NextUInt32() & 1U) != 0U;
        }

        public void NextBytes(byte[] buffer)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            int index = 0;
            while (index < buffer.Length)
            {
                ulong value = NextUInt64();
                for (int i = 0; i < 8 && index < buffer.Length; i++, index++)
                {
                    buffer[index] = (byte)(value & 0xFFUL);
                    value >>= 8;
                }
            }
        }

        public RandomSourceState CaptureState()
        {
            return RandomSourceState.FromUInt64(_state);
        }

        public void RestoreState(RandomSourceState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            SetState(state.ToUInt64());
        }

        private uint NextBelow(uint range)
        {
            if (range == 0U)
            {
                throw new ArgumentOutOfRangeException(nameof(range));
            }

            uint mask = range - 1U;
            mask |= mask >> 1;
            mask |= mask >> 2;
            mask |= mask >> 4;
            mask |= mask >> 8;
            mask |= mask >> 16;

            uint candidate;
            do
            {
                candidate = NextUInt32() & mask;
            }
            while (candidate >= range);
            return candidate;
        }

        private ulong NextBelow(ulong range)
        {
            if (range == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(range));
            }

            ulong mask = range - 1UL;
            mask |= mask >> 1;
            mask |= mask >> 2;
            mask |= mask >> 4;
            mask |= mask >> 8;
            mask |= mask >> 16;
            mask |= mask >> 32;

            ulong candidate;
            do
            {
                candidate = NextUInt64() & mask;
            }
            while (candidate >= range);
            return candidate;
        }
    }
}
