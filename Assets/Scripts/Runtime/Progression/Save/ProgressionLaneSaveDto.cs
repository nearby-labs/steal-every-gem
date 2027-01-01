#nullable enable

using System;

namespace StealEveryGem.Progression.Save
{
    [Serializable]
    public sealed class ProgressionLaneSaveDto
    {
        public ProgressionCoreSaveDto Core = new ProgressionCoreSaveDto();
        public AchievementBookSaveDto Achievements = new AchievementBookSaveDto();
        public HeistStatisticsSaveDto Statistics = new HeistStatisticsSaveDto();
    }
}
