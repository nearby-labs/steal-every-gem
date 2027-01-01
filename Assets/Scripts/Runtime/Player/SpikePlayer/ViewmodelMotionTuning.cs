using System;
using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    [Serializable]
    public sealed class ViewmodelMotionTuning
    {
        [Min(0f)] public float PositionSwayPerLookDegree = 0.00085f;
        [Min(0f)] public float RotationSwayPerLookDegree = 0.11f;
        [Min(0f)] public float MaximumLookSwayDegrees = 55f;
        [Min(0f)] public float LookSwayReturnSpeed = 10f;
        [Min(0f)] public float SwayFollowSpeed = 13f;
        [Min(0f)] public float EquipDuration = 0.18f;
        [Min(0f)] public float EquipDropDistance = 0.16f;
        [Min(0.5f)] public float UseSpringFrequency = 9f;
        [Range(0.05f, 2f)] public float UseSpringDamping = 0.68f;
        public Vector3 UsePositionImpulse = new Vector3(0f, -0.12f, -0.62f);
        public Vector3 UseRotationImpulseDegreesPerSecond = new Vector3(55f, -12f, 0f);
        [Min(0f)] public float HoldPulseInterval = 0.11f;
        [Range(0f, 1f)] public float HoldPulseStrength = 0.18f;

        public void Sanitize()
        {
            PositionSwayPerLookDegree = Mathf.Max(0f, PositionSwayPerLookDegree);
            RotationSwayPerLookDegree = Mathf.Max(0f, RotationSwayPerLookDegree);
            MaximumLookSwayDegrees = Mathf.Max(0f, MaximumLookSwayDegrees);
            LookSwayReturnSpeed = Mathf.Max(0f, LookSwayReturnSpeed);
            SwayFollowSpeed = Mathf.Max(0f, SwayFollowSpeed);
            EquipDuration = Mathf.Max(0.01f, EquipDuration);
            EquipDropDistance = Mathf.Max(0f, EquipDropDistance);
            UseSpringFrequency = Mathf.Max(0.5f, UseSpringFrequency);
            UseSpringDamping = Mathf.Max(0.05f, UseSpringDamping);
            HoldPulseInterval = Mathf.Max(0.01f, HoldPulseInterval);
            HoldPulseStrength = Mathf.Clamp01(HoldPulseStrength);
        }
    }
}
