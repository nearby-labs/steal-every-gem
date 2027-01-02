#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Machines.Automation
{
    /// <summary>
    /// Ordered aggregate gem payload. Composition is exact, but no per-gem objects or identities are created.
    /// </summary>
    internal sealed class GemPayload
    {
        private readonly List<GemStack> _stacks = new List<GemStack>(4);
        private long _totalCount;

        public long TotalCount => _totalCount;

        public bool IsEmpty => _totalCount == 0L;

        public IReadOnlyList<GemStack> Stacks => _stacks;

        public void Add(GemStack stack)
        {
            if (!stack.IsValid || stack.Count == 0L)
            {
                return;
            }

            for (int i = 0; i < _stacks.Count; i++)
            {
                if (_stacks[i].Gem != stack.Gem)
                {
                    continue;
                }

                _stacks[i] = new GemStack(stack.Gem, checked(_stacks[i].Count + stack.Count));
                _totalCount = checked(_totalCount + stack.Count);
                return;
            }

            _stacks.Add(stack);
            _totalCount = checked(_totalCount + stack.Count);
        }

        public void AddRange(IEnumerable<GemStack> stacks)
        {
            if (stacks == null)
            {
                return;
            }

            foreach (GemStack stack in stacks)
            {
                Add(stack);
            }
        }

        public void CopyFrom(IEnumerable<GemStack> stacks)
        {
            Clear();
            AddRange(stacks);
        }

        public void MoveAllTo(GemPayload destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            for (int i = 0; i < _stacks.Count; i++)
            {
                destination.Add(_stacks[i]);
            }

            Clear();
        }

        public GemStack[] ToArray()
        {
            if (_stacks.Count == 0)
            {
                return Array.Empty<GemStack>();
            }

            return _stacks.ToArray();
        }

        public void Clear()
        {
            _stacks.Clear();
            _totalCount = 0L;
        }
    }

    internal static class GemCompositionUtility
    {
        public static long Sum(IEnumerable<GemStack> stacks)
        {
            if (stacks == null)
            {
                return 0L;
            }

            long total = 0L;
            foreach (GemStack stack in stacks)
            {
                total = checked(total + stack.Count);
            }

            return total;
        }

        public static GemStack[] CloneNonEmpty(IEnumerable<GemStack> stacks)
        {
            if (stacks == null)
            {
                return Array.Empty<GemStack>();
            }

            var copy = new List<GemStack>();
            foreach (GemStack stack in stacks)
            {
                if (stack.IsValid && stack.Count > 0L)
                {
                    copy.Add(stack);
                }
            }

            return copy.Count == 0 ? Array.Empty<GemStack>() : copy.ToArray();
        }

        public static GemId FirstGemOrNone(IEnumerable<GemStack> stacks)
        {
            if (stacks == null)
            {
                return GemId.None;
            }

            foreach (GemStack stack in stacks)
            {
                if (stack.Count > 0L)
                {
                    return stack.Gem;
                }
            }

            return GemId.None;
        }
    }
}
