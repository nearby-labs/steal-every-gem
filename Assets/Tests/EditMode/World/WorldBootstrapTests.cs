#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.World;

namespace StealEveryGem.Tests.World
{
    public sealed class WorldBootstrapTests
    {
        [Test]
        public void BootstrapModule_RegistersLedgerAndSaveSection()
        {
            var runtime = new GameRuntime(new GameRuntimeOptions
            {
                UseFileSaveStore = false,
                RandomSeed = GameRuntimeOptions.DefaultRandomSeed
            });

            try
            {
                runtime.RegisterModule(new FoundationDataModule());
                runtime.RegisterModule(new WorldLedgerModule());
                runtime.Initialize();
                runtime.Start();

                var ledger = runtime.Services.Resolve<IWorldLedger>();
                var foundationLedger = runtime.Services.Resolve<IGemLedger>();
                Assert.AreSame(ledger, foundationLedger);
                Assert.AreEqual(111000000L, ledger.Validate().RemainingTotal);

                bool foundSaveSection = false;
                foreach (ISaveSectionSource source in runtime.Services.ResolveAll<ISaveSectionSource>())
                {
                    if (source.SaveSectionKey == GemWorldLedger.SaveKey)
                    {
                        foundSaveSection = true;
                        Assert.AreSame(ledger, source);
                    }
                }

                Assert.IsTrue(foundSaveSection, "world.ledger save section was not registered");
            }
            finally
            {
                runtime.Dispose();
            }
        }
    }
}
