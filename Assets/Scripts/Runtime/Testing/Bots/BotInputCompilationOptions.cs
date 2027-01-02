#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Testing.Bots
{
    /// <summary>Conversion policy for compiling fixed-point input recordings into high-level simulation commands.</summary>
    public sealed class BotInputCompilationOptions
    {
        public int PlayerIndex;
        public ChamberId Chamber = ChamberId.Vault;
        public int TargetX;
        public int TargetY;
        public int TargetZ;
        public int Radius = 1;
        public long MaxCountPerTick = 4L;
        public ToolId PrimaryTool = ToolId.BareHands;
        public bool InsertInvariantAssertions = true;
        public int InvariantIntervalTicks = 60;

        public void Validate()
        {
            if (PlayerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(PlayerIndex));
            }

            if (!Enum.IsDefined(typeof(ChamberId), Chamber) || Chamber == ChamberId.None)
            {
                throw new ArgumentOutOfRangeException(nameof(Chamber), "A valid chamber is required.");
            }

            if (Radius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Radius));
            }

            if (MaxCountPerTick <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxCountPerTick));
            }

            if (!Enum.IsDefined(typeof(ToolId), PrimaryTool))
            {
                throw new ArgumentOutOfRangeException(nameof(PrimaryTool));
            }

            if (InvariantIntervalTicks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(InvariantIntervalTicks));
            }
        }
    }
}
