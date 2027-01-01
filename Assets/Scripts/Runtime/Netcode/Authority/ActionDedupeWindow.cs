#nullable enable

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Monotonic action-id dedupe window with 64 entries of replay protection behind the newest accepted id.
    /// IDs start at one; zero is never a valid player action id.
    /// </summary>
    public struct ActionDedupeWindow
    {
        private ulong _newestActionId;
        private ulong _seenBits;

        public ulong NewestActionId => _newestActionId;

        public bool HasSeen(ulong actionId)
        {
            if (actionId == 0UL)
            {
                return true;
            }

            if (actionId > _newestActionId)
            {
                return false;
            }

            ulong delta = _newestActionId - actionId;
            return delta >= 64UL || (_seenBits & (1UL << unchecked((int)delta))) != 0UL;
        }

        public bool TryAccept(ulong actionId)
        {
            if (HasSeen(actionId))
            {
                return false;
            }

            if (_newestActionId == 0UL)
            {
                _newestActionId = actionId;
                _seenBits = 1UL;
                return true;
            }

            if (actionId < _newestActionId)
            {
                ulong oldDelta = _newestActionId - actionId;
                if (oldDelta >= 64UL)
                {
                    return false;
                }

                _seenBits |= 1UL << unchecked((int)oldDelta);
                return true;
            }

            ulong delta = actionId - _newestActionId;
            if (delta >= 64UL)
            {
                _seenBits = 1UL;
            }
            else
            {
                _seenBits = (_seenBits << unchecked((int)delta)) | 1UL;
            }

            _newestActionId = actionId;
            return true;
        }

        public void Reset()
        {
            _newestActionId = 0UL;
            _seenBits = 0UL;
        }
    }
}
