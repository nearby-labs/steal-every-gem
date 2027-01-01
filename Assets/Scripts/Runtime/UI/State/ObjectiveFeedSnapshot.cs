#nullable enable

using System;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.UI
{
    public readonly struct ObjectiveFeedRow
    {
        public ObjectiveFeedRow(
            string objectiveId,
            string title,
            ObjectiveStatus status,
            long progress,
            long targetProgress,
            string waypointId,
            bool isCompleting,
            string description = "")
        {
            ObjectiveId = objectiveId ?? string.Empty;
            Title = title ?? string.Empty;
            Status = status;
            Progress = progress;
            TargetProgress = targetProgress;
            WaypointId = waypointId ?? string.Empty;
            IsCompleting = isCompleting;
            Description = description ?? string.Empty;
        }

        public string ObjectiveId { get; }

        public string Title { get; }

        public ObjectiveStatus Status { get; }

        public long Progress { get; }

        public long TargetProgress { get; }

        public string WaypointId { get; }

        public bool IsCompleting { get; }

        public string Description { get; }

        public bool IsCompleted => Status == ObjectiveStatus.Completed;

        public bool IsAvailable => Status == ObjectiveStatus.Active || Status == ObjectiveStatus.Available;

        public string ProgressText => UiTextUtility.ProgressSuffix(Progress, TargetProgress);
    }

    public readonly struct ObjectiveFeedSnapshot
    {
        public ObjectiveFeedSnapshot(ObjectiveFeedRow[] rows, int overflowCount, int stateVersion)
        {
            Rows = rows ?? Array.Empty<ObjectiveFeedRow>();
            OverflowCount = Math.Max(0, overflowCount);
            StateVersion = stateVersion;
        }

        public ObjectiveFeedRow[] Rows { get; }

        public int OverflowCount { get; }

        public int StateVersion { get; }

        public static ObjectiveFeedSnapshot Empty => new ObjectiveFeedSnapshot(Array.Empty<ObjectiveFeedRow>(), 0, 0);
    }
}
