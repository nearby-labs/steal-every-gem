#nullable enable

namespace StealEveryGem.Progression.Content
{
    public enum GeodeType
    {
        CommonShell = 0,
        DenseShell = 1,
        FossilShell = 2,
        PrismaticShell = 3
    }

    public sealed class GeodeTypeDefinition
    {
        public GeodeTypeDefinition(
            GeodeType type,
            string contentId,
            string displayName,
            int spawnWeightMilli,
            long baseCaratMilliUnits,
            long baseCashCents,
            ProgressionEffect temporaryEffect,
            double temporaryEffectSeconds)
        {
            Type = type;
            ContentId = contentId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            SpawnWeightMilli = spawnWeightMilli;
            BaseCaratMilliUnits = baseCaratMilliUnits;
            BaseCashCents = baseCashCents;
            TemporaryEffect = temporaryEffect;
            TemporaryEffectSeconds = temporaryEffectSeconds;
        }

        public GeodeType Type { get; }

        public string ContentId { get; }

        public string DisplayName { get; }

        public int SpawnWeightMilli { get; }

        public long BaseCaratMilliUnits { get; }

        public long BaseCashCents { get; }

        public ProgressionEffect TemporaryEffect { get; }

        public double TemporaryEffectSeconds { get; }
    }
}
