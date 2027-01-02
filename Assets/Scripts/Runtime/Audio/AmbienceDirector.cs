#nullable enable

using System;
using StealEveryGem.Core.Random;
using StealEveryGem.Data;

namespace StealEveryGem.Audio
{
    public enum AmbienceZoneId
    {
        Lobby = 0,
        Vault = 1,
        Strongroom = 2,
        Hoard = 3
    }

    public struct AmbienceContext
    {
        public ChamberId Chamber;
        public float DescendDepth01;
        public bool IsMenu;
        public bool IsPaused;
        public bool HatchOpen;

        public static AmbienceContext CreateDefault()
        {
            return new AmbienceContext
            {
                Chamber = ChamberId.Vault,
                DescendDepth01 = 0.0f,
                IsMenu = false,
                IsPaused = false,
                HatchOpen = false
            };
        }
    }

    /// <summary>Depth and chamber-based crossfade logic for the four ambience beds.</summary>
    public sealed class AmbienceDirector
    {
        public const int ZoneCount = 4;

        private readonly float[] _targetWeights = new float[ZoneCount];
        private readonly float[] _currentWeights = new float[ZoneCount];
        private readonly float[] _scratch = new float[ZoneCount];

        public float HatchOcclusion01 { get; private set; }

        public float GetTargetWeight(AmbienceZoneId zone)
        {
            return _targetWeights[(int)zone];
        }

        public float GetCurrentWeight(AmbienceZoneId zone)
        {
            return _currentWeights[(int)zone];
        }

        public void CopyCurrentWeights(float[] destination)
        {
            if (destination.Length < ZoneCount)
            {
                throw new ArgumentException("Destination must have four ambience slots.", nameof(destination));
            }

            Array.Copy(_currentWeights, destination, ZoneCount);
        }

        public void Reset()
        {
            Array.Clear(_targetWeights, 0, ZoneCount);
            Array.Clear(_currentWeights, 0, ZoneCount);
            Array.Clear(_scratch, 0, ZoneCount);
            HatchOcclusion01 = 0.0f;
        }

        public void Update(in AmbienceContext context, float deltaSeconds)
        {
            ComputeDesiredWeights(context, _scratch);
            float pauseScale = context.IsPaused ? 0.45f : 1.0f;
            for (int i = 0; i < ZoneCount; i++)
            {
                _targetWeights[i] = _scratch[i] * pauseScale;
                float rate = _targetWeights[i] > _currentWeights[i] ? 0.55f : 0.38f;
                _currentWeights[i] = AudioMath.MoveTowards(_currentWeights[i], _targetWeights[i], rate * Math.Max(0.0f, deltaSeconds));
            }

            float targetOcclusion = context.HatchOpen ? 0.0f : AudioMath.Clamp01(context.DescendDepth01 * 0.7f);
            HatchOcclusion01 = AudioMath.MoveTowards(HatchOcclusion01, targetOcclusion, Math.Max(0.0f, deltaSeconds) * 0.8f);
        }

        internal static void ComputeDesiredWeights(in AmbienceContext context, float[] destination)
        {
            if (destination.Length < ZoneCount)
            {
                throw new ArgumentException("Destination must have four ambience slots.", nameof(destination));
            }

            for (int i = 0; i < ZoneCount; i++)
            {
                destination[i] = 0.0f;
            }

            float depth = AudioMath.Clamp01(context.DescendDepth01);
            if (context.IsMenu)
            {
                destination[(int)AmbienceZoneId.Lobby] = 0.7f;
                return;
            }

            switch (context.Chamber)
            {
                case ChamberId.Strongroom:
                    destination[(int)AmbienceZoneId.Strongroom] = 0.86f;
                    destination[(int)AmbienceZoneId.Vault] = 0.12f * (1.0f - depth);
                    destination[(int)AmbienceZoneId.Lobby] = 0.05f * (1.0f - depth);
                    break;
                case ChamberId.Hoard:
                    destination[(int)AmbienceZoneId.Hoard] = 0.92f;
                    destination[(int)AmbienceZoneId.Strongroom] = 0.1f * (1.0f - depth);
                    break;
                case ChamberId.Vault:
                default:
                    destination[(int)AmbienceZoneId.Vault] = 0.78f + depth * 0.12f;
                    destination[(int)AmbienceZoneId.Lobby] = 0.48f * (1.0f - depth);
                    break;
            }
        }
    }

    /// <summary>Seeded non-clockwork scheduler for sparse ambient detail emitters.</summary>
    public sealed class AmbientOneShotScheduler
    {
        private readonly XorShift64Random _random;
        private double _nextTime;

        public AmbientOneShotScheduler(ulong seed)
        {
            _random = new XorShift64Random(seed == 0UL ? 0xA0761D6478BD642FUL : seed);
            _nextTime = 2.0;
        }

        public void Reset(double nowSeconds)
        {
            _nextTime = nowSeconds + NextInterval();
        }

        public bool TryConsumeDue(double nowSeconds, float intensity01, out string cueId)
        {
            if (nowSeconds < _nextTime)
            {
                cueId = string.Empty;
                return false;
            }

            _nextTime = nowSeconds + NextInterval() / Math.Max(0.35f, 0.45f + AudioMath.Clamp01(intensity01));
            int pick = _random.NextInt32(0, 100);
            if (pick < 34)
            {
                cueId = AudioCueIds.AmbienceMetalTick;
            }
            else if (pick < 64)
            {
                cueId = AudioCueIds.AmbienceGemSettle;
            }
            else if (pick < 84)
            {
                cueId = AudioCueIds.AmbiencePipeKnock;
            }
            else
            {
                cueId = AudioCueIds.AmbienceValveServo;
            }

            return true;
        }

        private double NextInterval()
        {
            return 4.0 + _random.NextDouble() * 9.0;
        }
    }
}
