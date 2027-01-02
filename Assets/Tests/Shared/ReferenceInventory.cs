#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Data;

namespace StealEveryGem.TestSupport
{
    public sealed class ReferenceInventoryBag : IInventoryBag
    {
        private readonly IEventBus _events;
        private readonly Dictionary<GemId, long> _contents = new Dictionary<GemId, long>();
        private long _capacity;
        private long _used;

        public ReferenceInventoryBag(int playerIndex, long capacity, IEventBus events)
        {
            if (playerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            PlayerIndex = playerIndex;
            _capacity = capacity;
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public int PlayerIndex { get; }

        public long Capacity => _capacity;

        public long UsedCapacity => _used;

        public long FreeCapacity => _capacity - _used;

        public bool IsFull => FreeCapacity <= 0L;

        public IReadOnlyList<GemStack> Contents => CreateContentsArray();

        public void SetCapacity(long capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            if (capacity < _used)
            {
                throw new InvalidOperationException("Bag capacity cannot be reduced below used capacity.");
            }

            _capacity = capacity;
            _events.Publish(new BagContentsChangedEvent(PlayerIndex, new GemStack(GemId.None, 0L), _used, _capacity, BagChangeReason.CapacityChange));
        }

        public GemTransferResult Add(GemStack requested, BagChangeReason reason)
        {
            ValidateStack(requested);
            ValidateReason(reason);
            long transferred = Math.Min(requested.Count, FreeCapacity);
            if (transferred > 0)
            {
                long existing;
                _contents.TryGetValue(requested.Gem, out existing);
                _contents[requested.Gem] = checked(existing + transferred);
                _used = checked(_used + transferred);
                _events.Publish(new BagContentsChangedEvent(PlayerIndex, new GemStack(requested.Gem, transferred), _used, _capacity, reason));
                if (IsFull)
                {
                    _events.Publish(new BagFilledEvent(PlayerIndex, _capacity));
                }
            }

            return new GemTransferResult(requested, transferred);
        }

        public GemTransferResult Remove(GemStack requested, BagChangeReason reason)
        {
            ValidateStack(requested);
            ValidateReason(reason);
            long existing;
            _contents.TryGetValue(requested.Gem, out existing);
            long transferred = Math.Min(requested.Count, existing);
            if (transferred > 0)
            {
                long remaining = existing - transferred;
                if (remaining == 0)
                {
                    _contents.Remove(requested.Gem);
                }
                else
                {
                    _contents[requested.Gem] = remaining;
                }

                _used = checked(_used - transferred);
                _events.Publish(new BagContentsChangedEvent(PlayerIndex, new GemStack(requested.Gem, -transferred), _used, _capacity, reason));
            }

            return new GemTransferResult(requested, transferred);
        }

        public GemStack[] Empty(BagChangeReason reason)
        {
            ValidateReason(reason);
            GemStack[] removed = CreateContentsArray();
            _contents.Clear();
            _used = 0L;
            _events.Publish(new BagEmptiedEvent(PlayerIndex, removed, reason));
            return removed;
        }

        public InventoryBagSnapshot CaptureState()
        {
            return new InventoryBagSnapshot
            {
                PlayerIndex = PlayerIndex,
                Capacity = _capacity,
                Contents = CreateContentsArray()
            };
        }

        public void RestoreState(InventoryBagSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (snapshot.PlayerIndex != PlayerIndex)
            {
                throw new ArgumentException("Bag snapshot player index does not match this bag.", nameof(snapshot));
            }

            if (snapshot.Capacity < 0)
            {
                throw new ArgumentException("Bag snapshot capacity cannot be negative.", nameof(snapshot));
            }

            _contents.Clear();
            long used = 0L;
            GemStack[] contents = snapshot.Contents ?? Array.Empty<GemStack>();
            for (int i = 0; i < contents.Length; i++)
            {
                ValidateStack(contents[i]);
                if (contents[i].Count == 0)
                {
                    continue;
                }

                long existing;
                if (_contents.TryGetValue(contents[i].Gem, out existing))
                {
                    throw new ArgumentException("Bag snapshot contains duplicate gem stack " + contents[i].Gem + ".", nameof(snapshot));
                }

                _contents.Add(contents[i].Gem, contents[i].Count);
                used = checked(used + contents[i].Count);
            }

            if (used > snapshot.Capacity)
            {
                throw new ArgumentException("Bag snapshot contents exceed capacity.", nameof(snapshot));
            }

            _capacity = snapshot.Capacity;
            _used = used;
        }

        private GemStack[] CreateContentsArray()
        {
            var gems = new List<GemId>(_contents.Keys);
            gems.Sort();
            var result = new GemStack[gems.Count];
            for (int i = 0; i < gems.Count; i++)
            {
                result[i] = new GemStack(gems[i], _contents[gems[i]]);
            }

            return result;
        }

        private static void ValidateStack(GemStack stack)
        {
            if (!Enum.IsDefined(typeof(GemId), stack.Gem) || stack.Gem == GemId.None)
            {
                throw new ArgumentOutOfRangeException(nameof(stack), "Gem stack has an invalid gem id.");
            }

            if (stack.Count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stack), "Gem stack count cannot be negative.");
            }
        }

        private static void ValidateReason(BagChangeReason reason)
        {
            if (!Enum.IsDefined(typeof(BagChangeReason), reason))
            {
                throw new ArgumentOutOfRangeException(nameof(reason));
            }
        }
    }

    public sealed class ReferenceInventoryService : IInventoryService
    {
        private readonly IEventBus _events;
        private readonly Dictionary<int, ReferenceInventoryBag> _bags = new Dictionary<int, ReferenceInventoryBag>();

        public ReferenceInventoryService(IEventBus events)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public IReadOnlyList<int> PlayerIndices
        {
            get
            {
                var result = new List<int>(_bags.Keys);
                result.Sort();
                return result;
            }
        }

        public bool TryGetBag(int playerIndex, out IInventoryBag bag)
        {
            ReferenceInventoryBag? found;
            if (_bags.TryGetValue(playerIndex, out found) && found != null)
            {
                bag = found;
                return true;
            }

            bag = null!;
            return false;
        }

        public IInventoryBag GetOrCreateBag(int playerIndex, long initialCapacity)
        {
            if (playerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            if (initialCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity));
            }

            ReferenceInventoryBag? existing;
            if (_bags.TryGetValue(playerIndex, out existing) && existing != null)
            {
                return existing;
            }

            var created = new ReferenceInventoryBag(playerIndex, initialCapacity, _events);
            _bags.Add(playerIndex, created);
            return created;
        }

        public InventoryServiceSnapshot CaptureState()
        {
            var players = new List<int>(PlayerIndices);
            var result = new InventoryBagSnapshot[players.Count];
            for (int i = 0; i < players.Count; i++)
            {
                result[i] = _bags[players[i]].CaptureState();
            }

            return new InventoryServiceSnapshot { Bags = result };
        }

        public void RestoreState(InventoryServiceSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            InventoryBagSnapshot[] bags = snapshot.Bags ?? Array.Empty<InventoryBagSnapshot>();
            var replacement = new Dictionary<int, ReferenceInventoryBag>();
            for (int i = 0; i < bags.Length; i++)
            {
                InventoryBagSnapshot bagSnapshot = bags[i];
                if (bagSnapshot == null || bagSnapshot.PlayerIndex < 0)
                {
                    throw new ArgumentException("Inventory snapshot contains an invalid bag.", nameof(snapshot));
                }

                if (replacement.ContainsKey(bagSnapshot.PlayerIndex))
                {
                    throw new ArgumentException("Inventory snapshot contains duplicate player bag " + bagSnapshot.PlayerIndex + ".", nameof(snapshot));
                }

                var bag = new ReferenceInventoryBag(bagSnapshot.PlayerIndex, bagSnapshot.Capacity, _events);
                bag.RestoreState(bagSnapshot);
                replacement.Add(bagSnapshot.PlayerIndex, bag);
            }

            _bags.Clear();
            foreach (KeyValuePair<int, ReferenceInventoryBag> pair in replacement)
            {
                _bags.Add(pair.Key, pair.Value);
            }
        }
    }
}
