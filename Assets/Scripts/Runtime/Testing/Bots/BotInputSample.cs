#nullable enable

using System;

namespace StealEveryGem.Testing.Bots
{
    [Flags]
    public enum BotInputButtons
    {
        None = 0,
        Primary = 1 << 0,
        Secondary = 1 << 1,
        Interact = 1 << 2,
        Cancel = 1 << 3,
        Sprint = 1 << 4,
        Jump = 1 << 5,
        Menu = 1 << 6
    }

    /// <summary>
    /// Fixed-point, platform-independent input snapshot. Movement axes are thousandths of normalized input and
    /// look deltas are millidegrees so recordings/hash comparisons do not depend on floating-point formatting.
    /// Movement/look data is intended for player-level input playback; the headless fast-forward compiler consumes
    /// only buttons and tool selection.
    /// </summary>
    public readonly struct BotInputSample : IEquatable<BotInputSample>
    {
        public const int NoToolChange = -1;

        public BotInputSample(
            long tick,
            int moveForwardMilli,
            int moveRightMilli,
            int lookYawMilliDegrees,
            int lookPitchMilliDegrees,
            BotInputButtons buttons,
            int toolIndex)
        {
            if (tick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tick), "Input tick cannot be negative.");
            }

            ValidateAxis(moveForwardMilli, nameof(moveForwardMilli));
            ValidateAxis(moveRightMilli, nameof(moveRightMilli));
            if (lookYawMilliDegrees < -180000 || lookYawMilliDegrees > 180000)
            {
                throw new ArgumentOutOfRangeException(nameof(lookYawMilliDegrees), "Yaw must be within ±180 degrees in millidegrees.");
            }

            if (lookPitchMilliDegrees < -90000 || lookPitchMilliDegrees > 90000)
            {
                throw new ArgumentOutOfRangeException(nameof(lookPitchMilliDegrees), "Pitch must be within ±90 degrees in millidegrees.");
            }

            if (toolIndex < NoToolChange || toolIndex > 8)
            {
                throw new ArgumentOutOfRangeException(nameof(toolIndex), "Tool index must be -1 or a canonical tool tier in the 0-8 range.");
            }

            Tick = tick;
            MoveForwardMilli = moveForwardMilli;
            MoveRightMilli = moveRightMilli;
            LookYawMilliDegrees = lookYawMilliDegrees;
            LookPitchMilliDegrees = lookPitchMilliDegrees;
            Buttons = buttons;
            ToolIndex = toolIndex;
        }

        public static BotInputSample Neutral => new BotInputSample(0, 0, 0, 0, 0, BotInputButtons.None, NoToolChange);

        public long Tick { get; }

        public int MoveForwardMilli { get; }

        public int MoveRightMilli { get; }

        public int LookYawMilliDegrees { get; }

        public int LookPitchMilliDegrees { get; }

        public BotInputButtons Buttons { get; }

        public int ToolIndex { get; }

        public BotInputSample AtTick(long tick)
        {
            return new BotInputSample(tick, MoveForwardMilli, MoveRightMilli, LookYawMilliDegrees, LookPitchMilliDegrees, Buttons, ToolIndex);
        }

        public bool Equals(BotInputSample other)
        {
            return Tick == other.Tick &&
                   MoveForwardMilli == other.MoveForwardMilli &&
                   MoveRightMilli == other.MoveRightMilli &&
                   LookYawMilliDegrees == other.LookYawMilliDegrees &&
                   LookPitchMilliDegrees == other.LookPitchMilliDegrees &&
                   Buttons == other.Buttons &&
                   ToolIndex == other.ToolIndex;
        }

        public override bool Equals(object? obj)
        {
            return obj is BotInputSample other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Tick.GetHashCode();
                hash = (hash * 397) ^ MoveForwardMilli;
                hash = (hash * 397) ^ MoveRightMilli;
                hash = (hash * 397) ^ LookYawMilliDegrees;
                hash = (hash * 397) ^ LookPitchMilliDegrees;
                hash = (hash * 397) ^ (int)Buttons;
                hash = (hash * 397) ^ ToolIndex;
                return hash;
            }
        }

        private static void ValidateAxis(int value, string name)
        {
            if (value < -1000 || value > 1000)
            {
                throw new ArgumentOutOfRangeException(name, "Normalized input axes must be within ±1000 thousandths.");
            }
        }
    }
}
