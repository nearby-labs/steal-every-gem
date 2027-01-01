#nullable enable

namespace StealEveryGem.Core.Bootstrap
{
    public sealed class GameRuntimeOptions
    {
        public const ulong DefaultRandomSeed = 123456789123456789UL;

        public ulong RandomSeed = DefaultRandomSeed;
        public double FixedDeltaTime = 1.0 / 60.0;
        public bool RegisterDefaultSaveServices = true;
        public bool UseFileSaveStore = true;
        public string? SaveDirectory;
        public string GameVersion = "0.1.0";
    }
}
