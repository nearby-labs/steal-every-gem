namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Stable string identifiers used by the player-feel spike. Economy/data lanes can map
    /// these ids to their authoritative content without depending on player view assets.
    /// </summary>
    public static class SpikeToolIds
    {
        public const string Hands = "hands";
        public const string Bucket = "bucket";
        public const string Suitcase = "suitcase";
        public const string GemVac = "gem-vac";
        public const string BackpackVac = "backpack-vac";
        public const string CargoNet = "cargo-net";
        public const string NetLauncher = "net-launcher";
        public const string TubeLance = "tube-lance";
        public const string LaserPointer = "laser-pointer";

        public static readonly string[] All =
        {
            Hands,
            Bucket,
            Suitcase,
            GemVac,
            BackpackVac,
            CargoNet,
            NetLauncher,
            TubeLance,
            LaserPointer
        };
    }
}
