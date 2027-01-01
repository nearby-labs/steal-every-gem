#nullable enable

using System;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Slow, density/reward-driven dynamic mix logic. Attack is fast enough to preserve reward clarity;
    /// release is deliberately slow so dense cascades do not make the music pump.
    /// </summary>
    public sealed class DynamicMixController
    {
        private float _density01;
        private float _reward01;
        private float _musicDuck01;
        private float _ambienceDuck01;

        public float Density01 => _density01;

        public float Reward01 => _reward01;

        public float MusicGain { get; private set; } = 1.0f;

        public float AmbienceGain { get; private set; } = 1.0f;

        public float StingerGain { get; private set; } = 1.0f;

        public void NotifyGameplayDensity(float density01)
        {
            float clamped = AudioMath.Clamp01(density01);
            _density01 = Math.Max(_density01, clamped);
        }

        public void NotifyReward(float rewardStrength01)
        {
            float clamped = AudioMath.Clamp01(rewardStrength01);
            _reward01 = Math.Max(_reward01, clamped);
        }

        public void Reset()
        {
            _density01 = 0.0f;
            _reward01 = 0.0f;
            _musicDuck01 = 0.0f;
            _ambienceDuck01 = 0.0f;
            MusicGain = 1.0f;
            AmbienceGain = 1.0f;
            StingerGain = 1.0f;
        }

        public void Tick(float deltaSeconds)
        {
            float dt = Math.Max(0.0f, deltaSeconds);
            _density01 = AudioMath.MoveTowards(_density01, 0.0f, dt * 0.22f);
            _reward01 = AudioMath.MoveTowards(_reward01, 0.0f, dt * 0.75f);

            float targetMusicDuck = AudioMath.Clamp01(_density01 * 0.32f + _reward01 * 0.58f);
            float targetAmbienceDuck = AudioMath.Clamp01(_density01 * 0.18f + _reward01 * 0.45f);
            _musicDuck01 = MoveDuck(_musicDuck01, targetMusicDuck, dt);
            _ambienceDuck01 = MoveDuck(_ambienceDuck01, targetAmbienceDuck, dt);

            MusicGain = 1.0f - _musicDuck01 * 0.55f;
            AmbienceGain = 1.0f - _ambienceDuck01 * 0.65f;
            StingerGain = 1.0f + _reward01 * 0.08f;
        }

        private static float MoveDuck(float current, float target, float dt)
        {
            float rate = target > current ? 8.0f : 1.15f;
            return AudioMath.MoveTowards(current, target, rate * dt);
        }
    }
}
