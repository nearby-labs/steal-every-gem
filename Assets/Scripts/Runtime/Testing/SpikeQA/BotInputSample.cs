using System;

namespace StealEveryGem.Testing.SpikeQA
{
    [Flags]
    public enum BotInputButtons
    {
        None = 0,
        Primary = 1 << 0,
        Secondary = 1 << 1,
        Interact = 1 << 2,
        Jump = 1 << 3,
        Sprint = 1 << 4,
        Teleport = 1 << 5,
        Menu = 1 << 6
    }

    /// <summary>
    /// Fixed-point bot input state. Movement axes are thousandths of normalized input and look values are
    /// per-tick millidegrees, avoiding platform-dependent floating-point input serialization.
    /// </summary>
    public readonly struct BotInputSample : IEquatable<BotInputSample>
    {
        public const int NoToolChange = -1;

        private const int ValidButtonsMask = (int)(BotInputButtons.Primary
            | BotInputButtons.Secondary
            | BotInputButtons.Interact
            | BotInputButtons.Jump
            | BotInputButtons.Sprint
            | BotInputButtons.Teleport
            | BotInputButtons.Menu);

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
                throw new ArgumentOutOfRangeException(nameof(tick), "Input ticks cannot be negative.");
            }

            ValidateMilliAxis(moveForwardMilli, nameof(moveForwardMilli));
            ValidateMilliAxis(moveRightMilli, nameof(moveRightMilli));
            if (((int)buttons & ~ValidButtonsMask) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(buttons), "Buttons contain undefined bits.");
            }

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
                throw new ArgumentOutOfRangeException(nameof(toolIndex), "Tool index must be -1 for unchanged or a valid nine-tool index.");
            }

            Tick = tick;
            MoveForwardMilli = moveForwardMilli;
            MoveRightMilli = moveRightMilli;
            LookYawMilliDegrees = lookYawMilliDegrees;
            LookPitchMilliDegrees = lookPitchMilliDegrees;
            Buttons = buttons;
            ToolIndex = toolIndex;
        }

        public static BotInputSample Neutral
        {
            get { return new BotInputSample(0, 0, 0, 0, 0, BotInputButtons.None, NoToolChange); }
        }

        public long Tick { get; }
        public int MoveForwardMilli { get; }
        public int MoveRightMilli { get; }
        public int LookYawMilliDegrees { get; }
        public int LookPitchMilliDegrees { get; }
        public BotInputButtons Buttons { get; }
        public int ToolIndex { get; }

        public BotInputSample AtTick(long tick)
        {
            return new BotInputSample(
                tick,
                MoveForwardMilli,
                MoveRightMilli,
                LookYawMilliDegrees,
                LookPitchMilliDegrees,
                Buttons,
                ToolIndex);
        }

        public bool Equals(BotInputSample other)
        {
            return Tick == other.Tick
                && MoveForwardMilli == other.MoveForwardMilli
                && MoveRightMilli == other.MoveRightMilli
                && LookYawMilliDegrees == other.LookYawMilliDegrees
                && LookPitchMilliDegrees == other.LookPitchMilliDegrees
                && Buttons == other.Buttons
                && ToolIndex == other.ToolIndex;
        }

        public override bool Equals(object obj)
        {
            return obj is BotInputSample other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = Tick.GetHashCode();
                hashCode = (hashCode * 397) ^ MoveForwardMilli;
                hashCode = (hashCode * 397) ^ MoveRightMilli;
                hashCode = (hashCode * 397) ^ LookYawMilliDegrees;
                hashCode = (hashCode * 397) ^ LookPitchMilliDegrees;
                hashCode = (hashCode * 397) ^ (int)Buttons;
                hashCode = (hashCode * 397) ^ ToolIndex;
                return hashCode;
            }
        }

        private static void ValidateMilliAxis(int value, string name)
        {
            if (value < -1000 || value > 1000)
            {
                throw new ArgumentOutOfRangeException(name, "Normalized axes must be within ±1000 thousandths.");
            }
        }
    }
}
