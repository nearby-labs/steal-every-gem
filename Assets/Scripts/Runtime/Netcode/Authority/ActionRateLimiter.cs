#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Deterministic fixed-point token bucket advanced only by authoritative simulation ticks.
    /// It protects the host from malformed input floods without using wall-clock time.
    /// </summary>
    public struct ActionRateLimiter
    {
        private readonly int _capacityMilliTokens;
        private readonly int _refillMilliTokensPerTick;
        private int _milliTokens;

        public ActionRateLimiter(int actionsPerSecond, int ticksPerSecond)
        {
            if (actionsPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(actionsPerSecond));
            }

            if (ticksPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            }

            _capacityMilliTokens = actionsPerSecond * 1000;
            _refillMilliTokensPerTick = Math.Max(1, (actionsPerSecond * 1000) / ticksPerSecond);
            _milliTokens = _capacityMilliTokens;
        }

        public int AvailableMilliTokens => _milliTokens;

        public void Tick()
        {
            _milliTokens = Math.Min(_capacityMilliTokens, _milliTokens + _refillMilliTokensPerTick);
        }

        public bool TryConsume()
        {
            if (_milliTokens < 1000)
            {
                return false;
            }

            _milliTokens -= 1000;
            return true;
        }

        public void Reset()
        {
            _milliTokens = _capacityMilliTokens;
        }
    }
}
