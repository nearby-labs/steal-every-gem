#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    /// <summary>Exact composition-preserving personal bag. Counts are logical gems, never visual object counts.</summary>
    public sealed class EconomyInventoryBag : IInventoryBag
    {
        internal const int MaxGemValue = (int)GemId.RedDiamond;

        private readonly IEventBus? _events;
        private readonly long[] _counts = new long[MaxGemValue + 1];
        private long _capacity;
        private long _usedCapacity;

        public EconomyInventoryBag(int playerIndex, long capacity, IEventBus? events = null)
        {
            if (playerIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Player index cannot be negative.");
            }

            if (capacity <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "Bag capacity must be positive.");
            }

            PlayerIndex = playerIndex;
            _capacity = capacity;
            _events = events;
        }

        public int PlayerIndex { get; }

        public long Capacity => _capacity;

        public long UsedCapacity => _usedCapacity;

        public long FreeCapacity => _capacity - _usedCapacity;

        public bool IsFull => _usedCapacity >= _capacity;

        public IReadOnlyList<GemStack> Contents => CopyContents();

        public void SetCapacity(long capacity)
        {
            if (capacity <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "Bag capacity must be positive.");
            }

            if (capacity < _usedCapacity)
            {
                throw new InvalidOperationException($"Cannot reduce player {PlayerIndex} bag capacity to {capacity}; {_usedCapacity} gems are carried.");
            }

            if (capacity == _capacity)
            {
                return;
            }

            long previous = _capacity;
            bool wasFull = IsFull;
            _capacity = capacity;
            if (_events != null)
            {
                _events.Publish(new BagCapacityChangedEvent(PlayerIndex, previous, capacity, _usedCapacity));
                if (!wasFull && IsFull)
                {
                    _events.Publish(new BagFilledEvent(PlayerIndex, _capacity));
                }
            }
        }

        public GemTransferResult Add(GemStack requested, BagChangeReason reason)
        {
            ValidateStack(requested);
            long transferred = Math.Min(requested.Count, FreeCapacity);
            if (transferred <= 0L)
            {
                return new GemTransferResult(requested, 0L);
            }

            bool wasFull = IsFull;
            int index = IndexOf(requested.Gem);
            _counts[index] = checked(_counts[index] + transferred);
            _usedCapacity = checked(_usedCapacity + transferred);
            if (_events != null)
            {
                _events.Publish(new BagContentsChangedEvent(PlayerIndex, new GemStack(requested.Gem, transferred), _usedCapacity, _capacity, reason));
                if (!wasFull && IsFull)
                {
                    _events.Publish(new BagFilledEvent(PlayerIndex, _capacity));
                }
            }

            return new GemTransferResult(requested, transferred);
        }

        public GemTransferResult Remove(GemStack requested, BagChangeReason reason)
        {
            ValidateStack(requested);
            int index = IndexOf(requested.Gem);
            long transferred = Math.Min(requested.Count, _counts[index]);
            if (transferred <= 0L)
            {
                return new GemTransferResult(requested, 0L);
            }

            _counts[index] -= transferred;
            _usedCapacity -= transferred;
            if (_events != null)
            {
                _events.Publish(new BagContentsChangedEvent(PlayerIndex, new GemStack(requested.Gem, -transferred), _usedCapacity, _capacity, reason));
            }

            return new GemTransferResult(requested, transferred);
        }

        public GemStack[] Empty(BagChangeReason reason)
        {
            GemStack[] removed = CopyContents();
            if (removed.Length == 0)
            {
                return removed;
            }

            long remaining = _usedCapacity;
            for (int i = 0; i < removed.Length; i++)
            {
                int index = IndexOf(removed[i].Gem);
                _counts[index] = 0L;
                remaining -= removed[i].Count;
                if (_events != null)
                {
                    _events.Publish(new BagContentsChangedEvent(PlayerIndex, new GemStack(removed[i].Gem, -removed[i].Count), remaining, _capacity, reason));
                }
            }

            _usedCapacity = 0L;
            if (_events != null)
            {
                _events.Publish(new BagEmptiedEvent(PlayerIndex, removed, reason));
            }

            return removed;
        }

        public InventoryBagSnapshot CaptureState()
        {
            return new InventoryBagSnapshot
            {
                PlayerIndex = PlayerIndex,
                Capacity = _capacity,
                Contents = CopyContents()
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
                throw new InvalidOperationException($"Bag snapshot player {snapshot.PlayerIndex} cannot restore bag player {PlayerIndex}.");
            }

            ValidateSnapshot(snapshot.Capacity, snapshot.Contents);
            Array.Clear(_counts, 0, _counts.Length);
            long used = 0L;
            GemStack[] contents = snapshot.Contents ?? Array.Empty<GemStack>();
            for (int i = 0; i < contents.Length; i++)
            {
                int index = IndexOf(contents[i].Gem);
                _counts[index] = contents[i].Count;
                used = checked(used + contents[i].Count);
            }

            _capacity = snapshot.Capacity;
            _usedCapacity = used;
        }

        internal void ValidateSnapshot(long capacity, GemStack[]? contents)
        {
            if (capacity <= 0L)
            {
                throw new InvalidOperationException("Bag snapshot capacity must be positive.");
            }

            long used = 0L;
            var seen = new HashSet<GemId>();
            GemStack[] stacks = contents ?? Array.Empty<GemStack>();
            for (int i = 0; i < stacks.Length; i++)
            {
                ValidateStack(stacks[i]);
                if (!seen.Add(stacks[i].Gem))
                {
                    throw new InvalidOperationException($"Bag snapshot contains duplicate gem {stacks[i].Gem}.");
                }

                used = checked(used + stacks[i].Count);
            }

            if (used > capacity)
            {
                throw new InvalidOperationException($"Bag snapshot uses {used} capacity but capacity is {capacity}.");
            }
        }

        private GemStack[] CopyContents()
        {
            int count = 0;
            for (int i = 1; i < _counts.Length; i++)
            {
                if (_counts[i] > 0L)
                {
                    count++;
                }
            }

            var result = new GemStack[count];
            int write = 0;
            for (int i = 1; i < _counts.Length; i++)
            {
                if (_counts[i] > 0L)
                {
                    result[write++] = new GemStack((GemId)i, _counts[i]);
                }
            }

            return result;
        }

        internal static int IndexOf(GemId gem)
        {
            int index = (int)gem;
            if (index <= 0 || index > MaxGemValue)
            {
                throw new ArgumentOutOfRangeException(nameof(gem), "Gem must be one of the fifteen canonical gem ids.");
            }

            return index;
        }

        internal static void ValidateStack(GemStack stack)
        {
            if (!stack.IsValid)
            {
                throw new ArgumentException($"Invalid gem stack {stack}.", nameof(stack));
            }
        }
    }

    /// <summary>Deterministic per-player inventory service implementing the foundation inventory contract.</summary>
    public sealed class EconomyInventoryService : IInventoryService, ISaveSectionSource
    {
        private readonly Dictionary<int, EconomyInventoryBag> _bags = new Dictionary<int, EconomyInventoryBag>();
        private readonly IEventBus? _events;
        private readonly int _maxPlayers;

        public EconomyInventoryService(int maxPlayers, IEventBus? events = null)
        {
            if (maxPlayers <= 0 || maxPlayers > GameplayConstraints.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPlayers), "Inventory player count must be within the four-player constraint.");
            }

            _maxPlayers = maxPlayers;
            _events = events;
        }

        public string SaveSectionKey => "economy.inventory";

        public int SaveSectionVersion => 1;

        public int MaxPlayers => _maxPlayers;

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
            EconomyInventoryBag? concrete;
            if (_bags.TryGetValue(playerIndex, out concrete))
            {
                bag = concrete;
                return true;
            }

            bag = null!;
            return false;
        }

        public IInventoryBag GetOrCreateBag(int playerIndex, long initialCapacity)
        {
            ValidatePlayerIndex(playerIndex);
            EconomyInventoryBag? existing;
            if (_bags.TryGetValue(playerIndex, out existing))
            {
                return existing;
            }

            var created = new EconomyInventoryBag(playerIndex, initialCapacity, _events);
            _bags.Add(playerIndex, created);
            return created;
        }

        public InventoryServiceSnapshot CaptureState()
        {
            IReadOnlyList<int> indices = PlayerIndices;
            var bags = new InventoryBagSnapshot[indices.Count];
            for (int i = 0; i < indices.Count; i++)
            {
                bags[i] = _bags[indices[i]].CaptureState();
            }

            return new InventoryServiceSnapshot
            {
                Bags = bags
            };
        }

        public void RestoreState(InventoryServiceSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            RestoreSnapshots(snapshot.Bags ?? Array.Empty<InventoryBagSnapshot>());
        }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(CaptureState());
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != SaveSectionVersion)
            {
                throw new InvalidOperationException($"Unsupported inventory save version {version}; a migration must be registered first.");
            }

            InventoryServiceSnapshot snapshot = serializer.Deserialize<InventoryServiceSnapshot>(json);
            RestoreSnapshots(snapshot.Bags ?? Array.Empty<InventoryBagSnapshot>());
            if (_events != null)
            {
                _events.Publish(new EconomyStateRestoredEvent(SaveSectionKey));
            }
        }

        internal bool TryGetConcreteBag(int playerIndex, out EconomyInventoryBag bag)
        {
            EconomyInventoryBag? concrete;
            if (_bags.TryGetValue(playerIndex, out concrete))
            {
                bag = concrete;
                return true;
            }

            bag = null!;
            return false;
        }

        private void RestoreSnapshots(InventoryBagSnapshot[] snapshots)
        {
            var ordered = new List<InventoryBagSnapshot>(snapshots);
            ordered.Sort((left, right) => left.PlayerIndex.CompareTo(right.PlayerIndex));
            var seen = new HashSet<int>();
            for (int i = 0; i < ordered.Count; i++)
            {
                InventoryBagSnapshot snapshot = ordered[i];
                ValidatePlayerIndex(snapshot.PlayerIndex);
                if (!seen.Add(snapshot.PlayerIndex))
                {
                    throw new InvalidOperationException($"Duplicate inventory snapshot for player {snapshot.PlayerIndex}.");
                }

                var probe = new EconomyInventoryBag(snapshot.PlayerIndex, snapshot.Capacity);
                probe.ValidateSnapshot(snapshot.Capacity, snapshot.Contents);
            }

            _bags.Clear();
            for (int i = 0; i < ordered.Count; i++)
            {
                InventoryBagSnapshot snapshot = ordered[i];
                var bag = new EconomyInventoryBag(snapshot.PlayerIndex, snapshot.Capacity, _events);
                bag.RestoreState(snapshot);
                _bags.Add(snapshot.PlayerIndex, bag);
            }
        }

        private void ValidatePlayerIndex(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= _maxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), $"Player index must be within 0..{_maxPlayers - 1}.");
            }
        }
    }
}
