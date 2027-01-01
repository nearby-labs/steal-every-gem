#nullable enable

namespace StealEveryGem.Testing.Commands
{
    /// <summary>Deterministic scenario trace marker recorded by QA reporters or test subscribers.</summary>
    public readonly struct QaMarkerEvent
    {
        public QaMarkerEvent(string marker, string details, double simulationTime, long tickIndex)
        {
            Marker = marker ?? string.Empty;
            Details = details ?? string.Empty;
            SimulationTime = simulationTime;
            TickIndex = tickIndex;
        }

        public string Marker { get; }

        public string Details { get; }

        public double SimulationTime { get; }

        public long TickIndex { get; }
    }
}
