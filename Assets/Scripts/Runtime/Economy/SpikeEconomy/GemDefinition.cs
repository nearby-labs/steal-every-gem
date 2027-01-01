namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class GemDefinition
    {
        public GemDefinition(
            GemType gemType,
            string id,
            string displayName,
            VaultChamber chamber,
            int layerIndex,
            Money baseUnitValue)
        {
            GemType = gemType;
            Id = id;
            DisplayName = displayName;
            Chamber = chamber;
            LayerIndex = layerIndex;
            BaseUnitValue = baseUnitValue;
        }

        public GemType GemType { get; }
        public string Id { get; }
        public string DisplayName { get; }
        public VaultChamber Chamber { get; }
        public int LayerIndex { get; }
        public Money BaseUnitValue { get; }
    }
}
