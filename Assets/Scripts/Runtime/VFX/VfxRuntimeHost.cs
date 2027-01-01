#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Scene-side composition adapter for the VFX lane. It drains deterministic presentation commands once per frame
    /// and dispatches them to bounded pooled visual systems; it owns no gameplay state or rules.
    /// </summary>
    public sealed class VfxRuntimeHost : MonoBehaviour
    {
        private VfxEventDirector _director = null!;
        private VfxTuning _tuning = null!;
        private VfxBurstVisualSystem _bursts = null!;
        private GemStreamVisualSystem _streams = null!;
        private ShockwaveRingVisualSystem _rings = null!;
        private HatchRevealVisualSystem _hatch = null!;
        private MachineVfxVisualSystem _machines = null!;
        private GameFeelCameraRig _cameraRig = null!;
        private bool _initialized;
        private double _lastScaledTime;
        private double _nextCameraBindAttempt;

        public VfxBurstVisualSystem Bursts => _bursts;

        public GemStreamVisualSystem Streams => _streams;

        public ShockwaveRingVisualSystem Rings => _rings;

        public HatchRevealVisualSystem Hatch => _hatch;

        public MachineVfxVisualSystem Machines => _machines;

        public GameFeelCameraRig CameraRig => _cameraRig;

        public void Initialize(VfxEventDirector director, VfxTuning tuning)
        {
            if (_initialized)
            {
                return;
            }

            _director = director ?? throw new ArgumentNullException(nameof(director));
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            _bursts = CreateSystem<VfxBurstVisualSystem>("Burst Particle Pools");
            _streams = CreateSystem<GemStreamVisualSystem>("Instanced Gem Streams");
            _rings = CreateSystem<ShockwaveRingVisualSystem>("Shockwave Rings");
            _hatch = CreateSystem<HatchRevealVisualSystem>("Hatch Reveals");
            _machines = CreateSystem<MachineVfxVisualSystem>("Machine Feedback");
            _bursts.Initialize(tuning);
            _streams.Initialize(tuning);
            _rings.Initialize(tuning);
            _hatch.Initialize(tuning);
            _machines.Initialize(tuning, _bursts);
            _cameraRig = gameObject.AddComponent<GameFeelCameraRig>();
            _cameraRig.Initialize(director.CameraImpulses, director);
            _cameraRig.ReduceScreenEffects = tuning.ReduceScreenEffects;
            _lastScaledTime = director.CurrentScaledTime;
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            double scaledTime = _director.CurrentScaledTime;
            double unscaledTime = _director.CurrentUnscaledTime;
            double deltaSeconds = Math.Max(0.0, scaledTime - _lastScaledTime);
            _lastScaledTime = scaledTime;

            DrainCommands(scaledTime);
            _streams.UpdateVisuals(scaledTime);
            _rings.UpdateVisuals(scaledTime);
            _hatch.UpdateVisuals(scaledTime);
            _machines.UpdateVisuals(scaledTime, deltaSeconds);

            if (unscaledTime >= _nextCameraBindAttempt)
            {
                _cameraRig.TryAutoBind();
                _nextCameraBindAttempt = unscaledTime + 0.5;
            }

            float visualSpeed = _director.CameraImpulses.Evaluate(unscaledTime).VisualSimulationSpeed;
            if (_tuning.ReduceScreenEffects)
            {
                visualSpeed = Mathf.Lerp(1.0f, visualSpeed, 0.65f);
            }

            _bursts.SetVisualSimulationSpeed(visualSpeed);
        }

        private void DrainCommands(double scaledTime)
        {
            while (_director.TryDequeueCommand(out VfxCommand command))
            {
                switch (command.Kind)
                {
                    case VfxCommandKind.BeginGemStream:
                        _streams.Begin(command, scaledTime);
                        break;
                    case VfxCommandKind.EndGemStream:
                        _streams.End(command.StreamId);
                        break;
                    case VfxCommandKind.SpawnBurst:
                        _bursts.Emit(command);
                        break;
                    case VfxCommandKind.CraterPulse:
                        _rings.TriggerCrater(command, scaledTime);
                        EmitCompanionBurst(command, VfxBurstKind.ExcavationDust, 0.82f, 19);
                        break;
                    case VfxCommandKind.LayerSpectacle:
                        _rings.TriggerLayerSpectacle(command, scaledTime);
                        EmitCompanionBurst(command, VfxBurstKind.LayerSpectacle, 1.0f, 23);
                        break;
                    case VfxCommandKind.HatchReveal:
                        _hatch.Trigger(command, scaledTime);
                        _rings.TriggerHatchShockwave(command, scaledTime);
                        EmitCompanionBurst(command, VfxBurstKind.HatchDust, 1.0f, 29);
                        break;
                    case VfxCommandKind.MachineState:
                        _machines.HandleState(command, scaledTime);
                        break;
                    case VfxCommandKind.MachineProcessed:
                        _machines.HandleProcessed(command, scaledTime);
                        break;
                }
            }
        }

        private void EmitCompanionBurst(in VfxCommand source, VfxBurstKind kind, float scaleMultiplier, int seedOffset)
        {
            Color32 tint = source.Tint;
            if (tint.a == 0)
            {
                tint = kind == VfxBurstKind.HatchDust ? new Color32(255, 207, 112, 255) : new Color32(148, 205, 255, 255);
            }

            VfxCommand burst = VfxCommand.SpawnBurst(
                kind,
                source.Position,
                source.Normal,
                Mathf.Max(0.15f, source.Scale * scaleMultiplier),
                Mathf.Max(0.25f, source.Intensity),
                tint,
                source.GemCount,
                source.Seed + seedOffset,
                source.Priority);
            _bursts.Emit(burst);
        }

        private T CreateSystem<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }
    }
}
