#nullable enable

using System.Collections.Generic;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Original objective copy for known onboarding/mechanic identifiers. Unknown identifiers fall back to a readable
    /// humanized label so progression lanes can iterate on ids without leaving the HUD blank.
    /// </summary>
    public sealed class DefaultObjectivePresentationProvider : IObjectivePresentationProvider
    {
        private static readonly Dictionary<string, ObjectivePresentation> Presentations = CreateTable();

        public bool TryGetPresentation(string objectiveId, out ObjectivePresentation presentation)
        {
            return Presentations.TryGetValue(UiTextUtility.NormalizeKey(objectiveId), out presentation);
        }

        public ObjectivePresentation GetOrFallback(string objectiveId)
        {
            ObjectivePresentation presentation;
            if (TryGetPresentation(objectiveId, out presentation))
            {
                return presentation;
            }

            return new ObjectivePresentation(UiTextUtility.HumanizeIdentifier(objectiveId, "Objective"), string.Empty, false);
        }

        private static Dictionary<string, ObjectivePresentation> CreateTable()
        {
            var table = new Dictionary<string, ObjectivePresentation>();
            Add(table, "grab_gems", "Collect gems from the pit", "pit", true);
            Add(table, "collect_gems", "Collect gems from the pit", "pit", true);
            Add(table, "fill_bag", "Fill your carry bag", "pit", true);
            Add(table, "fence_gems", "Cash in your bag at the fence", "fence", true);
            Add(table, "sell_bag", "Cash in your bag at the fence", "fence", true);
            Add(table, "earn_first_carat", "Recover your first carat", "pit", true);
            Add(table, "open_facets", "Open the FACETS light board", "facets", true);
            Add(table, "cut_facet", "Cut one facet at the light board", "facets", true);
            Add(table, "buy_bucket", "Purchase the bucket at the black market", "blackmarket", true);
            Add(table, "hang_intake_bell", "Hang one intake bell at the bell board", "intakebells", false);
            Add(table, "point_swarm", "Mark a gem lode for the swarm", "pit", false);
            Add(table, "drop_beacon", "Place a swarm beacon with secondary input", "pit", false);
            Add(table, "open_chute_row", "Open one chute row at the sluice board", "sluiceboard", false);
            Add(table, "crack_geode", "Crack open a geode", "strongroom", false);
            Add(table, "repair_lift", "Repair the cargo lift", "cargolift", false);
            return table;
        }

        private static void Add(Dictionary<string, ObjectivePresentation> table, string id, string title, string waypointId, bool tutorial)
        {
            table[UiTextUtility.NormalizeKey(id)] = new ObjectivePresentation(title, waypointId, tutorial);
        }
    }
}
