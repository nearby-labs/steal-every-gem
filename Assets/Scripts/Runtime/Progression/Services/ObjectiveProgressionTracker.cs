#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;
using StealEveryGem.Progression.Save;

namespace StealEveryGem.Progression.Services
{
    public readonly struct ObjectiveProgressDelta
    {
        public ObjectiveProgressDelta(ObjectiveSnapshot snapshot, ObjectiveStatus previousStatus, long delta)
        {
            Snapshot = snapshot;
            PreviousStatus = previousStatus;
            Delta = delta;
        }

        public ObjectiveSnapshot Snapshot { get; }
        public ObjectiveStatus PreviousStatus { get; }
        public long Delta { get; }
        public bool StatusChanged => Snapshot != null && Snapshot.Status != PreviousStatus;
    }

    /// <summary>
    /// Deterministic objective-feed state machine. Hidden objectives do not accrue progress; available and active
    /// objectives do, so early player actions are not lost while prerequisite chains still control visibility.
    /// </summary>
    public sealed class ObjectiveProgressionTracker
    {
        private sealed class State
        {
            public ObjectiveDefinition Definition = null!;
            public ObjectiveStatus Status;
            public long Progress;
            public bool Pinned;
        }

        private readonly List<ObjectiveDefinition> _definitions;
        private readonly Dictionary<string, State> _states = new Dictionary<string, State>(StringComparer.Ordinal);
        private readonly List<State> _orderedStates = new List<State>();
        private readonly List<ObjectiveFeedEntry> _feedEntries = new List<ObjectiveFeedEntry>();
        private readonly List<ObjectiveFeedEntry> _activeEntries = new List<ObjectiveFeedEntry>();

        public ObjectiveProgressionTracker(IReadOnlyList<ObjectiveDefinition> definitions, int activeObjectiveLimit = 5)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            if (activeObjectiveLimit < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(activeObjectiveLimit));
            }

            ActiveObjectiveLimit = activeObjectiveLimit;
            _definitions = new List<ObjectiveDefinition>(definitions);
            _definitions.Sort((a, b) =>
            {
                int sort = a.SortOrder.CompareTo(b.SortOrder);
                return sort != 0 ? sort : string.CompareOrdinal(a.ObjectiveId, b.ObjectiveId);
            });

            for (int i = 0; i < _definitions.Count; i++)
            {
                ObjectiveDefinition definition = _definitions[i];
                if (_states.ContainsKey(definition.ObjectiveId))
                {
                    throw new InvalidOperationException("Duplicate objective id '" + definition.ObjectiveId + "'.");
                }

                var state = new State
                {
                    Definition = definition,
                    Status = ObjectiveStatus.Hidden,
                    Progress = 0L,
                    Pinned = false
                };
                _states.Add(definition.ObjectiveId, state);
                _orderedStates.Add(state);
            }

            var ignored = new List<ObjectiveProgressDelta>();
            Reset(ignored);
        }

        public int ActiveObjectiveLimit { get; }

        public void Reset(List<ObjectiveProgressDelta> deltas)
        {
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                State state = _orderedStates[i];
                state.Status = ObjectiveStatus.Hidden;
                state.Progress = 0L;
                state.Pinned = false;
            }

            RefreshAvailabilityAndActivation(deltas);
        }

        public bool TryGetSnapshot(string objectiveId, out ObjectiveSnapshot snapshot)
        {
            if (objectiveId != null && _states.TryGetValue(objectiveId, out State? state))
            {
                snapshot = CopySnapshot(state);
                return true;
            }

            snapshot = null!;
            return false;
        }

        public ObjectiveSnapshot[] CaptureSnapshots()
        {
            var result = new ObjectiveSnapshot[_orderedStates.Count];
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                result[i] = CopySnapshot(_orderedStates[i]);
            }

            return result;
        }

        public ObjectiveProgressionSaveState[] CaptureSaveStates()
        {
            var result = new ObjectiveProgressionSaveState[_orderedStates.Count];
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                State state = _orderedStates[i];
                result[i] = new ObjectiveProgressionSaveState
                {
                    ObjectiveId = state.Definition.ObjectiveId,
                    Status = state.Status,
                    Progress = state.Progress,
                    Pinned = state.Pinned
                };
            }

            return result;
        }

        public void RestoreSaveStates(ObjectiveProgressionSaveState[]? saved, List<ObjectiveProgressDelta> deltas)
        {
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                State state = _orderedStates[i];
                state.Status = ObjectiveStatus.Hidden;
                state.Progress = 0L;
                state.Pinned = false;
            }

            if (saved != null)
            {
                for (int i = 0; i < saved.Length; i++)
                {
                    ObjectiveProgressionSaveState restore = saved[i];
                    if (restore == null || !_states.TryGetValue(restore.ObjectiveId, out State? state))
                    {
                        continue;
                    }

                    state.Status = restore.Status;
                    state.Progress = Math.Max(0L, Math.Min(restore.Progress, state.Definition.TargetProgress));
                    if (state.Status == ObjectiveStatus.Completed)
                    {
                        state.Progress = state.Definition.TargetProgress;
                    }

                    state.Pinned = restore.Pinned;
                }
            }

            // Preserve completed progress exactly, but re-evaluate visibility/activation so older saves cannot leave
            // a prerequisite chain permanently hidden after migration.
            RefreshAvailabilityAndActivation(deltas);
        }

        public int ApplyProgress(
            ObjectiveMeasureKind measureKind,
            string measureKey,
            long value,
            bool valueIsTotal,
            List<ObjectiveProgressDelta> deltas)
        {
            if (deltas == null)
            {
                throw new ArgumentNullException(nameof(deltas));
            }

            int changed = 0;
            string normalizedKey = NormalizeMeasureKey(measureKey);
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                State state = _orderedStates[i];
                ObjectiveDefinition definition = state.Definition;
                if (definition.MeasureKind != measureKind)
                {
                    continue;
                }

                if (definition.MeasureKey.Length > 0 && NormalizeMeasureKey(definition.MeasureKey) != normalizedKey)
                {
                    continue;
                }

                if (state.Status == ObjectiveStatus.Hidden || state.Status == ObjectiveStatus.Completed)
                {
                    continue;
                }

                long previousProgress = state.Progress;
                long nextProgress = valueIsTotal ? Math.Max(state.Progress, value) : checked(state.Progress + value);
                nextProgress = Math.Max(0L, Math.Min(nextProgress, definition.TargetProgress));
                long delta = nextProgress - previousProgress;
                ObjectiveStatus previousStatus = state.Status;
                bool statusChanged = false;
                if (delta != 0)
                {
                    state.Progress = nextProgress;
                }

                if (state.Progress >= definition.TargetProgress && state.Status != ObjectiveStatus.Completed)
                {
                    state.Status = ObjectiveStatus.Completed;
                    state.Progress = definition.TargetProgress;
                    statusChanged = true;
                }

                if (delta != 0 || statusChanged)
                {
                    deltas.Add(new ObjectiveProgressDelta(CopySnapshot(state), previousStatus, delta));
                    changed++;
                }
            }

            if (changed > 0)
            {
                RefreshAvailabilityAndActivation(deltas);
            }

            return changed;
        }

        public bool SetPinned(string objectiveId, bool pinned, List<ObjectiveProgressDelta> deltas)
        {
            if (objectiveId == null || !_states.TryGetValue(objectiveId, out State? state) || state.Status == ObjectiveStatus.Hidden)
            {
                return false;
            }

            if (state.Pinned == pinned)
            {
                return true;
            }

            state.Pinned = pinned;
            RefreshAvailabilityAndActivation(deltas);
            return true;
        }

        public IReadOnlyList<ObjectiveFeedEntry> GetFeedEntries()
        {
            _feedEntries.Clear();
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                State state = _orderedStates[i];
                if (state.Status == ObjectiveStatus.Hidden)
                {
                    continue;
                }

                _feedEntries.Add(CreateEntry(state));
            }

            return _feedEntries;
        }

        public IReadOnlyList<ObjectiveFeedEntry> GetActiveFeedEntries()
        {
            _activeEntries.Clear();
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                State state = _orderedStates[i];
                if (state.Status != ObjectiveStatus.Active)
                {
                    continue;
                }

                _activeEntries.Add(CreateEntry(state));
            }

            return _activeEntries;
        }

        public bool TryGetFeedEntry(string objectiveId, out ObjectiveFeedEntry entry)
        {
            if (objectiveId != null && _states.TryGetValue(objectiveId, out State? state) && state.Status != ObjectiveStatus.Hidden)
            {
                entry = CreateEntry(state);
                return true;
            }

            entry = null!;
            return false;
        }

        public int CountActive()
        {
            int count = 0;
            for (int i = 0; i < _orderedStates.Count; i++)
            {
                if (_orderedStates[i].Status == ObjectiveStatus.Active)
                {
                    count++;
                }
            }

            return count;
        }

        public static string NormalizeMeasureKey(string? key)
        {
            return string.IsNullOrWhiteSpace(key) ? string.Empty : key.Trim().ToLowerInvariant();
        }

        private void RefreshAvailabilityAndActivation(List<ObjectiveProgressDelta> deltas)
        {
            bool changed;
            int guard = 0;
            do
            {
                changed = false;
                guard++;
                if (guard > _orderedStates.Count + 4)
                {
                    throw new InvalidOperationException("Objective prerequisite graph did not settle.");
                }

                for (int i = 0; i < _orderedStates.Count; i++)
                {
                    State state = _orderedStates[i];
                    if (state.Status == ObjectiveStatus.Completed)
                    {
                        continue;
                    }

                    bool prerequisitesComplete = ArePrerequisitesComplete(state.Definition);
                    if (!prerequisitesComplete)
                    {
                        if (state.Status != ObjectiveStatus.Hidden)
                        {
                            ObjectiveStatus previous = state.Status;
                            state.Status = ObjectiveStatus.Hidden;
                            deltas.Add(new ObjectiveProgressDelta(CopySnapshot(state), previous, 0L));
                            changed = true;
                        }

                        continue;
                    }

                    if (state.Status == ObjectiveStatus.Hidden)
                    {
                        ObjectiveStatus previous = state.Status;
                        state.Status = ObjectiveStatus.Available;
                        deltas.Add(new ObjectiveProgressDelta(CopySnapshot(state), previous, 0L));
                        changed = true;
                    }
                }

                for (int i = 0; i < _orderedStates.Count; i++)
                {
                    State state = _orderedStates[i];
                    if (state.Status != ObjectiveStatus.Available)
                    {
                        continue;
                    }

                    bool canActivate = state.Pinned || (state.Definition.ActivateWhenAvailable && CountActive() < ActiveObjectiveLimit);
                    if (!canActivate)
                    {
                        continue;
                    }

                    ObjectiveStatus previous = state.Status;
                    state.Status = ObjectiveStatus.Active;
                    deltas.Add(new ObjectiveProgressDelta(CopySnapshot(state), previous, 0L));
                    changed = true;
                }

                // If pins are removed while the feed is full, demote the newest unpinned active objectives first.
                for (int i = _orderedStates.Count - 1; i >= 0 && CountActive() > ActiveObjectiveLimit; i--)
                {
                    State state = _orderedStates[i];
                    if (state.Status != ObjectiveStatus.Active || state.Pinned)
                    {
                        continue;
                    }

                    ObjectiveStatus previous = state.Status;
                    state.Status = ObjectiveStatus.Available;
                    deltas.Add(new ObjectiveProgressDelta(CopySnapshot(state), previous, 0L));
                    changed = true;
                }
            }
            while (changed);
        }

        private bool ArePrerequisitesComplete(ObjectiveDefinition definition)
        {
            string[] prerequisites = definition.PrerequisiteObjectiveIds;
            for (int i = 0; i < prerequisites.Length; i++)
            {
                if (!_states.TryGetValue(prerequisites[i], out State? prerequisite) || prerequisite.Status != ObjectiveStatus.Completed)
                {
                    return false;
                }
            }

            return true;
        }

        private ObjectiveSnapshot CopySnapshot(State state)
        {
            return new ObjectiveSnapshot
            {
                ObjectiveId = state.Definition.ObjectiveId,
                Status = state.Status,
                Progress = state.Progress,
                TargetProgress = state.Definition.TargetProgress
            };
        }

        private ObjectiveFeedEntry CreateEntry(State state)
        {
            return new ObjectiveFeedEntry(state.Definition, CopySnapshot(state), state.Pinned);
        }
    }
}
