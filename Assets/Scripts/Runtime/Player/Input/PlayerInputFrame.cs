#nullable enable

using UnityEngine;

namespace StealEveryGem.Player.Input
{
    /// <summary>
    /// One device-independent input sample. Pressed/released transitions are carried explicitly so a fixed-step
    /// simulation never depends on Unity's frame ordering.
    /// </summary>
    public readonly struct PlayerInputFrame
    {
        public PlayerInputFrame(
            long sampleIndex,
            double sampleTime,
            Vector2 move,
            Vector2 look,
            PlayerInputButtons heldButtons,
            PlayerInputButtons pressedButtons,
            PlayerInputButtons releasedButtons,
            PlayerInputDeviceKind deviceKind)
        {
            SampleIndex = sampleIndex;
            SampleTime = sampleTime;
            Move = move;
            Look = look;
            HeldButtons = heldButtons;
            PressedButtons = pressedButtons;
            ReleasedButtons = releasedButtons;
            DeviceKind = deviceKind;
        }

        public long SampleIndex { get; }

        public double SampleTime { get; }

        public Vector2 Move { get; }

        /// <summary>Raw look input. Mouse values are pixels/ticks; stick values are normalized before processing.</summary>
        public Vector2 Look { get; }

        public PlayerInputButtons HeldButtons { get; }

        public PlayerInputButtons PressedButtons { get; }

        public PlayerInputButtons ReleasedButtons { get; }

        public PlayerInputDeviceKind DeviceKind { get; }

        public static PlayerInputFrame Empty(long sampleIndex, double sampleTime)
        {
            return new PlayerInputFrame(
                sampleIndex,
                sampleTime,
                Vector2.zero,
                Vector2.zero,
                PlayerInputButtons.None,
                PlayerInputButtons.None,
                PlayerInputButtons.None,
                PlayerInputDeviceKind.None);
        }

        public bool IsHeld(PlayerInputButtons button)
        {
            return (HeldButtons & button) != 0;
        }

        public bool WasPressed(PlayerInputButtons button)
        {
            return (PressedButtons & button) != 0;
        }

        public bool WasReleased(PlayerInputButtons button)
        {
            return (ReleasedButtons & button) != 0;
        }
    }

    public interface IPlayerInputSource
    {
        PlayerInputFrame ReadInput(long sampleIndex, double sampleTime);
    }

    /// <summary>Input source used by tests, bots, replay, and deterministic validation.</summary>
    public sealed class QueuedPlayerInputSource : IPlayerInputSource
    {
        private PlayerInputFrame[] _frames = new PlayerInputFrame[64];
        private int _count;
        private int _cursor;
        private PlayerInputFrame _lastFrame;

        public int Count => _count;

        public void Enqueue(in PlayerInputFrame frame)
        {
            if (_count == _frames.Length)
            {
                var resized = new PlayerInputFrame[_frames.Length * 2];
                for (int i = 0; i < _count; i++)
                {
                    resized[i] = _frames[(_cursor + i) % _frames.Length];
                }

                _frames = resized;
                _cursor = 0;
            }

            _frames[(_cursor + _count) % _frames.Length] = frame;
            _count++;
        }

        public PlayerInputFrame ReadInput(long sampleIndex, double sampleTime)
        {
            if (_count > 0)
            {
                _lastFrame = _frames[_cursor];
                _frames[_cursor] = default;
                _cursor = (_cursor + 1) % _frames.Length;
                _count--;
                return _lastFrame;
            }

            return new PlayerInputFrame(
                sampleIndex,
                sampleTime,
                _lastFrame.Move,
                Vector2.zero,
                _lastFrame.HeldButtons,
                PlayerInputButtons.None,
                PlayerInputButtons.None,
                _lastFrame.DeviceKind == PlayerInputDeviceKind.None ? PlayerInputDeviceKind.Simulated : _lastFrame.DeviceKind);
        }

        public void Clear()
        {
            for (int i = 0; i < _frames.Length; i++)
            {
                _frames[i] = default;
            }

            _count = 0;
            _cursor = 0;
            _lastFrame = default;
        }
    }
}
