using System;
using System.Globalization;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// xoshiro128** RNG with explicit serializable state. It is deterministic across platforms because it only uses integer arithmetic.
    /// </summary>
    public sealed class DeterministicRng
    {
        private uint _state0;
        private uint _state1;
        private uint _state2;
        private uint _state3;

        public DeterministicRng(uint seed)
        {
            Seed(seed);
        }

        private DeterministicRng(uint state0, uint state1, uint state2, uint state3)
        {
            SetState(state0, state1, state2, state3);
        }

        public uint NextUInt()
        {
            uint result;
            unchecked
            {
                result = RotateLeft(_state1 * 5U, 7) * 9U;
            }

            uint t = _state1 << 9;

            _state2 ^= _state0;
            _state3 ^= _state1;
            _state1 ^= _state2;
            _state0 ^= _state3;

            _state2 ^= t;
            _state3 = RotateLeft(_state3, 11);

            return result;
        }

        public ulong NextUInt64()
        {
            ulong high = NextUInt();
            ulong low = NextUInt();
            return (high << 32) | low;
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (minInclusive >= maxExclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "The maximum must be greater than the minimum.");
            }

            uint range = unchecked((uint)((long)maxExclusive - minInclusive));
            if (range == 0U)
            {
                // The range covers every int value.
                return unchecked((int)NextUInt());
            }

            // Rejection sampling avoids modulo bias while remaining fully deterministic.
            ulong rangeSpace = 1UL << 32;
            ulong limit = rangeSpace - (rangeSpace % range);
            uint value;
            do
            {
                value = NextUInt();
            }
            while (value >= limit);

            return unchecked((int)((long)minInclusive + (value % range)));
        }

        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
        }

        public float NextFloat()
        {
            return (float)((NextUInt() >> 8) * (1.0 / 16777216.0));
        }

        public bool NextBool()
        {
            return (NextUInt() & 1U) != 0U;
        }

        public uint[] CaptureState()
        {
            return new[] { _state0, _state1, _state2, _state3 };
        }

        public void RestoreState(uint[] state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (state.Length != 4)
            {
                throw new ArgumentException("RNG state must contain exactly four uint values.", nameof(state));
            }

            SetState(state[0], state[1], state[2], state[3]);
        }

        public DeterministicRng Clone()
        {
            return new DeterministicRng(_state0, _state1, _state2, _state3);
        }

        public string SerializeState()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:x8},{1:x8},{2:x8},{3:x8}",
                _state0,
                _state1,
                _state2,
                _state3);
        }

        public static DeterministicRng FromSerializedState(string serializedState)
        {
            if (string.IsNullOrEmpty(serializedState))
            {
                throw new ArgumentException("Serialized RNG state is required.", nameof(serializedState));
            }

            string[] parts = serializedState.Split(',');
            if (parts.Length != 4)
            {
                throw new FormatException("RNG state must contain four comma-separated hexadecimal values.");
            }

            uint[] values = new uint[4];
            for (int i = 0; i < parts.Length; i++)
            {
                values[i] = uint.Parse(parts[i], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            }

            return new DeterministicRng(values[0], values[1], values[2], values[3]);
        }

        private void Seed(uint seed)
        {
            uint state = seed;
            _state0 = SplitMix32(ref state);
            _state1 = SplitMix32(ref state);
            _state2 = SplitMix32(ref state);
            _state3 = SplitMix32(ref state);

            if (_state0 == 0U && _state1 == 0U && _state2 == 0U && _state3 == 0U)
            {
                _state0 = 0x9e3779b9U;
            }
        }

        private void SetState(uint state0, uint state1, uint state2, uint state3)
        {
            if (state0 == 0U && state1 == 0U && state2 == 0U && state3 == 0U)
            {
                throw new ArgumentException("The all-zero xoshiro state is invalid.");
            }

            _state0 = state0;
            _state1 = state1;
            _state2 = state2;
            _state3 = state3;
        }

        private static uint SplitMix32(ref uint state)
        {
            unchecked
            {
                state += 0x9e3779b9U;
                uint z = state;
                z = (z ^ (z >> 16)) * 0x21f0aaadU;
                z = (z ^ (z >> 15)) * 0x735a2d97U;
                return z ^ (z >> 15);
            }
        }

        private static uint RotateLeft(uint value, int offset)
        {
            return (value << offset) | (value >> (32 - offset));
        }
    }
}
