#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Testing.Bots
{
    public sealed class BotProgramGenerationOptions
    {
        public ulong Seed = 0xB07B07B07B07B071UL;
        public int PlayerIndex;
        public ChamberId Chamber = ChamberId.Vault;
        public double DurationSeconds = 60.0;
        public double CommandIntervalSeconds = 1.0;
        public long MaxExcavationCount = 10L;
        public int MaxRadius = 2;
        public int MachineCount = 2;
        public string[] PurchaseOfferIds = Array.Empty<string>();
        public bool IncludeInvariants = true;
        public bool IncludeSaveLoad = true;
        public bool IncludePresentationProbes = true;

        public void Validate()
        {
            if (Seed == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(Seed), "Bot generation seed must be non-zero.");
            }

            if (PlayerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(PlayerIndex));
            }

            if (!Enum.IsDefined(typeof(ChamberId), Chamber) || Chamber == ChamberId.None)
            {
                throw new ArgumentOutOfRangeException(nameof(Chamber), "A valid chamber is required.");
            }

            if (!double.IsFinite(DurationSeconds) || DurationSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(DurationSeconds));
            }

            if (!double.IsFinite(CommandIntervalSeconds) || CommandIntervalSeconds <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(CommandIntervalSeconds));
            }

            if (MaxExcavationCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxExcavationCount));
            }

            if (MaxRadius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxRadius));
            }

            if (MachineCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MachineCount));
            }

            if (PurchaseOfferIds == null)
            {
                throw new ArgumentNullException(nameof(PurchaseOfferIds));
            }
        }
    }
}
