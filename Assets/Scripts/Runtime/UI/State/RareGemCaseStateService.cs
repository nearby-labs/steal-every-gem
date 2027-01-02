#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;

namespace StealEveryGem.UI
{
    /// <summary>
    /// 3×3 rare-gem case presentation state. It preserves progression ownership while making every collected buff
    /// permanently inspectable and every empty slot readable as a collection goal.
    /// </summary>
    public sealed class RareGemCaseStateService : IInitializableService, IStartableService, ITickableService, IShutdownService
    {
        private readonly UiSubscriptionBag _subscriptions = new UiSubscriptionBag();
        private readonly Dictionary<string, RareGemState> _states = new Dictionary<string, RareGemState>(StringComparer.Ordinal);
        private readonly DefaultRareGemPresentationProvider _fallbackProvider = new DefaultRareGemPresentationProvider();
        private readonly List<string> _orderedIdsScratch = new List<string>(12);

        private IEventBus? _events;
        private IProgressionService? _progression;
        private IRareGemPresentationProvider? _presentationProvider;
        private int _selectedSlotIndex;
        private bool _dirty = true;

        public int StateVersion { get; private set; }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            context.Services.TryResolve(out _progression);
            if (!context.Services.TryResolve(out _presentationProvider))
            {
                _presentationProvider = _fallbackProvider;
            }

            _subscriptions.Add(context.Events.Subscribe<RareGemCollectedEvent>(OnRareGemCollected));
        }

        public void Start()
        {
            SyncFromProgression();
            FlushChanges();
        }

        public void Tick(GameTick tick)
        {
            FlushChanges();
        }

        public void Shutdown()
        {
            _subscriptions.Dispose();
        }

        public void SyncFromProgression()
        {
            if (_progression == null)
            {
                SeedCanonicalEmptySlots();
                MarkDirty();
                return;
            }

            ProgressionSnapshot snapshot = _progression.CaptureState();
            RareGemSnapshot[] rareGems = snapshot.RareGems ?? Array.Empty<RareGemSnapshot>();
            for (int i = 0; i < rareGems.Length; i++)
            {
                if (rareGems[i] != null && !string.IsNullOrWhiteSpace(rareGems[i].RareGemId))
                {
                    _states[rareGems[i].RareGemId] = new RareGemState(rareGems[i].Collected, rareGems[i].DisplayCaseIndex);
                }
            }

            SeedCanonicalEmptySlots();
            ClampSelection();
            MarkDirty();
        }

        public void SelectSlot(int slotIndex)
        {
            RareGemCaseSnapshot snapshot = CaptureSnapshot();
            if (slotIndex >= 0 && slotIndex < snapshot.Slots.Length && slotIndex != _selectedSlotIndex)
            {
                _selectedSlotIndex = slotIndex;
                MarkDirty();
            }
        }

        public void SelectNext(int delta)
        {
            RareGemCaseSnapshot snapshot = CaptureSnapshot();
            if (snapshot.Slots.Length == 0)
            {
                return;
            }

            int current = _selectedSlotIndex >= 0 ? _selectedSlotIndex : 0;
            _selectedSlotIndex = ((current + delta) % snapshot.Slots.Length + snapshot.Slots.Length) % snapshot.Slots.Length;
            MarkDirty();
        }

        public RareGemCaseSnapshot CaptureSnapshot()
        {
            BuildOrderedIds(_orderedIdsScratch);
            int count = _orderedIdsScratch.Count;
            if (count == 0)
            {
                return RareGemCaseSnapshot.Empty;
            }

            if (_selectedSlotIndex < 0 || _selectedSlotIndex >= count)
            {
                _selectedSlotIndex = 0;
            }

            var slots = new RareGemCaseSlotViewModel[count];
            int collected = 0;
            for (int i = 0; i < count; i++)
            {
                string id = _orderedIdsScratch[i];
                RareGemState state;
                if (!_states.TryGetValue(id, out state))
                {
                    state = new RareGemState(false, -1);
                }

                RareGemPresentation presentation = GetPresentation(id);
                if (state.Collected)
                {
                    collected++;
                }

                slots[i] = new RareGemCaseSlotViewModel(
                    i,
                    id,
                    presentation.DisplayName,
                    state.Collected,
                    presentation.BenefitText,
                    presentation.FlavorText,
                    presentation.AccentColor,
                    i == _selectedSlotIndex);
            }

            return new RareGemCaseSnapshot(slots, _selectedSlotIndex, collected, count, StateVersion);
        }

        public void FlushChanges()
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            StateVersion++;
            _events?.Publish(new RareGemCaseStateChangedEvent(StateVersion));
        }

        private void OnRareGemCollected(RareGemCollectedEvent eventData)
        {
            RareGemState existing;
            if (_states.TryGetValue(eventData.RareGemId, out existing))
            {
                _states[eventData.RareGemId] = new RareGemState(true, existing.DisplayCaseIndex);
            }
            else
            {
                _states[eventData.RareGemId] = new RareGemState(true, -1);
            }

            SyncFromProgression();
        }

        private void SeedCanonicalEmptySlots()
        {
            string[] canonical = DefaultRareGemPresentationProvider.CanonicalRareGemIds;
            for (int i = 0; i < canonical.Length; i++)
            {
                if (!_states.ContainsKey(canonical[i]))
                {
                    _states.Add(canonical[i], new RareGemState(false, i));
                }
            }
        }

        private void BuildOrderedIds(List<string> output)
        {
            output.Clear();
            string[] canonical = DefaultRareGemPresentationProvider.CanonicalRareGemIds;
            for (int i = 0; i < canonical.Length; i++)
            {
                if (_states.ContainsKey(canonical[i]))
                {
                    output.Add(canonical[i]);
                }
            }

            var extras = new List<string>();
            foreach (KeyValuePair<string, RareGemState> pair in _states)
            {
                bool isCanonical = false;
                for (int i = 0; i < canonical.Length; i++)
                {
                    if (string.Equals(canonical[i], pair.Key, StringComparison.Ordinal))
                    {
                        isCanonical = true;
                        break;
                    }
                }

                if (!isCanonical)
                {
                    extras.Add(pair.Key);
                }
            }

            extras.Sort(StringComparer.Ordinal);
            for (int i = 0; i < extras.Count; i++)
            {
                output.Add(extras[i]);
            }
        }

        private RareGemPresentation GetPresentation(string id)
        {
            RareGemPresentation presentation;
            if (_presentationProvider != null && _presentationProvider.TryGetPresentation(id, out presentation))
            {
                return presentation;
            }

            return _fallbackProvider.GetOrFallback(id);
        }

        private void ClampSelection()
        {
            if (_selectedSlotIndex < 0)
            {
                _selectedSlotIndex = 0;
            }
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private readonly struct RareGemState
        {
            public RareGemState(bool collected, int displayCaseIndex)
            {
                Collected = collected;
                DisplayCaseIndex = displayCaseIndex;
            }

            public bool Collected { get; }

            public int DisplayCaseIndex { get; }
        }
    }
}
