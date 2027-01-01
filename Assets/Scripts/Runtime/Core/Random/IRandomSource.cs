#nullable enable

namespace StealEveryGem.Core.Random
{
    /// <summary>
    /// Deterministic pseudo-random stream. Implementations must produce identical sequences on every target platform.
    /// </summary>
    public interface IRandomSource
    {
        ulong State { get; }

        void SetState(ulong state);

        ulong NextUInt64();

        uint NextUInt32();

        int NextInt32();

        int NextInt32(int minInclusive, int maxExclusive);

        long NextInt64(long minInclusive, long maxExclusive);

        float NextSingle();

        double NextDouble();

        bool NextBool();

        void NextBytes(byte[] buffer);

        RandomSourceState CaptureState();

        void RestoreState(RandomSourceState state);
    }
}
