#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Player.CameraFeel
{
    /// <summary>Central camera-feel tuning. The reference default FOV evidence is 80.</summary>
    [Serializable]
    public sealed class PlayerCameraTuning
    {
        [Range(45.0f, 120.0f)] public float BaseFov = 80.0f;
        [Min(0.0f)] public float SprintFovAdd = 3.5f;
        [Min(0.0f)] public float SpeedForFullSprintFov = 6.8f;
        [Min(0.0f)] public float BobFrequency = 8.2f;
        [Min(0.0f)] public float BobVerticalAmplitude = 0.026f;
        [Min(0.0f)] public float BobLateralAmplitude = 0.016f;
        [Range(0.0f, 1.0f)] public float CrouchBobMultiplier = 0.55f;
        [Min(0.0f)] public float BobReturnSpeed = 8.0f;
        [Min(0.0f)] public float ImpulsePitchDegrees = 0.85f;
        [Min(0.0f)] public float ImpulseYawDegrees = 0.45f;
        [Min(0.0f)] public float ImpulseFovDegrees = 1.1f;
        [Min(0.1f)] public float ImpulseShakeFrequency = 24.0f;
        [Min(0.1f)] public float ImpulseNoiseFrequency = 11.0f;
        [Min(0.0f)] public float MaximumImpulseStrength = 1.5f;

        public static PlayerCameraTuning CreateDefault()
        {
            return new PlayerCameraTuning();
        }

        public bool Validate()
        {
            return Finite(BaseFov) && BaseFov >= 45.0f && BaseFov <= 120.0f &&
                   FiniteNonNegative(SprintFovAdd) && FinitePositive(SpeedForFullSprintFov) &&
                   FiniteNonNegative(BobFrequency) && FiniteNonNegative(BobVerticalAmplitude) && FiniteNonNegative(BobLateralAmplitude) &&
                   CrouchBobMultiplier >= 0.0f && CrouchBobMultiplier <= 1.0f && FiniteNonNegative(BobReturnSpeed) &&
                   FiniteNonNegative(ImpulsePitchDegrees) && FiniteNonNegative(ImpulseYawDegrees) && FiniteNonNegative(ImpulseFovDegrees) &&
                   FinitePositive(ImpulseShakeFrequency) && FinitePositive(ImpulseNoiseFrequency) && FiniteNonNegative(MaximumImpulseStrength);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool FinitePositive(float value) => Finite(value) && value > 0.0f;

        private static bool FiniteNonNegative(float value) => Finite(value) && value >= 0.0f;
    }

    public readonly struct PlayerCameraFrame
    {
        public PlayerCameraFrame(Vector3 localPositionOffset, Vector3 localEulerOffset, float fovOffset)
        {
            LocalPositionOffset = localPositionOffset;
            LocalEulerOffset = localEulerOffset;
            FovOffset = fovOffset;
        }

        public Vector3 LocalPositionOffset { get; }

        public Vector3 LocalEulerOffset { get; }

        public float FovOffset { get; }

        public static PlayerCameraFrame Zero => new PlayerCameraFrame(Vector3.zero, Vector3.zero, 0.0f);
    }

    /// <summary>
    /// Fixed-memory deterministic camera feel evaluator. Impulses use stable string hashes as seeds rather than
    /// UnityEngine.Random, so replaying the same event stream reproduces the same presentation motion.
    /// </summary>
    public sealed class PlayerCameraFeel
    {
        private const int MaxImpulses = 8;

        private readonly PlayerCameraTuning _tuning;
        private readonly ImpulseSlot[] _impulses = new ImpulseSlot[MaxImpulses];
        private float _bobPhase;
        private Vector2 _bobOffset;

        public PlayerCameraFeel(PlayerCameraTuning tuning)
        {
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            if (!_tuning.Validate())
            {
                throw new InvalidOperationException("Player camera tuning is invalid.");
            }
        }

        public int ActiveImpulseCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _impulses.Length; i++)
                {
                    if (_impulses[i].Active)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public void AddImpulse(string impulseId, float strength, float durationSeconds)
        {
            if (durationSeconds <= 0.0f || strength == 0.0f || float.IsNaN(strength) || float.IsNaN(durationSeconds))
            {
                return;
            }

            int slot = -1;
            int oldest = 0;
            float oldestElapsed = -1.0f;
            for (int i = 0; i < _impulses.Length; i++)
            {
                if (!_impulses[i].Active)
                {
                    slot = i;
                    break;
                }

                if (_impulses[i].Elapsed > oldestElapsed)
                {
                    oldestElapsed = _impulses[i].Elapsed;
                    oldest = i;
                }
            }

            if (slot < 0)
            {
                slot = oldest;
            }

            _impulses[slot] = new ImpulseSlot(
                true,
                StableHash(impulseId),
                Mathf.Clamp(strength, -_tuning.MaximumImpulseStrength, _tuning.MaximumImpulseStrength),
                durationSeconds,
                0.0f);
        }

        public PlayerCameraFrame Evaluate(double deltaTime, float planarSpeed, bool grounded, float crouchAmount)
        {
            if (deltaTime <= 0.0 || double.IsNaN(deltaTime) || double.IsInfinity(deltaTime))
            {
                return PlayerCameraFrame.Zero;
            }

            float dt = (float)deltaTime;
            float speed01 = Mathf.Clamp01(planarSpeed / _tuning.SpeedForFullSprintFov);
            float bobScale = (1.0f - crouchAmount) + _tuning.CrouchBobMultiplier * crouchAmount;
            if (grounded && planarSpeed > 0.15f)
            {
                _bobPhase += dt * _tuning.BobFrequency * Mathf.Lerp(0.65f, 1.25f, speed01);
            }
            else
            {
                _bobOffset = Vector2.MoveTowards(_bobOffset, Vector2.zero, _tuning.BobReturnSpeed * dt * 0.01f);
            }

            float bobX = Mathf.Sin(_bobPhase) * _tuning.BobLateralAmplitude * speed01 * bobScale;
            float bobY = Mathf.Abs(Mathf.Sin(_bobPhase * 0.5f + Mathf.PI * 0.5f)) * _tuning.BobVerticalAmplitude * speed01 * bobScale;
            if (grounded && planarSpeed > 0.15f)
            {
                _bobOffset = new Vector2(bobX, bobY);
            }

            float pitch = 0.0f;
            float yaw = 0.0f;
            float fovImpulse = 0.0f;
            for (int i = 0; i < _impulses.Length; i++)
            {
                if (!_impulses[i].Active)
                {
                    continue;
                }

                ImpulseSlot impulse = _impulses[i];
                impulse.Elapsed += dt;
                if (impulse.Elapsed >= impulse.Duration)
                {
                    _impulses[i] = default;
                    continue;
                }

                float t = impulse.Elapsed / impulse.Duration;
                float envelope = (1.0f - t) * (1.0f - t);
                float phaseA = impulse.Seed % 1024 * 0.01f;
                float phaseB = impulse.Seed % 2048 * 0.013f;
                float noisePitch = Mathf.Sin(impulse.Elapsed * _tuning.ImpulseShakeFrequency + phaseA) +
                                   0.45f * Mathf.Sin(impulse.Elapsed * _tuning.ImpulseNoiseFrequency + phaseB);
                float noiseYaw = Mathf.Cos(impulse.Elapsed * (_tuning.ImpulseShakeFrequency * 0.83f) + phaseB) +
                                 0.35f * Mathf.Sin(impulse.Elapsed * (_tuning.ImpulseNoiseFrequency * 1.31f) + phaseA);
                pitch += noisePitch * impulse.Strength * envelope * _tuning.ImpulsePitchDegrees;
                yaw += noiseYaw * impulse.Strength * envelope * _tuning.ImpulseYawDegrees;
                fovImpulse += impulse.Strength * envelope * _tuning.ImpulseFovDegrees;
                _impulses[i] = impulse;
            }

            float sprintFov = speed01 * _tuning.SprintFovAdd;
            return BuildFrame(_bobOffset.x, _bobOffset.y, pitch, yaw, sprintFov + fovImpulse);
        }

        public void Reset()
        {
            for (int i = 0; i < _impulses.Length; i++)
            {
                _impulses[i] = default;
            }

            _bobPhase = 0.0f;
            _bobOffset = Vector2.zero;
        }

        private PlayerCameraFrame BuildFrame(float bobX, float bobY, float pitch, float yaw, float fov)
        {
            return new PlayerCameraFrame(
                new Vector3(bobX, bobY, 0.0f),
                new Vector3(pitch, yaw, 0.0f),
                fov);
        }

        private static int StableHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261u;
                if (!string.IsNullOrEmpty(value))
                {
                    for (int i = 0; i < value.Length; i++)
                    {
                        hash ^= value[i];
                        hash *= 16777619u;
                    }
                }

                return (int)(hash & 0x7FFFFFFFu);
            }
        }

        private struct ImpulseSlot
        {
            public ImpulseSlot(bool active, int seed, float strength, float duration, float elapsed)
            {
                Active = active;
                Seed = seed;
                Strength = strength;
                Duration = duration;
                Elapsed = elapsed;
            }

            public bool Active;
            public int Seed;
            public float Strength;
            public float Duration;
            public float Elapsed;
        }
    }
}
