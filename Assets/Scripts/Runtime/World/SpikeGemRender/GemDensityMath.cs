using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeGemRender
{
    public static class GemDensityMath
    {
        public const float DefaultLayerDepthStride = 0.24f;

        public static uint Hash32(int x, int y, int seed)
        {
            unchecked
            {
                var hash = (uint)seed * 0x9E3779B1u + 0x85EBCA6Bu;
                hash ^= (uint)x * 0xC2B2AE35u;
                hash = (hash ^ (hash >> 13)) * 0x27D4EB2Du;
                hash ^= (uint)y * 0x165667B1u;
                hash = (hash ^ (hash >> 15)) * 0x9E3779B1u;
                hash ^= hash >> 16;
                return hash;
            }
        }

        public static uint Hash32(int x, int y, int z, int seed)
        {
            unchecked
            {
                var hash = Hash32(x, y, seed);
                hash ^= (uint)z * 0x27D4EB2Du;
                hash = (hash ^ (hash >> 15)) * 0x85EBCA6Bu;
                hash ^= hash >> 13;
                return hash;
            }
        }

        public static float Hash01(int x, int y, int seed)
        {
            return (Hash32(x, y, seed) & 0x00FFFFFF) / 16777215f;
        }

        public static float Hash01(int x, int y, int z, int seed)
        {
            return (Hash32(x, y, z, seed) & 0x00FFFFFF) / 16777215f;
        }

        public static float ValueNoise2D(float x, float y, int seed)
        {
            var x0 = (int)Math.Floor(x);
            var y0 = (int)Math.Floor(y);
            var tx = Smoothstep01(x - x0);
            var ty = Smoothstep01(y - y0);

            var v00 = Hash01(x0, y0, seed);
            var v10 = Hash01(x0 + 1, y0, seed);
            var v01 = Hash01(x0, y0 + 1, seed);
            var v11 = Hash01(x0 + 1, y0 + 1, seed);
            var x0lerp = Lerp(v00, v10, tx);
            var x1lerp = Lerp(v01, v11, tx);
            return Lerp(x0lerp, x1lerp, ty);
        }

        public static float Fbm2D(float x, float y, int seed, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            if (octaves <= 0)
            {
                return 0f;
            }

            var sum = 0f;
            var amplitude = 1f;
            var amplitudeSum = 0f;
            var frequency = 1f;

            for (var octave = 0; octave < octaves; octave++)
            {
                sum += ValueNoise2D(x * frequency, y * frequency, seed + octave * 101) * amplitude;
                amplitudeSum += amplitude;
                frequency *= lacunarity;
                amplitude *= gain;
            }

            return amplitudeSum > 0f ? sum / amplitudeSum : 0f;
        }

        public static float Smoothstep01(float value)
        {
            value = Clamp01(value);
            return value * value * (3f - 2f * value);
        }

        public static float Clamp01(float value)
        {
            if (value < 0f)
            {
                return 0f;
            }

            return value > 1f ? 1f : value;
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Clamp01(t);
        }

        /// <summary>
        /// Allocates an exact integer total across weighted buckets using largest remainders.
        /// Ties resolve by bucket index so the result is deterministic across platforms.
        /// </summary>
        public static long[] AllocateExactCounts(float[] weights, long total)
        {
            if (weights == null)
            {
                throw new ArgumentNullException(nameof(weights));
            }

            if (total < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(total), "Cannot allocate a negative gem count.");
            }

            var result = new long[weights.Length];
            if (total == 0 || weights.Length == 0)
            {
                return result;
            }

            var weightSum = 0d;
            for (var i = 0; i < weights.Length; i++)
            {
                if (float.IsNaN(weights[i]) || float.IsInfinity(weights[i]) || weights[i] < 0f)
                {
                    throw new ArgumentOutOfRangeException(nameof(weights), $"Weight {i} must be finite and non-negative.");
                }

                weightSum += weights[i];
            }

            if (weightSum <= 0d)
            {
                return result;
            }

            var fractions = new double[weights.Length];
            var allocated = 0L;
            for (var i = 0; i < weights.Length; i++)
            {
                var ideal = weights[i] / weightSum * total;
                var floor = (long)Math.Floor(ideal);
                result[i] = floor;
                fractions[i] = ideal - floor;
                allocated += floor;
            }

            var remainder = total - allocated;
            if (remainder <= 0)
            {
                return result;
            }

            var order = CreateFractionOrder(fractions);
            for (var orderIndex = 0; orderIndex < order.Length && remainder > 0; orderIndex++)
            {
                result[order[orderIndex]]++;
                remainder--;
            }

            return result;
        }

        /// <summary>
        /// Distributes an exact integer amount proportionally without exceeding per-bucket capacities.
        /// This is used for excavation so removals remain deterministic and never overdraw a cell.
        /// </summary>
        public static long[] DistributeProportionalWithCaps(double[] weights, long[] caps, long total)
        {
            if (weights == null)
            {
                throw new ArgumentNullException(nameof(weights));
            }

            if (caps == null)
            {
                throw new ArgumentNullException(nameof(caps));
            }

            if (weights.Length != caps.Length)
            {
                throw new ArgumentException("Weight and capacity arrays must have the same length.", nameof(caps));
            }

            if (total < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(total), "Cannot distribute a negative amount.");
            }

            var allocations = new long[weights.Length];
            var totalCapacity = 0L;
            var activeCount = 0;
            for (var i = 0; i < caps.Length; i++)
            {
                if (double.IsNaN(weights[i]) || double.IsInfinity(weights[i]) || weights[i] < 0d)
                {
                    throw new ArgumentOutOfRangeException(nameof(weights), $"Weight {i} must be finite and non-negative.");
                }

                if (caps[i] < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(caps), $"Capacity {i} cannot be negative.");
                }

                totalCapacity += caps[i];
                if (caps[i] > 0 && weights[i] > 0d)
                {
                    activeCount++;
                }
            }

            total = Math.Min(total, totalCapacity);
            if (total == 0 || activeCount == 0)
            {
                return allocations;
            }

            var active = new bool[weights.Length];
            for (var i = 0; i < active.Length; i++)
            {
                active[i] = caps[i] > 0 && weights[i] > 0d;
            }

            var remaining = total;
            var fractions = new double[weights.Length];
            while (remaining > 0)
            {
                var activeWeightSum = 0d;
                var anyActive = false;
                for (var i = 0; i < weights.Length; i++)
                {
                    if (active[i] && allocations[i] < caps[i])
                    {
                        activeWeightSum += weights[i];
                        anyActive = true;
                    }
                    else
                    {
                        active[i] = false;
                    }
                }

                if (!anyActive || activeWeightSum <= 0d)
                {
                    break;
                }

                var passTotal = remaining;
                var allocatedThisPass = 0L;
                for (var i = 0; i < weights.Length; i++)
                {
                    fractions[i] = 0d;
                    if (!active[i])
                    {
                        continue;
                    }

                    var ideal = weights[i] / activeWeightSum * passTotal;
                    var floor = (long)Math.Floor(ideal);
                    var capacity = caps[i] - allocations[i];
                    var grant = Math.Min(floor, capacity);
                    allocations[i] += grant;
                    allocatedThisPass += grant;
                    fractions[i] = ideal - floor;
                }

                remaining -= allocatedThisPass;
                if (remaining <= 0)
                {
                    break;
                }

                var order = CreateFractionOrder(fractions);
                var grantedSingles = false;
                for (var orderIndex = 0; orderIndex < order.Length && remaining > 0; orderIndex++)
                {
                    var index = order[orderIndex];
                    if (!active[index] || allocations[index] >= caps[index])
                    {
                        continue;
                    }

                    allocations[index]++;
                    remaining--;
                    grantedSingles = true;
                }

                if (allocatedThisPass != 0L || grantedSingles)
                {
                    continue;
                }

                break;
            }

            return allocations;
        }

        public static float CircleCellOverlap01(Vector2 circleCenter, float radius, Vector2 cellCenter, float cellHalfSize)
        {
            if (radius <= 0f || cellHalfSize <= 0f)
            {
                return 0f;
            }

            var cornerRadius = cellHalfSize * 1.41421356237f;
            var distance = Vector2.Distance(circleCenter, cellCenter);
            if (distance >= radius + cornerRadius)
            {
                return 0f;
            }

            if (distance + cornerRadius <= radius)
            {
                return 1f;
            }

            var linear = (radius + cornerRadius - distance) / (2f * cornerRadius);
            return Smoothstep01(linear);
        }

        public static int CalculateVisibleLayerIndex(float layerCoordinate, float depletion01, int layerCount, float layerDepthStride = DefaultLayerDepthStride)
        {
            if (layerCount <= 0)
            {
                return 0;
            }

            var stride = Mathf.Max(0.01f, layerDepthStride);
            var excavatedCoordinate = layerCoordinate + Clamp01(depletion01) / stride;
            return Mathf.Clamp((int)Math.Floor(excavatedCoordinate), 0, layerCount - 1);
        }

        /// <summary>
        /// Counts exact canonical-strata gem types in a contiguous ordinal interval without iterating individual gems.
        /// Ordinal zero is the initial surface gem; excavation consumes ordinals in increasing depth order.
        /// </summary>
        public static void CountExactLayerOrdinals(
            long initialCount,
            long startOrdinal,
            long endOrdinalExclusive,
            float layerCoordinate,
            int layerCount,
            float layerDepthStride,
            long[] output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (initialCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCount));
            }

            if (startOrdinal < 0 || startOrdinal > endOrdinalExclusive || endOrdinalExclusive > initialCount)
            {
                throw new ArgumentOutOfRangeException(nameof(startOrdinal), "Ordinal interval must be inside the initial cell count.");
            }

            if (layerCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(layerCount));
            }

            if (output.Length < layerCount)
            {
                throw new ArgumentException("Output must have room for every gem layer.", nameof(output));
            }

            for (var i = 0; i < layerCount; i++)
            {
                output[i] = 0L;
            }

            if (startOrdinal == endOrdinalExclusive)
            {
                return;
            }

            var stride = Mathf.Max(0.01f, layerDepthStride);
            var coordinate = Mathf.Clamp(layerCoordinate, 0f, layerCount);
            for (var layerIndex = 0; layerIndex < layerCount; layerIndex++)
            {
                double lowerDepth = (layerIndex - coordinate) * stride;
                double upperDepth = layerIndex == layerCount - 1
                    ? 1d
                    : (layerIndex + 1 - coordinate) * stride;
                lowerDepth = Math.Max(0d, lowerDepth);
                upperDepth = Math.Max(0d, Math.Min(1d, upperDepth));
                if (upperDepth <= lowerDepth)
                {
                    continue;
                }

                var layerStartOrdinal = ClampOrdinal((long)Math.Ceiling(lowerDepth * initialCount), initialCount);
                var layerEndOrdinal = ClampOrdinal((long)Math.Ceiling(upperDepth * initialCount), initialCount);
                var overlapStart = Math.Max(startOrdinal, layerStartOrdinal);
                var overlapEnd = Math.Min(endOrdinalExclusive, layerEndOrdinal);
                if (overlapEnd > overlapStart)
                {
                    output[layerIndex] = overlapEnd - overlapStart;
                }
            }
        }

        /// <summary>
        /// Creates a quaternion in Unity's Z-then-X-then-Y Euler composition without calling engine-native math.
        /// Keeping this pure makes planner output executable in offline validation harnesses as well as EditMode tests.
        /// </summary>
        public static Quaternion CreateUnityEulerQuaternion(float xDegrees, float yDegrees, float zDegrees)
        {
            var x = CreateAxisQuaternion(new Vector3(1f, 0f, 0f), xDegrees);
            var y = CreateAxisQuaternion(new Vector3(0f, 1f, 0f), yDegrees);
            var z = CreateAxisQuaternion(new Vector3(0f, 0f, 1f), zDegrees);
            return MultiplyQuaternion(MultiplyQuaternion(y, x), z);
        }

        public static Matrix4x4 CreateTRSMatrix(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var x = rotation.x + rotation.x;
            var y = rotation.y + rotation.y;
            var z = rotation.z + rotation.z;
            var xx = rotation.x * x;
            var yy = rotation.y * y;
            var zz = rotation.z * z;
            var xy = rotation.x * y;
            var xz = rotation.x * z;
            var yz = rotation.y * z;
            var wx = rotation.w * x;
            var wy = rotation.w * y;
            var wz = rotation.w * z;

            var result = new Matrix4x4();
            result.m00 = (1f - (yy + zz)) * scale.x;
            result.m01 = (xy - wz) * scale.y;
            result.m02 = (xz + wy) * scale.z;
            result.m03 = position.x;
            result.m10 = (xy + wz) * scale.x;
            result.m11 = (1f - (xx + zz)) * scale.y;
            result.m12 = (yz - wx) * scale.z;
            result.m13 = position.y;
            result.m20 = (xz - wy) * scale.x;
            result.m21 = (yz + wx) * scale.y;
            result.m22 = (1f - (xx + yy)) * scale.z;
            result.m23 = position.z;
            result.m30 = 0f;
            result.m31 = 0f;
            result.m32 = 0f;
            result.m33 = 1f;
            return result;
        }

        private static Quaternion CreateAxisQuaternion(Vector3 axis, float degrees)
        {
            var halfRadians = degrees * Mathf.Deg2Rad * 0.5f;
            var sine = Mathf.Sin(halfRadians);
            return new Quaternion(axis.x * sine, axis.y * sine, axis.z * sine, Mathf.Cos(halfRadians));
        }

        private static Quaternion MultiplyQuaternion(Quaternion left, Quaternion right)
        {
            return new Quaternion(
                left.w * right.x + left.x * right.w + left.y * right.z - left.z * right.y,
                left.w * right.y - left.x * right.z + left.y * right.w + left.z * right.x,
                left.w * right.z + left.x * right.y - left.y * right.x + left.z * right.w,
                left.w * right.w - left.x * right.x - left.y * right.y - left.z * right.z);
        }

        private static long ClampOrdinal(long value, long initialCount)
        {
            if (value < 0L)
            {
                return 0L;
            }

            return value > initialCount ? initialCount : value;
        }

        private static int[] CreateFractionOrder(double[] fractions)
        {
            var order = new int[fractions.Length];
            for (var i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }

            Array.Sort(order, (a, b) =>
            {
                var comparison = fractions[b].CompareTo(fractions[a]);
                return comparison != 0 ? comparison : a.CompareTo(b);
            });
            return order;
        }
    }
}
