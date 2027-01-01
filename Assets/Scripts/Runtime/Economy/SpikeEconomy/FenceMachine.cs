using System;
using System.Collections.Generic;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public sealed class FenceMachine
    {
        public const long DefaultBatchCapacity = 500L;

        private readonly GemPriceBook _priceBook;
        private readonly Queue<FenceSaleBatch> _pendingBatches;
        private long _pendingGemCount;
        private Money _pendingValue;
        private int _nextBatchSequenceNumber;

        public FenceMachine(GemPriceBook priceBook)
            : this(priceBook, DefaultBatchCapacity)
        {
        }

        public FenceMachine(GemPriceBook priceBook, long batchCapacity)
        {
            if (priceBook == null)
            {
                throw new ArgumentNullException(nameof(priceBook));
            }

            if (batchCapacity <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(batchCapacity), batchCapacity, "Fence batch capacity must be positive.");
            }

            _priceBook = priceBook;
            BatchCapacity = batchCapacity;
            _pendingBatches = new Queue<FenceSaleBatch>();
            _pendingValue = Money.Zero;
        }

        public long BatchCapacity { get; }
        public int PendingBatchCount => _pendingBatches.Count;
        public long PendingGemCount => _pendingGemCount;
        public Money PendingValue => _pendingValue;
        public bool HasPendingBatches => _pendingBatches.Count > 0;
        public long LifetimeGemsFenced { get; private set; }
        public Money LifetimeMoneyFenced { get; private set; }

        public FenceIntake LoadBag(LootBag bag)
        {
            if (bag == null)
            {
                throw new ArgumentNullException(nameof(bag));
            }

            FenceSale sale = FenceSaleBatcher.CreateSale(bag.GetComposition(), _priceBook, BatchCapacity);
            bag.RemoveAll();
            foreach (FenceSaleBatch batch in sale.Batches)
            {
                var queuedBatch = new FenceSaleBatch(_nextBatchSequenceNumber, new List<FenceSaleLine>(batch.Lines));
                _nextBatchSequenceNumber++;
                _pendingBatches.Enqueue(queuedBatch);
            }

            _pendingGemCount = checked(_pendingGemCount + sale.TotalGems);
            _pendingValue += sale.TotalValue;
            return new FenceIntake(sale.TotalGems, sale.TotalValue, sale.Batches.Count, sale.CreateAggregatedLedgerLines());
        }

        public IReadOnlyList<FenceSaleBatch> GetPendingBatches()
        {
            return new List<FenceSaleBatch>(_pendingBatches);
        }

        public bool TryProcessNextBatch(Wallet wallet, out FenceBatchSettlement settlement)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (_pendingBatches.Count == 0)
            {
                settlement = null;
                return false;
            }

            FenceSaleBatch batch = _pendingBatches.Peek();
            long newLifetimeGems = checked(LifetimeGemsFenced + batch.TotalGems);
            Money newLifetimeMoney = LifetimeMoneyFenced + batch.Subtotal;
            wallet.Deposit(batch.Subtotal);
            _pendingBatches.Dequeue();

            LifetimeGemsFenced = newLifetimeGems;
            LifetimeMoneyFenced = newLifetimeMoney;
            _pendingGemCount = checked(_pendingGemCount - batch.TotalGems);
            _pendingValue -= batch.Subtotal;

            settlement = new FenceBatchSettlement(batch, wallet.Balance);
            return true;
        }

        public FenceSettlementSummary ProcessAll(Wallet wallet)
        {
            return ProcessBatches(wallet, int.MaxValue);
        }

        public FenceSettlementSummary ProcessBatches(Wallet wallet, int maxBatches)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (maxBatches < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxBatches), maxBatches, "Batch limit cannot be negative.");
            }

            int processed = 0;
            long gems = 0L;
            Money value = Money.Zero;

            while (processed < maxBatches && HasPendingBatches)
            {
                FenceBatchSettlement settlement;
                if (!TryProcessNextBatch(wallet, out settlement))
                {
                    break;
                }

                processed++;
                gems = checked(gems + settlement.Batch.TotalGems);
                value += settlement.Batch.Subtotal;
            }

            return new FenceSettlementSummary(processed, gems, value, wallet.Balance);
        }

        public FenceMachineSnapshot CreateSnapshot()
        {
            var batches = new List<FenceSaleBatchSnapshot>();
            foreach (FenceSaleBatch batch in _pendingBatches)
            {
                var lines = new List<FenceSaleLineSnapshot>();
                foreach (FenceSaleLine line in batch.Lines)
                {
                    lines.Add(new FenceSaleLineSnapshot
                    {
                        GemType = (int)line.GemType,
                        Count = line.Count,
                        UnitPriceCents = line.UnitPrice.Cents
                    });
                }

                batches.Add(new FenceSaleBatchSnapshot
                {
                    SequenceNumber = batch.SequenceNumber,
                    Lines = lines.ToArray()
                });
            }

            return new FenceMachineSnapshot
            {
                BatchCapacity = BatchCapacity,
                NextBatchSequenceNumber = _nextBatchSequenceNumber,
                LifetimeGemsFenced = LifetimeGemsFenced,
                LifetimeMoneyFencedCents = LifetimeMoneyFenced.Cents,
                PendingBatches = batches.ToArray()
            };
        }

        public static FenceMachine Restore(FenceMachineSnapshot snapshot, GemPriceBook priceBook)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var machine = new FenceMachine(priceBook, snapshot.BatchCapacity);
            machine._nextBatchSequenceNumber = snapshot.NextBatchSequenceNumber;
            machine.LifetimeGemsFenced = snapshot.LifetimeGemsFenced;
            machine.LifetimeMoneyFenced = Money.FromCents(snapshot.LifetimeMoneyFencedCents);

            if (snapshot.PendingBatches != null)
            {
                foreach (FenceSaleBatchSnapshot batchSnapshot in snapshot.PendingBatches)
                {
                    var lines = new List<FenceSaleLine>();
                    if (batchSnapshot.Lines != null)
                    {
                        foreach (FenceSaleLineSnapshot lineSnapshot in batchSnapshot.Lines)
                        {
                            lines.Add(new FenceSaleLine(
                                (GemType)lineSnapshot.GemType,
                                lineSnapshot.Count,
                                Money.FromCents(lineSnapshot.UnitPriceCents)));
                        }
                    }

                    var batch = new FenceSaleBatch(batchSnapshot.SequenceNumber, lines);
                    machine._pendingBatches.Enqueue(batch);
                    machine._pendingGemCount = checked(machine._pendingGemCount + batch.TotalGems);
                    machine._pendingValue += batch.Subtotal;
                }
            }

            return machine;
        }
    }
}
