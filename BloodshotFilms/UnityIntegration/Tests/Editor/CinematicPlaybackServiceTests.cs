#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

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
            public CinematicPlaybackRequest LastRequest;
            public CinematicPlaybackAcceptance NextAcceptance = CinematicPlaybackAcceptance.Accepted;

            public CinematicPlaybackAcceptance TryPlay(CinematicPlaybackRequest request)
            {
                PlayCalls++;
                LastRequest = request;
                return NextAcceptance;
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
        public void SinkMediaMissingPropagatesWithoutEnteringPlaybackState()
        {
            var service = new CinematicPlaybackService();
            var sink = new FakeSink { NextAcceptance = CinematicPlaybackAcceptance.MediaMissing };
            Assert.IsTrue(service.AttachSink(sink));

            Assert.AreEqual(CinematicPlaybackAcceptance.MediaMissing, service.TryPlay(new CinematicPlaybackRequest(CinematicCueId.IntroReveal)));
            Assert.AreEqual(CinematicPlaybackState.Idle, service.State);
            Assert.AreEqual(CinematicCueId.None, service.CurrentCue);
            Assert.AreEqual(1, sink.PlayCalls);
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
        public void CueAdapterMapsGameplayFacingCuesExactly()
        {
            var service = new CinematicPlaybackService();
            var sink = new FakeSink();
            Assert.IsTrue(service.AttachSink(sink));
            var adapter = new CinematicCueAdapter(service);

            Assert.AreEqual(CinematicPlaybackAcceptance.Accepted, adapter.PlayIntroReveal());
            Assert.AreEqual(CinematicCueId.IntroReveal, sink.LastRequest.Cue);
            Assert.IsFalse(sink.LastRequest.Loop);
            Assert.IsTrue(sink.LastRequest.AudioEnabled);
            sink.RaiseStarted(CinematicCueId.IntroReveal);
            sink.RaiseEnded(CinematicCueId.IntroReveal, CinematicPlaybackEndReason.Completed);

            Assert.AreEqual(CinematicPlaybackAcceptance.Accepted, adapter.PlayChamberLayerTransition());
            Assert.AreEqual(CinematicCueId.LayerTransition, sink.LastRequest.Cue);
            sink.RaiseStarted(CinematicCueId.LayerTransition);
            sink.RaiseEnded(CinematicCueId.LayerTransition, CinematicPlaybackEndReason.Completed);

            Assert.AreEqual(CinematicPlaybackAcceptance.Accepted, adapter.PlayFinalCompletion());
            Assert.AreEqual(CinematicCueId.VaultCompletion, sink.LastRequest.Cue);
            sink.RaiseStarted(CinematicCueId.VaultCompletion);
            sink.RaiseEnded(CinematicCueId.VaultCompletion, CinematicPlaybackEndReason.Completed);

            int acceptedCalls = sink.PlayCalls;
            Assert.AreEqual(CinematicPlaybackAcceptance.InvalidRequest, adapter.PlayIntroReveal(-0.01f));
            Assert.AreEqual(acceptedCalls, sink.PlayCalls);
        }

        [Test]
        public void CueAdapterPropagatesNoSinkInsteadOfPretendingPlayback()
        {
            var adapter = new CinematicCueAdapter(new CinematicPlaybackService());
            Assert.AreEqual(CinematicPlaybackAcceptance.NoSink, adapter.PlayFinalCompletion());
        }

        [Test]
        public void ControllerReportsMediaMissingForAbsentStreamingAssetWithoutPretendingPlayback()
        {
            var root = new GameObject("CinematicMissingMediaTest");
            root.SetActive(false);
            try
            {
                var controller = root.AddComponent<CinematicPlaybackController>();
                var binding = new CinematicPlaybackController.ClipBinding
                {
                    Cue = CinematicCueId.IntroReveal,
                    StreamingAssetsRelativePath = "Cinematics/__definitely_missing__.webm"
                };
                FieldInfo? clipsField = typeof(CinematicPlaybackController).GetField("clips", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(clipsField);
                clipsField!.SetValue(controller, new[] { binding });
                root.SetActive(true);

                Assert.AreEqual(CinematicPlaybackAcceptance.MediaMissing, controller.TryPlay(new CinematicPlaybackRequest(CinematicCueId.IntroReveal)));
                Assert.AreEqual(CinematicCueId.None, controller.ActiveCue);
                Assert.IsFalse(controller.IsPreparing);
                Assert.IsFalse(controller.IsDisplayVisible);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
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
