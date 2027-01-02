#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Data;

namespace StealEveryGem.Player.Tools
{
    public readonly struct PlayerToolUnlockedEvent
    {
        public PlayerToolUnlockedEvent(int playerIndex, ToolId tool)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
        }

        public int PlayerIndex { get; }

        public ToolId Tool { get; }
    }

    /// <summary>
    /// Exact per-player tool ownership/selection state. Economy decides when UnlockTool is called; this class only
    /// preserves ownership, canonical ordering, deterministic selection, and events.
    /// </summary>
    public sealed class PlayerToolbelt : IPlayerToolbelt
    {
        private readonly IEventBus? _events;
        private uint _unlockedMask;
        private ToolId _activeTool;

        public PlayerToolbelt(int playerIndex, IEventBus? events = null)
        {
            if (playerIndex < 0 || playerIndex >= GameplayConstraints.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            PlayerIndex = playerIndex;
            _events = events;
            _activeTool = ToolId.BareHands;
            _unlockedMask = Mask(ToolId.BareHands);
        }

        public int PlayerIndex { get; }

        public ToolId ActiveTool => _activeTool;

        public int UnlockedCount => CountBits(_unlockedMask);

        public bool IsToolUnlocked(ToolId tool)
        {
            return tool != ToolId.None && (_unlockedMask & Mask(tool)) != 0u;
        }

        public bool TrySelectTool(ToolId tool)
        {
            if (!IsToolUnlocked(tool) || tool == _activeTool)
            {
                return false;
            }

            ToolId previous = _activeTool;
            _activeTool = tool;
            _events?.Publish(new ActiveToolChangedEvent(PlayerIndex, previous, tool));
            return true;
        }

        public void UnlockTool(ToolId tool)
        {
            if (!IsValidTool(tool))
            {
                throw new ArgumentOutOfRangeException(nameof(tool), "Unknown tool id.");
            }

            uint mask = Mask(tool);
            if ((_unlockedMask & mask) != 0u)
            {
                return;
            }

            _unlockedMask |= mask;
            _events?.Publish(new PlayerToolUnlockedEvent(PlayerIndex, tool));
        }

        public bool TrySelectNext(bool wrap = true)
        {
            return TrySelectRelative(1, wrap);
        }

        public bool TrySelectPrevious(bool wrap = true)
        {
            return TrySelectRelative(-1, wrap);
        }

        public bool TrySelectCanonicalSlot(int zeroBasedSlot)
        {
            if (zeroBasedSlot < 0 || zeroBasedSlot >= ToolCatalog.CanonicalToolCount)
            {
                return false;
            }

            return TrySelectTool(ToolCatalog.GetCanonicalToolId(zeroBasedSlot));
        }

        public bool TryGetCanonicalSlot(ToolId tool, out int zeroBasedSlot)
        {
            for (int i = 0; i < ToolCatalog.CanonicalToolCount; i++)
            {
                if (ToolCatalog.GetCanonicalToolId(i) == tool)
                {
                    zeroBasedSlot = i;
                    return true;
                }
            }

            zeroBasedSlot = -1;
            return false;
        }

        public PlayerToolbeltSnapshot CaptureState()
        {
            var unlocked = new List<ToolId>(UnlockedCount);
            for (int i = 0; i < ToolCatalog.CanonicalToolCount; i++)
            {
                ToolId tool = ToolCatalog.GetCanonicalToolId(i);
                if (IsToolUnlocked(tool))
                {
                    unlocked.Add(tool);
                }
            }

            return new PlayerToolbeltSnapshot
            {
                PlayerIndex = PlayerIndex,
                ActiveTool = _activeTool,
                UnlockedTools = unlocked.ToArray()
            };
        }

        public void RestoreState(PlayerToolbeltSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.PlayerIndex != PlayerIndex)
            {
                throw new ArgumentException("Toolbelt snapshot belongs to a different player.", nameof(snapshot));
            }

            uint restoredMask = 0u;
            ToolId[] tools = snapshot.UnlockedTools ?? Array.Empty<ToolId>();
            for (int i = 0; i < tools.Length; i++)
            {
                if (!IsValidTool(tools[i]))
                {
                    throw new ArgumentException("Toolbelt snapshot contains an unknown tool id.", nameof(snapshot));
                }

                restoredMask |= Mask(tools[i]);
            }

            if ((restoredMask & Mask(ToolId.BareHands)) == 0u)
            {
                restoredMask |= Mask(ToolId.BareHands);
            }

            if (!IsValidTool(snapshot.ActiveTool) || (restoredMask & Mask(snapshot.ActiveTool)) == 0u)
            {
                throw new ArgumentException("Toolbelt snapshot active tool is missing or locked.", nameof(snapshot));
            }

            ToolId previous = _activeTool;
            _unlockedMask = restoredMask;
            _activeTool = snapshot.ActiveTool;
            if (previous != _activeTool)
            {
                _events?.Publish(new ActiveToolChangedEvent(PlayerIndex, previous, _activeTool));
            }
        }

        private bool TrySelectRelative(int direction, bool wrap)
        {
            if (!TryGetCanonicalSlot(_activeTool, out int currentSlot))
            {
                currentSlot = 0;
            }

            for (int step = 1; step <= ToolCatalog.CanonicalToolCount; step++)
            {
                int candidate = currentSlot + direction * step;
                if (wrap)
                {
                    candidate = (candidate % ToolCatalog.CanonicalToolCount + ToolCatalog.CanonicalToolCount) % ToolCatalog.CanonicalToolCount;
                }
                else if (candidate < 0 || candidate >= ToolCatalog.CanonicalToolCount)
                {
                    return false;
                }

                ToolId tool = ToolCatalog.GetCanonicalToolId(candidate);
                if (IsToolUnlocked(tool))
                {
                    return TrySelectTool(tool);
                }
            }

            return false;
        }

        private static bool IsValidTool(ToolId tool)
        {
            return tool >= ToolId.BareHands && tool <= ToolId.LaserPointer;
        }

        private static uint Mask(ToolId tool)
        {
            return 1u << ((int)tool - 1);
        }

        private static int CountBits(uint value)
        {
            int count = 0;
            while (value != 0u)
            {
                value &= value - 1u;
                count++;
            }

            return count;
        }
    }
}
