using System;

namespace StealEveryGem.PlayableCore
{
    /// <summary>
    /// Authoritative exact-count ledger for all chamber contents. The MVP is layer-accurate but
    /// not spatially granular; spatial density chunks adapt this same conservation contract.
    /// </summary>
    public sealed class VaultLedger
    {
        private readonly GemCountSet[] remainingByChamber =
        {
            new GemCountSet(),
            new GemCountSet(),
            new GemCountSet(),
        };

        public VaultLedger()
        {
            Reset();
        }

        public void Reset()
        {
            foreach (GemCountSet set in remainingByChamber)
            {
                set.Clear();
            }

            foreach (GemDefinition definition in GemCatalog.All)
            {
                remainingByChamber[(int)definition.Chamber][definition.Id] = definition.Count;
            }
        }

        public ulong Remaining(ChamberId chamber)
        {
            return remainingByChamber[(int)chamber].Total;
        }

        public ulong Remaining(ChamberId chamber, GemTypeId type)
        {
            return remainingByChamber[(int)chamber][type];
        }

        public bool IsExcavated(ChamberId chamber)
        {
            return Remaining(chamber) == 0;
        }

        public GemTypeId? GetExposedType(ChamberId chamber)
        {
            ChamberDefinition definition = GemCatalog.GetChamber(chamber);
            foreach (GemDefinition layer in definition.Layers)
            {
                if (Remaining(chamber, layer.Id) > 0)
                {
                    return layer.Id;
                }
            }

            return null;
        }

        public int GetExposedLayerIndex(ChamberId chamber)
        {
            GemTypeId? exposed = GetExposedType(chamber);
            return exposed.HasValue ? GemCatalog.Get(exposed.Value).LayerIndex : -1;
        }

        /// <summary>
        /// Removes up to <paramref name="maximumGems"/> from the currently exposed top-down layers.
        /// Returns the exact number removed and writes their type composition into target.
        /// </summary>
        public ulong ExtractInto(ChamberId chamber, ulong maximumGems, GemCountSet target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            target.Clear();
            if (maximumGems == 0)
            {
                return 0;
            }

            ulong remainingToExtract = maximumGems;
            ChamberDefinition definition = GemCatalog.GetChamber(chamber);
            foreach (GemDefinition layer in definition.Layers)
            {
                if (remainingToExtract == 0)
                {
                    break;
                }

                GemCountSet remaining = remainingByChamber[(int)chamber];
                ulong available = remaining[layer.Id];
                if (available == 0)
                {
                    continue;
                }

                ulong amount = Math.Min(available, remainingToExtract);
                remaining[layer.Id] = available - amount;
                target[layer.Id] += amount;
                remainingToExtract -= amount;
            }

            return maximumGems - remainingToExtract;
        }

        public GemCountSet Snapshot(ChamberId chamber)
        {
            return remainingByChamber[(int)chamber].Clone();
        }

        public void Restore(ChamberId chamber, GemCountSet counts)
        {
            remainingByChamber[(int)chamber].CopyFrom(counts);
        }
    }
}
