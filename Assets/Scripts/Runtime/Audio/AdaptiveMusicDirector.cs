#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Audio
{
    public enum MusicLayerId
    {
        Pulse = 0,
        Pluck = 1,
        Groove = 2,
        Machinery = 3,
        Sparkle = 4,
        Finale = 5
    }

    /// <summary>Presentation input for adaptive music. Values are normalized except chamber/tool tier.</summary>
    public struct AdaptiveMusicContext
    {
        public ChamberId Chamber;
        public int ActiveToolTier;
        public float CollectionRate01;
        public float Automation01;
        public float RemainingGems01;
        public float RecentReward01;
        public bool IsMenu;
        public bool IsPaused;
        public bool CompletionHush;

        public static AdaptiveMusicContext CreateDefault()
        {
            return new AdaptiveMusicContext
            {
                Chamber = ChamberId.Vault,
                ActiveToolTier = 0,
                CollectionRate01 = 0.0f,
                Automation01 = 0.0f,
                RemainingGems01 = 1.0f,
                RecentReward01 = 0.0f,
                IsMenu = false,
                IsPaused = false,
                CompletionHush = false
            };
        }
    }

    /// <summary>
    /// Allocation-free vertical-layer music logic. Targets are recalculated every tick while the player applies them
    /// only on bar boundaries except for intentional completion hushes.
    /// </summary>
    public sealed class AdaptiveMusicDirector
    {
        public const int LayerCount = 6;

        private readonly float[] _targetGains = new float[LayerCount];
        private readonly float[] _currentGains = new float[LayerCount];
        private readonly float[] _scratch = new float[LayerCount];

        public float GetTargetGain(MusicLayerId layer)
        {
            return _targetGains[(int)layer];
        }

        public float GetCurrentGain(MusicLayerId layer)
        {
            return _currentGains[(int)layer];
        }

        public void CopyCurrentGains(float[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (destination.Length < LayerCount)
            {
                throw new ArgumentException("Destination must have at least six music layer slots.", nameof(destination));
            }

            Array.Copy(_currentGains, destination, LayerCount);
        }

        public void CopyTargetGains(float[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (destination.Length < LayerCount)
            {
                throw new ArgumentException("Destination must have at least six music layer slots.", nameof(destination));
            }

            Array.Copy(_targetGains, destination, LayerCount);
        }

        public void Reset()
        {
            Array.Clear(_targetGains, 0, LayerCount);
            Array.Clear(_currentGains, 0, LayerCount);
            Array.Clear(_scratch, 0, LayerCount);
        }

        public void Update(in AdaptiveMusicContext context, float deltaSeconds)
        {
            ComputeTargets(context);
            Advance(deltaSeconds, context.CompletionHush);
        }

        /// <summary>Recomputes target layer gains without advancing the audible smoothed state.</summary>
        public void ComputeTargets(in AdaptiveMusicContext context)
        {
            ComputeDesiredGains(context, _scratch);
            float pauseScale = context.IsPaused ? 0.38f : 1.0f;
            for (int i = 0; i < LayerCount; i++)
            {
                _targetGains[i] = _scratch[i] * pauseScale;
            }
        }

        /// <summary>Advances current audible layer gains toward the last committed targets.</summary>
        public void Advance(float deltaSeconds, bool completionHush)
        {
            for (int i = 0; i < LayerCount; i++)
            {
                float rate = _targetGains[i] > _currentGains[i] ? 0.85f : 0.55f;
                if (completionHush)
                {
                    rate = 8.0f;
                }

                _currentGains[i] = AudioMath.MoveTowards(_currentGains[i], _targetGains[i], rate * Math.Max(0.0f, deltaSeconds));
            }
        }

        internal static void ComputeDesiredGains(in AdaptiveMusicContext context, float[] destination)
        {
            if (destination.Length < LayerCount)
            {
                throw new ArgumentException("Destination must have at least six music layer slots.", nameof(destination));
            }

            for (int i = 0; i < LayerCount; i++)
            {
                destination[i] = 0.0f;
            }

            if (context.CompletionHush)
            {
                return;
            }

            float collection = AudioMath.Clamp01(context.CollectionRate01);
            float automation = AudioMath.Clamp01(context.Automation01);
            float reward = AudioMath.Clamp01(context.RecentReward01);
            float remaining = AudioMath.Clamp01(context.RemainingGems01);
            float tool01 = AudioMath.Clamp01(context.ActiveToolTier / 8.0f);
            float finaleApproach = remaining < 0.15f ? 1.0f - remaining / 0.15f : 0.0f;

            if (context.IsMenu)
            {
                destination[(int)MusicLayerId.Pulse] = 0.14f;
                destination[(int)MusicLayerId.Pluck] = 0.38f;
                return;
            }

            switch (context.Chamber)
            {
                case ChamberId.Strongroom:
                    destination[(int)MusicLayerId.Pulse] = 0.52f;
                    destination[(int)MusicLayerId.Pluck] = 0.24f + collection * 0.14f;
                    destination[(int)MusicLayerId.Groove] = 0.34f + collection * 0.28f + tool01 * 0.12f;
                    destination[(int)MusicLayerId.Machinery] = 0.28f + automation * 0.46f;
                    destination[(int)MusicLayerId.Sparkle] = 0.06f + reward * 0.16f;
                    break;
                case ChamberId.Hoard:
                    destination[(int)MusicLayerId.Pulse] = 0.45f;
                    destination[(int)MusicLayerId.Pluck] = 0.2f + collection * 0.1f;
                    destination[(int)MusicLayerId.Groove] = 0.28f + collection * 0.22f;
                    destination[(int)MusicLayerId.Machinery] = 0.34f + automation * 0.32f;
                    destination[(int)MusicLayerId.Sparkle] = 0.24f + automation * 0.32f + reward * 0.18f;
                    break;
                case ChamberId.Vault:
                default:
                    destination[(int)MusicLayerId.Pulse] = 0.58f;
                    destination[(int)MusicLayerId.Pluck] = 0.38f + collection * 0.18f;
                    destination[(int)MusicLayerId.Groove] = 0.16f + collection * 0.42f + tool01 * 0.18f;
                    destination[(int)MusicLayerId.Machinery] = 0.04f + automation * 0.22f;
                    destination[(int)MusicLayerId.Sparkle] = 0.05f + reward * 0.18f + finaleApproach * 0.12f;
                    break;
            }

            destination[(int)MusicLayerId.Finale] = AudioMath.Clamp01(finaleApproach * 0.55f + reward * 0.18f);
            for (int i = 0; i < LayerCount; i++)
            {
                destination[i] = AudioMath.Clamp01(destination[i]);
            }
        }
    }
}
