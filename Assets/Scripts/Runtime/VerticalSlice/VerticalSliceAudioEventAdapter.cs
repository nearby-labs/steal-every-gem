#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.PlayableCore;
using UnityEngine;
using PlayableChamberId = StealEveryGem.PlayableCore.ChamberId;
using PlayableToolId = StealEveryGem.PlayableCore.ToolId;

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

    /// <summary>
    /// Rich presentation surface implemented by the adaptive audio sink. Legacy vertical-slice cue events
    /// remain for simple sinks/tests, while these methods carry exact positions, tools, receipts, and context.
    /// </summary>
    public interface IVerticalSliceAdaptiveAudioSink
    {
        void SetListenerTransform(Transform listener);

        void UpdateSliceContext(
            PlayableChamberId chamber,
            PlayableToolId equippedTool,
            ulong remainingGems,
            ulong totalGems,
            bool menuOpen,
            bool hatchOpen,
            bool heistComplete);

        void SetDigging(bool digging, Vector3 position, PlayableToolId tool, float toolPower01);

        void NotifyGemsCollected(
            PlayableChamberId chamber,
            PlayableToolId tool,
            ulong gemCount,
            Vector3 sourcePosition,
            Vector3 destinationPosition,
            float durationSeconds,
            int deterministicSeed);

        void PlayDig(Vector3 position, float pitch, PlayableToolId tool, bool spatial, float volumeScale);

        void PlayFence(SaleReceipt receipt, Vector3 position, bool spatial);

        void PlayChamberEmptied(PlayableChamberId chamber);

        void PlayPurchase(string offerId, long paidCents);

        void PlayFacetCut(string facetId, int totalCutsInStone, bool stoneComplete);

        void PlayBagFull(ulong capacity);

        void PlayDescend(Vector3 ropePosition, PlayableChamberId destinationChamber, bool spatial);

        void ResetSliceState();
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
    /// (or a test double) without mutating simulation state. Adaptive sinks additionally receive exact
    /// presentation context through explicit forwarding methods, keeping the controller free of audio policy.
    /// </summary>
    public sealed class VerticalSliceAudioEventAdapter : IInitializableService, IShutdownService
    {
        private IVerticalSliceAudioSink? _sink;
        private IVerticalSliceAdaptiveAudioSink? _adaptiveSink;
        private EventSubscription _subscription;

        public int PlayedCueCount { get; private set; }

        public string LastCueId { get; private set; } = string.Empty;

        public bool HasAdaptiveSink => _adaptiveSink != null;

        public void AttachSink(IVerticalSliceAudioSink? sink)
        {
            _sink = sink;
            _adaptiveSink = sink as IVerticalSliceAdaptiveAudioSink;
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
            _adaptiveSink = null;
        }

        public void SetListenerTransform(Transform listener)
        {
            _adaptiveSink?.SetListenerTransform(listener);
        }

        public void UpdateSliceContext(
            PlayableChamberId chamber,
            PlayableToolId equippedTool,
            ulong remainingGems,
            ulong totalGems,
            bool menuOpen,
            bool hatchOpen,
            bool heistComplete)
        {
            _adaptiveSink?.UpdateSliceContext(chamber, equippedTool, remainingGems, totalGems, menuOpen, hatchOpen, heistComplete);
        }

        public void SetDigging(bool digging, Vector3 position, PlayableToolId tool, float toolPower01)
        {
            _adaptiveSink?.SetDigging(digging, position, tool, toolPower01);
        }

        public void NotifyGemsCollected(
            PlayableChamberId chamber,
            PlayableToolId tool,
            ulong gemCount,
            Vector3 sourcePosition,
            Vector3 destinationPosition,
            float durationSeconds,
            int deterministicSeed)
        {
            _adaptiveSink?.NotifyGemsCollected(chamber, tool, gemCount, sourcePosition, destinationPosition, durationSeconds, deterministicSeed);
        }

        public bool TryPlayDig(Vector3 position, float pitch, PlayableToolId tool, bool spatial, float volumeScale)
        {
            if (_adaptiveSink == null)
            {
                return false;
            }

            _adaptiveSink.PlayDig(position, pitch, tool, spatial, volumeScale);
            return true;
        }

        public bool TryPlayFence(SaleReceipt receipt, Vector3 position, bool spatial)
        {
            if (_adaptiveSink == null)
            {
                return false;
            }

            _adaptiveSink.PlayFence(receipt, position, spatial);
            return true;
        }

        public void PlayChamberEmptied(PlayableChamberId chamber)
        {
            _adaptiveSink?.PlayChamberEmptied(chamber);
        }

        public bool TryPlayPurchase(string offerId, long paidCents)
        {
            if (_adaptiveSink == null)
            {
                return false;
            }

            _adaptiveSink.PlayPurchase(offerId, paidCents);
            return true;
        }

        public bool TryPlayFacetCut(string facetId, int totalCutsInStone, bool stoneComplete)
        {
            if (_adaptiveSink == null)
            {
                return false;
            }

            _adaptiveSink.PlayFacetCut(facetId, totalCutsInStone, stoneComplete);
            return true;
        }

        public bool TryPlayBagFull(ulong capacity)
        {
            if (_adaptiveSink == null)
            {
                return false;
            }

            _adaptiveSink.PlayBagFull(capacity);
            return true;
        }

        public bool TryPlayDescend(Vector3 ropePosition, PlayableChamberId destinationChamber, bool spatial)
        {
            if (_adaptiveSink == null)
            {
                return false;
            }

            _adaptiveSink.PlayDescend(ropePosition, destinationChamber, spatial);
            return true;
        }

        public void ResetSliceState()
        {
            _adaptiveSink?.ResetSliceState();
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
