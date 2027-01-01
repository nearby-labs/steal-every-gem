using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Small managed quaternion helpers mirroring Unity's ZXY Euler composition.
    /// Keeping this math managed makes player-feel simulation deterministic in ordinary
    /// test runners while producing the same rotations inside Unity.
    /// </summary>
    public static class SpikeQuaternionMath
    {
        public static Quaternion EulerDegrees(float x, float y, float z)
        {
            Quaternion xRotation = AxisAngleDegrees(Vector3.right, x);
            Quaternion yRotation = AxisAngleDegrees(Vector3.up, y);
            Quaternion zRotation = AxisAngleDegrees(Vector3.forward, z);
            return yRotation * xRotation * zRotation;
        }

        public static Quaternion EulerDegrees(Vector3 eulerDegrees)
        {
            return EulerDegrees(eulerDegrees.x, eulerDegrees.y, eulerDegrees.z);
        }

        public static Quaternion AxisAngleDegrees(Vector3 axis, float degrees)
        {
            if (axis.sqrMagnitude < 0.000001f || degrees == 0f)
            {
                return Quaternion.identity;
            }

            Vector3 normalizedAxis = axis.normalized;
            float halfRadians = degrees * Mathf.Deg2Rad * 0.5f;
            float sin = Mathf.Sin(halfRadians);
            float cos = Mathf.Cos(halfRadians);
            return new Quaternion(
                normalizedAxis.x * sin,
                normalizedAxis.y * sin,
                normalizedAxis.z * sin,
                cos);
        }
    }
}
