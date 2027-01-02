#nullable enable

using System;

namespace StealEveryGem.Testing.Performance
{
    [Serializable]
    public sealed class PerformanceBudget
    {
        public double MaxMeanRunMilliseconds = 100.0;
        public double MaxP95RunMilliseconds = 150.0;
        public double MaxSingleRunMilliseconds = 250.0;
        public long MaxMeanAllocatedBytes = 1024L * 1024L;
        public long MaxP95AllocatedBytes = 2L * 1024L * 1024L;

        public static PerformanceBudget Unbounded()
        {
            return new PerformanceBudget
            {
                MaxMeanRunMilliseconds = double.MaxValue,
                MaxP95RunMilliseconds = double.MaxValue,
                MaxSingleRunMilliseconds = double.MaxValue,
                MaxMeanAllocatedBytes = long.MaxValue,
                MaxP95AllocatedBytes = long.MaxValue
            };
        }
    }
}
