using System;
using UnityEngine;

namespace StealEveryGem.World.SpikeVault
{
    public enum VaultPitPlan
    {
        Elliptical = 0,
        Rectilinear = 1
    }

    public static class VaultPitGeometry
    {
        public const float RectilinearShapeExponent = 5.25f;
        private const float Epsilon = 0.00001f;

        public static float GetShapeExponent(VaultPitPlan plan)
        {
            return plan == VaultPitPlan.Rectilinear ? RectilinearShapeExponent : 2f;
        }

        public static float EvaluatePlanRadius(float theta, float semiWidth, float semiDepth, VaultPitPlan plan)
        {
            ValidateSemiAxes(semiWidth, semiDepth);

            float exponent = GetShapeExponent(plan);
            float cos = Mathf.Abs(Mathf.Cos(theta));
            float sin = Mathf.Abs(Mathf.Sin(theta));
            float widthTerm = Mathf.Pow(cos / semiWidth, exponent);
            float depthTerm = Mathf.Pow(sin / semiDepth, exponent);
            return Mathf.Pow(widthTerm + depthTerm, -1f / exponent);
        }

        public static Vector3 EvaluatePlanPosition(
            float theta,
            float semiWidth,
            float semiDepth,
            VaultPitPlan plan,
            float y = 0f,
            float radialOffset = 0f)
        {
            float radius = EvaluatePlanRadius(theta, semiWidth, semiDepth, plan) + radialOffset;
            return new Vector3(Mathf.Cos(theta) * radius, y, Mathf.Sin(theta) * radius);
        }

        public static float EvaluateRectangleRadius(float theta, float halfWidth, float halfDepth)
        {
            if (halfWidth <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(halfWidth), "Half width must be positive.");
            }

            if (halfDepth <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(halfDepth), "Half depth must be positive.");
            }

            float cos = Mathf.Max(Mathf.Abs(Mathf.Cos(theta)), Epsilon);
            float sin = Mathf.Max(Mathf.Abs(Mathf.Sin(theta)), Epsilon);
            return Mathf.Min(halfWidth / cos, halfDepth / sin);
        }

        public static Vector3 EvaluateRectanglePosition(float theta, float halfWidth, float halfDepth, float y = 0f)
        {
            float radius = EvaluateRectangleRadius(theta, halfWidth, halfDepth);
            return new Vector3(Mathf.Cos(theta) * radius, y, Mathf.Sin(theta) * radius);
        }

        internal static Vector3 EvaluatePlanOutwardNormal(
            float theta,
            float semiWidth,
            float semiDepth,
            VaultPitPlan plan)
        {
            Vector3 position = EvaluatePlanPosition(theta, semiWidth, semiDepth, plan);
            float exponent = GetShapeExponent(plan);
            float widthPower = Mathf.Pow(semiWidth, exponent);
            float depthPower = Mathf.Pow(semiDepth, exponent);
            float xDerivative = position.x * Mathf.Pow(Mathf.Abs(position.x), exponent - 2f) / widthPower;
            float zDerivative = position.z * Mathf.Pow(Mathf.Abs(position.z), exponent - 2f) / depthPower;
            var gradient = new Vector3(xDerivative, 0f, zDerivative);
            if (gradient.sqrMagnitude <= 0.000001f)
            {
                return new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta)).normalized;
            }

            return gradient.normalized;
        }

        public static bool ContainsPlanPosition(
            float x,
            float z,
            float semiWidth,
            float semiDepth,
            VaultPitPlan plan,
            float boundaryScale = 1f)
        {
            ValidateSemiAxes(semiWidth, semiDepth);
            if (boundaryScale <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(boundaryScale), "Boundary scale must be positive.");
            }

            float exponent = GetShapeExponent(plan);
            float scaledWidth = semiWidth * boundaryScale;
            float scaledDepth = semiDepth * boundaryScale;
            float widthTerm = Mathf.Pow(Mathf.Abs(x) / scaledWidth, exponent);
            float depthTerm = Mathf.Pow(Mathf.Abs(z) / scaledDepth, exponent);
            return widthTerm + depthTerm <= 1f;
        }

        public static float NormalizeAngle01(float theta)
        {
            float wrapped = Mathf.Repeat(theta, Mathf.PI * 2f);
            return wrapped / (Mathf.PI * 2f);
        }

        private static void ValidateSemiAxes(float semiWidth, float semiDepth)
        {
            if (semiWidth <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(semiWidth), "Semi width must be positive.");
            }

            if (semiDepth <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(semiDepth), "Semi depth must be positive.");
            }
        }
    }
}
