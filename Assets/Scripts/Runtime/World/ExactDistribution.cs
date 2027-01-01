#nullable enable

using System;

namespace StealEveryGem.World
{
    /// <summary>
    /// Deterministic exact integer proportional allocation. World counts and weights are bounded far below the
    /// products representable by Int64, so generation and extraction never depend on floating-point rounding.
    /// </summary>
    internal static class ExactDistribution
    {
        public static long DistributeCapped(
            long desired,
            long[] capacities,
            long[] weights,
            long[] output,
            long[] proposedScratch,
            long[] remainderScratch,
            int count)
        {
            if (desired <= 0L)
            {
                Array.Clear(output, 0, count);
                return 0L;
            }

            long totalCapacity = 0L;
            for (int i = 0; i < count; i++)
            {
                if (capacities[i] < 0L)
                {
                    throw new ArgumentOutOfRangeException(nameof(capacities), "Capacities cannot be negative.");
                }

                if (weights[i] < 0L)
                {
                    throw new ArgumentOutOfRangeException(nameof(weights), "Weights cannot be negative.");
                }

                totalCapacity = checked(totalCapacity + capacities[i]);
            }

            if (totalCapacity == 0L)
            {
                Array.Clear(output, 0, count);
                return 0L;
            }

            if (desired >= totalCapacity)
            {
                for (int i = 0; i < count; i++)
                {
                    output[i] = capacities[i];
                }

                return totalCapacity;
            }

            Array.Clear(output, 0, count);
            long remaining = desired;
            int guard = count * 2 + 4;
            while (remaining > 0L)
            {
                if (--guard < 0)
                {
                    throw new InvalidOperationException("Exact capped distribution failed to converge.");
                }

                long weightSum = 0L;
                int activeCount = 0;
                for (int i = 0; i < count; i++)
                {
                    if (output[i] < capacities[i])
                    {
                        activeCount++;
                        weightSum = checked(weightSum + weights[i]);
                    }
                }

                if (activeCount == 0)
                {
                    break;
                }

                if (weightSum == 0L)
                {
                    long fallbackAllocated = AllocateSequentially(capacities, output, count, remaining);
                    if (fallbackAllocated == 0L)
                    {
                        break;
                    }

                    remaining -= fallbackAllocated;
                    continue;
                }

                Array.Clear(proposedScratch, 0, count);
                Array.Clear(remainderScratch, 0, count);
                long baseSum = 0L;
                for (int i = 0; i < count; i++)
                {
                    if (output[i] >= capacities[i] || weights[i] == 0L)
                    {
                        continue;
                    }

                    long product = remaining * weights[i];
                    proposedScratch[i] = product / weightSum;
                    remainderScratch[i] = product % weightSum;
                    baseSum += proposedScratch[i];
                }

                long residual = remaining - baseSum;
                while (residual > 0L)
                {
                    int best = -1;
                    long bestRemainder = -1L;
                    for (int i = 0; i < count; i++)
                    {
                        if (output[i] + proposedScratch[i] >= capacities[i])
                        {
                            continue;
                        }

                        if (remainderScratch[i] > bestRemainder)
                        {
                            bestRemainder = remainderScratch[i];
                            best = i;
                        }
                    }

                    if (best < 0)
                    {
                        break;
                    }

                    proposedScratch[best]++;
                    residual--;
                }

                long roundAllocated = 0L;
                for (int i = 0; i < count; i++)
                {
                    if (output[i] >= capacities[i])
                    {
                        continue;
                    }

                    long spare = capacities[i] - output[i];
                    long take = Math.Min(spare, proposedScratch[i]);
                    output[i] += take;
                    roundAllocated += take;
                }

                if (roundAllocated == 0L)
                {
                    roundAllocated = AllocateSequentially(capacities, output, count, remaining);
                    if (roundAllocated == 0L)
                    {
                        break;
                    }
                }

                remaining -= roundAllocated;
            }

            return desired - remaining;
        }

        private static long AllocateSequentially(long[] capacities, long[] output, int count, long desired)
        {
            long allocated = 0L;
            for (int i = 0; i < count && allocated < desired; i++)
            {
                long spare = capacities[i] - output[i];
                if (spare <= 0L)
                {
                    continue;
                }

                long take = Math.Min(spare, desired - allocated);
                output[i] += take;
                allocated += take;
            }

            return allocated;
        }
    }
}
