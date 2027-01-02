#nullable enable

using System;

namespace StealEveryGem.Cinematic
{
    /// <summary>
    /// Presentation playback coordinator. It intentionally owns no Unity objects and no gameplay state.
    /// A scene controller attaches as the single sink; progression/UI callers use the service interface.
    /// </summary>
    public sealed class CinematicPlaybackService : ICinematicPlaybackService, IDisposable
    {
        private ICinematicPlaybackSink? _sink;

        public event Action<CinematicCueId>? PlaybackStarted;
        public event Action<CinematicCueId, CinematicPlaybackEndReason>? PlaybackEnded;

        public CinematicPlaybackState State { get; private set; } = CinematicPlaybackState.Idle;
        public CinematicCueId CurrentCue { get; private set; } = CinematicCueId.None;
        public bool IsBusy => State != CinematicPlaybackState.Idle;
        public bool HasSink => _sink != null;

        public bool AttachSink(ICinematicPlaybackSink sink)
        {
            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            if (ReferenceEquals(_sink, sink))
            {
                return true;
            }

            if (_sink != null)
            {
                return false;
            }

            _sink = sink;
            _sink.PlaybackStarted += HandleSinkPlaybackStarted;
            _sink.PlaybackEnded += HandleSinkPlaybackEnded;
            return true;
        }

        public bool DetachSink(ICinematicPlaybackSink sink)
        {
            if (!ReferenceEquals(_sink, sink))
            {
                return false;
            }

            _sink!.PlaybackStarted -= HandleSinkPlaybackStarted;
            _sink.PlaybackEnded -= HandleSinkPlaybackEnded;
            _sink = null;
            State = CinematicPlaybackState.Idle;
            CurrentCue = CinematicCueId.None;
            return true;
        }

        public CinematicPlaybackAcceptance TryPlay(CinematicPlaybackRequest request)
        {
            if (!request.IsValid)
            {
                return CinematicPlaybackAcceptance.InvalidRequest;
            }

            if (_sink == null)
            {
                return CinematicPlaybackAcceptance.NoSink;
            }

            CinematicPlaybackAcceptance acceptance = _sink.TryPlay(request);
            if (acceptance == CinematicPlaybackAcceptance.Accepted)
            {
                State = CinematicPlaybackState.Preparing;
                CurrentCue = request.Cue;
            }

            return acceptance;
        }

        public void Stop(float fadeOutSeconds = 0f)
        {
            if (_sink == null || State == CinematicPlaybackState.Idle)
            {
                return;
            }

            State = CinematicPlaybackState.Stopping;
            _sink.Stop(fadeOutSeconds);
        }

        private void HandleSinkPlaybackStarted(CinematicCueId cue)
        {
            if (cue == CinematicCueId.None)
            {
                return;
            }

            CurrentCue = cue;
            State = CinematicPlaybackState.Playing;
            PlaybackStarted?.Invoke(cue);
        }

        private void HandleSinkPlaybackEnded(CinematicCueId cue, CinematicPlaybackEndReason reason)
        {
            if (cue != CinematicCueId.None && CurrentCue == CinematicCueId.None)
            {
                CurrentCue = cue;
            }

            State = CinematicPlaybackState.Idle;
            CinematicCueId completedCue = CurrentCue;
            CurrentCue = CinematicCueId.None;
            if (completedCue != CinematicCueId.None)
            {
                PlaybackEnded?.Invoke(completedCue, reason);
            }
        }

        public void Dispose()
        {
            if (_sink != null)
            {
                _sink.PlaybackStarted -= HandleSinkPlaybackStarted;
                _sink.PlaybackEnded -= HandleSinkPlaybackEnded;
                _sink = null;
            }

            State = CinematicPlaybackState.Idle;
            CurrentCue = CinematicCueId.None;
        }
    }
}
