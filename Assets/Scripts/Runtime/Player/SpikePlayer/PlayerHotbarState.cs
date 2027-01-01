using System;
using System.Collections.Generic;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Input-independent hotbar state. Only acquired tools occupy slots, so there are no dead slots.
    /// </summary>
    public sealed class PlayerHotbarState
    {
        private readonly List<string> _toolIds = new List<string>();

        public int Count => _toolIds.Count;
        public int SelectedIndex { get; private set; } = -1;
        public string SelectedToolId => SelectedIndex >= 0 && SelectedIndex < _toolIds.Count ? _toolIds[SelectedIndex] : null;
        public IReadOnlyList<string> ToolIds => _toolIds;

        public event Action<int, string> SelectionChanged;

        public bool AddTool(string toolId, bool select = false)
        {
            ValidateToolId(toolId);
            if (_toolIds.Contains(toolId))
            {
                return false;
            }

            _toolIds.Add(toolId);
            if (select || SelectedIndex < 0)
            {
                SelectIndex(_toolIds.Count - 1);
            }

            return true;
        }

        public bool RemoveTool(string toolId)
        {
            ValidateToolId(toolId);
            int removedIndex = _toolIds.IndexOf(toolId);
            if (removedIndex < 0)
            {
                return false;
            }

            _toolIds.RemoveAt(removedIndex);
            if (_toolIds.Count == 0)
            {
                SetSelectedIndex(-1);
            }
            else if (removedIndex == SelectedIndex)
            {
                int replacementIndex = Math.Min(removedIndex, _toolIds.Count - 1);
                if (replacementIndex == SelectedIndex)
                {
                    SelectionChanged?.Invoke(SelectedIndex, SelectedToolId);
                }
                else
                {
                    SetSelectedIndex(replacementIndex);
                }
            }
            else if (removedIndex < SelectedIndex)
            {
                SetSelectedIndex(SelectedIndex - 1);
            }

            return true;
        }

        public bool SelectOneBasedSlot(int oneBasedSlot)
        {
            if (oneBasedSlot <= 0)
            {
                return false;
            }

            return SelectIndex(oneBasedSlot - 1);
        }

        public bool SelectIndex(int index)
        {
            if (index < 0 || index >= _toolIds.Count || index == SelectedIndex)
            {
                return false;
            }

            SetSelectedIndex(index);
            return true;
        }

        public bool Cycle(int delta)
        {
            if (_toolIds.Count == 0 || delta == 0)
            {
                return false;
            }

            int count = _toolIds.Count;
            int current = SelectedIndex < 0 ? 0 : SelectedIndex;
            int next = PositiveModulo(current + delta, count);
            return SelectIndex(next);
        }

        public void Clear()
        {
            _toolIds.Clear();
            SetSelectedIndex(-1);
        }

        private void SetSelectedIndex(int index)
        {
            if (SelectedIndex == index)
            {
                return;
            }

            SelectedIndex = index;
            SelectionChanged?.Invoke(index, SelectedToolId);
        }

        private static int PositiveModulo(int value, int modulo)
        {
            int result = value % modulo;
            return result < 0 ? result + modulo : result;
        }

        private static void ValidateToolId(string toolId)
        {
            if (string.IsNullOrWhiteSpace(toolId))
            {
                throw new ArgumentException("Tool id must be a non-empty string.", nameof(toolId));
            }
        }
    }
}
