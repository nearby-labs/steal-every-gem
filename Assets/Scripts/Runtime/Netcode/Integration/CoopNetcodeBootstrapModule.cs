#nullable enable

using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Reflection-discovered composition hook. It registers only netcode-owned abstractions and adapts foundation
    /// services when downstream lanes provide them; it does not create gameplay rules or transport singletons itself.
    /// Scene integration still owns creating/configuring CoopSessionShell and pumping TickAuthority from the game clock.
    /// </summary>
    [GameBootstrapModule]
    public sealed class CoopNetcodeBootstrapModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Simulation + 500;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (!services.IsRegistered<CoopNetworkConfig>())
            {
                services.RegisterSingleton(CoopNetworkConfig.CreateDefault());
            }

            if (!services.IsRegistered<ICoopSimulationGateway>())
            {
                services.RegisterFactory<ICoopSimulationGateway>(resolver =>
                {
                    IGemLedger? gemLedger = resolver.TryResolve(out IGemLedger resolvedLedger) ? resolvedLedger : null;
                    IInventoryService? inventory = resolver.TryResolve(out IInventoryService resolvedInventory) ? resolvedInventory : null;
                    IEconomyService? economy = resolver.TryResolve(out IEconomyService resolvedEconomy) ? resolvedEconomy : null;
                    IMachineAutomationService? machines = resolver.TryResolve(out IMachineAutomationService resolvedMachines) ? resolvedMachines : null;
                    ICoopToolOwnershipProvider? toolOwnership = resolver.TryResolve(out ICoopToolOwnershipProvider resolvedToolOwnership) ? resolvedToolOwnership : null;
                    return new FoundationCoopSimulationGateway(gemLedger, inventory, economy, machines, 30L, toolOwnership);
                });
            }

            if (!services.IsRegistered<ICoopPlatformServices>())
            {
                services.RegisterSingleton<ICoopPlatformServices>(CoopPlatformUnavailableProviders.CreateSteamUnavailable());
            }
        }
    }
}
