using System;
using System.Collections.Generic;

namespace StealEveryGem.Economy.SpikeEconomy
{
    public static class FenceSaleBatcher
    {
        public static FenceSale CreateSale(IEnumerable<GemStack> contents, GemPriceBook priceBook, long maxGemsPerBatch)
        {
            if (contents == null)
            {
                throw new ArgumentNullException(nameof(contents));
            }

            if (priceBook == null)
            {
                throw new ArgumentNullException(nameof(priceBook));
            }

            if (maxGemsPerBatch <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(maxGemsPerBatch), maxGemsPerBatch, "Fence batch capacity must be positive.");
            }

            var counts = new long[GemCatalog.GemTypeCount];
            foreach (GemStack stack in contents)
            {
                int index = GemCatalog.GetIndex(stack.GemType);
                counts[index] = checked(counts[index] + stack.Count);
            }

            var batches = new List<FenceSaleBatch>();
            var currentLines = new List<FenceSaleLine>();
            long currentBatchCount = 0L;

            for (int gemIndex = 0; gemIndex < counts.Length; gemIndex++)
            {
                long remaining = counts[gemIndex];
                GemType gemType = (GemType)gemIndex;
                Money unitPrice = priceBook.GetUnitPrice(gemType);

                while (remaining > 0L)
                {
                    if (currentBatchCount == maxGemsPerBatch)
                    {
                        FlushBatch(batches, currentLines);
                        currentLines = new List<FenceSaleLine>();
                        currentBatchCount = 0L;
                    }

                    long space = maxGemsPerBatch - currentBatchCount;
                    long chunk = Math.Min(remaining, space);
                    currentLines.Add(new FenceSaleLine(gemType, chunk, unitPrice));
                    currentBatchCount = checked(currentBatchCount + chunk);
                    remaining -= chunk;

                    if (currentBatchCount == maxGemsPerBatch)
                    {
                        FlushBatch(batches, currentLines);
                        currentLines = new List<FenceSaleLine>();
                        currentBatchCount = 0L;
                    }
                }
            }

            if (currentLines.Count > 0)
            {
                FlushBatch(batches, currentLines);
            }

            return new FenceSale(batches);
        }

        private static void FlushBatch(List<FenceSaleBatch> batches, List<FenceSaleLine> lines)
        {
            batches.Add(new FenceSaleBatch(batches.Count, new List<FenceSaleLine>(lines)));
        }
    }
}
