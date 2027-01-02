#nullable enable

namespace StealEveryGem.Progression.Content
{
    /// <summary>
    /// Original objective-feed chain. The feed teaches the full loop first, then keeps optional collection,
    /// automation, and mastery goals visible without copying reference wording.
    /// </summary>
    public static class ProgressionObjectiveContent
    {
        public static ObjectiveDefinition[] CreateDefault()
        {
            return new[]
            {
                O("objective.first_handful", 10, "First Handful", "Take your first gems from the Vault floor.", "vault.pit",
                    ObjectiveMeasureKind.ExcavationCount, string.Empty, 1),
                O("objective.fill_bag", 20, "A Heavy Pocket", "Fill your bag completely.", "vault.pit",
                    ObjectiveMeasureKind.BagFilledCount, string.Empty, 1, "objective.first_handful"),
                O("objective.first_fence", 30, "Turn Sparkle Into Cash", "Fence a bag of gems at any working fence.", "vault.fence",
                    ObjectiveMeasureKind.SaleCount, string.Empty, 1, "objective.fill_bag"),
                O("objective.buy_bigger_bag", 40, "Room for More", "Buy any bag-capacity upgrade at the black market.", "vault.blackmarket",
                    ObjectiveMeasureKind.PurchaseUnlock, "bag.capacity", 1, "objective.first_fence"),
                O("objective.open_cutting_board", 50, "Read the Lightboard", "Open the FACETS board once.", "vault.facets",
                    ObjectiveMeasureKind.FacetBoardOpenedCount, string.Empty, 1, "objective.first_fence"),
                O("objective.cut_first_facet", 60, "Make the First Cut", "Spend carats to cut any facet.", "vault.facets",
                    ObjectiveMeasureKind.FacetCutCount, string.Empty, 1, "objective.open_cutting_board"),
                O("objective.buy_bucket", 70, "A Proper Scoop", "Buy the bucket at the black market.", "vault.blackmarket",
                    ObjectiveMeasureKind.PurchaseUnlock, "tool.bucket", 1, "objective.first_fence"),
                O("objective.use_bucket", 80, "Test the Scoop", "Collect 100 gems while using the bucket.", "vault.pit",
                    ObjectiveMeasureKind.ExcavationCount, "tool.bucket", 100, "objective.buy_bucket"),
                O("objective.reach_emerald", 90, "Green Below Blue", "Dig deep enough to expose the emerald layer.", "vault.pit",
                    ObjectiveMeasureKind.LayerReached, "vault.1", 1, "objective.first_handful"),
                O("objective.reach_diamond", 100, "Light at the Bottom", "Expose the diamond layer at the bottom of the Vault.", "vault.pit",
                    ObjectiveMeasureKind.LayerReached, "vault.4", 1, "objective.reach_emerald"),
                O("objective.rare_glint", 110, "Follow the Odd Glint", "Recover one rare gem and slot it into the case.", "vault.rarecase",
                    ObjectiveMeasureKind.RareGemCount, string.Empty, 1, "objective.reach_emerald"),
                O("objective.empty_vault", 120, "One Million Down", "Fence the final Vault gem so the floor hatch opens.", "vault.hatch",
                    ObjectiveMeasureKind.ChamberCompleted, "vault", 1, "objective.first_fence"),
                O("objective.descend_strongroom", 130, "Take the Rope Down", "Drop through the opened hatch into the Strongroom.", "strongroom.entry",
                    ObjectiveMeasureKind.ChamberDescended, "strongroom", 1, "objective.empty_vault"),
                O("objective.buy_vacuum", 140, "Harness the Gale", "Buy the gem vac.", "vault.blackmarket",
                    ObjectiveMeasureKind.PurchaseUnlock, "tool.gemvac", 1, "objective.buy_bucket"),
                O("objective.use_tube_port", 150, "Send It Through the Tube", "Use a tube port to process a batch of gems.", "strongroom.tubeport",
                    ObjectiveMeasureKind.MachineProcessedCount, "tubeport", 1, "objective.descend_strongroom"),
                O("objective.hang_first_bell", 160, "Ring the First Bell", "Commission one intake bell from the bell board.", "strongroom.bells",
                    ObjectiveMeasureKind.MachineOperationalCount, "intakebell", 1, "objective.descend_strongroom"),
                O("objective.crack_first_geode", 170, "Crack the Shell", "Expose and crack one Strongroom geode.", "strongroom.pit",
                    ObjectiveMeasureKind.GeodeCrackedCount, string.Empty, 1, "objective.descend_strongroom"),
                O("objective.cut_strongroom_facet", 180, "Use the Second Page", "Cut any facet on the Strongroom FACETS page.", "strongroom.facets",
                    ObjectiveMeasureKind.FacetCutCount, "strongroom", 1, "objective.crack_first_geode"),
                O("objective.crack_ten_geodes", 190, "Shell Collector", "Crack ten geodes.", "strongroom.pit",
                    ObjectiveMeasureKind.GeodeCrackedCount, string.Empty, 10, "objective.crack_first_geode"),
                O("objective.empty_strongroom", 200, "Ten Million Down", "Fence the final Strongroom gem.", "strongroom.hatch",
                    ObjectiveMeasureKind.ChamberCompleted, "strongroom", 1, "objective.descend_strongroom"),
                O("objective.descend_hoard", 210, "The Final Rope", "Drop into the Hoard.", "hoard.entry",
                    ObjectiveMeasureKind.ChamberDescended, "hoard", 1, "objective.empty_strongroom"),
                O("objective.buy_net_launcher", 220, "Cast Wider", "Buy the net launcher.", "strongroom.blackmarket",
                    ObjectiveMeasureKind.PurchaseUnlock, "tool.netlauncher", 1, "objective.descend_strongroom"),
                O("objective.buy_tube_lance", 230, "Plug Into the Vault", "Buy the tube lance.", "strongroom.blackmarket",
                    ObjectiveMeasureKind.PurchaseUnlock, "tool.tubelance", 1, "objective.buy_net_launcher"),
                O("objective.buy_pointer", 240, "Paint the Target", "Buy the laser pointer and command the swarm.", "hoard.blackmarket",
                    ObjectiveMeasureKind.PurchaseUnlock, "tool.laserpointer", 1, "objective.buy_tube_lance", "objective.descend_hoard"),
                O("objective.open_first_chute_row", 250, "Open the Floor", "Open one row of floor chutes.", "hoard.sluice",
                    ObjectiveMeasureKind.MachineRowOpenedCount, string.Empty, 1, "objective.descend_hoard"),
                O("objective.open_all_chute_rows", 260, "Every Grate Singing", "Open all eight floor-chute rows.", "hoard.sluice",
                    ObjectiveMeasureKind.MachineRowOpenedCount, string.Empty, 8, "objective.open_first_chute_row"),
                O("objective.restore_logistics", 270, "Bring the Pit Back Online", "Repair all four floor fences and the cargo lift.", "vault.lift",
                    ObjectiveMeasureKind.RepairCompletedCount, string.Empty, 5, "objective.first_fence"),
                O("objective.empty_hoard", 280, "Nothing Left Glittering", "Fence the final Hoard gem and finish the heist.", "hoard.finish",
                    ObjectiveMeasureKind.ChamberCompleted, "hoard", 1, "objective.descend_hoard"),
                O("objective.complete_vault_board", 290, "Ten Stones, No Rough Edges", "Cut every facet on the ten Vault stones. Carats earned deeper underground still count.", "vault.facets",
                    ObjectiveMeasureKind.FacetCutCount, "vault", 200, "objective.cut_first_facet"),
                O("objective.collect_all_rares", 300, "The Complete Case", "Recover all nine rare gems.", "vault.rarecase",
                    ObjectiveMeasureKind.RareGemCount, string.Empty, 9, "objective.rare_glint"),
                O("objective.crack_hundred_geodes", 310, "A Century of Shells", "Crack one hundred geodes across the campaign.", "strongroom.pit",
                    ObjectiveMeasureKind.GeodeCrackedCount, string.Empty, 100, "objective.crack_ten_geodes")
            };
        }

        private static ObjectiveDefinition O(
            string id,
            int sortOrder,
            string title,
            string description,
            string waypoint,
            ObjectiveMeasureKind measureKind,
            string measureKey,
            long target,
            params string[] prerequisites)
        {
            return new ObjectiveDefinition(id, sortOrder, title, description, waypoint, measureKind, measureKey, target, prerequisites, true);
        }
    }
}
