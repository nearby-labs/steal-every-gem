#nullable enable

using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Testing.Bots;
using StealEveryGem.Testing.Commands;
using StealEveryGem.Testing.FastForward;
using StealEveryGem.Testing.Invariants;
using StealEveryGem.Testing.SaveValidation;
using StealEveryGem.Testing.Snapshots;

namespace StealEveryGem.Testing
{
    /// <summary>
    /// Explicit QA composition module for test/validation runtimes. It is intentionally not auto-discovered by the
    /// production bootstrapper: test bootstraps opt in by registering this module, keeping bot/cheat-like commands out
    /// of shipping runtime composition while preserving exact production contracts for validation.
    /// </summary>
    public sealed class QaAutomationModule : IGameBootstrapModule
    {
        public const int QaValidationOrder = 2000;

        public int Order => QaValidationOrder;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            services.RegisterSingleton<ISimulationCommandHandler>(new NoOpSimulationCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new WaitSimulationCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new ExcavateToBagCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new FenceBagCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new PurchaseCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new MachineCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new UnlockToolCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new SelectToolCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new SaveGameCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new LoadGameCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new SetTimeScaleCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new AssertInvariantsCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new MarkerCommandHandler());
            services.RegisterSingleton<ISimulationCommandHandler>(new PresentationProbeCommandHandler());

            services.RegisterFactory<SimulationCommandDispatcher>(resolver => new SimulationCommandDispatcher(
                resolver,
                resolver.Resolve<IEventBus>()));
            services.RegisterFactory<SimulationStateSnapshotter>(resolver => new SimulationStateSnapshotter(
                resolver.Resolve<ISaveJsonSerializer>()));
            services.RegisterFactory<SimulationInvariantValidator>(resolver => new SimulationInvariantValidator(resolver));
            FastForwardSimulation? fastForward = null;
            FastForwardSimulation CreateFastForward(IServiceResolver resolver)
            {
                if (fastForward == null)
                {
                    fastForward = new FastForwardSimulation(
                        resolver.Resolve<GameRuntime>(),
                        resolver.Resolve<SimulationCommandDispatcher>(),
                        resolver.Resolve<SimulationStateSnapshotter>(),
                        resolver.Resolve<SimulationInvariantValidator>());
                }

                return fastForward;
            }

            services.RegisterFactory<IFastForwardSimulation>(CreateFastForward);
            services.RegisterFactory<FastForwardSimulation>(CreateFastForward);
            services.RegisterFactory<BotProgramGenerator>(resolver => new BotProgramGenerator(
                resolver.Resolve<ISaveJsonSerializer>()));
            services.RegisterFactory<SaveCorruptionHarness>(resolver => new SaveCorruptionHarness(
                resolver.Resolve<ISaveJsonSerializer>()));
        }
    }
}
