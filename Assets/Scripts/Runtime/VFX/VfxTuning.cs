#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Code-owned baseline tuning for presentation feedback. These values are deliberately centralized so the
    /// data/tuning lane can replace them with authored assets without changing event translation or render code.
    /// </summary>
    [Serializable]
    public sealed class VfxTuning
    {
        public int CommandBufferCapacity = 512;
        public int MaxConcurrentStreams = 32;
        public int MaxStreamGemInstances = 96;
        public int StreamArcSegments = 20;
        public float StreamGemBaseScale = 0.085f;
        public float StreamArcHeight = 1.8f;
        public float StreamCountReference = 10000.0f;
        public float StreamMinimumDuration = 0.22f;
        public float StreamMaximumDuration = 4.0f;

        public int MaxTrackedMachines = 128;
        public float MachinePulseBudgetPerSecond = 8.0f;
        public float MachineActivePulseInterval = 0.9f;
        public bool EmitMachineTransferStreams = true;
        public bool EmitExcavationBursts = true;
        public bool AutoCreateRuntimeHost = true;

        public int GenericBurstPoolSize = 4;
        public int ScoopBurstPoolSize = 5;
        public int VacuumBurstPoolSize = 5;
        public int SparkleBurstPoolSize = 6;
        public int ClatterBurstPoolSize = 8;
        public int ExcavationDustPoolSize = 5;
        public int SalePourPoolSize = 3;
        public int MachineBurstPoolSize = 8;
        public int SpectacleBurstPoolSize = 5;
        public int ShockwaveRingPoolSize = 14;
        public int HatchShaftPoolSize = 2;

        public float CountIntensityReference = 4096.0f;
        public float MinimumEffectIntensity = 0.12f;
        public float MaximumEffectIntensity = 1.0f;
        public float MaximumEffectScale = 8.0f;
        public float GlobalIntensity = 1.0f;
        public bool ReduceFlashing;
        public bool ReduceScreenEffects;

        public int MaxCameraImpulses = 24;
        public float CameraShakeAmplitude = 0.16f;
        public float CameraShakeRotationDegrees = 1.8f;
        public float CameraFovPunchDegrees = 4.0f;
        public float CameraFovSurgeDegrees = 9.0f;
        public float CameraHitStopFovPullbackDegrees = 2.5f;
        public float CameraHitStopMinimumSimulationSpeed = 0.35f;

        public float CraterRingLifetime = 0.75f;
        public float LayerRingLifetime = 1.5f;
        public float HatchShaftLifetime = 2.4f;
        public float LayerSpectacleScale = 12.0f;
        public float HatchRevealScale = 7.0f;
        public float SalePourCameraStrength = 0.2f;

        public static VfxTuning CreateDefault()
        {
            return new VfxTuning();
        }

        public float ClampIntensity(float intensity)
        {
            if (float.IsNaN(intensity) || float.IsInfinity(intensity))
            {
                return MinimumEffectIntensity;
            }

            return Math.Min(MaximumEffectIntensity, Math.Max(MinimumEffectIntensity, intensity * GlobalIntensity));
        }

        public float ClampScale(float scale)
        {
            if (float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0.0f)
            {
                return 1.0f;
            }

            return Math.Min(MaximumEffectScale, scale);
        }

        public bool Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            Require(errors, CommandBufferCapacity >= 64, "CommandBufferCapacity must be at least 64.");
            Require(errors, MaxConcurrentStreams > 0 && MaxConcurrentStreams <= 256, "MaxConcurrentStreams must be in 1-256.");
            Require(errors, MaxStreamGemInstances > 0 && MaxStreamGemInstances <= 512, "MaxStreamGemInstances must be in 1-512.");
            Require(errors, StreamArcSegments >= 4 && StreamArcSegments <= 64, "StreamArcSegments must be in 4-64.");
            RequirePositiveFinite(errors, StreamGemBaseScale, nameof(StreamGemBaseScale));
            RequirePositiveFinite(errors, StreamArcHeight, nameof(StreamArcHeight));
            RequirePositiveFinite(errors, StreamCountReference, nameof(StreamCountReference));
            RequirePositiveFinite(errors, StreamMinimumDuration, nameof(StreamMinimumDuration));
            Require(errors, StreamMaximumDuration >= StreamMinimumDuration, "StreamMaximumDuration must be >= StreamMinimumDuration.");
            Require(errors, MaxTrackedMachines > 0 && MaxTrackedMachines <= 512, "MaxTrackedMachines must be in 1-512.");
            RequirePositiveFinite(errors, MachinePulseBudgetPerSecond, nameof(MachinePulseBudgetPerSecond));
            RequirePositiveFinite(errors, MachineActivePulseInterval, nameof(MachineActivePulseInterval));
            RequireNonNegative(errors, GenericBurstPoolSize, nameof(GenericBurstPoolSize));
            RequireNonNegative(errors, ScoopBurstPoolSize, nameof(ScoopBurstPoolSize));
            RequireNonNegative(errors, VacuumBurstPoolSize, nameof(VacuumBurstPoolSize));
            RequireNonNegative(errors, SparkleBurstPoolSize, nameof(SparkleBurstPoolSize));
            RequireNonNegative(errors, ClatterBurstPoolSize, nameof(ClatterBurstPoolSize));
            RequireNonNegative(errors, ExcavationDustPoolSize, nameof(ExcavationDustPoolSize));
            RequireNonNegative(errors, SalePourPoolSize, nameof(SalePourPoolSize));
            RequireNonNegative(errors, MachineBurstPoolSize, nameof(MachineBurstPoolSize));
            RequireNonNegative(errors, SpectacleBurstPoolSize, nameof(SpectacleBurstPoolSize));
            RequireNonNegative(errors, ShockwaveRingPoolSize, nameof(ShockwaveRingPoolSize));
            Require(errors, HatchShaftPoolSize >= 0 && HatchShaftPoolSize <= 8, "HatchShaftPoolSize must be in 0-8.");
            RequirePositiveFinite(errors, CountIntensityReference, nameof(CountIntensityReference));
            Require(errors, MinimumEffectIntensity >= 0.0f && MinimumEffectIntensity <= MaximumEffectIntensity, "MinimumEffectIntensity must be in 0-MaximumEffectIntensity.");
            Require(errors, MaximumEffectIntensity <= 4.0f, "MaximumEffectIntensity must not exceed 4.");
            RequirePositiveFinite(errors, MaximumEffectScale, nameof(MaximumEffectScale));
            RequirePositiveFinite(errors, GlobalIntensity, nameof(GlobalIntensity));
            Require(errors, MaxCameraImpulses > 0 && MaxCameraImpulses <= 64, "MaxCameraImpulses must be in 1-64.");
            RequireNonNegativeFinite(errors, CameraShakeAmplitude, nameof(CameraShakeAmplitude));
            RequireNonNegativeFinite(errors, CameraShakeRotationDegrees, nameof(CameraShakeRotationDegrees));
            RequireNonNegativeFinite(errors, CameraFovPunchDegrees, nameof(CameraFovPunchDegrees));
            RequireNonNegativeFinite(errors, CameraFovSurgeDegrees, nameof(CameraFovSurgeDegrees));
            RequireNonNegativeFinite(errors, CameraHitStopFovPullbackDegrees, nameof(CameraHitStopFovPullbackDegrees));
            Require(errors, CameraHitStopMinimumSimulationSpeed >= 0.0f && CameraHitStopMinimumSimulationSpeed <= 1.0f, "CameraHitStopMinimumSimulationSpeed must be in 0-1.");
            RequirePositiveFinite(errors, CraterRingLifetime, nameof(CraterRingLifetime));
            RequirePositiveFinite(errors, LayerRingLifetime, nameof(LayerRingLifetime));
            RequirePositiveFinite(errors, HatchShaftLifetime, nameof(HatchShaftLifetime));
            RequirePositiveFinite(errors, LayerSpectacleScale, nameof(LayerSpectacleScale));
            RequirePositiveFinite(errors, HatchRevealScale, nameof(HatchRevealScale));
            RequireNonNegativeFinite(errors, SalePourCameraStrength, nameof(SalePourCameraStrength));
            return errors.Count == 0;
        }

        private static void Require(List<string> errors, bool condition, string message)
        {
            if (!condition)
            {
                errors.Add(message);
            }
        }

        private static void RequirePositiveFinite(List<string> errors, float value, string name)
        {
            if (!IsFinite(value) || value <= 0.0f)
            {
                errors.Add(name + " must be positive and finite.");
            }
        }

        private static void RequireNonNegativeFinite(List<string> errors, float value, string name)
        {
            if (!IsFinite(value) || value < 0.0f)
            {
                errors.Add(name + " must be non-negative and finite.");
            }
        }

        private static void RequireNonNegative(List<string> errors, int value, string name)
        {
            if (value < 0)
            {
                errors.Add(name + " must be non-negative.");
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
