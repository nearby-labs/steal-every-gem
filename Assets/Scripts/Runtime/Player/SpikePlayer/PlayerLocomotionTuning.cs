using System;
using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    [Serializable]
    public sealed class PlayerLocomotionTuning
    {
        [Min(0f)] public float WalkSpeed = 3.8f;
        [Min(0f)] public float SprintSpeed = 6.1f;
        [Min(0f)] public float GroundAcceleration = 34f;
        [Min(0f)] public float GroundDeceleration = 42f;
        [Min(0f)] public float AirAcceleration = 8.5f;
        [Min(0f)] public float Gravity = 25f;
        [Min(0f)] public float JumpVelocity = 7.1f;
        [Min(0f)] public float CoyoteTime = 0.12f;
        [Min(0f)] public float JumpBufferTime = 0.14f;
        [Min(0f)] public float JumpGroundingIgnoreTime = 0.08f;
        [Min(0f)] public float GroundSnapVelocity = 2.5f;

        public void Sanitize()
        {
            WalkSpeed = Mathf.Max(0f, WalkSpeed);
            SprintSpeed = Mathf.Max(WalkSpeed, SprintSpeed);
            GroundAcceleration = Mathf.Max(0f, GroundAcceleration);
            GroundDeceleration = Mathf.Max(0f, GroundDeceleration);
            AirAcceleration = Mathf.Max(0f, AirAcceleration);
            Gravity = Mathf.Max(0f, Gravity);
            JumpVelocity = Mathf.Max(0f, JumpVelocity);
            CoyoteTime = Mathf.Max(0f, CoyoteTime);
            JumpBufferTime = Mathf.Max(0f, JumpBufferTime);
            JumpGroundingIgnoreTime = Mathf.Max(0f, JumpGroundingIgnoreTime);
            GroundSnapVelocity = Mathf.Max(0f, GroundSnapVelocity);
        }
    }
}
