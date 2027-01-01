#nullable enable

namespace StealEveryGem.Core.Time
{
    /// <summary>
    /// Deterministic clock advanced only by explicit calls. The bootstrap may call Advance once per frame,
    /// while tests and fast-forward can drive it manually.
    /// </summary>
    public interface IGameClock
    {
        long TickIndex { get; }

        long FixedStepIndex { get; }

        double ScaledTime { get; }

        double UnscaledTime { get; }

        double DeltaTime { get; }

        double UnscaledDeltaTime { get; }

        double TimeScale { get; }

        double FixedDeltaTime { get; }

        int LastFixedStepCount { get; }

        void SetTimeScale(double timeScale);

        void SetFixedDeltaTime(double fixedDeltaTime);

        /// <summary>Advances one explicit tick and returns the number of newly available fixed steps.</summary>
        int Advance(double unscaledDeltaTime);

        GameClockState CaptureState();

        void RestoreState(GameClockState state);
    }
}
