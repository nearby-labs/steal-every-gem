#nullable enable

using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace StealEveryGem.Cinematic.Tests
{
    public sealed class CinematicPlaybackServiceTests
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

        [Test]
        public void TryPlayWithoutSinkReturnsNoSink()
        {
            var service = new CinematicPlaybackService();
            CinematicPlaybackAcceptance result = service.TryPlay(new CinematicPlaybackRequest(CinematicCueId.IntroReveal));
            Assert.AreEqual(CinematicPlaybackAcceptance.NoSink, result);
            Assert.AreEqual(CinematicPlaybackState.Idle, service.State);
        }

        [Test]
        public void InvalidRequestIsRejectedBeforeSink()
        {
            var service = new CinematicPlaybackService();
            var sink = new FakeSink();
            Assert.IsTrue(service.AttachSink(sink));
            Assert.AreEqual(CinematicPlaybackAcceptance.InvalidRequest, service.TryPlay(new CinematicPlaybackRequest(CinematicCueId.None)));
            Assert.AreEqual(0, sink.PlayCalls);
        }

        [Test]
        public void AcceptedPlaybackFollowsPreparingPlayingIdleLifecycle()
        {
            var service = new CinematicPlaybackService();
            var sink = new FakeSink();
            Assert.IsTrue(service.AttachSink(sink));
            CinematicCueId started = CinematicCueId.None;
            CinematicCueId ended = CinematicCueId.None;
            CinematicPlaybackEndReason? endReason = null;
            service.PlaybackStarted += cue => started = cue;
            service.PlaybackEnded += (cue, reason) => { ended = cue; endReason = reason; };

            Assert.AreEqual(CinematicPlaybackAcceptance.Accepted, service.TryPlay(new CinematicPlaybackRequest(CinematicCueId.VaultCompletion, 0.25f)));
            Assert.AreEqual(CinematicPlaybackState.Preparing, service.State);
            Assert.AreEqual(CinematicCueId.VaultCompletion, service.CurrentCue);

            sink.RaiseStarted(CinematicCueId.VaultCompletion);
            Assert.AreEqual(CinematicPlaybackState.Playing, service.State);
            Assert.AreEqual(CinematicCueId.VaultCompletion, started);

            sink.RaiseEnded(CinematicCueId.VaultCompletion, CinematicPlaybackEndReason.Completed);
            Assert.AreEqual(CinematicPlaybackState.Idle, service.State);
            Assert.AreEqual(CinematicCueId.None, service.CurrentCue);
            Assert.AreEqual(CinematicCueId.VaultCompletion, ended);
            Assert.AreEqual(CinematicPlaybackEndReason.Completed, endReason);
        }

        [Test]
        public void OnlyOneSinkMayAttachAndDetachRestoresAvailability()
        {
            var service = new CinematicPlaybackService();
            var first = new FakeSink();
            var second = new FakeSink();
            Assert.IsTrue(service.AttachSink(first));
            Assert.IsFalse(service.AttachSink(second));
            Assert.IsFalse(service.DetachSink(second));
            Assert.IsTrue(service.DetachSink(first));
            Assert.IsTrue(service.AttachSink(second));
        }

        [Test]
        public void StopForwardsFadeAndCompletionReturnsToIdle()
        {
            var service = new CinematicPlaybackService();
            var sink = new FakeSink();
            Assert.IsTrue(service.AttachSink(sink));
            Assert.AreEqual(CinematicPlaybackAcceptance.Accepted, service.TryPlay(new CinematicPlaybackRequest(CinematicCueId.TitleCard)));
            sink.RaiseStarted(CinematicCueId.TitleCard);

            service.Stop(0.4f);
            Assert.AreEqual(1, sink.StopCalls);
            Assert.AreEqual(0.4f, sink.LastFadeOutSeconds, 0.0001f);
            Assert.AreEqual(CinematicPlaybackState.Stopping, service.State);

            sink.RaiseEnded(CinematicCueId.TitleCard, CinematicPlaybackEndReason.Stopped);
            Assert.AreEqual(CinematicPlaybackState.Idle, service.State);
        }

        [Test]
        public void MediaCatalogIsInternallyValidAndMatchesExpectedDurations()
        {
            var errors = new List<string>();
            CinematicMediaCatalog.Validate(errors);
            Assert.IsEmpty(errors);
            Assert.IsTrue(CinematicMediaCatalog.TryGet(CinematicCueId.IntroReveal, out CinematicMediaAsset intro));
            Assert.AreEqual("vault_reveal", intro.FilmId);
            Assert.AreEqual(6.0, intro.DurationSeconds, 0.0001);
            Assert.IsTrue(intro.RequiredInUnity);
            Assert.IsFalse(CinematicMediaCatalog.TryGet(CinematicCueId.None, out _));
        }

        [Test]
        public void LetterboxFitCentersWideAndTightContainers()
        {
            CinematicRectF wide = CinematicLetterbox.Fit(200f, 100f, 16f / 9f);
            Assert.AreEqual(100f, wide.Height, 0.0001f);
            Assert.AreEqual(177.7778f, wide.Width, 0.001f);
            Assert.AreEqual(11.1111f, wide.X, 0.001f);
            Assert.AreEqual(0f, wide.Y, 0.0001f);

            CinematicRectF tall = CinematicLetterbox.Fit(100f, 100f, 16f / 9f);
            Assert.AreEqual(100f, tall.Width, 0.0001f);
            Assert.AreEqual(56.25f, tall.Height, 0.0001f);
            Assert.AreEqual(21.875f, tall.Y, 0.0001f);
        }
    }
}
