#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;

namespace StealEveryGem.VerticalSlice
{
    public interface IVerticalSliceAudioSink
    {
        void PlayDig(float pitch);

        void PlayFence(ulong gemCount);

        void PlayPurchase();

        void PlayDenied();

        void PlayBagFull();

        void PlayDescend();
    }

    public static class VerticalSliceAudioCues
    {
        public const string Dig = "vertical_slice.dig";
        public const string FenceSmall = "vertical_slice.fence.small";
        public const string FenceMedium = "vertical_slice.fence.medium";
        public const string FenceLarge = "vertical_slice.fence.large";
        public const string Purchase = "vertical_slice.purchase";
        public const string Denied = "vertical_slice.denied";
        public const string BagFull = "vertical_slice.bag_full";
        public const string Descend = "vertical_slice.descend";

        public static string GetFenceCueId(ulong gemCount)
        {
            if (gemCount >= 500UL)
            {
                return FenceLarge;
            }

            if (gemCount >= 80UL)
            {
                return FenceMedium;
            }

            return FenceSmall;
        }
    }

    /// <summary>
    /// Subscribes to Core AudioCueRequestedEvent on IEventBus and dispatches cues to VerticalSliceAudio
    /// (or a test double) without mutating simulation state.
    /// </summary>
    public sealed class VerticalSliceAudioEventAdapter : IInitializableService, IShutdownService
    {
        private IVerticalSliceAudioSink? _sink;
        private EventSubscription _subscription;

        public int PlayedCueCount { get; private set; }

        public string LastCueId { get; private set; } = string.Empty;

        public void AttachSink(IVerticalSliceAudioSink? sink)
        {
            _sink = sink;
        }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _subscription.Dispose();
            _subscription = context.Events.Subscribe<AudioCueRequestedEvent>(HandleAudioCueRequested);
        }

        public void Shutdown()
        {
            _subscription.Dispose();
            _sink = null;
        }

        private void HandleAudioCueRequested(AudioCueRequestedEvent cue)
        {
            if (_sink == null || string.IsNullOrEmpty(cue.CueId))
            {
                return;
            }

            switch (cue.CueId)
            {
                case VerticalSliceAudioCues.Dig:
                    _sink.PlayDig(cue.Pitch);
                    break;
                case VerticalSliceAudioCues.FenceSmall:
                    _sink.PlayFence(1UL);
                    break;
                case VerticalSliceAudioCues.FenceMedium:
                    _sink.PlayFence(80UL);
                    break;
                case VerticalSliceAudioCues.FenceLarge:
                    _sink.PlayFence(500UL);
                    break;
                case VerticalSliceAudioCues.Purchase:
                    _sink.PlayPurchase();
                    break;
                case VerticalSliceAudioCues.Denied:
                    _sink.PlayDenied();
                    break;
                case VerticalSliceAudioCues.BagFull:
                    _sink.PlayBagFull();
                    break;
                case VerticalSliceAudioCues.Descend:
                    _sink.PlayDescend();
                    break;
                default:
                    return;
            }

            LastCueId = cue.CueId;
            PlayedCueCount++;
        }
    }
}
