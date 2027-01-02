using System;
using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    [Serializable]
    public sealed class PlayerLookTuning
    {
        [Min(0f)] public float MouseDegreesPerPixel = 0.11f;
        [Min(0f)] public float StickDegreesPerSecond = 165f;
        public bool InvertX;
        public bool InvertY;
        public float MinPitchDegrees = -86f;
        public float MaxPitchDegrees = 86f;

        public void Sanitize()
        {
            MouseDegreesPerPixel = Mathf.Max(0f, MouseDegreesPerPixel);
            StickDegreesPerSecond = Mathf.Max(0f, StickDegreesPerSecond);
            MinPitchDegrees = Mathf.Clamp(MinPitchDegrees, -89.9f, 89.9f);
            MaxPitchDegrees = Mathf.Clamp(MaxPitchDegrees, -89.9f, 89.9f);
            if (MinPitchDegrees > MaxPitchDegrees)
            {
                float minimum = MinPitchDegrees;
                MinPitchDegrees = MaxPitchDegrees;
                MaxPitchDegrees = minimum;
            }
        }
    }
}
