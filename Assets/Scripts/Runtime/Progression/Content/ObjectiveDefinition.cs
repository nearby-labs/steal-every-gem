#nullable enable

using StealEveryGem.Data;

namespace StealEveryGem.Progression.Content
{
    public enum ObjectiveMeasureKind
    {
        None = 0,
        ExcavationCount = 1,
        BagFilledCount = 2,
        SaleCount = 3,
        PurchaseUnlock = 4,
        FacetBoardOpenedCount = 5,
        FacetCutCount = 6,
        LayerReached = 7,
        RareGemCount = 8,
        ChamberCompleted = 9,
        ChamberDescended = 10,
        MachineOperationalCount = 11,
        MachineRowOpenedCount = 12,
        GeodeCrackedCount = 13,
        SystemUnlocked = 14,
        RepairCompletedCount = 15,
        CrewSaleCount = 16,
        MachineProcessedCount = 17
    }

    /// <summary>
    /// Immutable user-facing objective content. Progress evaluation is deterministic and event-driven.
    /// </summary>
    public sealed class ObjectiveDefinition
    {
        public ObjectiveDefinition(
            string objectiveId,
            int sortOrder,
            string title,
            string description,
            string waypointKey,
            ObjectiveMeasureKind measureKind,
            string measureKey,
            long targetProgress,
            string[] prerequisiteObjectiveIds,
            bool activateWhenAvailable)
        {
            ObjectiveId = objectiveId ?? string.Empty;
            SortOrder = sortOrder;
            Title = title ?? string.Empty;
            Description = description ?? string.Empty;
            WaypointKey = waypointKey ?? string.Empty;
            MeasureKind = measureKind;
            MeasureKey = measureKey ?? string.Empty;
            TargetProgress = targetProgress;
            PrerequisiteObjectiveIds = prerequisiteObjectiveIds != null
                ? (string[])prerequisiteObjectiveIds.Clone()
                : new string[0];
            ActivateWhenAvailable = activateWhenAvailable;
        }

        public string ObjectiveId { get; }

        public int SortOrder { get; }

        public string Title { get; }

        public string Description { get; }

        public string WaypointKey { get; }

        public ObjectiveMeasureKind MeasureKind { get; }

        public string MeasureKey { get; }

        public long TargetProgress { get; }

        public string[] PrerequisiteObjectiveIds { get; }

        public bool ActivateWhenAvailable { get; }
    }
}
