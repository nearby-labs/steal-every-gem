#nullable enable

using System;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Time;

namespace StealEveryGem.Core.Save
{
    /// <summary>
    /// Built-in save section for deterministic clock and root RNG state.
    /// </summary>
    public sealed class RuntimeStateSaveSection : ISaveSectionSource
    {
        public const string SectionKey = "core.runtime";
        public const int CurrentVersion = 1;

        private readonly IGameClock _clock;
        private readonly IRandomSource _random;

        public RuntimeStateSaveSection(IGameClock clock, IRandomSource random)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public string SaveSectionKey => SectionKey;

        public int SaveSectionVersion => CurrentVersion;

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(new RuntimeSaveState
            {
                Clock = _clock.CaptureState(),
                Random = _random.CaptureState()
            });
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != CurrentVersion)
            {
                throw new InvalidOperationException($"Unsupported runtime save version {version}.");
            }

            RuntimeSaveState state = serializer.Deserialize<RuntimeSaveState>(json);
            if (state.Clock == null || state.Random == null)
            {
                throw new InvalidOperationException("Runtime save state is incomplete.");
            }

            _clock.RestoreState(state.Clock);
            _random.RestoreState(state.Random);
        }

        [Serializable]
        private sealed class RuntimeSaveState
        {
            public GameClockState? Clock;
            public RandomSourceState? Random;
        }
    }
}
