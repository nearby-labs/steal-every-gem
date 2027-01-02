#nullable enable

using System;

namespace StealEveryGem.Audio
{
    public static class AudioMath
    {
        public const float MinAudibleLinearGain = 0.0001f;
        public const float MinMixerDb = -80.0f;

        public static float Clamp01(float value)
        {
            return Clamp(value, 0.0f, 1.0f);
        }

        public static float Clamp(float value, float min, float max)
        {
            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }

        public static float Lerp(float from, float to, float t)
        {
            return from + (to - from) * Clamp01(t);
        }

        public static float MoveTowards(float current, float target, float maxDelta)
        {
            float delta = target - current;
            if (Math.Abs(delta) <= maxDelta)
            {
                return target;
            }

            return current + Math.Sign(delta) * maxDelta;
        }

        public static float LinearToDecibels(float linear)
        {
            if (linear <= MinAudibleLinearGain)
            {
                return MinMixerDb;
            }

            return 20.0f * (float)Math.Log10(linear);
        }

        public static float DecibelsToLinear(float decibels)
        {
            return (float)Math.Pow(10.0, decibels / 20.0);
        }

        public static float CentsToPitch(float cents)
        {
            return (float)Math.Pow(2.0, cents / 1200.0);
        }

        public static float MidiToFrequency(int midiNote)
        {
            return 440.0f * (float)Math.Pow(2.0, (midiNote - 69) / 12.0);
        }

        public static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        public static float SoftClip(float sample)
        {
            return (float)Math.Tanh(sample);
        }

        public static float EqualPowerLeft(float pan)
        {
            double angle = (Clamp(pan, -1.0f, 1.0f) + 1.0) * Math.PI * 0.25;
            return (float)Math.Cos(angle);
        }

        public static float EqualPowerRight(float pan)
        {
            double angle = (Clamp(pan, -1.0f, 1.0f) + 1.0) * Math.PI * 0.25;
            return (float)Math.Sin(angle);
        }
    }
}
