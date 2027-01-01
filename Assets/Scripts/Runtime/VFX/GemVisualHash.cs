#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>Stable integer hashing for procedural presentation. This does not consume gameplay RNG state.</summary>
    public static class GemVisualHash
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private const ulong MixA = 0x9E3779B97F4A7C15UL;
        private const ulong MixB = 0xBF58476D1CE4E5B9UL;
        private const ulong MixC = 0x94D049BB133111EBUL;

        public static ulong Combine(ulong left, ulong right)
        {
            unchecked
            {
                ulong value = left ^ right;
                value ^= value >> 30;
                value *= MixB;
                value ^= value >> 27;
                value *= MixC;
                value ^= value >> 31;
                return value;
            }
        }

        public static ulong Hash(uint seed, int a)
        {
            unchecked
            {
                ulong hash = OffsetBasis ^ seed;
                hash = (hash ^ (uint)a) * Prime;
                return Finalize(hash);
            }
        }

        public static ulong Hash(uint seed, int a, int b)
        {
            unchecked
            {
                ulong hash = OffsetBasis ^ seed;
                hash = (hash ^ (uint)a) * Prime;
                hash = (hash ^ (uint)b) * Prime;
                return Finalize(hash);
            }
        }

        public static ulong Hash(uint seed, int a, int b, int c)
        {
            unchecked
            {
                ulong hash = OffsetBasis ^ seed;
                hash = (hash ^ (uint)a) * Prime;
                hash = (hash ^ (uint)b) * Prime;
                hash = (hash ^ (uint)c) * Prime;
                return Finalize(hash);
            }
        }

        public static ulong Hash(uint seed, int a, int b, int c, int d)
        {
            unchecked
            {
                ulong hash = OffsetBasis ^ seed;
                hash = (hash ^ (uint)a) * Prime;
                hash = (hash ^ (uint)b) * Prime;
                hash = (hash ^ (uint)c) * Prime;
                hash = (hash ^ (uint)d) * Prime;
                return Finalize(hash);
            }
        }

        public static ulong Hash(uint seed, GemChunkCoordinate coordinate, int salt)
        {
            return Hash(seed, coordinate.X, coordinate.Y, coordinate.Z, salt + (int)coordinate.Chamber * 1000003);
        }

        public static ulong Hash(uint seed, GemId gem, int salt)
        {
            return Hash(seed, (int)gem, salt);
        }

        public static float Unit(ulong hash)
        {
            return (hash >> 40) * (1.0f / 16777216.0f);
        }

        public static float Range(ulong hash, float minimum, float maximum)
        {
            return minimum + (maximum - minimum) * Unit(hash);
        }

        public static int Range(ulong hash, int minimumInclusive, int maximumExclusive)
        {
            if (maximumExclusive <= minimumInclusive)
            {
                return minimumInclusive;
            }

            uint range = unchecked((uint)maximumExclusive - (uint)minimumInclusive);
            return minimumInclusive + (int)(hash % range);
        }

        public static uint QuantizeToUInt(ulong hash)
        {
            return (uint)(hash >> 32);
        }

        private static ulong Finalize(ulong value)
        {
            unchecked
            {
                value += MixA;
                value ^= value >> 30;
                value *= MixB;
                value ^= value >> 27;
                value *= MixC;
                value ^= value >> 31;
                return value == 0UL ? 1UL : value;
            }
        }
    }

    public static class GemGpuPacking
    {
        public static uint PackColor(Color32 color)
        {
            return color.r | ((uint)color.g << 8) | ((uint)color.b << 16) | ((uint)color.a << 24);
        }

        public static uint PackGemAndShape(GemId gem, GemVisualShapeHint shape)
        {
            return ((uint)gem & 0xFFu) | (((uint)shape & 0xFFu) << 8);
        }
    }
}
