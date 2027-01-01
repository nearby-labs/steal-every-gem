#nullable enable

using System;

namespace StealEveryGem.Core.Random
{
    [Serializable]
    public sealed class RandomSourceState
    {
        public long State;

        public static RandomSourceState FromUInt64(ulong state)
        {
            return new RandomSourceState { State = unchecked((long)state) };
        }

        public ulong ToUInt64()
        {
            return unchecked((ulong)State);
        }
    }
}
