#nullable enable

using StealEveryGem.Core.Random;

namespace StealEveryGem.World
{
    /// <summary>
    /// Integer-only coherent value noise. Every operation is exact across runtimes because generation must produce
    /// identical ledger counts in editor, players, and fast-forward validation.
    /// </summary>
    internal static class DeterministicNoise2D
    {
        private const int Scale = WorldUnits.FixedPointScale;

        public static int SampleFbm01(ulong seed, int x, int z, int width, int depth, int salt)
        {
            int broad = SampleValueNoise01(seed, x, z, width, depth, 3, 3, salt);
            int detail = SampleValueNoise01(seed, x, z, width, depth, 7, 7, salt + 7919);
            return (broad * 2 + detail) / 3;
        }

        public static int SampleValueNoise01(
            ulong seed,
            int x,
            int z,
            int width,
            int depth,
            int controlCellsX,
            int controlCellsZ,
            int salt)
        {
            long u = (2L * x + 1L) * controlCellsX * Scale / (2L * width);
            long v = (2L * z + 1L) * controlCellsZ * Scale / (2L * depth);
            int ix = (int)(u >> 16);
            int iz = (int)(v >> 16);
            int fx = (int)(u & 0xFFFF);
            int fz = (int)(v & 0xFFFF);

            if (ix >= controlCellsX)
            {
                ix = controlCellsX - 1;
                fx = Scale;
            }

            if (iz >= controlCellsZ)
            {
                iz = controlCellsZ - 1;
                fz = Scale;
            }

            int tx = Smoothstep(fx);
            int tz = Smoothstep(fz);
            int v00 = LatticeValue(seed, ix, iz, salt);
            int v10 = LatticeValue(seed, ix + 1, iz, salt);
            int v01 = LatticeValue(seed, ix, iz + 1, salt);
            int v11 = LatticeValue(seed, ix + 1, iz + 1, salt);
            int top = Lerp(v00, v10, tx);
            int bottom = Lerp(v01, v11, tx);
            return Lerp(top, bottom, tz);
        }

        private static int LatticeValue(ulong seed, int x, int z, int salt)
        {
            unchecked
            {
                ulong input = (ulong)(uint)x << 32;
                input ^= (uint)z;
                input ^= (ulong)(uint)salt * 0x9E3779B97F4A7C15UL;
                return (int)(DeterministicRandomUtility.Mix64(seed ^ input) >> 48);
            }
        }

        private static int Smoothstep(int value)
        {
            long t = value;
            long numerator = t * t * (3L * Scale - 2L * t);
            return (int)(numerator / ((long)Scale * Scale));
        }

        private static int Lerp(int a, int b, int t)
        {
            return a + (int)((b - a) * (long)t / Scale);
        }
    }
}
