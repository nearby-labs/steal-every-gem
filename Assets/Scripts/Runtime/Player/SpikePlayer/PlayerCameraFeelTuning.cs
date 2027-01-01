using System;
using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    [Serializable]
    public sealed class PlayerCameraFeelTuning
    {
        [Min(1f)] public float BaseFieldOfView = 72f;
        [Min(0f)] public float SprintFieldOfViewIncrease = 5.5f;
        [Min(0f)] public float FieldOfViewResponseSpeed = 8f;
        [Min(0.05f)] public float StrideLength = 1.75f;
        [Min(0f)] public float BobReferenceSpeed = 5.5f;
        [Min(0f)] public float MinimumBobSpeed = 0.35f;
        [Min(0f)] public float BobPositionAmplitude = 0.034f;
        [Min(0f)] public float BobLateralAmplitude = 0.018f;
        [Min(0f)] public float BobRotationDegrees = 0.55f;
        [Min(0f)] public float BobBlendSpeed = 9f;
        [Min(0.5f)] public float KickSpringFrequency = 8f;
        [Range(0.05f, 2f)] public float KickSpringDamping = 0.72f;
        [Min(0f)] public float LandingKickVelocityScale = 0.055f;
        [Min(0f)] public float MaximumLandingKickVelocity = 0.95f;
        [Min(0f)] public float LandingRotationDegrees = 38f;
        [Min(0.5f)] public float FovKickFrequency = 7f;
        [Range(0.05f, 2f)] public float FovKickDamping = 0.8f;

        public void Sanitize()
        {
            BaseFieldOfView = Mathf.Max(1f, BaseFieldOfView);
            SprintFieldOfViewIncrease = Mathf.Max(0f, SprintFieldOfViewIncrease);
            FieldOfViewResponseSpeed = Mathf.Max(0f, FieldOfViewResponseSpeed);
            StrideLength = Mathf.Max(0.05f, StrideLength);
            BobReferenceSpeed = Mathf.Max(0.1f, BobReferenceSpeed);
            MinimumBobSpeed = Mathf.Max(0f, MinimumBobSpeed);
            BobPositionAmplitude = Mathf.Max(0f, BobPositionAmplitude);
            BobLateralAmplitude = Mathf.Max(0f, BobLateralAmplitude);
            BobRotationDegrees = Mathf.Max(0f, BobRotationDegrees);
            BobBlendSpeed = Mathf.Max(0f, BobBlendSpeed);
            KickSpringFrequency = Mathf.Max(0.5f, KickSpringFrequency);
            KickSpringDamping = Mathf.Max(0.05f, KickSpringDamping);
            LandingKickVelocityScale = Mathf.Max(0f, LandingKickVelocityScale);
            MaximumLandingKickVelocity = Mathf.Max(0f, MaximumLandingKickVelocity);
            LandingRotationDegrees = Mathf.Max(0f, LandingRotationDegrees);
            FovKickFrequency = Mathf.Max(0.5f, FovKickFrequency);
            FovKickDamping = Mathf.Max(0.05f, FovKickDamping);
        }
    }
}
