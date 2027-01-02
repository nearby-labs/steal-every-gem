#nullable enable

using StealEveryGem.Data;

namespace StealEveryGem.Progression.Content
{
    /// <summary>
    /// Nine original rare gems. Their bonus categories preserve the reference fantasy without copying names or text.
    /// </summary>
    public static class ProgressionRareGemContent
    {
        public static RareGemDefinition[] CreateDefault()
        {
            return new[]
            {
                R("rare.asterline", 0, "Asterline", "A blue-white star seems to turn inside the cut.", "Direct tools work 8% faster.",
                    0, new ProgressionEffect("direct.action_speed_percent", 0.08)),
                R("rare.longeye_quartz", 1, "Longeye Quartz", "A clear lens that never quite reflects the room correctly.", "Direct tool reach +0.5 m.",
                    0, new ProgressionEffect("direct.reach_m", 0.5)),
                R("rare.crimson_crown", 2, "Crimson Crown", "A red stone cut like a crooked little coronet.", "Fence sale value +8%.",
                    1, new ProgressionEffect("fence.value_percent", 0.08)),
                R("rare.quick_pearl", 3, "Quick Pearl", "It rolls toward the fence whenever you look away.", "Fence processing speed +20%.",
                    1, new ProgressionEffect("fence.speed_percent", 0.20)),
                R("rare.echo_opal", 4, "Echo Opal", "Every facet answers a fraction of a second late.", "Phantom strike output +25%.",
                    2, new ProgressionEffect("machine.phantom.strike_percent", 0.25)),
                R("rare.deep_pouch_sapphire", 5, "Deep Pouch Sapphire", "Impossibly light for its size, as if most of it is elsewhere.", "Bag capacity +25%.",
                    2, new ProgressionEffect("bag.capacity_percent", 0.25)),
                R("rare.moonwake_stone", 6, "Moonwake Stone", "A pale gem that leaves a brief trail in peripheral vision.", "Courier carry capacity +30%.",
                    3, new ProgressionEffect("machine.drone.carry_percent", 0.30)),
                R("rare.prism_shard", 7, "Prism Shard", "One edge splits light into colors that should not fit inside it.", "Golden grab multiplier +1x.",
                    3, new ProgressionEffect("direct.critical_multiplier_bonus", 1.0)),
                R("rare.northdrop", 8, "Northdrop", "A black-blue drop that always settles toward the nearest unfinished corner.", "Collectible scan cooldowns improved by 50%.",
                    4, new ProgressionEffect("progression.scan_ping_speed_percent", 0.50))
            };
        }

        private static RareGemDefinition R(
            string id,
            int caseIndex,
            string displayName,
            string flavor,
            string bonus,
            int hostLayer,
            ProgressionEffect effect)
        {
            return new RareGemDefinition(id, caseIndex, displayName, flavor, bonus, ChamberId.Vault, hostLayer, effect);
        }
    }
}
