#nullable enable

using System;

namespace StealEveryGem.UI
{
    public readonly struct UiToastRequest
    {
        public UiToastRequest(
            string dedupeKey,
            UiToastKind kind,
            UiToastPlacement placement,
            string title,
            string body,
            float durationSeconds,
            bool critical)
        {
            DedupeKey = dedupeKey ?? string.Empty;
            Kind = kind;
            Placement = placement;
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
            DurationSeconds = durationSeconds <= 0.0f ? 4.5f : durationSeconds;
            Critical = critical;
        }

        public string DedupeKey { get; }

        public UiToastKind Kind { get; }

        public UiToastPlacement Placement { get; }

        public string Title { get; }

        public string Body { get; }

        public float DurationSeconds { get; }

        public bool Critical { get; }
    }

    public readonly struct UiToastViewModel
    {
        public UiToastViewModel(int instanceId, UiToastKind kind, UiToastPlacement placement, string title, string body, float remainingSeconds, float durationSeconds)
        {
            InstanceId = instanceId;
            Kind = kind;
            Placement = placement;
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
            RemainingSeconds = Math.Max(0.0f, remainingSeconds);
            DurationSeconds = Math.Max(0.01f, durationSeconds);
        }

        public int InstanceId { get; }

        public UiToastKind Kind { get; }

        public UiToastPlacement Placement { get; }

        public string Title { get; }

        public string Body { get; }

        public float RemainingSeconds { get; }

        public float DurationSeconds { get; }

        public float NormalizedRemaining => RemainingSeconds / DurationSeconds;
    }

    public readonly struct ToastNotificationSnapshot
    {
        public ToastNotificationSnapshot(UiToastViewModel[] bottomRightToasts, UiToastViewModel[] topCenterToasts, int queuedCount, int stateVersion)
        {
            BottomRightToasts = bottomRightToasts ?? Array.Empty<UiToastViewModel>();
            TopCenterToasts = topCenterToasts ?? Array.Empty<UiToastViewModel>();
            QueuedCount = Math.Max(0, queuedCount);
            StateVersion = stateVersion;
        }

        public UiToastViewModel[] BottomRightToasts { get; }

        public UiToastViewModel[] TopCenterToasts { get; }

        public int QueuedCount { get; }

        public int StateVersion { get; }

        public static ToastNotificationSnapshot Empty => new ToastNotificationSnapshot(
            Array.Empty<UiToastViewModel>(),
            Array.Empty<UiToastViewModel>(),
            0,
            0);
    }
}
