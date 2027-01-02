#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    /// <summary>Stable priority ordering for snapshot blocks. Ordering affects timeliness only, never information access.</summary>
    public static class CoopSnapshotSendPlanner
    {
        public static int BuildOrder(CoopSnapshotPackage package, CoopInterestManager interest, int playerSlot, long serverTick, int[] destination)
        {
            if (package == null)
            {
                throw new ArgumentNullException(nameof(package));
            }

            if (interest == null)
            {
                throw new ArgumentNullException(nameof(interest));
            }

            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            int count = Math.Min(package.Blocks.Length, destination.Length);
            for (int i = 0; i < count; i++)
            {
                destination[i] = i;
            }

            for (int i = 1; i < count; i++)
            {
                int value = destination[i];
                CoopInterestPriority valuePriority = EffectivePriority(package.Blocks[value], interest, playerSlot, serverTick);
                int j = i - 1;
                while (j >= 0)
                {
                    int existing = destination[j];
                    CoopInterestPriority existingPriority = EffectivePriority(package.Blocks[existing], interest, playerSlot, serverTick);
                    if ((int)existingPriority >= (int)valuePriority)
                    {
                        break;
                    }

                    destination[j + 1] = existing;
                    j--;
                }

                destination[j + 1] = value;
            }

            return count;
        }

        public static CoopInterestPriority EffectivePriority(CoopSnapshotBlock block, CoopInterestManager interest, int playerSlot, long serverTick)
        {
            return interest.GetSnapshotBlockPriority(playerSlot, block.Kind, block.Chamber, serverTick);
        }
    }
}
