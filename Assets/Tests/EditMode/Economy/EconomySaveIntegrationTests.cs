#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Economy;
using UnityEngine;

namespace StealEveryGem.Tests.Economy
{
    public sealed class EconomySaveIntegrationTests
    {
        [Test]
        public void RuntimeSaveLoad_RestoresEconomyInventoryToolbeltShopAndWalletSectionsTogether()
        {
            var runtime = new GameRuntime(new GameRuntimeOptions
            {
                UseFileSaveStore = false,
                RandomSeed = 123456789123456789UL
            });

            GameCatalogSet? catalogs = null;
            EconomyCatalog? economyCatalog = null;
            try
            {
                runtime.RegisterModule(new FoundationDataModule());
                runtime.RegisterModule(new EconomyModule());
                runtime.Initialize();
                runtime.Start();

                catalogs = runtime.Services.Resolve<GameCatalogSet>();
                economyCatalog = runtime.Services.Resolve<EconomyCatalog>();
                var economy = runtime.Services.Resolve<IEconomyRuntimeService>();
                var inventory = runtime.Services.Resolve<IInventoryService>();
                var toolbelts = runtime.Services.Resolve<EconomyToolbeltService>();
                var wallet = runtime.Services.Resolve<EconomyWallet>();
                var saves = runtime.Services.Resolve<ISaveGameService>();

                economy.EnsurePlayer(0);
                IInventoryBag bag;
                Assert.IsTrue(inventory.TryGetBag(0, out bag));
                bag.Add(new GemStack(GemId.Sapphire, 2L), BagChangeReason.ExcavationDeposit);
                bag.Add(new GemStack(GemId.Emerald, 1L), BagChangeReason.ExcavationDeposit);
                SaleResult sale = economy.FenceBag(0);
                Assert.IsTrue(sale.Completed, sale.FailureReason);
                Assert.AreEqual(3900L, sale.Quote.TotalCents);

                wallet.Deposit(new CurrencyAmount(CurrencyKind.Dollars, 2000000000L), CurrencyTransactionReason.GeodeReward);
                Assert.IsTrue(economy.TryPurchase("shop.bag.01.pouch", 0).Completed);
                Assert.IsTrue(economy.TryPurchase("shop.tool.bucket", 0).Completed);
                Assert.IsTrue(economy.TryPurchase("shop.machine.tube-port.1", 0).Completed);
                Assert.IsTrue(economy.TryPurchase("shop.machine.drone.1", 0).Completed);
                Assert.IsTrue(economy.TryPurchase("shop.upgrade.drone-payload.1", 0).Completed);
                Assert.IsTrue(economy.TryAddGemValueFacet(GemId.Sapphire));
                economy.AddGlobalSaleBonusBasisPoints(500);
                economy.AddBagCapacityFlatBonus(0, 10L);

                bag.Add(new GemStack(GemId.Sapphire, 7L), BagChangeReason.ExcavationDeposit);
                IPlayerToolbelt belt = toolbelts.GetOrCreateToolbelt(0);
                Assert.IsTrue(belt.TrySelectTool(ToolId.Bucket));

                SaveOperationResult save = saves.Save("economy-integration", "Economy Integration");
                Assert.IsTrue(save.Success, save.ErrorMessage);
                Assert.AreEqual(0, save.Warnings.Length);

                long expectedBalance = wallet.GetBalance(CurrencyKind.Dollars);
                long expectedLifetimeEarned = wallet.LifetimeDollarCentsEarned;

                bag.Empty(BagChangeReason.Restore);
                bag.Add(new GemStack(GemId.Ruby, 2L), BagChangeReason.ExcavationDeposit);
                wallet.Deposit(new CurrencyAmount(CurrencyKind.Dollars, 123456L), CurrencyTransactionReason.GeodeReward);
                Assert.IsTrue(economy.TryPurchase("shop.bag.02.belt-pouch", 0).Completed);
                Assert.IsTrue(economy.TryAddGemValueFacet(GemId.Sapphire));
                Assert.IsTrue(belt.TrySelectTool(ToolId.BareHands));

                SaveOperationResult load = saves.Load("economy-integration");
                Assert.IsTrue(load.Success, load.ErrorMessage);
                Assert.AreEqual(0, load.Warnings.Length, string.Join("\n", load.Warnings));

                Assert.AreEqual(expectedBalance, wallet.GetBalance(CurrencyKind.Dollars));
                Assert.AreEqual(expectedLifetimeEarned, wallet.LifetimeDollarCentsEarned);
                Assert.AreEqual(1, economy.GetHighestOwnedBagTier(0));
                Assert.AreEqual(90L, economy.GetEffectiveBagCapacity(0));
                Assert.AreEqual(1, economy.GetGemValueFacetLevel(GemId.Sapphire));
                Assert.AreEqual(500, economy.GlobalSaleBonusBasisPoints);
                Assert.AreEqual(1, economy.GetMachineUpgradeLevel("upgrade.drone.payload"));
                Assert.IsTrue(economy.IsMachineEntitled(new MachineInstanceId(MachineKind.TubePort, ChamberId.Strongroom, 0)));

                IInventoryBag restoredBag;
                Assert.IsTrue(inventory.TryGetBag(0, out restoredBag));
                Assert.AreEqual(90L, restoredBag.Capacity);
                Assert.AreEqual(7L, restoredBag.UsedCapacity);
                Assert.AreEqual(1, restoredBag.Contents.Count);
                Assert.AreEqual(GemId.Sapphire, restoredBag.Contents[0].Gem);
                Assert.AreEqual(7L, restoredBag.Contents[0].Count);

                IPlayerToolbelt restoredBelt;
                Assert.IsTrue(toolbelts.TryGetToolbelt(0, out restoredBelt));
                Assert.AreEqual(ToolId.Bucket, restoredBelt.ActiveTool);
                Assert.IsTrue(restoredBelt.IsToolUnlocked(ToolId.Bucket));
            }
            finally
            {
                runtime.Dispose();
                if (economyCatalog != null)
                {
                    Object.DestroyImmediate(economyCatalog);
                }

                if (catalogs != null)
                {
                    Object.DestroyImmediate(catalogs.Gems);
                    Object.DestroyImmediate(catalogs.Tools);
                    Object.DestroyImmediate(catalogs.VaultComplex);
                }
            }
        }
    }
}
