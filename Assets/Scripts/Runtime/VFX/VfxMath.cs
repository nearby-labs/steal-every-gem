#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.VFX
{
    public static class VfxMath
    {
        public static float CountToIntensity(long count, float referenceCount, float minimum = 0.12f, float maximum = 1.0f)
        {
            if (count <= 0L || referenceCount <= 0.0f)
            {
                return minimum;
            }

            double numerator = Math.Log10((double)count + 1.0);
            double denominator = Math.Log10((double)referenceCount + 1.0);
            float scaled = denominator <= 0.0 ? maximum : (float)(numerator / denominator);
            return Mathf.Clamp(scaled, minimum, maximum);
        }

        /// <summary>
        /// Converts an exact ledger count to a bounded representative visual count. The logarithmic curve preserves
        /// escalation without implying that rendered instances are exact gem objects.
        /// </summary>
        public static int EstimateStreamInstanceCount(long exactGemCount, float intensity, int cap)
        {
            if (cap <= 0 || exactGemCount <= 0L)
            {
                return 0;
            }

            double logScaled = Math.Log10((double)exactGemCount + 1.0) * 14.0;
            int count = 6 + (int)Math.Ceiling(logScaled * Mathf.Clamp01(intensity));
            return Math.Min(cap, count);
        }

        public static int CombineSeed(int left, int right)
        {
            unchecked
            {
                uint x = (uint)left;
                x ^= (uint)right + 0x9E3779B9U + (x << 6) + (x >> 2);
                return (int)(x & 0x7FFFFFFFU);
            }
        }

        public static int CombineSeed(int seed, long value)
        {
            unchecked
            {
                int low = (int)(value & 0xFFFFFFFFL);
                int high = (int)((ulong)value >> 32);
                return CombineSeed(CombineSeed(seed, low), high);
            }
        }

        public static int NonZeroSeed(int seed)
        {
            return seed == 0 ? 0x13579BDF : seed;
        }

        public static uint Hash32(int seed, int index)
        {
            unchecked
            {
                uint x = (uint)seed;
                x ^= (uint)index * 0x9E3779B9U;
                x ^= x >> 16;
                x *= 0x7FEB352DU;
                x ^= x >> 15;
                x *= 0x846CA68BU;
                x ^= x >> 16;
                return x;
            }
        }

        public static float Hash01(int seed, int index)
        {
            return (Hash32(seed, index) >> 8) * (1.0f / 16777216.0f);
        }

        public static float SignedHash01(int seed, int index)
        {
            return Hash01(seed, index) * 2.0f - 1.0f;
        }

        public static Vector3 QuadraticBezier(Vector3 start, Vector3 control, Vector3 end, float t)
        {
            float u = 1.0f - t;
            return u * u * start + 2.0f * u * t * control + t * t * end;
        }

        public static Vector3 Sanitize(Vector3 value, Vector3 fallback)
        {
            if (!IsFinite(value.x) || !IsFinite(value.y) || !IsFinite(value.z))
            {
                return fallback;
            }

            return value;
        }

        public static Vector3 SanitizeNormal(Vector3 value)
        {
            Vector3 sanitized = Sanitize(value, Vector3.up);
            return sanitized.sqrMagnitude < 0.0001f ? Vector3.up : sanitized.normalized;
        }

        public static float SanitizePositive(float value, float fallback)
        {
            return !IsFinite(value) || value <= 0.0f ? fallback : value;
        }

        public static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        public static float SmoothAttackRelease(float normalizedTime, float attackFraction)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float attack = Mathf.Clamp(attackFraction, 0.01f, 0.95f);
            if (t < attack)
            {
                return Mathf.Clamp01(t / attack);
            }

            float release = 1.0f - (t - attack) / (1.0f - attack);
            release = Mathf.Clamp01(release);
            return release * release * (3.0f - 2.0f * release);
        }
    }
}
