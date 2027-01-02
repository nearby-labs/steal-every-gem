using System;

namespace StealEveryGem.World.SpikeGemRender
{
    [Serializable]
    public struct GemDepositCell
    {
        public long InitialCount;
        public long RemainingCount;
        public float LayerCoordinate;
        public float HeightBias;
        public float InitialVisualDensity;

        public float Density => InitialCount <= 0 ? 0f : Math.Min(1f, RemainingCount / (float)InitialCount);
        public float VisualDensity => InitialVisualDensity * Density;
        public float Depletion => 1f - Density;
        public bool IsDepleted => RemainingCount <= 0;
    }
}
