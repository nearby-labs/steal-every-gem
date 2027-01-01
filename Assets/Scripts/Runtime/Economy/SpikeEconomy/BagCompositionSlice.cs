using System;

namespace StealEveryGem.Economy.SpikeEconomy
{
    [Serializable]
    public struct BagCompositionSlice
    {
        public GemType GemType;
        public long Count;
        public int CapacityPermille;

        public BagCompositionSlice(GemType gemType, long count, int capacityPermille)
        {
            GemType = gemType;
            Count = count;
            CapacityPermille = capacityPermille;
        }
    }
}
