#nullable enable

using System;
using StealEveryGem.Core.Save;
using StealEveryGem.Progression.Services;

namespace StealEveryGem.Progression.Save
{
    /// <summary>Versioned progression-lane save section composing core progression, achievements, and statistics.</summary>
    public sealed class ProgressionSaveSection : ISaveSectionSource
    {
        public const string SectionKey = "progression.lane";
        public const int CurrentVersion = 1;

        private readonly ProgressionRuntimeService _progression;
        private readonly AchievementBookService _achievements;
        private readonly HeistStatisticsService _statistics;

        public ProgressionSaveSection(ProgressionRuntimeService progression, AchievementBookService achievements, HeistStatisticsService statistics)
        {
            _progression = progression ?? throw new ArgumentNullException(nameof(progression));
            _achievements = achievements ?? throw new ArgumentNullException(nameof(achievements));
            _statistics = statistics ?? throw new ArgumentNullException(nameof(statistics));
        }

        public string SaveSectionKey => SectionKey;

        public int SaveSectionVersion => CurrentVersion;

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(new ProgressionLaneSaveDto
            {
                Core = _progression.CaptureDetailedState(),
                Achievements = _achievements.CaptureDetailedState(),
                Statistics = _statistics.CaptureState()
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
                throw new InvalidOperationException("Unsupported progression save version " + version + ".");
            }

            ProgressionLaneSaveDto state = serializer.Deserialize<ProgressionLaneSaveDto>(json);
            if (state == null)
            {
                throw new InvalidOperationException("Progression save section is empty.");
            }

            _statistics.RestoreState(state.Statistics ?? new HeistStatisticsSaveDto());
            _progression.RestoreDetailedState(state.Core ?? new ProgressionCoreSaveDto());
            _achievements.RestoreDetailedState(state.Achievements ?? new AchievementBookSaveDto());
        }
    }
}
