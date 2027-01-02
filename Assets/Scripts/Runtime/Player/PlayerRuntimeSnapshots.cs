#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Player.Movement;
using StealEveryGem.Player.Tools;

namespace StealEveryGem.Player
{
    [Serializable]
    public sealed class PlayerRuntimeSnapshot
    {
        public int PlayerIndex;
        public bool HasState;
        public PlayerMotorState Motor = new PlayerMotorState();
        public PlayerToolbeltSnapshot Toolbelt = new PlayerToolbeltSnapshot();
        public PlayerToolState ToolState = new PlayerToolState();
    }

    [Serializable]
    public sealed class PlayerRuntimeServiceSnapshot
    {
        public PlayerRuntimeSnapshot[] Players = Array.Empty<PlayerRuntimeSnapshot>();
    }

    public interface IPlayerToolbeltProvider
    {
        bool TryGetToolbelt(int playerIndex, out IPlayerToolbelt toolbelt);

        IPlayerToolbelt GetOrCreateToolbelt(int playerIndex);
    }
}
