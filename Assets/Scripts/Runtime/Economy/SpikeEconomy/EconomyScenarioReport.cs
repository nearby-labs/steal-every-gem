using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class EconomyScenarioReport
    {
        private readonly ReadOnlyCollection<string> _steps;

        public EconomyScenarioReport(bool success, IList<string> steps)
        {
            Success = success;
            _steps = new ReadOnlyCollection<string>(new List<string>(steps));
        }

        public bool Success { get; }
        public IReadOnlyList<string> Steps => _steps;
    }
}
