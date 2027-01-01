using System;
using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Input-independent yaw/pitch integrator. Positive pitch looks downward in Unity's
    /// X-axis convention, so upward mouse motion subtracts pitch unless inverted.
    /// </summary>
    [Serializable]
    public sealed class PlayerLookState
    {
        public float YawDegrees;
        public float PitchDegrees;

        public Vector2 LastAppliedDeltaDegrees { get; private set; }

        public Quaternion BodyRotation => SpikeQuaternionMath.EulerDegrees(0f, YawDegrees, 0f);
        public Quaternion CameraLocalRotation => SpikeQuaternionMath.EulerDegrees(PitchDegrees, 0f, 0f);

        public void ResetLook(float yawDegrees = 0f, float pitchDegrees = 0f)
        {
            YawDegrees = NormalizeAngle(yawDegrees);
            PitchDegrees = pitchDegrees;
            LastAppliedDeltaDegrees = Vector2.zero;
        }

        public void Apply(in PlayerInputFrame input, PlayerLookTuning tuning, float deltaTime)
        {
            if (tuning == null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            tuning.Sanitize();
            float xDegrees = input.MouseLookDelta.x * tuning.MouseDegreesPerPixel
                + input.StickLook.x * tuning.StickDegreesPerSecond * deltaTime;
            float yDegrees = input.MouseLookDelta.y * tuning.MouseDegreesPerPixel
                + input.StickLook.y * tuning.StickDegreesPerSecond * deltaTime;

            if (tuning.InvertX)
            {
                xDegrees = -xDegrees;
            }

            if (!tuning.InvertY)
            {
                yDegrees = -yDegrees;
            }

            float oldPitch = PitchDegrees;
            YawDegrees = NormalizeAngle(YawDegrees + xDegrees);
            PitchDegrees = Mathf.Clamp(PitchDegrees + yDegrees, tuning.MinPitchDegrees, tuning.MaxPitchDegrees);
            LastAppliedDeltaDegrees = new Vector2(xDegrees, PitchDegrees - oldPitch);
        }

        public static float NormalizeAngle(float degrees)
        {
            return Mathf.Repeat(degrees + 180f, 360f) - 180f;
        }
    }
}
