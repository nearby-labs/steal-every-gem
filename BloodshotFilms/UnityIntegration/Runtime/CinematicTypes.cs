#nullable enable

using System;

namespace StealEveryGem.Cinematic
{
    /// <summary>
    /// Stable cue identifiers consumed by gameplay/progression integration. These are presentation cues only;
    /// they never carry or mutate simulation state.
    /// </summary>
    public enum CinematicCueId
    {
        None = 0,
        IntroReveal = 1,
        LayerTransition = 2,
        VaultCompletion = 3,
        TitleCard = 4,
        KeyArtMacro = 5,
        ToolVacuumStream = 6
    }

    public enum CinematicPlaybackState
    {
        Idle = 0,
        Preparing = 1,
        Playing = 2,
        Stopping = 3
    }

    public enum CinematicPlaybackEndReason
    {
        Completed = 0,
        Stopped = 1,
        Error = 2,
        MediaMissing = 3
    }

    public enum CinematicPlaybackAcceptance
    {
        Accepted = 0,
        NoSink = 1,
        UnknownCue = 2,
        InvalidRequest = 3,
        MediaMissing = 4
    }

    public readonly struct CinematicPlaybackRequest
    {
        public readonly CinematicCueId Cue;
        public readonly float FadeInSeconds;
        public readonly bool Loop;
        public readonly bool AudioEnabled;

        public CinematicPlaybackRequest(CinematicCueId cue, float fadeInSeconds = 0f, bool loop = false, bool audioEnabled = true)
        {
            Cue = cue;
            FadeInSeconds = fadeInSeconds;
            Loop = loop;
            AudioEnabled = audioEnabled;
        }

        public bool IsValid => Cue != CinematicCueId.None && FadeInSeconds >= 0f && !float.IsNaN(FadeInSeconds) && !float.IsInfinity(FadeInSeconds);
    }

    /// <summary>Unity-facing playback engine implemented by CinematicPlaybackController.</summary>
    public interface ICinematicPlaybackSink
    {
        event Action<CinematicCueId> PlaybackStarted;
        event Action<CinematicCueId, CinematicPlaybackEndReason> PlaybackEnded;

        CinematicPlaybackAcceptance TryPlay(CinematicPlaybackRequest request);
        void Stop(float fadeOutSeconds);
    }

    /// <summary>Small deterministic facade gameplay lanes can call without touching VideoPlayer or scene objects.</summary>
    public interface ICinematicPlaybackService
    {
        event Action<CinematicCueId> PlaybackStarted;
        event Action<CinematicCueId, CinematicPlaybackEndReason> PlaybackEnded;

        CinematicPlaybackState State { get; }
        CinematicCueId CurrentCue { get; }
        bool IsBusy { get; }

        CinematicPlaybackAcceptance TryPlay(CinematicPlaybackRequest request);
        void Stop(float fadeOutSeconds = 0f);
    }
}
