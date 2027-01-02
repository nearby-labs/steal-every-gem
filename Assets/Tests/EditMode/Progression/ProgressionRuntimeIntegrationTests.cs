#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Services;

namespace StealEveryGem.Tests.Progression
{
    public sealed class ProgressionRuntimeIntegrationTests
    {
        [Test]
        public void FencedLedgerSale_CompletesVaultAndOpensHatch()
        {
            var bus = new EventBus();
            var clock = new DeterministicGameClock();
            var random = new XorShift64Random(123456789UL);
            var service = new ProgressionRuntimeService(
                GameCatalogSet.CreateDefault(),
                ProgressionContentCatalog.CreateDefault(),
                bus,
                clock,
                random,
                null);
            service.Initialize(new GameRuntimeContext(new ServiceRegistry(), bus, clock, random));

            PublishExcavation(bus, 1L);
            bus.Publish(new BagFilledEvent(0, 30L));
            PublishSale(bus, 1L);
            PublishSale(bus, 999999L);

            Assert.AreEqual(ChamberProgressState.Emptied, service.GetChamberState(ChamberId.Vault));
            Assert.IsTrue(service.IsHatchOpen(ChamberId.Vault));
            Assert.IsTrue(service.CanDescend(ChamberId.Vault));
            Assert.IsTrue(service.TryGetObjective("objective.empty_vault", out ObjectiveSnapshot objective));
            Assert.AreEqual(ObjectiveStatus.Completed, objective.Status);
        }

        [Test]
        public void DetailedSaveRestore_PreservesVaultCompletion()
        {
            var bus = new EventBus();
            var clock = new DeterministicGameClock();
            var random = new XorShift64Random(123456789UL);
            var service = new ProgressionRuntimeService(GameCatalogSet.CreateDefault(), ProgressionContentCatalog.CreateDefault(), bus, clock, random, null);
            service.Initialize(new GameRuntimeContext(new ServiceRegistry(), bus, clock, random));
            var line = new SaleLine(new GemStack(GemId.Sapphire, 1000000L), 100L, 100000000L);
            bus.Publish(new GemsFencedEvent(new SaleResult(0, new SaleQuote(new[] { line }, 100000000L), true, string.Empty)));
            var save = service.CaptureDetailedState();

            var restored = new ProgressionRuntimeService(GameCatalogSet.CreateDefault(), ProgressionContentCatalog.CreateDefault(), bus, clock, random, null);
            restored.RestoreDetailedState(save);

            Assert.AreEqual(ChamberProgressState.Emptied, restored.GetChamberState(ChamberId.Vault));
            Assert.IsTrue(restored.IsHatchOpen(ChamberId.Vault));
            Assert.AreEqual(service.CaptureDetailedState().Geodes.TotalCracked, restored.CaptureDetailedState().Geodes.TotalCracked);
        }

        private static void PublishExcavation(EventBus bus, long count)
        {
            var coordinate = new GemChunkCoordinate(ChamberId.Vault, 0, 0, 0);
            var request = new GemExcavationRequest(coordinate, 1.0f, count, ExcavationMode.Surface, ExcavationSourceKind.PlayerTool, 0, ToolId.BareHands);
            var result = new GemExcavationResult(request, new[] { new GemStack(GemId.Sapphire, count) }, 1000000L - count, false, false, -1);
            bus.Publish(new GemsExcavatedEvent(request, result));
        }

        private static void PublishSale(EventBus bus, long count)
        {
            var line = new SaleLine(new GemStack(GemId.Sapphire, count), 100L, count * 100L);
            bus.Publish(new GemsFencedEvent(new SaleResult(0, new SaleQuote(new[] { line }, count * 100L), true, string.Empty)));
        }
    }
}
