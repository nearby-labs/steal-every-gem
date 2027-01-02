#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Events;
using StealEveryGem.Data;
using StealEveryGem.Economy;
using UnityEngine;

namespace StealEveryGem.Tests.Economy
{
    public abstract class EconomyTestFixture
    {
        protected EventBus Events = null!;
        protected GameCatalogSet Catalogs = null!;
        protected EconomyCatalog EconomyCatalog = null!;
        protected EconomyInventoryService Inventory = null!;
        protected EconomyToolbeltService Toolbelts = null!;
        protected EconomyWallet Wallet = null!;
        protected EconomyService Economy = null!;
        protected EconomyTubePortShippingService TubeShipping = null!;

        [SetUp]
        public void CreateEconomyHarness()
        {
            Events = new EventBus();
            Catalogs = GameCatalogSet.CreateDefault();
            EconomyCatalog = EconomyCatalog.CreateDefault();
            Inventory = new EconomyInventoryService(Catalogs.VaultComplex.MaxPlayers, Events);
            Toolbelts = new EconomyToolbeltService(Catalogs.VaultComplex.MaxPlayers, Events);
            Wallet = new EconomyWallet(Events);
            Economy = new EconomyService(
                EconomyCatalog,
                Catalogs.Gems,
                Catalogs.Tools,
                Catalogs.VaultComplex,
                Inventory,
                Toolbelts,
                Wallet,
                Events);
            TubeShipping = new EconomyTubePortShippingService(Economy, Inventory, Events);
        }

        [TearDown]
        public void DestroyEconomyHarness()
        {
            Object.DestroyImmediate(EconomyCatalog);
            Object.DestroyImmediate(Catalogs.Gems);
            Object.DestroyImmediate(Catalogs.Tools);
            Object.DestroyImmediate(Catalogs.VaultComplex);
            Events.Clear();
        }

        protected void DepositDollars(long cents)
        {
            Wallet.Deposit(new StealEveryGem.Core.Contracts.CurrencyAmount(StealEveryGem.Core.Contracts.CurrencyKind.Dollars, cents), StealEveryGem.Core.Contracts.CurrencyTransactionReason.GeodeReward);
        }
    }
}
