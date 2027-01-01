#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using StealEveryGem.Data;

namespace StealEveryGem.Progression.Content
{
    /// <summary>
    /// Data-driven FACETS adaptation: three persistent board pages with 10+6+4 stones and 416 individually
    /// purchasable cuts. Names, cadence, and effect tuning are original while preserving the verified structure.
    /// </summary>
    public static class ProgressionFacetContent
    {
        private static readonly long[] VaultCosts4 = { 1000L, 1000L, 2000L, 3000L };
        private static readonly long[] VaultCosts5 = { 1000L, 1000L, 2000L, 2000L, 3000L };
        private static readonly long[] StrongroomCosts5 = { 7000L, 8000L, 9000L, 11000L, 12000L };
        private static readonly long[] StrongroomCosts6 = { 7000L, 8000L, 9000L, 11000L, 13000L, 15000L };
        private static readonly long[] HoardCosts5 = { 19000L, 22000L, 25000L, 29000L, 33000L };
        private static readonly long[] HoardCosts6 = { 19000L, 23000L, 27000L, 32000L, 38000L, 44000L };

        public static FacetStoneDefinition[] CreateDefault()
        {
            var stones = new List<FacetStoneDefinition>(20);
            int globalIndex = 0;

            AddVaultHands(stones, globalIndex++);
            AddVaultBucket(stones, globalIndex++);
            AddVaultSuitcase(stones, globalIndex++);
            AddVaultGemVac(stones, globalIndex++);
            AddVaultBackpackVac(stones, globalIndex++);
            AddVaultCargoNet(stones, globalIndex++);
            AddVaultPhantoms(stones, globalIndex++);
            AddVaultBag(stones, globalIndex++);
            AddVaultFence(stones, globalIndex++);
            AddVaultDrones(stones, globalIndex++);

            AddStrongroomLauncher(stones, globalIndex++);
            AddStrongroomLance(stones, globalIndex++);
            AddStrongroomIntakes(stones, globalIndex++);
            AddStrongroomSquad(stones, globalIndex++);
            AddStrongroomGeodes(stones, globalIndex++);
            AddStrongroomEconomy(stones, globalIndex++);

            AddHoardPointer(stones, globalIndex++);
            AddHoardSwarm(stones, globalIndex++);
            AddHoardChutes(stones, globalIndex++);
            AddHoardCountingHouse(stones, globalIndex++);

            return stones.ToArray();
        }

        private static void AddVaultHands(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.hands", "Hands", "Direct control, tricks, and golden grabs", ChamberId.Vault, 0, 0, globalIndex, string.Empty, "#69c7ff");
            stone.Add(Chain("palm_training", "Palm Training", "direct.grab_count_flat", "Carry more loose pieces in every direct grab.", 3.0, V(4, 5, 6, 7), VaultCosts4, Preview.Count));
            stone.Add(Chain("quick_wrists", "Quick Wrists", "direct.action_speed_percent", "Shorten the rhythm of direct collection actions.", 0.0, V(.06, .12, .19, .27), VaultCosts4, Preview.Percent));
            stone.Add(Chain("tacky_pad", "Grippy Palm", "direct.loose_pickup_m", "Pull loosened pieces toward your gloves from farther away.", 0.0, V(.4, .8, 1.3, 1.8), VaultCosts4, Preview.Meters));
            stone.Add(Chain("brighteye", "Brighteye", "direct.rich_snatch_range_m", "Reveal and snatch rich pieces beyond normal reach.", 0.0, V(4, 5, 6, 7), VaultCosts4, Preview.Meters));
            stone.Add(Chain("lucky_cadence", "Lucky Cadence", "direct.critical_every", "Every counted direct action charges a golden grab.", 0.0, V(8, 7, 6, 5), VaultCosts4, Preview.Cadence));
            stones.Add(stone.Build());
        }

        private static void AddVaultBucket(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.bucket", "Bucket", "Manual scooping lines", ChamberId.Vault, 0, 1, globalIndex, "tool.bucket", "#57a8ff");
            stone.Add(Chain("deep_lip", "Deep Lip", "tool.bucket.scoop_count_flat", "Raise the number of gems moved by each dip.", 9.0, V(10, 11, 12, 14, 16), VaultCosts5, Preview.Count));
            stone.Add(Chain("quick_dip", "Quick Dip", "tool.bucket.action_speed_percent", "Shorten the time between bucket dips.", 0.0, V(.07, .14, .22, .30, .39), VaultCosts5, Preview.Percent));
            stone.Add(Chain("twin_lip", "Twin Lip", "tool.bucket.second_scoop_percent", "Let the offhand lip pull a partial second scoop.", 0.0, V(.10, .18, .25, .33, .40), VaultCosts5, Preview.Percent));
            stone.Add(Chain("bright_sieve", "Bright Sieve", "tool.bucket.rich_sense_m", "Bias the scoop toward valuable pieces in a widening radius.", 0.0, V(.2, .4, .7, 1.0, 1.3), VaultCosts5, Preview.Meters));
            stones.Add(stone.Build());
        }

        private static void AddVaultSuitcase(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.suitcase", "Suitcase", "Locking carry-case work", ChamberId.Vault, 0, 2, globalIndex, "tool.suitcase", "#d7b56d");
            stone.Add(Chain("wide_mouth", "Wide Mouth", "tool.suitcase.width_percent", "Open the case mouth over a broader patch of fill.", 0.0, V(.07, .14, .22, .31, .40), VaultCosts5, Preview.Percent));
            stone.Add(Chain("deep_lining", "Deep Lining", "tool.suitcase.capacity_flat", "Pack more gems into each case scoop.", 38.0, V(42, 48, 55, 63, 72), VaultCosts5, Preview.Count));
            stone.Add(Chain("fast_latch", "Fast Latch", "tool.suitcase.action_speed_percent", "Reduce the latch-and-lift pause after every scoop.", 0.0, V(.06, .13, .20, .28, .36), VaultCosts5, Preview.Percent));
            stone.Add(Chain("pressure_seal", "Pressure Seal", "tool.suitcase.auto_eject", "Upgrade the case seal until it can eject into nearby tube hardware.", 0.0, V(1, 2, 3, 4, 5), VaultCosts5, Preview.Tier));
            stones.Add(stone.Build());
        }

        private static void AddVaultGemVac(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.gemvac", "Gem Vac", "Close suction control", ChamberId.Vault, 0, 3, globalIndex, "tool.gemvac", "#77e0d0");
            stone.Add(Chain("turbo_impeller", "Turbo Impeller", "tool.gemvac.rate_percent", "Increase hand-vacuum throughput.", 0.0, V(.08, .16, .25, .34, .44), VaultCosts5, Preview.Percent));
            stone.Add(Chain("broad_throat", "Broad Throat", "tool.gemvac.cone_degrees", "Widen the suction cone.", 30.0, V(33, 36, 40, 45, 51), VaultCosts5, Preview.Degrees));
            stone.Add(Chain("fast_spin", "Rapid Rotor", "tool.gemvac.spinup_percent", "Reach full suction sooner while holding the nozzle steady.", 0.0, V(.10, .20, .32, .45, .60), VaultCosts5, Preview.Percent));
            stone.Add(Chain("shine_sieve", "Shine Sieve", "tool.gemvac.polished_filter", "Separate higher-value polished material inside the vacuum stream.", 0.0, V(1, 2, 3, 4, 5), VaultCosts5, Preview.Tier));
            stones.Add(stone.Build());
        }

        private static void AddVaultBackpackVac(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.backpackvac", "Backpack Vac", "Sustained suction rig", ChamberId.Vault, 0, 4, globalIndex, "tool.backpackvac", "#91e08a");
            stone.Add(Chain("cyclone_impeller", "Cyclone Impeller", "tool.backpack.rate_percent", "Increase backpack vacuum throughput.", 0.0, V(.08, .17, .26, .36, .47), VaultCosts5, Preview.Percent));
            stone.Add(Chain("balanced_rig", "Balanced Rig", "tool.backpack.movement_penalty_reduction_percent", "Reduce the rig's movement penalty.", 0.0, V(.08, .16, .25, .35, .45), VaultCosts5, Preview.Percent));
            stone.Add(Chain("cool_manifold", "Cool Manifold", "tool.backpack.heat_reduction_percent", "Reduce heat buildup during long suction bursts.", 0.0, V(.08, .17, .27, .38, .50), VaultCosts5, Preview.Percent));
            stone.Add(Chain("radial_pulse", "Radial Pulse", "tool.backpack.pulse_unlock", "Charge a stationary pulse that sweeps all around the rig.", 0.0, V(1, 2, 3, 4, 5), VaultCosts5, Preview.Tier));
            stones.Add(stone.Build());
        }

        private static void AddVaultCargoNet(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.cargonet", "Cargo Net", "Thrown area recovery", ChamberId.Vault, 0, 5, globalIndex, "tool.cargonet", "#f0a35e");
            stone.Add(Chain("heavy_weave", "Heavy Weave", "tool.cargonet.capacity_percent", "Increase the amount a recovered net can carry.", 0.0, V(.08, .16, .25, .35, .46), VaultCosts5, Preview.Percent));
            stone.Add(Chain("wide_mesh", "Broad Weave", "tool.cargonet.width_m", "Spread the net across a wider strip of fill.", 4.5, V(4.8, 5.1, 5.5, 6.0, 6.6), VaultCosts5, Preview.Meters));
            stone.Add(Chain("perfect_arc", "Perfect Arc", "tool.cargonet.perfect_window_percent", "Widen the timing window for a high-yield throw.", 0.0, V(.08, .16, .25, .35, .45), VaultCosts5, Preview.Percent));
            stone.Add(Chain("homing_cord", "Homing Cord", "tool.cargonet.auto_return", "Upgrade the recovery cord until the net returns on its own.", 0.0, V(1, 2, 3, 4, 5), VaultCosts5, Preview.Tier));
            stones.Add(stone.Build());
        }

        private static void AddVaultPhantoms(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.phantoms", "Phantoms", "Echo-hand copying", ChamberId.Vault, 0, 6, globalIndex, "machine.phantom", "#b792ff");
            stone.Add(Chain("shadow_pressure", "Shadow Pressure", "machine.phantom.strike_percent", "Raise the fraction of your strike each phantom copies.", .12, V(.14, .16, .19, .22, .25), VaultCosts5, Preview.Percent));
            stone.Add(Chain("overtime", "Extended Shift", "machine.phantom.action_speed_percent", "Reduce the pause between phantom actions.", 0.0, V(.08, .16, .25, .35, .46), VaultCosts5, Preview.Percent));
            stone.Add(Chain("synchronized_shift", "Synchronized Shift", "machine.phantom.sync_strike_percent", "Charge a stronger synchronized echo strike.", 0.0, V(.15, .30, .50, .75, 1.00), VaultCosts5, Preview.Percent));
            stone.Add(Chain("mirror_luck", "Mirror Luck", "machine.phantom.critical_chance_percent", "Give phantoms a chance to mirror empowered grabs.", 0.0, V(.03, .06, .10, .14, .18), VaultCosts5, Preview.Percent));
            stones.Add(stone.Build());
        }

        private static void AddVaultBag(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.bag", "Bag", "Carried inventory logistics", ChamberId.Vault, 0, 7, globalIndex, string.Empty, "#e4d06d");
            stone.Add(Chain("stretch_lining", "Elastic Lining", "bag.capacity_flat", "Add flat capacity to every carried bag.", 30.0, V(33, 37, 42, 48, 55), VaultCosts5, Preview.Count));
            stone.Add(Chain("flexible_frame", "Flexible Frame", "bag.capacity_percent", "Scale bag capacity with a flexible frame.", 0.0, V(.05, .11, .18, .26, .35), VaultCosts5, Preview.Percent));
            stone.Add(Chain("sorting_teeth", "Sorting Teeth", "bag.auto_sort", "Teach the bag to pack mixed gems efficiently.", 0.0, V(1, 2, 3, 4, 5), VaultCosts5, Preview.Tier));
            stone.Add(Chain("overflow_lattice", "Overflow Lattice", "bag.overflow_efficiency_percent", "Compress part of an overfull load instead of stopping collection.", 0.0, V(.10, .20, .30, .45, .60), VaultCosts5, Preview.Percent));
            stones.Add(stone.Build());
        }

        private static void AddVaultFence(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.fence", "Fence", "Counting and sale machinery", ChamberId.Vault, 0, 8, globalIndex, string.Empty, "#ff7373");
            stone.Add(Chain("counting_gears", "Counting Gears", "fence.speed_percent", "Process full bags faster.", 0.0, V(.06, .13, .20, .28, .37), VaultCosts5, Preview.Percent));
            stone.Add(Chain("quiet_buyer", "Quiet Buyer", "fence.value_percent", "Improve baseline sale value through a quieter buyer network.", 0.0, V(.03, .06, .10, .14, .19), VaultCosts5, Preview.Percent));
            stone.Add(Chain("parallel_trays", "Parallel Trays", "fence.parallel_queue_count", "Add parallel counting trays for queued batches.", 0.0, V(1, 2, 2, 3, 4), VaultCosts5, Preview.Tier));
            stone.Add(Chain("momentum_premium", "Momentum Premium", "fence.momentum_bonus_percent", "Pay a small premium while your collection momentum remains high.", 0.0, V(.02, .04, .07, .10, .14), VaultCosts5, Preview.Percent));
            stones.Add(stone.Build());
        }

        private static void AddVaultDrones(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.drones", "Drones", "Courier logistics", ChamberId.Vault, 0, 9, globalIndex, "machine.drone", "#8bd7ff");
            stone.Add(Chain("cargo_harness", "Cargo Harness", "machine.drone.carry_percent", "Increase the share of a bag each courier can haul.", 0.0, V(.06, .12, .20, .28, .38), VaultCosts5, Preview.Percent));
            stone.Add(Chain("tailwind_rotors", "Tailwind Rotors", "machine.drone.speed_percent", "Increase courier flight speed.", 0.0, V(.07, .14, .23, .32, .43), VaultCosts5, Preview.Percent));
            stone.Add(Chain("smart_dispatch", "Smart Dispatch", "machine.drone.dispatch_flexibility", "Unlock configurable dispatch thresholds and priority rules.", 0.0, V(1, 2, 3, 4, 5), VaultCosts5, Preview.Tier));
            stone.Add(Chain("route_memory", "Route Memory", "machine.drone.route_efficiency_percent", "Reduce wasted time on repeated courier routes.", 0.0, V(.06, .12, .20, .29, .39), VaultCosts5, Preview.Percent));
            stones.Add(stone.Build());
        }

        private static void AddStrongroomLauncher(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.launcher", "Launcher", "Fired-net recovery", ChamberId.Strongroom, 1, 0, globalIndex, "tool.netlauncher", "#ffad5c");
            stone.Add(Chain("dense_payload", "Dense Payload", "tool.netlauncher.yield_percent", "Increase the yield of every fired net.", 0.0, V(.08, .17, .27, .38, .50), StrongroomCosts5, Preview.Percent));
            stone.Add(Chain("quick_winch", "Winch Ratchet", "tool.netlauncher.cooldown_speed_percent", "Speed up net-launcher reloads.", 0.0, V(.07, .15, .23, .32, .42), StrongroomCosts5, Preview.Percent));
            stone.Add(Chain("wide_mouth_cannon", "Wide-Mouth Cannon", "tool.netlauncher.width_m", "Increase the projectile net's effective width.", 0.0, V(.2, .4, .7, 1.0, 1.3, 1.7), StrongroomCosts6, Preview.Meters));
            stone.Add(Chain("volley_cradle", "Volley Cradle", "tool.netlauncher.volley_count", "Load additional nets into a single volley.", 0.0, V(1, 1, 2, 2, 3, 3), StrongroomCosts6, Preview.Tier));
            stones.Add(stone.Build());
        }

        private static void AddStrongroomLance(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.lance", "Lance", "Anchored industrial extraction", ChamberId.Strongroom, 1, 1, globalIndex, "tool.tubelance", "#d4d9e8");
            stone.Add(Chain("hand_crank", "Hand Crank", "tool.tubelance.unplugged_rate_percent", "Increase unplugged lance throughput.", 0.0, V(.08, .16, .25, .35, .46), StrongroomCosts5, Preview.Percent));
            stone.Add(Chain("pressure_coupling", "Pressure Coupling", "tool.tubelance.plugged_rate_percent", "Increase plugged-in lance throughput.", 0.0, V(.08, .17, .27, .38, .50), StrongroomCosts5, Preview.Percent));
            stone.Add(Chain("long_hose", "Long Hose", "tool.tubelance.hose_m", "Extend the usable hose radius from tube couplings.", 0.0, V(1, 2, 3, 4, 5, 7), StrongroomCosts6, Preview.Meters));
            stone.Add(Chain("socket_surge", "Socket Surge", "tool.tubelance.socket_surge_percent", "Build a stronger surge after remaining socketed.", 0.0, V(.08, .16, .25, .35, .46, .60), StrongroomCosts6, Preview.Percent));
            stones.Add(stone.Build());
        }

        private static void AddStrongroomIntakes(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.intakes", "Intakes", "Ceiling bell automation", ChamberId.Strongroom, 1, 2, globalIndex, "machine.intakebell", "#ffd36b");
            stone.Add(Chain("flue", "Draw Channel", "machine.intake.rate_flat", "Increase each bell's constant extraction rate.", 15.0, V(16, 17, 18, 20, 22), StrongroomCosts5, Preview.GemsPerSecond));
            stone.Add(Chain("long_chains", "Long Chains", "machine.intake.reach_m", "Lower bells into a wider effective volume.", 0.0, V(.5, 1.0, 1.6, 2.2, 3.0), StrongroomCosts5, Preview.Meters));
            stone.Add(Chain("resonance", "Resonance", "machine.intake.resonance_chain", "Chain neighboring bells into resonance.", 0.0, V(1, 2, 3, 4, 5, 6), StrongroomCosts6, Preview.Tier));
            stone.Add(Chain("overdrive_clock", "Overdrive Clock", "machine.intake.overdrive_seconds", "Extend synchronized bell overdrive.", 0.0, V(5, 10, 15, 20, 25, 30), StrongroomCosts6, Preview.Seconds));
            stones.Add(stone.Build());
        }

        private static void AddStrongroomSquad(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.squad", "Squad", "Crew and echo coordination", ChamberId.Strongroom, 1, 3, globalIndex, string.Empty, "#9ca7ff");
            stone.Add(Chain("shared_rhythm", "Shared Rhythm", "crew.combo_percent", "Build a stronger shared crew rhythm.", 0.0, V(.03, .06, .10, .14, .19), StrongroomCosts5, Preview.Percent));
            stone.Add(Chain("offhand_memory", "Offhand Memory", "direct.offhand_output_percent", "Let the offhand echo continue working while both hands are free.", 0.0, V(.05, .10, .15, .21, .28), StrongroomCosts5, Preview.Percent));
            stone.Add(Chain("perfect_mirror", "Perfect Mirror", "machine.phantom.sync_strike_percent", "Strengthen synchronized echo strikes after your own empowered grabs.", 0.0, V(.15, .30, .50, .70, .95, 1.20), StrongroomCosts6, Preview.Percent));
            stone.Add(Chain("convoy_logic", "Convoy Logic", "machine.drone.route_efficiency_percent", "Coordinate courier launch timing into efficient convoys.", 0.0, V(.06, .13, .20, .28, .37, .47), StrongroomCosts6, Preview.Percent));
            stones.Add(stone.Build());
        }

        private static void AddStrongroomGeodes(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.geodes", "Geodes", "Shell detection and carat recovery", ChamberId.Strongroom, 1, 4, globalIndex, string.Empty, "#61e4c5");
            stone.Add(Chain("stone_ear", "Stone Ear", "geode.detection_m", "Hear hollow shells from farther away.", 0.0, V(1, 2, 3, 5, 7), StrongroomCosts5, Preview.Meters));
            stone.Add(Chain("seam_sense", "Seam Sense", "geode.crack_speed_percent", "Speed up expose-strike-split cracking interactions.", 0.0, V(.08, .16, .25, .35, .46), StrongroomCosts5, Preview.Percent));
            stone.Add(Chain("carat_squeeze", "Carat Squeeze", "economy.carats_from_gems_percent", "Recover more trace carats from ordinary stolen gems.", 0.0, V(.03, .06, .10, .14, .19, .25), StrongroomCosts6, Preview.Percent));
            stone.Add(Chain("heart_of_the_shell", "Heart of the Shell", "economy.geode_carat_flat", "Recover more carats from every cracked geode.", 0.0, V(.5, 1.0, 1.5, 2.0, 2.5, 3.0), StrongroomCosts6, Preview.Carats));
            stones.Add(stone.Build());
        }

        private static void AddStrongroomEconomy(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.strongroom", "Strongroom", "Second-chamber economy", ChamberId.Strongroom, 1, 5, globalIndex, string.Empty, "#ff986b");
            stone.Add(Chain("deep_buyer", "Deep Buyer", "economy.strongroom_value_percent", "Raise Strongroom gem sale values.", 0.0, V(.04, .08, .13, .18, .24), StrongroomCosts5, Preview.Percent));
            stone.Add(Chain("floor_forecast", "Floor Forecast", "progression.forecast_depth_layers", "Forecast deeper layer movement before it is exposed.", 0.0, V(1, 1, 2, 2, 3), StrongroomCosts5, Preview.Tier));
            stone.Add(Chain("audit_lens", "Audit Lens", "progression.audit_radius_percent", "Improve the final-piece cleanup audit pulse.", 0.0, V(.08, .16, .25, .35, .46, .60), StrongroomCosts6, Preview.Percent));
            stone.Add(Chain("vein_reading", "Vein Reading", "direct.rich_bias_percent", "Bias direct extraction toward richer Strongroom seams.", 0.0, V(.04, .08, .13, .18, .24, .31), StrongroomCosts6, Preview.Percent));
            stones.Add(stone.Build());
        }

        private static void AddHoardPointer(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.pointer", "Pointer", "Swarm targeting control", ChamberId.Hoard, 2, 0, globalIndex, "tool.laserpointer", "#ff6666");
            stone.Add(Chain("broad_beam", "Broad Beam", "tool.pointer.command_bandwidth_percent", "Increase command bandwidth for painted swarm targets.", 0.0, V(.08, .16, .25, .35, .46), HoardCosts5, Preview.Percent));
            stone.Add(Chain("sticky_lock", "Sticky Lock", "tool.pointer.lock_seconds", "Maintain target lock for longer after the beam leaves the surface.", 0.0, V(1, 2, 3, 4, 6), HoardCosts5, Preview.Seconds));
            stone.Add(Chain("split_lens", "Split Lens", "tool.pointer.split_zones", "Split the swarm across simultaneous painted zones.", 0.0, V(1, 1, 2, 2, 3), HoardCosts5, Preview.Tier));
            stone.Add(Chain("corridor_prism", "Corridor Prism", "tool.pointer.corridor_mode", "Upgrade point painting into corridor painting.", 0.0, V(1, 2, 3, 4, 5, 6), HoardCosts6, Preview.Tier));
            stones.Add(stone.Build());
        }

        private static void AddHoardSwarm(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.swarm", "Swarm", "Autonomous stripping agents", ChamberId.Hoard, 2, 1, globalIndex, "upgrade.swarm.1", "#f7f2f2");
            stone.Add(Chain("agent_speed", "Agent Speed", "machine.swarm.rate_percent", "Increase per-agent stripping speed.", 0.0, V(.08, .17, .27, .38, .50), HoardCosts5, Preview.Percent));
            stone.Add(Chain("colony_density", "Colony Density", "machine.swarm.count_percent", "Increase the effective number of working agents.", 0.0, V(.06, .13, .20, .28, .37), HoardCosts5, Preview.Percent));
            stone.Add(Chain("terrain_memory", "Terrain Memory", "machine.swarm.navigation_percent", "Improve swarm navigation across holes and steep lodes.", 0.0, V(.08, .16, .25, .35, .46), HoardCosts5, Preview.Percent));
            stone.Add(Chain("colony_surge", "Colony Surge", "machine.swarm.surge_seconds", "Extend the swarm surge after a full batch sale.", 0.0, V(4, 8, 12, 16, 20, 25), HoardCosts6, Preview.Seconds));
            stones.Add(stone.Build());
        }

        private static void AddHoardChutes(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.chutes", "Chutes", "Passive floor drainage", ChamberId.Hoard, 2, 2, globalIndex, "machine.floorchute", "#b7ff84");
            stone.Add(Chain("deep_suction", "Deep Suction", "machine.chute.rate_flat", "Increase each open chute's passive extraction rate.", 25.0, V(28, 33, 40, 50, 60), HoardCosts5, Preview.GemsPerSecond));
            stone.Add(Chain("backflush", "Backflush", "machine.chute.backflush_m", "Loosen buried pieces around active floor grates.", 0.0, V(.5, 1.0, 1.6, 2.2, 3.0), HoardCosts5, Preview.Meters));
            stone.Add(Chain("row_diagnostics", "Row Diagnostics", "machine.chute.row_diagnostics", "Expose per-row flow diagnostics and blockage warnings.", 0.0, V(1, 2, 3, 4, 5), HoardCosts5, Preview.Tier));
            stone.Add(Chain("pressure_wave", "Pressure Wave", "machine.chute.pressure_wave_seconds", "Charge a synchronized all-drain pressure wave.", 0.0, V(4, 8, 12, 16, 20, 25), HoardCosts6, Preview.Seconds));
            stones.Add(stone.Build());
        }

        private static void AddHoardCountingHouse(List<FacetStoneDefinition> stones, int globalIndex)
        {
            var stone = new StoneBuilder("stone.countinghouse", "Counting House", "Bulk sale and final audit", ChamberId.Hoard, 2, 3, globalIndex, string.Empty, "#ffe0a3");
            stone.Add(Chain("red_light_buyer", "Red-Light Buyer", "economy.hoard_value_percent", "Raise Hoard gem sale values.", 0.0, V(.05, .10, .16, .22, .30), HoardCosts5, Preview.Percent));
            stone.Add(Chain("spectrum_lots", "Spectrum Lots", "economy.mixed_lot_bonus_percent", "Pay escalating bonuses for mixed-type lots.", 0.0, V(.03, .06, .10, .14, .19), HoardCosts5, Preview.Percent));
            stone.Add(Chain("rapid_count", "Rapid Count", "fence.speed_percent", "Increase bulk counting speed.", 0.0, V(.08, .16, .25, .35, .46), HoardCosts5, Preview.Percent));
            stone.Add(Chain("last_light_audit", "Last-Light Audit", "progression.audit_radius_percent", "Strengthen the endgame final-piece audit scan.", 0.0, V(.10, .20, .32, .45, .60, .80), HoardCosts6, Preview.Percent));
            stones.Add(stone.Build());
        }

        private static ChainSpec Chain(
            string chainId,
            string displayName,
            string effectKey,
            string description,
            double baseValue,
            double[] values,
            long[] costs,
            Preview preview)
        {
            return new ChainSpec(chainId, displayName, effectKey, description, baseValue, values, costs, preview);
        }

        private static double[] V(params double[] values)
        {
            return values;
        }

        private enum Preview
        {
            Count = 0,
            Percent = 1,
            Meters = 2,
            Degrees = 3,
            Seconds = 4,
            Tier = 5,
            Cadence = 6,
            GemsPerSecond = 7,
            Carats = 8
        }

        private sealed class ChainSpec
        {
            public ChainSpec(
                string chainId,
                string displayName,
                string effectKey,
                string description,
                double baseValue,
                double[] values,
                long[] costs,
                Preview preview)
            {
                ChainId = chainId;
                DisplayName = displayName;
                EffectKey = effectKey;
                Description = description;
                BaseValue = baseValue;
                Values = values;
                Costs = costs;
                PreviewKind = preview;
            }

            public string ChainId { get; }

            public string DisplayName { get; }

            public string EffectKey { get; }

            public string Description { get; }

            public double BaseValue { get; }

            public double[] Values { get; }

            public long[] Costs { get; }

            public Preview PreviewKind { get; }
        }

        private sealed class StoneBuilder
        {
            private readonly string _stoneId;
            private readonly string _displayName;
            private readonly string _subtitle;
            private readonly ChamberId _boardChamber;
            private readonly int _boardPageIndex;
            private readonly int _stoneIndexOnBoard;
            private readonly int _globalStoneIndex;
            private readonly string _systemUnlockKey;
            private readonly string _accentColorHex;
            private readonly List<ChainSpec> _chains = new List<ChainSpec>(4);

            public StoneBuilder(
                string stoneId,
                string displayName,
                string subtitle,
                ChamberId boardChamber,
                int boardPageIndex,
                int stoneIndexOnBoard,
                int globalStoneIndex,
                string systemUnlockKey,
                string accentColorHex)
            {
                _stoneId = stoneId;
                _displayName = displayName;
                _subtitle = subtitle;
                _boardChamber = boardChamber;
                _boardPageIndex = boardPageIndex;
                _stoneIndexOnBoard = stoneIndexOnBoard;
                _globalStoneIndex = globalStoneIndex;
                _systemUnlockKey = NormalizeKey(systemUnlockKey);
                _accentColorHex = accentColorHex;
            }

            public void Add(ChainSpec chain)
            {
                _chains.Add(chain);
            }

            public FacetStoneDefinition Build()
            {
                var facets = new List<FacetDefinition>();
                for (int chainIndex = 0; chainIndex < _chains.Count; chainIndex++)
                {
                    ChainSpec chain = _chains[chainIndex];
                    if (chain.Values.Length != chain.Costs.Length)
                    {
                        throw new InvalidOperationException($"Facet chain '{_stoneId}.{chain.ChainId}' has mismatched value/cost lengths.");
                    }

                    string prerequisiteFacetId = string.Empty;
                    double previousValue = chain.BaseValue;
                    for (int step = 0; step < chain.Values.Length; step++)
                    {
                        string facetId = "facet." + _stoneId.Substring("stone.".Length) + "." + chain.ChainId + "." + (step + 1).ToString("D2", CultureInfo.InvariantCulture);
                        double targetValue = chain.Values[step];
                        ProgressionEffectOperation operation = ProgressionEffectCatalog.GetOperation(chain.EffectKey);
                        double contribution = operation == ProgressionEffectOperation.Add
                            ? targetValue - previousValue
                            : targetValue;

                        string roman = Roman(step + 1);
                        string displayName = chain.DisplayName + " " + roman;
                        string previewBefore = FormatPreview(previousValue, chain.PreviewKind);
                        string previewAfter = FormatPreview(targetValue, chain.PreviewKind);
                        bool isCapstone = chainIndex == _chains.Count - 1 && step == chain.Values.Length - 1;
                        string requiredUnlock = _systemUnlockKey;
                        string description = chain.Description + " This is cut " + (step + 1).ToString(CultureInfo.InvariantCulture) + " in the " + chain.DisplayName + " chain.";
                        facets.Add(new FacetDefinition(
                            facetId,
                            _stoneId,
                            facets.Count,
                            chainIndex,
                            step,
                            displayName,
                            description,
                            chain.Costs[step],
                            new ProgressionEffect(chain.EffectKey, contribution),
                            previewBefore,
                            previewAfter,
                            requiredUnlock,
                            prerequisiteFacetId,
                            isCapstone));

                        prerequisiteFacetId = facetId;
                        previousValue = targetValue;
                    }
                }

                return new FacetStoneDefinition(
                    _stoneId,
                    _displayName,
                    _subtitle,
                    _boardChamber,
                    _boardPageIndex,
                    _stoneIndexOnBoard,
                    _globalStoneIndex,
                    _systemUnlockKey,
                    _accentColorHex,
                    facets.ToArray());
            }
        }

        private static string NormalizeKey(string key)
        {
            return string.IsNullOrWhiteSpace(key) ? string.Empty : key.Trim().ToLowerInvariant();
        }

        private static string FormatPreview(double value, Preview preview)
        {
            CultureInfo culture = CultureInfo.InvariantCulture;
            switch (preview)
            {
                case Preview.Count:
                    return Math.Round(value).ToString("0", culture) + " gems";
                case Preview.Percent:
                    return (value * 100.0).ToString("0.#", culture) + "%";
                case Preview.Meters:
                    return value.ToString("0.#", culture) + " m";
                case Preview.Degrees:
                    return value.ToString("0.#", culture) + "°";
                case Preview.Seconds:
                    return value.ToString("0.#", culture) + " s";
                case Preview.Tier:
                    return value <= 0.0 ? "offline" : "tier " + Math.Round(value).ToString("0", culture);
                case Preview.Cadence:
                    return value <= 0.0 ? "disabled" : "every " + Math.Round(value).ToString("0", culture);
                case Preview.GemsPerSecond:
                    return value.ToString("0.#", culture) + " gems/s";
                case Preview.Carats:
                    return value.ToString("0.#", culture) + " ct";
                default:
                    return value.ToString("0.###", culture);
            }
        }

        private static string Roman(int value)
        {
            switch (value)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                case 6: return "VI";
                default: return value.ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}
