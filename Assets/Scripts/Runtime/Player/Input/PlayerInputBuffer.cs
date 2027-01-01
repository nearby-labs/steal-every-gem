#nullable enable

using System;

namespace StealEveryGem.Player.Input
{
    /// <summary>
    /// Fixed-memory press buffer. It stores the newest press/release per button lane and consumes presses at most once,
    /// avoiding event-list allocations in the fixed-step hot path.
    /// </summary>
    public sealed class PlayerInputBuffer
    {
        public const int ButtonLaneCount = 17;

        private readonly double[] _pressedAt = new double[ButtonLaneCount];
        private readonly double[] _releasedAt = new double[ButtonLaneCount];
        private readonly double[] _consumedAt = new double[ButtonLaneCount];
        private readonly long[] _pressedSample = new long[ButtonLaneCount];
        private PlayerInputButtons _held;
        private double _bufferSeconds;
        private long _lastSampleIndex = -1L;

        public PlayerInputBuffer(double bufferSeconds = 0.16)
        {
            if (!IsFinite(bufferSeconds) || bufferSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(bufferSeconds), "Input buffer duration must be finite and non-negative.");
            }

            _bufferSeconds = bufferSeconds;
            Reset();
        }

        public double BufferSeconds => _bufferSeconds;

        public PlayerInputButtons HeldButtons => _held;

        public long LastSampleIndex => _lastSampleIndex;

        public void SetBufferSeconds(double bufferSeconds)
        {
            if (!IsFinite(bufferSeconds) || bufferSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(bufferSeconds), "Input buffer duration must be finite and non-negative.");
            }

            _bufferSeconds = bufferSeconds;
        }

        public void Reset()
        {
            for (int i = 0; i < ButtonLaneCount; i++)
            {
                _pressedAt[i] = double.NegativeInfinity;
                _releasedAt[i] = double.NegativeInfinity;
                _consumedAt[i] = double.NegativeInfinity;
                _pressedSample[i] = -1L;
            }

            _held = PlayerInputButtons.None;
            _lastSampleIndex = -1L;
        }

        public void Submit(in PlayerInputFrame frame)
        {
            _held = frame.HeldButtons;
            _lastSampleIndex = frame.SampleIndex;
            SubmitEdges(frame.PressedButtons, frame.SampleTime, frame.SampleIndex, true);
            SubmitEdges(frame.ReleasedButtons, frame.SampleTime, frame.SampleIndex, false);
        }

        public bool IsHeld(PlayerInputButtons button)
        {
            return (_held & button) != 0;
        }

        public bool IsPressedWithin(PlayerInputButtons button, double now)
        {
            int lane = GetSingleButtonLane(button);
            double pressedAt = _pressedAt[lane];
            return pressedAt > _consumedAt[lane] && now - pressedAt <= _bufferSeconds;
        }

        public bool ConsumePress(PlayerInputButtons button, double now)
        {
            int lane = GetSingleButtonLane(button);
            double pressedAt = _pressedAt[lane];
            if (pressedAt <= _consumedAt[lane] || now - pressedAt > _bufferSeconds)
            {
                return false;
            }

            _consumedAt[lane] = pressedAt;
            return true;
        }

        public bool TryConsumeAny(PlayerInputButtons buttons, double now, out PlayerInputButtons consumed)
        {
            uint remaining = (uint)buttons;
            while (remaining != 0u)
            {
                int lane = LowestBitIndex(remaining);
                var candidate = (PlayerInputButtons)(1u << lane);
                if (ConsumePress(candidate, now))
                {
                    consumed = candidate;
                    return true;
                }

                remaining &= remaining - 1u;
            }

            consumed = PlayerInputButtons.None;
            return false;
        }

        public double TimeSincePressed(PlayerInputButtons button, double now)
        {
            return now - _pressedAt[GetSingleButtonLane(button)];
        }

        public double TimeSinceReleased(PlayerInputButtons button, double now)
        {
            return now - _releasedAt[GetSingleButtonLane(button)];
        }

        public long LastPressedSample(PlayerInputButtons button)
        {
            return _pressedSample[GetSingleButtonLane(button)];
        }

        private void SubmitEdges(PlayerInputButtons edges, double sampleTime, long sampleIndex, bool pressed)
        {
            uint remaining = (uint)edges;
            while (remaining != 0u)
            {
                int lane = LowestBitIndex(remaining);
                if (pressed)
                {
                    _pressedAt[lane] = sampleTime;
                    _pressedSample[lane] = sampleIndex;
                }
                else
                {
                    _releasedAt[lane] = sampleTime;
                }

                remaining &= remaining - 1u;
            }
        }

        private static int GetSingleButtonLane(PlayerInputButtons button)
        {
            uint value = (uint)button;
            if (value == 0u || (value & (value - 1u)) != 0u || value >= (1u << ButtonLaneCount))
            {
                throw new ArgumentException("Exactly one supported button lane is required.", nameof(button));
            }

            return LowestBitIndex(value);
        }

        private static int LowestBitIndex(uint value)
        {
            int index = 0;
            while ((value & 1u) == 0u)
            {
                value >>= 1;
                index++;
            }

            return index;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
