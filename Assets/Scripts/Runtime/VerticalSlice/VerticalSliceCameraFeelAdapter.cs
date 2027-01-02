#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Player.Spike;
using UnityEngine;

namespace StealEveryGem.VerticalSlice
{
    public interface IVerticalSliceCameraImpulseSink
    {
        void AddKick(Vector3 positionImpulse, Vector3 rotationImpulseDegreesPerSecond, float fovImpulseDegreesPerSecond);
    }

    public sealed class FirstPersonCameraFeelImpulseSink : IVerticalSliceCameraImpulseSink
    {
        private readonly FirstPersonCameraFeel _cameraFeel;

        public FirstPersonCameraFeelImpulseSink(FirstPersonCameraFeel cameraFeel)
        {
            _cameraFeel = cameraFeel ?? throw new ArgumentNullException(nameof(cameraFeel));
        }

        public void AddKick(Vector3 positionImpulse, Vector3 rotationImpulseDegreesPerSecond, float fovImpulseDegreesPerSecond)
        {
            if (_cameraFeel != null)
            {
                _cameraFeel.AddKick(positionImpulse, rotationImpulseDegreesPerSecond, fovImpulseDegreesPerSecond);
            }
        }
    }

    public static class VerticalSliceCameraImpulses
    {
        public const string DigClick = "vertical_slice.dig.click";
        public const string DigHold = "vertical_slice.dig.hold";
        public const string Fence = "vertical_slice.fence";
        public const string Purchase = "vertical_slice.purchase";
        public const string Descend = "vertical_slice.descend";
    }

    /// <summary>
    /// Subscribes to Core CameraImpulseRequestedEvent and translates gameplay impulses into subtle
    /// FirstPersonCameraFeel kicks.
    /// </summary>
    public sealed class VerticalSliceCameraFeelAdapter : IInitializableService, IShutdownService
    {
        private IVerticalSliceCameraImpulseSink? _sink;
        private EventSubscription _subscription;

        public int AppliedImpulseCount { get; private set; }

        public string LastImpulseId { get; private set; } = string.Empty;

        public bool ReducedMotion { get; set; }

        public void AttachSink(IVerticalSliceCameraImpulseSink? sink)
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
            _subscription = context.Events.Subscribe<CameraImpulseRequestedEvent>(HandleImpulseRequested);
        }

        public void Shutdown()
        {
            _subscription.Dispose();
            _sink = null;
        }

        private void HandleImpulseRequested(CameraImpulseRequestedEvent request)
        {
            if (ReducedMotion || _sink == null || string.IsNullOrEmpty(request.ImpulseId))
            {
                return;
            }

            float strength = request.Strength > 0f && float.IsFinite(request.Strength) ? request.Strength : 1f;
            if (strength > 2.5f)
            {
                strength = 2.5f;
            }

            switch (request.ImpulseId)
            {
                case VerticalSliceCameraImpulses.DigClick:
                    _sink.AddKick(
                        new Vector3(0f, -0.012f * strength, -0.018f * strength),
                        new Vector3(-4.5f * strength, 0f, 0.8f * strength),
                        1.4f * strength);
                    break;
                case VerticalSliceCameraImpulses.DigHold:
                    _sink.AddKick(
                        new Vector3(0f, -0.004f * strength, -0.006f * strength),
                        new Vector3(-1.4f * strength, 0f, 0.35f * strength),
                        0.45f * strength);
                    break;
                case VerticalSliceCameraImpulses.Fence:
                    _sink.AddKick(
                        new Vector3(0f, -0.016f * strength, -0.012f * strength),
                        new Vector3(-2.6f * strength, 0f, 0f),
                        1.8f * strength);
                    break;
                case VerticalSliceCameraImpulses.Purchase:
                    _sink.AddKick(
                        new Vector3(0f, 0.008f * strength, 0f),
                        new Vector3(-1.8f * strength, 0f, 0f),
                        1.2f * strength);
                    break;
                case VerticalSliceCameraImpulses.Descend:
                    _sink.AddKick(
                        new Vector3(0f, -0.028f * strength, 0f),
                        new Vector3(3.2f * strength, 0f, 0f),
                        2.4f * strength);
                    break;
                default:
                    return;
            }

            LastImpulseId = request.ImpulseId;
            AppliedImpulseCount++;
        }
    }
}
