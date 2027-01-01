#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Cinematic;

internal static class CinematicHarness
{
    private sealed class FakeSink : ICinematicPlaybackSink
    {
        public event Action<CinematicCueId>? PlaybackStarted;
        public event Action<CinematicCueId, CinematicPlaybackEndReason>? PlaybackEnded;
        public int PlayCalls;
        public int StopCalls;
        public float LastFadeOutSeconds;

        public CinematicPlaybackAcceptance TryPlay(CinematicPlaybackRequest request)
        {
            PlayCalls++;
            return CinematicPlaybackAcceptance.Accepted;
        }

        public void Stop(float fadeOutSeconds)
        {
            StopCalls++;
            LastFadeOutSeconds = fadeOutSeconds;
        }

        public void RaiseStarted(CinematicCueId cue)
        {
            PlaybackStarted?.Invoke(cue);
        }

        public void RaiseEnded(CinematicCueId cue, CinematicPlaybackEndReason reason)
        {
            PlaybackEnded?.Invoke(cue, reason);
        }
    }

    private static int _checks;

    private static void Require(bool condition, string message)
    {
        _checks++;
        if (!condition)
        {
            throw new InvalidOperationException("Harness assertion failed: " + message);
        }
    }

    private static void RequireNear(float expected, float actual, float tolerance, string message)
    {
        Require(Math.Abs(expected - actual) <= tolerance, message + $" expected={expected} actual={actual}");
    }

    public static int Main()
    {
        var service = new CinematicPlaybackService();
        Require(service.State == CinematicPlaybackState.Idle, "service starts idle");
        Require(service.TryPlay(new CinematicPlaybackRequest(CinematicCueId.IntroReveal)) == CinematicPlaybackAcceptance.NoSink, "no sink result");

        var sink = new FakeSink();
        Require(service.AttachSink(sink), "attach first sink");
        Require(!service.AttachSink(new FakeSink()), "second sink rejected");
        Require(service.TryPlay(new CinematicPlaybackRequest(CinematicCueId.None)) == CinematicPlaybackAcceptance.InvalidRequest, "invalid cue rejected before sink");
        Require(sink.PlayCalls == 0, "invalid request does not reach sink");

        CinematicCueId started = CinematicCueId.None;
        CinematicCueId ended = CinematicCueId.None;
        CinematicPlaybackEndReason? reason = null;
        service.PlaybackStarted += cue => started = cue;
        service.PlaybackEnded += (cue, endReason) => { ended = cue; reason = endReason; };

        Require(service.TryPlay(new CinematicPlaybackRequest(CinematicCueId.VaultCompletion, 0.25f)) == CinematicPlaybackAcceptance.Accepted, "valid playback accepted");
        Require(service.State == CinematicPlaybackState.Preparing, "accepted playback prepares before reveal");
        Require(service.CurrentCue == CinematicCueId.VaultCompletion, "current cue tracks preparing playback");
        sink.RaiseStarted(CinematicCueId.VaultCompletion);
        Require(service.State == CinematicPlaybackState.Playing, "started playback enters playing state");
        Require(started == CinematicCueId.VaultCompletion, "started event emitted");

        service.Stop(0.4f);
        Require(sink.StopCalls == 1, "stop forwarded to sink");
        RequireNear(0.4f, sink.LastFadeOutSeconds, 0.0001f, "fade out forwarded");
        Require(service.State == CinematicPlaybackState.Stopping, "service enters stopping state");
        sink.RaiseEnded(CinematicCueId.VaultCompletion, CinematicPlaybackEndReason.Stopped);
        Require(service.State == CinematicPlaybackState.Idle, "end event returns service to idle");
        Require(ended == CinematicCueId.VaultCompletion, "ended event emitted");
        Require(reason == CinematicPlaybackEndReason.Stopped, "stopped reason emitted");

        var errors = new List<string>();
        CinematicMediaCatalog.Validate(errors);
        Require(errors.Count == 0, "media catalog validates: " + string.Join("; ", errors));
        Require(CinematicMediaCatalog.TryGet(CinematicCueId.IntroReveal, out CinematicMediaAsset intro), "intro catalog entry exists");
        Require(intro.FilmId == "vault_reveal", "intro film id exact");
        RequireNear(6.0f, (float)intro.DurationSeconds, 0.0001f, "intro duration exact");
        Require(intro.RequiredInUnity, "intro is required in Unity");
        Require(!CinematicMediaCatalog.TryGet(CinematicCueId.None, out _), "none cue absent from catalog");

        CinematicRectF wide = CinematicLetterbox.Fit(200f, 100f, 16f / 9f);
        RequireNear(100f, wide.Height, 0.0001f, "wide fit height");
        RequireNear(177.7778f, wide.Width, 0.001f, "wide fit width");
        RequireNear(11.1111f, wide.X, 0.001f, "wide fit x");
        CinematicRectF tall = CinematicLetterbox.Fit(100f, 100f, 16f / 9f);
        RequireNear(100f, tall.Width, 0.0001f, "tall fit width");
        RequireNear(56.25f, tall.Height, 0.0001f, "tall fit height");
        RequireNear(21.875f, tall.Y, 0.0001f, "tall fit y");

        Console.WriteLine($"CinematicHarness PASS checks={_checks}");
        return 0;
    }
}
