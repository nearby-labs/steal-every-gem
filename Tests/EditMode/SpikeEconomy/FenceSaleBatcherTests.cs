using System.Linq;
using NUnit.Framework;
using StealEveryGem.Economy.SpikeEconomy;

namespace StealEveryGem.Tests.EditMode.SpikeEconomy
{
    public sealed class FenceSaleBatcherTests
    {
        [Test]
        public void BatchingSortsGemTypesAndMergesDuplicateInputStacks()
        {
            var contents = new[]
            {
                new GemStack(GemType.Diamond, 25L),
                new GemStack(GemType.Sapphire, 40L),
                new GemStack(GemType.Diamond, 5L)
            };

            FenceSale sale = FenceSaleBatcher.CreateSale(contents, GemPriceBook.CreateBase(), 100L);

            Assert.AreEqual(1, sale.Batches.Count);
            Assert.AreEqual(2, sale.Batches[0].Lines.Count);
            Assert.AreEqual(GemType.Sapphire, sale.Batches[0].Lines[0].GemType);
            Assert.AreEqual(40L, sale.Batches[0].Lines[0].Count);
            Assert.AreEqual(GemType.Diamond, sale.Batches[0].Lines[1].GemType);
            Assert.AreEqual(30L, sale.Batches[0].Lines[1].Count);
            Assert.AreEqual(70L, sale.TotalGems);
            Assert.AreEqual(Money.FromWholeDollars(5200L), sale.TotalValue);
        }

        [Test]
        public void BatchingSplitsLargeStacksAcrossDeterministicBatchBoundaries()
        {
            var contents = new[]
            {
                new GemStack(GemType.Emerald, 5L),
                new GemStack(GemType.Sapphire, 25L)
            };

            FenceSale sale = FenceSaleBatcher.CreateSale(contents, GemPriceBook.CreateBase(), 10L);

            Assert.AreEqual(3, sale.Batches.Count);
            Assert.AreEqual(0, sale.Batches[0].SequenceNumber);
            Assert.AreEqual(1, sale.Batches[1].SequenceNumber);
            Assert.AreEqual(2, sale.Batches[2].SequenceNumber);

            Assert.AreEqual(1, sale.Batches[0].Lines.Count);
            Assert.AreEqual(GemType.Sapphire, sale.Batches[0].Lines[0].GemType);
            Assert.AreEqual(10L, sale.Batches[0].Lines[0].Count);

            Assert.AreEqual(1, sale.Batches[1].Lines.Count);
            Assert.AreEqual(GemType.Sapphire, sale.Batches[1].Lines[0].GemType);
            Assert.AreEqual(10L, sale.Batches[1].Lines[0].Count);

            Assert.AreEqual(2, sale.Batches[2].Lines.Count);
            Assert.AreEqual(GemType.Sapphire, sale.Batches[2].Lines[0].GemType);
            Assert.AreEqual(5L, sale.Batches[2].Lines[0].Count);
            Assert.AreEqual(GemType.Emerald, sale.Batches[2].Lines[1].GemType);
            Assert.AreEqual(5L, sale.Batches[2].Lines[1].Count);

            Assert.AreEqual(30L, sale.TotalGems);
            Assert.AreEqual(Money.FromWholeDollars(350L), sale.TotalValue);
        }

        [Test]
        public void AggregatedLedgerLinesCollapseBatchSplitsBackIntoOneLinePerGem()
        {
            var contents = new[]
            {
                new GemStack(GemType.Sapphire, 25L),
                new GemStack(GemType.Emerald, 5L)
            };

            FenceSale sale = FenceSaleBatcher.CreateSale(contents, GemPriceBook.CreateBase(), 10L);
            var lines = sale.CreateAggregatedLedgerLines().ToArray();

            Assert.AreEqual(2, lines.Length);
            Assert.AreEqual(GemType.Sapphire, lines[0].GemType);
            Assert.AreEqual(25L, lines[0].Count);
            Assert.AreEqual(Money.FromWholeDollars(250L), lines[0].Subtotal);
            Assert.AreEqual(GemType.Emerald, lines[1].GemType);
            Assert.AreEqual(5L, lines[1].Count);
            Assert.AreEqual(Money.FromWholeDollars(100L), lines[1].Subtotal);
        }

        [Test]
        public void EmptyInputCreatesEmptySale()
        {
            FenceSale sale = FenceSaleBatcher.CreateSale(new GemStack[0], GemPriceBook.CreateBase(), 10L);
            Assert.AreEqual(0, sale.Batches.Count);
            Assert.AreEqual(0L, sale.TotalGems);
            Assert.AreEqual(Money.Zero, sale.TotalValue);
        }
    }
}
