#nullable enable

using System;

namespace StealEveryGem.UI
{
    public readonly struct InteractionPromptSnapshot : IEquatable<InteractionPromptSnapshot>
    {
        public InteractionPromptSnapshot(
            bool visible,
            string inputLabel,
            string actionLabel,
            string reasonLabel,
            float holdProgress,
            bool isHoldInteraction,
            bool canInteract,
            bool isUrgent,
            string targetId,
            int stateVersion,
            PromptInputKind inputKind = PromptInputKind.None)
        {
            Visible = visible;
            InputLabel = inputLabel ?? string.Empty;
            ActionLabel = actionLabel ?? string.Empty;
            ReasonLabel = reasonLabel ?? string.Empty;
            HoldProgress = holdProgress;
            IsHoldInteraction = isHoldInteraction;
            CanInteract = canInteract;
            IsUrgent = isUrgent;
            TargetId = targetId ?? string.Empty;
            StateVersion = stateVersion;
            InputKind = inputKind;
        }

        public bool Visible { get; }

        public string InputLabel { get; }

        public string ActionLabel { get; }

        public string ReasonLabel { get; }

        public float HoldProgress { get; }

        public bool IsHoldInteraction { get; }

        public bool CanInteract { get; }

        public bool IsUrgent { get; }

        public string TargetId { get; }

        public int StateVersion { get; }

        public PromptInputKind InputKind { get; }

        public static InteractionPromptSnapshot Hidden => new InteractionPromptSnapshot(
            false,
            string.Empty,
            string.Empty,
            string.Empty,
            0.0f,
            false,
            false,
            false,
            string.Empty,
            0);

        public bool Equals(InteractionPromptSnapshot other)
        {
            return Visible == other.Visible &&
                   string.Equals(InputLabel, other.InputLabel, StringComparison.Ordinal) &&
                   string.Equals(ActionLabel, other.ActionLabel, StringComparison.Ordinal) &&
                   string.Equals(ReasonLabel, other.ReasonLabel, StringComparison.Ordinal) &&
                   HoldProgress.Equals(other.HoldProgress) &&
                   IsHoldInteraction == other.IsHoldInteraction &&
                   CanInteract == other.CanInteract &&
                   IsUrgent == other.IsUrgent &&
                   string.Equals(TargetId, other.TargetId, StringComparison.Ordinal) &&
                   InputKind == other.InputKind;
        }

        public override bool Equals(object? obj)
        {
            return obj is InteractionPromptSnapshot other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Visible.GetHashCode();
                hash = (hash * 397) ^ (InputLabel != null ? InputLabel.GetHashCode() : 0);
                hash = (hash * 397) ^ (ActionLabel != null ? ActionLabel.GetHashCode() : 0);
                hash = (hash * 397) ^ (ReasonLabel != null ? ReasonLabel.GetHashCode() : 0);
                hash = (hash * 397) ^ HoldProgress.GetHashCode();
                hash = (hash * 397) ^ IsHoldInteraction.GetHashCode();
                hash = (hash * 397) ^ CanInteract.GetHashCode();
                hash = (hash * 397) ^ IsUrgent.GetHashCode();
                hash = (hash * 397) ^ (TargetId != null ? TargetId.GetHashCode() : 0);
                hash = (hash * 397) ^ InputKind.GetHashCode();
                return hash;
            }
        }

        public InteractionPromptSnapshot WithVersion(int version)
        {
            return new InteractionPromptSnapshot(
                Visible,
                InputLabel,
                ActionLabel,
                ReasonLabel,
                HoldProgress,
                IsHoldInteraction,
                CanInteract,
                IsUrgent,
                TargetId,
                version,
                InputKind);
        }
    }
}
