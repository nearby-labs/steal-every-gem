#nullable enable

using System;
using System.Text;

namespace StealEveryGem.Core.Random
{
    public static class DeterministicRandomUtility
    {
        private const ulong FnvOffsetBasis = 14695981039346656037UL;
        private const ulong FnvPrime = 1099511628211UL;

        /// <summary>
        /// Derives a stable non-zero seed for a named independent stream. Names are case-sensitive and ordinal.
        /// </summary>
        public static ulong DeriveSeed(ulong rootSeed, string streamName)
        {
            if (streamName == null)
            {
                throw new ArgumentNullException(nameof(streamName));
            }

            unchecked
            {
                ulong hash = FnvOffsetBasis;
                byte[] bytes = Encoding.UTF8.GetBytes(streamName);
                for (int i = 0; i < bytes.Length; i++)
                {
                    hash ^= bytes[i];
                    hash *= FnvPrime;
                }

                ulong mixed = Mix64(rootSeed ^ hash ^ 0x9E3779B97F4A7C15UL);
                return mixed == 0UL ? 0xA0761D6478BD642FUL : mixed;
            }
        }

        public static ulong Mix64(ulong value)
        {
            unchecked
            {
                value += 0x9E3779B97F4A7C15UL;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }
    }
}
