#nullable enable

using System;

namespace StealEveryGem.Cinematic
{
    /// <summary>
    /// Minimal gameplay-facing cue API. Central integration can call these methods after the corresponding
    /// gameplay transition is already committed; the adapter only forwards presentation requests and never
    /// mutates simulation state or hides a playback failure.
    /// </summary>
    public interface ICinematicCueAdapter
    {
        CinematicPlaybackAcceptance PlayIntroReveal(float fadeInSeconds = 0.20f, bool audioEnabled = true);
        CinematicPlaybackAcceptance PlayChamberLayerTransition(float fadeInSeconds = 0.15f, bool audioEnabled = true);
        CinematicPlaybackAcceptance PlayFinalCompletion(float fadeInSeconds = 0.20f, bool audioEnabled = true);
    }

    public sealed class CinematicCueAdapter : ICinematicCueAdapter
    {
        private readonly ICinematicPlaybackService _playbackService;

        public CinematicCueAdapter(ICinematicPlaybackService playbackService)
        {
            _playbackService = playbackService ?? throw new ArgumentNullException(nameof(playbackService));
        }

        public CinematicPlaybackAcceptance PlayIntroReveal(float fadeInSeconds = 0.20f, bool audioEnabled = true)
        {
            return Play(CinematicCueId.IntroReveal, fadeInSeconds, audioEnabled);
        }

        public CinematicPlaybackAcceptance PlayChamberLayerTransition(float fadeInSeconds = 0.15f, bool audioEnabled = true)
        {
            return Play(CinematicCueId.LayerTransition, fadeInSeconds, audioEnabled);
        }

        public CinematicPlaybackAcceptance PlayFinalCompletion(float fadeInSeconds = 0.20f, bool audioEnabled = true)
        {
            return Play(CinematicCueId.VaultCompletion, fadeInSeconds, audioEnabled);
        }

        private CinematicPlaybackAcceptance Play(CinematicCueId cue, float fadeInSeconds, bool audioEnabled)
        {
            var request = new CinematicPlaybackRequest(cue, fadeInSeconds, loop: false, audioEnabled: audioEnabled);
            return _playbackService.TryPlay(request);
        }
    }
}
