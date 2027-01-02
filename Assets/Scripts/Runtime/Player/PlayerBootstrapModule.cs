#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;
using StealEveryGem.Player.Input;
using StealEveryGem.Player.Integration;
using StealEveryGem.Player.Movement;
using StealEveryGem.Player.Tools;

namespace StealEveryGem.Player
{
    /// <summary>Reflection-discovered composition module for the player lane; no bootstrapper edits are required.</summary>
    [GameBootstrapModule]
    public sealed class PlayerBootstrapModule : IGameBootstrapModule
    {
        public int Order => BootstrapOrders.Presentation;

        public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var movementTuning = PlayerMovementTuning.CreateDefault();
            var lookTuning = PlayerLookTuning.CreateDefault();
            var toolTuning = PlayerToolTuning.CreateDefault();
            ValidateTuning(movementTuning, lookTuning, toolTuning);
            services.RegisterSingleton(movementTuning);
            services.RegisterSingleton(lookTuning);
            services.RegisterSingleton(toolTuning);

            services.RegisterFactory<IPlayerToolEnvironment>(resolver =>
            {
                resolver.TryResolve(out IGemLedger gemLedger);
                resolver.TryResolve(out IInventoryService inventoryService);
                resolver.TryResolve(out IPlayerGemWorldTargeting worldTargeting);
                resolver.TryResolve(out IPlayerToolModifierProvider modifiers);
                resolver.TryResolve(out ITubeLanceConnectionProvider tubeConnections);
                resolver.TryResolve(out IDroneSwarmDesignationSink droneSwarmSink);
                resolver.TryResolve(out IAutomatedExtractionSink automatedExtractionSink);
                resolver.TryResolve(out VaultComplexDefinition vaultComplex);
                return new ContractPlayerToolEnvironment(
                    context.Events,
                    context.Clock,
                    toolTuning,
                    gemLedger,
                    inventoryService,
                    worldTargeting,
                    modifiers,
                    tubeConnections,
                    droneSwarmSink,
                    automatedExtractionSink,
                    vaultComplex);
            });

            services.RegisterFactory<PlayerRuntimeService>(resolver =>
            {
                if (!resolver.TryResolve(out ToolCatalog toolCatalog))
                {
                    toolCatalog = ToolCatalog.CreateDefault();
                }

                return new PlayerRuntimeService(
                    context.Events,
                    movementTuning,
                    lookTuning,
                    toolTuning,
                    toolCatalog,
                    resolver.Resolve<IPlayerToolEnvironment>());
            });
            services.RegisterFactory<IPlayerInteractionService>(resolver => resolver.Resolve<PlayerRuntimeService>());
            services.RegisterFactory<IPlayerToolbeltProvider>(resolver => resolver.Resolve<PlayerRuntimeService>());
            services.RegisterFactory<ISaveSectionSource>(resolver => resolver.Resolve<PlayerRuntimeService>());
        }

        private static void ValidateTuning(PlayerMovementTuning movement, PlayerLookTuning look, PlayerToolTuning tools)
        {
            var errors = new List<string>();
            if (!movement.Validate())
            {
                errors.Add("movement tuning");
            }

            if (!look.Validate())
            {
                errors.Add("look tuning");
            }

            if (!tools.Validate())
            {
                errors.Add("tool tuning");
            }

            if (errors.Count == 0)
            {
                return;
            }

            var message = new StringBuilder("Player lane tuning validation failed for:");
            for (int i = 0; i < errors.Count; i++)
            {
                message.Append(' ').Append(errors[i]);
            }

            throw new InvalidOperationException(message.ToString());
        }
    }
}
