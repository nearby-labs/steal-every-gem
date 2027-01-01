#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.VFX
{
    public readonly struct CameraImpulseSample
    {
        public CameraImpulseSample(
            Vector3 positionalOffset,
            Vector3 rotationEulerDegrees,
            float fovDeltaDegrees,
            float hitStopWeight,
            float visualSimulationSpeed,
            float shakeTrauma)
        {
            PositionalOffset = positionalOffset;
            RotationEulerDegrees = rotationEulerDegrees;
            FovDeltaDegrees = fovDeltaDegrees;
            HitStopWeight = hitStopWeight;
            VisualSimulationSpeed = visualSimulationSpeed;
            ShakeTrauma = shakeTrauma;
        }

        public static CameraImpulseSample Zero => new CameraImpulseSample(Vector3.zero, Vector3.zero, 0.0f, 0.0f, 1.0f, 0.0f);

        public Vector3 PositionalOffset { get; }

        public Vector3 RotationEulerDegrees { get; }

        public float FovDeltaDegrees { get; }

        public float HitStopWeight { get; }

        /// <summary>Presentation-only particle speed multiplier; authoritative simulation time is never changed.</summary>
        public float VisualSimulationSpeed { get; }

        public float ShakeTrauma { get; }
    }

    /// <summary>
    /// Deterministic trauma/impulse evaluator. It produces additive camera offsets and FOV deltas but intentionally
    /// does not mutate the authoritative game clock; hit-stop is a presentation-local freeze/slowdown illusion.
    /// </summary>
    public sealed class CameraImpulseController
    {
        private struct ImpulseSlot
        {
            public bool Active;
            public VfxCameraImpulseKind Kind;
            public float Strength;
            public float Duration;
            public double StartTime;
            public int Seed;
        }

        private readonly VfxTuning _tuning;
        private readonly ImpulseSlot[] _slots;

        public CameraImpulseController(VfxTuning tuning)
        {
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            _slots = new ImpulseSlot[Math.Max(1, tuning.MaxCameraImpulses)];
        }

        public int ActiveCount { get; private set; }

        public long EnqueuedCount { get; private set; }

        public void Enqueue(VfxCameraImpulseKind kind, float strength, float durationSeconds, int seed, double unscaledTime)
        {
            if (!VfxMath.IsFinite(strength) || !VfxMath.IsFinite(durationSeconds) || durationSeconds <= 0.0f)
            {
                return;
            }

            CompactExpired(unscaledTime);
            int slotIndex = FindReusableSlot();
            if (slotIndex < 0)
            {
                return;
            }

            _slots[slotIndex] = new ImpulseSlot
            {
                Active = true,
                Kind = kind,
                Strength = Mathf.Clamp(strength, 0.0f, 4.0f),
                Duration = Mathf.Clamp(durationSeconds, 0.03f, 8.0f),
                StartTime = unscaledTime,
                Seed = VfxMath.NonZeroSeed(seed)
            };
            ActiveCount++;
            EnqueuedCount++;
        }

        public CameraImpulseSample Evaluate(double unscaledTime)
        {
            CompactExpired(unscaledTime);
            float trauma = 0.0f;
            float shakeFrequency = 8.0f;
            float strongestShake = 0.0f;
            float fovDelta = 0.0f;
            float hitStop = 0.0f;
            int noiseSeed = 1;

            for (int i = 0; i < _slots.Length; i++)
            {
                ImpulseSlot slot = _slots[i];
                if (!slot.Active)
                {
                    continue;
                }

                float normalizedAge = (float)((unscaledTime - slot.StartTime) / slot.Duration);
                if (normalizedAge < 0.0f || normalizedAge >= 1.0f)
                {
                    continue;
                }

                float envelope = VfxMath.SmoothAttackRelease(normalizedAge, slot.Kind == VfxCameraImpulseKind.HitStop ? 0.06f : 0.12f);
                float weightedStrength = slot.Strength * envelope;
                switch (slot.Kind)
                {
                    case VfxCameraImpulseKind.HitStop:
                        hitStop = Mathf.Max(hitStop, Mathf.Clamp01(weightedStrength));
                        fovDelta -= _tuning.CameraHitStopFovPullbackDegrees * Mathf.Clamp01(weightedStrength);
                        break;
                    case VfxCameraImpulseKind.FovPunch:
                        fovDelta += _tuning.CameraFovPunchDegrees * weightedStrength;
                        break;
                    case VfxCameraImpulseKind.FovSurge:
                        fovDelta += _tuning.CameraFovSurgeDegrees * weightedStrength;
                        break;
                    default:
                        trauma += weightedStrength;
                        if (weightedStrength > strongestShake)
                        {
                            strongestShake = weightedStrength;
                            shakeFrequency = FrequencyFor(slot.Kind);
                            noiseSeed = slot.Seed;
                        }

                        break;
                }
            }

            trauma = Mathf.Clamp01(trauma);
            hitStop = Mathf.Clamp01(hitStop);
            float accessibilityScale = _tuning.ReduceScreenEffects ? 0.35f : 1.0f;
            float shakeCurve = trauma * trauma * accessibilityScale;
            float noiseTimeScale = 1.0f - hitStop * 0.82f;
            double noiseTime = unscaledTime * noiseTimeScale;
            float positionalAmplitude = _tuning.CameraShakeAmplitude * shakeCurve * (1.0f - hitStop * 0.55f);
            float rotationalAmplitude = _tuning.CameraShakeRotationDegrees * shakeCurve * (1.0f - hitStop * 0.45f);

            Vector3 positional = new Vector3(
                Noise1(noiseSeed, noiseTime, shakeFrequency, 0) * positionalAmplitude,
                Noise1(noiseSeed, noiseTime, shakeFrequency * 1.13f, 1) * positionalAmplitude,
                Noise1(noiseSeed, noiseTime, shakeFrequency * 0.87f, 2) * positionalAmplitude * 0.55f);
            Vector3 rotational = new Vector3(
                Noise1(noiseSeed, noiseTime, shakeFrequency * 0.71f, 3) * rotationalAmplitude,
                Noise1(noiseSeed, noiseTime, shakeFrequency * 0.79f, 4) * rotationalAmplitude,
                Noise1(noiseSeed, noiseTime, shakeFrequency * 0.53f, 5) * rotationalAmplitude * 0.7f);

            if (_tuning.ReduceScreenEffects)
            {
                fovDelta *= 0.55f;
            }

            float visualSpeed = Mathf.Lerp(1.0f, _tuning.CameraHitStopMinimumSimulationSpeed, hitStop);
            return new CameraImpulseSample(positional, rotational, fovDelta, hitStop, visualSpeed, trauma);
        }

        public float GetHitStopWeight(double unscaledTime)
        {
            return Evaluate(unscaledTime).HitStopWeight;
        }

        public void Clear()
        {
            Array.Clear(_slots, 0, _slots.Length);
            ActiveCount = 0;
        }

        private int FindReusableSlot()
        {
            int weakestIndex = -1;
            float weakestStrength = float.MaxValue;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active)
                {
                    return i;
                }

                if (_slots[i].Strength < weakestStrength)
                {
                    weakestStrength = _slots[i].Strength;
                    weakestIndex = i;
                }
            }

            if (weakestIndex >= 0)
            {
                ActiveCount--;
            }

            return weakestIndex;
        }

        private void CompactExpired(double unscaledTime)
        {
            int active = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active)
                {
                    continue;
                }

                if (unscaledTime - _slots[i].StartTime >= _slots[i].Duration)
                {
                    _slots[i] = default;
                }
                else
                {
                    active++;
                }
            }

            ActiveCount = active;
        }

        private static float FrequencyFor(VfxCameraImpulseKind kind)
        {
            switch (kind)
            {
                case VfxCameraImpulseKind.ShakeSmall:
                    return 11.0f;
                case VfxCameraImpulseKind.ShakeLarge:
                case VfxCameraImpulseKind.HatchSlam:
                    return 4.5f;
                case VfxCameraImpulseKind.LayerThump:
                    return 5.5f;
                case VfxCameraImpulseKind.BagFullNudge:
                    return 8.5f;
                case VfxCameraImpulseKind.SaleKick:
                    return 6.5f;
                case VfxCameraImpulseKind.ShakeMedium:
                default:
                    return 7.5f;
            }
        }

        private static float Noise1(int seed, double time, float frequency, int channel)
        {
            double phase = (seed & 0xFFFF) * 0.0137 + channel * 19.19;
            double x = time * frequency + phase;
            return (float)(Math.Sin(x) * 0.54 + Math.Sin(x * 1.73 + 1.31) * 0.31 + Math.Sin(x * 2.39 + 4.17) * 0.15);
        }
    }
}
