#nullable enable

using StealEveryGem.Data;

namespace StealEveryGem.World
{
    /// <summary>
    /// Deterministic normalized ellipsoid describing a locally rich concentration of one gem layer.
    /// Coordinates and radii are 16.16 fixed-point fractions of the chamber footprint bounding box.
    /// </summary>
    public readonly struct GemLode
    {
        public GemLode(
            ChamberId chamber,
            int layerIndex,
            GemId gem,
            int trunkIndex,
            int centerXFixed,
            int centerZFixed,
            int radiusXFixed,
            int radiusZFixed,
            int strengthFixed)
        {
            Chamber = chamber;
            LayerIndex = layerIndex;
            Gem = gem;
            TrunkIndex = trunkIndex;
            CenterXFixed = centerXFixed;
            CenterZFixed = centerZFixed;
            RadiusXFixed = radiusXFixed;
            RadiusZFixed = radiusZFixed;
            StrengthFixed = strengthFixed;
        }

        public readonly ChamberId Chamber;
        public readonly int LayerIndex;
        public readonly GemId Gem;
        public readonly int TrunkIndex;
        public readonly int CenterXFixed;
        public readonly int CenterZFixed;
        public readonly int RadiusXFixed;
        public readonly int RadiusZFixed;
        public readonly int StrengthFixed;

        public float CenterX01 => WorldUnits.FixedToFloat(CenterXFixed);

        public float CenterZ01 => WorldUnits.FixedToFloat(CenterZFixed);

        public float RadiusX01 => WorldUnits.FixedToFloat(RadiusXFixed);

        public float RadiusZ01 => WorldUnits.FixedToFloat(RadiusZFixed);

        public float Strength => WorldUnits.FixedToFloat(StrengthFixed);
    }
}
