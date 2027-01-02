#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Player.Input
{
    /// <summary>
    /// Data-first look/move processing tuning. Values are deliberately centralized so gameplay code contains no
    /// scattered sensitivity constants.
    /// </summary>
    [Serializable]
    public sealed class PlayerLookTuning
    {
        [Min(0.001f)] public float MouseDegreesPerUnit = 0.055f;
        [Min(1.0f)] public float GamepadDegreesPerSecond = 168.0f;
        [Range(0.0f, 0.95f)] public float GamepadMoveDeadzone = 0.16f;
        [Range(0.0f, 0.95f)] public float GamepadLookDeadzone = 0.18f;
        [Min(0.25f)] public float GamepadLookExponent = 1.35f;
        [Min(0.0f)] public float GamepadLookAcceleration = 1.75f;
        public bool InvertLookX;
        public bool InvertLookY;
        [Min(10.0f)] public float PitchLimitDegrees = 89.0f;

        public static PlayerLookTuning CreateDefault()
        {
            return new PlayerLookTuning();
        }

        public bool Validate()
        {
            return IsFinite(MouseDegreesPerUnit) && MouseDegreesPerUnit > 0.0f &&
                   IsFinite(GamepadDegreesPerSecond) && GamepadDegreesPerSecond > 0.0f &&
                   IsFinite(GamepadMoveDeadzone) && GamepadMoveDeadzone >= 0.0f && GamepadMoveDeadzone < 1.0f &&
                   IsFinite(GamepadLookDeadzone) && GamepadLookDeadzone >= 0.0f && GamepadLookDeadzone < 1.0f &&
                   IsFinite(GamepadLookExponent) && GamepadLookExponent > 0.0f &&
                   IsFinite(GamepadLookAcceleration) && GamepadLookAcceleration >= 0.0f &&
                   IsFinite(PitchLimitDegrees) && PitchLimitDegrees > 0.0f && PitchLimitDegrees < 179.0f;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    public static class PlayerLookProcessor
    {
        public static Vector2 ProcessMove(Vector2 move, PlayerInputDeviceKind deviceKind, PlayerLookTuning tuning)
        {
            if (tuning == null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            if (deviceKind == PlayerInputDeviceKind.Gamepad || deviceKind == PlayerInputDeviceKind.Joystick)
            {
                move = ApplyRadialDeadzone(move, tuning.GamepadMoveDeadzone);
            }

            if (move.sqrMagnitude > 1.0f)
            {
                move.Normalize();
            }

            return move;
        }

        /// <summary>
        /// Converts one input sample into deterministic yaw/pitch degrees. Mouse input is a delta, while stick input is
        /// a normalized rate multiplied by <paramref name="deltaTime"/>.
        /// </summary>
        public static Vector2 ProcessLookDelta(
            Vector2 look,
            PlayerInputDeviceKind deviceKind,
            double deltaTime,
            PlayerLookTuning tuning)
        {
            if (tuning == null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            Vector2 degrees;
            if (deviceKind == PlayerInputDeviceKind.Gamepad || deviceKind == PlayerInputDeviceKind.Joystick)
            {
                Vector2 filtered = ApplyRadialDeadzone(look, tuning.GamepadLookDeadzone);
                float magnitude = filtered.magnitude;
                if (magnitude > 0.0f)
                {
                    float curved = Mathf.Pow(magnitude, tuning.GamepadLookExponent);
                    float accelerated = curved * (1.0f + curved * tuning.GamepadLookAcceleration);
                    filtered = filtered / magnitude * accelerated;
                }

                degrees = filtered * (tuning.GamepadDegreesPerSecond * (float)deltaTime);
            }
            else
            {
                degrees = look * tuning.MouseDegreesPerUnit;
            }

            if (tuning.InvertLookX)
            {
                degrees.x = -degrees.x;
            }

            if (!tuning.InvertLookY)
            {
                degrees.y = -degrees.y;
            }

            return degrees;
        }

        public static float ClampPitch(float pitchDegrees, PlayerLookTuning tuning)
        {
            return Mathf.Clamp(pitchDegrees, -tuning.PitchLimitDegrees, tuning.PitchLimitDegrees);
        }

        public static Vector2 ApplyRadialDeadzone(Vector2 value, float deadzone)
        {
            float magnitude = value.magnitude;
            if (magnitude <= deadzone || magnitude <= 0.0f)
            {
                return Vector2.zero;
            }

            float normalized = Mathf.InverseLerp(deadzone, 1.0f, Mathf.Min(1.0f, magnitude));
            return value / magnitude * normalized;
        }
    }
}
