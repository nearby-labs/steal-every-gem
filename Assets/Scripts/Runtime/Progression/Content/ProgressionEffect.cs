#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Progression.Content
{
    public enum ProgressionEffectOperation
    {
        Add = 0,
        Highest = 1,
        Lowest = 2,
        Multiply = 3
    }

    /// <summary>
    /// One deterministic modifier contribution. Units are defined by the registered effect key.
    /// </summary>
    public readonly struct ProgressionEffect
    {
        public ProgressionEffect(string key, double value)
        {
            Key = key ?? string.Empty;
            Value = value;
        }

        public string Key { get; }

        public double Value { get; }
    }

    public sealed class ProgressionEffectDefinition
    {
        public ProgressionEffectDefinition(string key, string unit, ProgressionEffectOperation operation, string description)
        {
            Key = key ?? string.Empty;
            Unit = unit ?? string.Empty;
            Operation = operation;
            Description = description ?? string.Empty;
        }

        public string Key { get; }

        public string Unit { get; }

        public ProgressionEffectOperation Operation { get; }

        public string Description { get; }
    }

    /// <summary>
    /// Stable registry of modifier keys produced by progression and consumed by other lanes. Keeping the keys
    /// explicit makes unsupported or mistyped upgrade effects fail validation instead of silently doing nothing.
    /// </summary>
    public static class ProgressionEffectCatalog
    {
        private static readonly ProgressionEffectDefinition[] Definitions =
        {
            D("direct.grab_count_flat", "gems", ProgressionEffectOperation.Add, "Additional pieces in each direct grab."),
            D("direct.action_speed_percent", "fraction", ProgressionEffectOperation.Add, "Direct-action cadence increase."),
            D("direct.width_percent", "fraction", ProgressionEffectOperation.Add, "Direct-tool collection width increase."),
            D("direct.critical_every", "actions", ProgressionEffectOperation.Lowest, "Cadence of empowered direct actions; zero means disabled."),
            D("direct.critical_multiplier_bonus", "multiplier", ProgressionEffectOperation.Add, "Additional empowered-grab multiplier."),
            D("direct.rich_snatch_range_m", "meters", ProgressionEffectOperation.Highest, "Range for rich-piece remote snatching; zero means disabled."),
            D("direct.rich_snatch_count_flat", "gems", ProgressionEffectOperation.Add, "Additional rich pieces taken by remote snatch."),
            D("direct.reach_m", "meters", ProgressionEffectOperation.Add, "Additional direct-tool reach."),
            D("direct.loose_pickup_m", "meters", ProgressionEffectOperation.Add, "Additional loose-piece pickup radius."),
            D("direct.rich_bias_percent", "fraction", ProgressionEffectOperation.Add, "Bias toward high-value pieces."),
            D("direct.offhand_output_percent", "fraction", ProgressionEffectOperation.Add, "Offhand echo output fraction."),
            D("player.walk_speed_percent", "fraction", ProgressionEffectOperation.Add, "Movement speed increase."),
            D("player.momentum_gain_percent", "fraction", ProgressionEffectOperation.Add, "Momentum gain increase."),
            D("player.momentum_cap_percent", "fraction", ProgressionEffectOperation.Add, "Momentum cap increase."),

            D("bag.capacity_flat", "gems", ProgressionEffectOperation.Add, "Flat carried-capacity increase."),
            D("bag.capacity_percent", "fraction", ProgressionEffectOperation.Add, "Percentage carried-capacity increase."),
            D("bag.auto_sort", "flag", ProgressionEffectOperation.Highest, "Automatic bag sorting behavior."),
            D("bag.overflow_efficiency_percent", "fraction", ProgressionEffectOperation.Highest, "Conversion efficiency when compressing overflow."),
            D("bag.deposit_speed_percent", "fraction", ProgressionEffectOperation.Add, "Bag deposit speed increase."),
            D("fence.speed_percent", "fraction", ProgressionEffectOperation.Add, "Fence processing speed increase."),
            D("fence.value_percent", "fraction", ProgressionEffectOperation.Add, "Fence sale value increase."),
            D("fence.parallel_queue_count", "queues", ProgressionEffectOperation.Highest, "Parallel fence queues."),
            D("fence.momentum_bonus_percent", "fraction", ProgressionEffectOperation.Add, "Sale bonus while momentum is high."),

            D("tool.bucket.scoop_count_flat", "gems", ProgressionEffectOperation.Add, "Additional bucket scoop count."),
            D("tool.bucket.action_speed_percent", "fraction", ProgressionEffectOperation.Add, "Bucket cadence increase."),
            D("tool.bucket.second_scoop_percent", "fraction", ProgressionEffectOperation.Add, "Offhand bucket scoop fraction."),
            D("tool.bucket.rich_sense_m", "meters", ProgressionEffectOperation.Add, "Bucket rich-piece sense range."),
            D("tool.suitcase.width_percent", "fraction", ProgressionEffectOperation.Add, "Suitcase collection width increase."),
            D("tool.suitcase.capacity_flat", "gems", ProgressionEffectOperation.Add, "Suitcase scoop capacity increase."),
            D("tool.suitcase.action_speed_percent", "fraction", ProgressionEffectOperation.Add, "Suitcase cadence increase."),
            D("tool.suitcase.auto_eject", "tier", ProgressionEffectOperation.Highest, "Suitcase automatic tube-port ejection tier."),
            D("tool.gemvac.rate_percent", "fraction", ProgressionEffectOperation.Add, "Hand vacuum throughput increase."),
            D("tool.gemvac.cone_degrees", "degrees", ProgressionEffectOperation.Add, "Hand vacuum cone increase."),
            D("tool.gemvac.spinup_percent", "fraction", ProgressionEffectOperation.Add, "Hand vacuum spin-up increase."),
            D("tool.gemvac.polished_filter", "flag", ProgressionEffectOperation.Highest, "Vacuum polished-gem filtering."),
            D("tool.backpack.rate_percent", "fraction", ProgressionEffectOperation.Add, "Backpack vacuum throughput increase."),
            D("tool.backpack.movement_penalty_reduction_percent", "fraction", ProgressionEffectOperation.Add, "Backpack movement penalty reduction."),
            D("tool.backpack.heat_reduction_percent", "fraction", ProgressionEffectOperation.Add, "Backpack heat buildup reduction."),
            D("tool.backpack.pulse_unlock", "flag", ProgressionEffectOperation.Highest, "Stationary radial pulse unlock."),
            D("tool.cargonet.capacity_percent", "fraction", ProgressionEffectOperation.Add, "Cargo net capacity increase."),
            D("tool.cargonet.width_m", "meters", ProgressionEffectOperation.Add, "Cargo net width increase."),
            D("tool.cargonet.auto_return", "flag", ProgressionEffectOperation.Highest, "Cargo net automatic return."),
            D("tool.cargonet.perfect_window_percent", "fraction", ProgressionEffectOperation.Add, "Perfect throw timing window increase."),
            D("tool.netlauncher.yield_percent", "fraction", ProgressionEffectOperation.Add, "Net launcher yield increase."),
            D("tool.netlauncher.cooldown_speed_percent", "fraction", ProgressionEffectOperation.Add, "Net launcher cooldown increase."),
            D("tool.netlauncher.width_m", "meters", ProgressionEffectOperation.Add, "Net launcher projectile width increase."),
            D("tool.netlauncher.volley_count", "nets", ProgressionEffectOperation.Highest, "Net launcher volley count."),
            D("tool.tubelance.unplugged_rate_percent", "fraction", ProgressionEffectOperation.Add, "Unplugged tube-lance throughput increase."),
            D("tool.tubelance.plugged_rate_percent", "fraction", ProgressionEffectOperation.Add, "Plugged tube-lance throughput increase."),
            D("tool.tubelance.hose_m", "meters", ProgressionEffectOperation.Add, "Tube-lance hose reach increase."),
            D("tool.tubelance.cone_degrees", "degrees", ProgressionEffectOperation.Add, "Tube-lance cone increase."),
            D("tool.tubelance.socket_surge_percent", "fraction", ProgressionEffectOperation.Add, "Tube-lance socket surge strength."),
            D("tool.pointer.command_bandwidth_percent", "fraction", ProgressionEffectOperation.Add, "Swarm-pointer command bandwidth increase."),
            D("tool.pointer.lock_seconds", "seconds", ProgressionEffectOperation.Add, "Swarm-pointer target-lock duration increase."),
            D("tool.pointer.split_zones", "zones", ProgressionEffectOperation.Highest, "Number of simultaneous painted swarm zones."),
            D("tool.pointer.corridor_mode", "tier", ProgressionEffectOperation.Highest, "Painted corridor targeting tier."),

            D("machine.phantom.strike_percent", "fraction", ProgressionEffectOperation.Add, "Phantom copied-tool strike fraction increase."),
            D("machine.phantom.action_speed_percent", "fraction", ProgressionEffectOperation.Add, "Phantom action cadence increase."),
            D("machine.phantom.sync_strike_percent", "fraction", ProgressionEffectOperation.Add, "Synchronized phantom strike strength."),
            D("machine.phantom.critical_chance_percent", "fraction", ProgressionEffectOperation.Add, "Phantom critical chance increase."),
            D("machine.drone.carry_percent", "fraction", ProgressionEffectOperation.Add, "Courier carry share increase."),
            D("machine.drone.speed_percent", "fraction", ProgressionEffectOperation.Add, "Courier flight speed increase."),
            D("machine.drone.dispatch_flexibility", "flag", ProgressionEffectOperation.Highest, "Configurable courier dispatch threshold."),
            D("machine.drone.route_efficiency_percent", "fraction", ProgressionEffectOperation.Add, "Courier routing efficiency increase."),
            D("machine.intake.rate_flat", "gems/s", ProgressionEffectOperation.Add, "Intake bell extraction-rate increase."),
            D("machine.intake.reach_m", "meters", ProgressionEffectOperation.Add, "Intake bell reach increase."),
            D("machine.intake.resonance_chain", "flag", ProgressionEffectOperation.Highest, "Neighboring bell resonance chaining."),
            D("machine.intake.overdrive_seconds", "seconds", ProgressionEffectOperation.Add, "Intake overdrive duration."),
            D("machine.chute.rate_flat", "gems/s", ProgressionEffectOperation.Add, "Floor-chute extraction-rate increase."),
            D("machine.chute.backflush_m", "meters", ProgressionEffectOperation.Add, "Floor-chute backflush radius."),
            D("machine.chute.row_diagnostics", "flag", ProgressionEffectOperation.Highest, "Floor-chute row diagnostics."),
            D("machine.chute.pressure_wave_seconds", "seconds", ProgressionEffectOperation.Add, "All-chute pressure-wave duration."),
            D("machine.swarm.rate_percent", "fraction", ProgressionEffectOperation.Add, "Swarm extraction-rate increase."),
            D("machine.swarm.count_percent", "fraction", ProgressionEffectOperation.Add, "Effective swarm count increase."),
            D("machine.swarm.navigation_percent", "fraction", ProgressionEffectOperation.Add, "Swarm navigation efficiency increase."),
            D("machine.swarm.surge_seconds", "seconds", ProgressionEffectOperation.Add, "Swarm surge duration."),

            D("economy.carats_from_gems_percent", "fraction", ProgressionEffectOperation.Add, "Passive carat accrual increase."),
            D("economy.geode_carat_flat", "carats", ProgressionEffectOperation.Add, "Additional carats from each geode."),
            D("economy.vault_value_percent", "fraction", ProgressionEffectOperation.Add, "Vault gem sale-value increase."),
            D("economy.strongroom_value_percent", "fraction", ProgressionEffectOperation.Add, "Strongroom gem sale-value increase."),
            D("economy.hoard_value_percent", "fraction", ProgressionEffectOperation.Add, "Hoard gem sale-value increase."),
            D("economy.mixed_lot_bonus_percent", "fraction", ProgressionEffectOperation.Add, "Mixed-lot sale bonus."),
            D("progression.audit_radius_percent", "fraction", ProgressionEffectOperation.Add, "Final-piece audit pulse radius increase."),
            D("progression.scan_ping_speed_percent", "fraction", ProgressionEffectOperation.Add, "Collectible scan cooldown improvement."),
            D("progression.forecast_depth_layers", "layers", ProgressionEffectOperation.Highest, "Layer forecast depth."),
            D("crew.combo_percent", "fraction", ProgressionEffectOperation.Add, "Co-op synchronized crew bonus."),

            D("geode.detection_m", "meters", ProgressionEffectOperation.Add, "Geode detection radius increase."),
            D("geode.crack_speed_percent", "fraction", ProgressionEffectOperation.Add, "Geode cracking interaction speed increase."),
            D("geode.fossil_overcharge_percent", "fraction", ProgressionEffectOperation.Add, "Temporary fossil-shell tool overcharge."),
            D("geode.prismatic_audit", "flag", ProgressionEffectOperation.Highest, "Temporary prismatic audit highlight.")
        };

        private static readonly Dictionary<string, ProgressionEffectDefinition> ByKey = BuildIndex();

        public static IReadOnlyList<ProgressionEffectDefinition> All => Definitions;

        public static bool TryGet(string key, out ProgressionEffectDefinition definition)
        {
            if (key != null && ByKey.TryGetValue(key, out ProgressionEffectDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = null!;
            return false;
        }

        public static bool Contains(string key)
        {
            return key != null && ByKey.ContainsKey(key);
        }

        public static ProgressionEffectOperation GetOperation(string key)
        {
            return TryGet(key, out ProgressionEffectDefinition definition) ? definition.Operation : ProgressionEffectOperation.Add;
        }

        private static ProgressionEffectDefinition D(string key, string unit, ProgressionEffectOperation operation, string description)
        {
            return new ProgressionEffectDefinition(key, unit, operation, description);
        }

        private static Dictionary<string, ProgressionEffectDefinition> BuildIndex()
        {
            var index = new Dictionary<string, ProgressionEffectDefinition>(StringComparer.Ordinal);
            for (int i = 0; i < Definitions.Length; i++)
            {
                index.Add(Definitions[i].Key, Definitions[i]);
            }

            return index;
        }
    }
}
