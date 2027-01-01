#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Core.Contracts
{
    public enum BagChangeReason
    {
        ExcavationDeposit = 0,
        FenceWithdrawal = 1,
        MachineTransfer = 2,
        DroneTransfer = 3,
        CapacityChange = 4,
        Restore = 5
    }

    public readonly struct GemTransferResult
    {
        public GemTransferResult(GemStack requested, long transferred)
        {
            Requested = requested;
            Transferred = transferred;
        }

        public GemStack Requested { get; }

        public long Transferred { get; }

        public long Rejected => Requested.Count - Transferred;

        public bool FullyTransferred => Transferred == Requested.Count;
    }

    [Serializable]
    public sealed class InventoryBagSnapshot
    {
        public int PlayerIndex;
        public long Capacity;
        public GemStack[] Contents = Array.Empty<GemStack>();
    }

    [Serializable]
    public sealed class InventoryServiceSnapshot
    {
        public InventoryBagSnapshot[] Bags = Array.Empty<InventoryBagSnapshot>();
    }

    public interface IInventoryBag : IStatefulSimulation<InventoryBagSnapshot>
    {
        int PlayerIndex { get; }

        long Capacity { get; }

        long UsedCapacity { get; }

        long FreeCapacity { get; }

        bool IsFull { get; }

        IReadOnlyList<GemStack> Contents { get; }

        void SetCapacity(long capacity);

        GemTransferResult Add(GemStack requested, BagChangeReason reason);

        GemTransferResult Remove(GemStack requested, BagChangeReason reason);

        GemStack[] Empty(BagChangeReason reason);
    }

    public interface IInventoryService : IStatefulSimulation<InventoryServiceSnapshot>
    {
        IReadOnlyList<int> PlayerIndices { get; }

        bool TryGetBag(int playerIndex, out IInventoryBag bag);

        IInventoryBag GetOrCreateBag(int playerIndex, long initialCapacity);
    }

    public readonly struct BagContentsChangedEvent
    {
        public BagContentsChangedEvent(int playerIndex, GemStack delta, long usedCapacity, long capacity, BagChangeReason reason)
        {
            PlayerIndex = playerIndex;
            Delta = delta;
            UsedCapacity = usedCapacity;
            Capacity = capacity;
            Reason = reason;
        }

        public int PlayerIndex { get; }

        public GemStack Delta { get; }

        public long UsedCapacity { get; }

        public long Capacity { get; }

        public BagChangeReason Reason { get; }
    }

    public readonly struct BagFilledEvent
    {
        public BagFilledEvent(int playerIndex, long capacity)
        {
            PlayerIndex = playerIndex;
            Capacity = capacity;
        }

        public int PlayerIndex { get; }

        public long Capacity { get; }
    }

    public readonly struct BagEmptiedEvent
    {
        public BagEmptiedEvent(int playerIndex, GemStack[] removedContents, BagChangeReason reason)
        {
            PlayerIndex = playerIndex;
            RemovedContents = removedContents;
            Reason = reason;
        }

        public int PlayerIndex { get; }

        public GemStack[] RemovedContents { get; }

        public BagChangeReason Reason { get; }
    }
}
