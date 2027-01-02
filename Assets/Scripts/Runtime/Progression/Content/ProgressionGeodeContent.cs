#nullable enable

namespace StealEveryGem.Progression.Content
{
    /// <summary>
    /// Original geode reward table. Spawn weights are deterministic milli-probabilities and sum to one.
    /// </summary>
    public static class ProgressionGeodeContent
    {
        public static GeodeTypeDefinition[] CreateDefault()
        {
            return new[]
            {
                new GeodeTypeDefinition(
                    GeodeType.CommonShell,
                    "geode.common",
                    "Common Shell",
                    700,
                    1000L,
                    25000L,
                    new ProgressionEffect(string.Empty, 0.0),
                    0.0),
                new GeodeTypeDefinition(
                    GeodeType.DenseShell,
                    "geode.dense",
                    "Dense Shell",
                    200,
                    2000L,
                    50000L,
                    new ProgressionEffect(string.Empty, 0.0),
                    0.0),
                new GeodeTypeDefinition(
                    GeodeType.FossilShell,
                    "geode.fossil",
                    "Fossil Shell",
                    70,
                    1000L,
                    75000L,
                    new ProgressionEffect("geode.fossil_overcharge_percent", 0.15),
                    90.0),
                new GeodeTypeDefinition(
                    GeodeType.PrismaticShell,
                    "geode.prismatic",
                    "Prismatic Shell",
                    30,
                    3000L,
                    250000L,
                    new ProgressionEffect("geode.prismatic_audit", 1.0),
                    120.0)
            };
        }
    }
}
