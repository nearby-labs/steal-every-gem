#nullable enable

using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>Small explicit math helpers used where deterministic ordering matters.</summary>
    public static class GemVisualMath
    {
        public static Quaternion AxisAngle(Vector3 axis, float degrees)
        {
            float magnitudeSquared = axis.x * axis.x + axis.y * axis.y + axis.z * axis.z;
            if (magnitudeSquared <= 0.0000001f)
            {
                return new Quaternion(0.0f, 0.0f, 0.0f, 1.0f);
            }

            float inverseMagnitude = 1.0f / Mathf.Sqrt(magnitudeSquared);
            float halfRadians = degrees * Mathf.Deg2Rad * 0.5f;
            float sin = Mathf.Sin(halfRadians);
            float cos = Mathf.Cos(halfRadians);
            return new Quaternion(axis.x * inverseMagnitude * sin, axis.y * inverseMagnitude * sin, axis.z * inverseMagnitude * sin, cos);
        }

        /// <summary>Matches Unity Euler composition: Z, then X, then Y.</summary>
        public static Quaternion EulerZxy(float xDegrees, float yDegrees, float zDegrees)
        {
            Quaternion xRotation = AxisAngle(new Vector3(1.0f, 0.0f, 0.0f), xDegrees);
            Quaternion yRotation = AxisAngle(new Vector3(0.0f, 1.0f, 0.0f), yDegrees);
            Quaternion zRotation = AxisAngle(new Vector3(0.0f, 0.0f, 1.0f), zDegrees);
            return yRotation * xRotation * zRotation;
        }

        public static Quaternion Normalize(Quaternion value)
        {
            float magnitudeSquared = value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w;
            if (magnitudeSquared <= 0.0000001f)
            {
                return new Quaternion(0.0f, 0.0f, 0.0f, 1.0f);
            }

            float inverseMagnitude = 1.0f / Mathf.Sqrt(magnitudeSquared);
            return new Quaternion(value.x * inverseMagnitude, value.y * inverseMagnitude, value.z * inverseMagnitude, value.w * inverseMagnitude);
        }
    }
}
