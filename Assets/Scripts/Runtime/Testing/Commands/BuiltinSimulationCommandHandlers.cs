#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Testing.Invariants;
using UnityEngine;

namespace StealEveryGem.Testing.Commands
{
    public abstract class SimulationCommandHandlerBase : ISimulationCommandHandler
    {
        public abstract string Verb { get; }

        public virtual int Order => 0;

        public abstract SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context);

        protected static TPayload Payload<TPayload>(ScheduledSimulationCommand command, SimulationCommandContext context) where TPayload : class, new()
        {
            return SimulationCommandPayloads.DeserializeOrDefault<TPayload>(context.Serializer, command.PayloadJson);
        }
    }

    public sealed class NoOpSimulationCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "noop";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            return SimulationCommandResult.Executed();
        }
    }

    public sealed class WaitSimulationCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "wait";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            return SimulationCommandResult.Executed();
        }
    }

    /// <summary>
    /// Executes ledger extraction and deposits the exact extracted composition into the player's bag. The request is
    /// clamped to free bag capacity before extraction so correct ledger/inventory implementations cannot lose gems.
    /// A partial transfer after that point is treated as an integration error because it violates conservation.
    /// </summary>
    public sealed class ExcavateToBagCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "excavate_to_bag";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            ExcavateToBagPayload payload = Payload<ExcavateToBagPayload>(command, context);
            payload.Validate();

            IGemLedger ledger = context.Services.Resolve<IGemLedger>();
            IInventoryService inventory = context.Services.Resolve<IInventoryService>();
            long initialCapacity = payload.InitialBagCapacity > 0 ? payload.InitialBagCapacity : 30L;
            VaultComplexDefinition vault;
            if (payload.InitialBagCapacity <= 0 && context.Services.TryResolve(out vault) && vault != null)
            {
                initialCapacity = vault.StartingBagCapacity;
            }

            IInventoryBag bag = inventory.GetOrCreateBag(payload.PlayerIndex, initialCapacity);
            long maxCount = Math.Min(payload.MaxCount, bag.FreeCapacity);
            if (maxCount <= 0)
            {
                return SimulationCommandResult.Rejected("Player bag is full.");
            }

            GemExcavationResult result = ledger.Excavate(payload.ToRequest(maxCount));
            if (result.ExtractedTotal <= 0)
            {
                return SimulationCommandResult.Rejected("Excavation extracted no gems.");
            }

            long added = 0L;
            IReadOnlyList<GemStack> extracted = result.Extracted;
            for (int i = 0; i < extracted.Count; i++)
            {
                GemTransferResult transfer = bag.Add(extracted[i], BagChangeReason.ExcavationDeposit);
                added += transfer.Transferred;
                if (!transfer.FullyTransferred)
                {
                    return SimulationCommandResult.Error(
                        "Bag accepted only " + transfer.Transferred + " of " + extracted[i].Count + " " + extracted[i].Gem +
                        " after extraction was clamped to free capacity; gem conservation is broken.");
                }
            }

            if (added != result.ExtractedTotal)
            {
                return SimulationCommandResult.Error("Bag transfer total does not equal ledger extraction total.");
            }

            return result.FullySatisfied || result.ExtractedTotal == maxCount
                ? SimulationCommandResult.Executed("Extracted " + result.ExtractedTotal + " gems.")
                : SimulationCommandResult.Rejected("Excavation was only partially satisfied.");
        }
    }

    /// <summary>
    /// Fences the exact current bag composition through the economy contract, then empties the bag only after a
    /// successful sale. This exposes non-atomic economy/inventory integrations immediately in regression scenarios.
    /// </summary>
    public sealed class FenceBagCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "fence_bag";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            PlayerOnlyPayload payload = Payload<PlayerOnlyPayload>(command, context);
            payload.Validate();

            IInventoryService inventory = context.Services.Resolve<IInventoryService>();
            IEconomyService economy = context.Services.Resolve<IEconomyService>();
            IInventoryBag bag;
            if (!inventory.TryGetBag(payload.PlayerIndex, out bag) || bag == null)
            {
                return SimulationCommandResult.Rejected("Player has no bag.");
            }

            if (bag.UsedCapacity <= 0)
            {
                return SimulationCommandResult.Rejected("Player bag is empty.");
            }

            var contents = new List<GemStack>(bag.Contents);
            SaleResult sale = economy.FenceGems(payload.PlayerIndex, contents);
            if (!sale.Completed)
            {
                return SimulationCommandResult.Rejected("Fence rejected sale: " + sale.FailureReason);
            }

            GemStack[] removed = bag.Empty(BagChangeReason.FenceWithdrawal);
            long removedCount = GemStackUtility.SumCounts(removed);
            long soldCount = sale.Quote == null ? removedCount : sale.Quote.TotalGemCount;
            if (removedCount != soldCount)
            {
                return SimulationCommandResult.Error(
                    "Fence sale count " + soldCount + " does not match bag withdrawal count " + removedCount + "; sale is not atomic.");
            }

            return SimulationCommandResult.Executed("Fenced " + removedCount + " gems.");
        }
    }

    public sealed class PurchaseCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "purchase";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            PurchaseCommandPayload payload = Payload<PurchaseCommandPayload>(command, context);
            payload.Validate();

            IEconomyService economy = context.Services.Resolve<IEconomyService>();
            PurchaseResult result = economy.TryPurchase(payload.OfferId, payload.PlayerIndex);
            return result.Completed
                ? SimulationCommandResult.Executed("Purchased " + payload.OfferId + ".")
                : SimulationCommandResult.Rejected("Purchase rejected: " + result.FailureReason);
        }
    }

    public sealed class MachineCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "machine";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            MachineCommandPayload payload = Payload<MachineCommandPayload>(command, context);
            payload.Validate();

            IMachineAutomationService machines = context.Services.Resolve<IMachineAutomationService>();
            MachineCommandResult result = machines.Execute(payload.ToCommand());
            return result.Accepted
                ? SimulationCommandResult.Executed("Machine command accepted.")
                : SimulationCommandResult.Rejected("Machine command rejected: " + result.FailureReason);
        }
    }

    public sealed class UnlockToolCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "unlock_tool";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            ToolCommandPayload payload = Payload<ToolCommandPayload>(command, context);
            payload.Validate();
            IPlayerToolbelt toolbelt = FindToolbelt(context, payload.PlayerIndex);
            toolbelt.UnlockTool(payload.Tool);
            return SimulationCommandResult.Executed("Unlocked " + payload.Tool + ".");
        }

        internal static IPlayerToolbelt FindToolbelt(SimulationCommandContext context, int playerIndex)
        {
            IReadOnlyList<IPlayerToolbelt> toolbelts = context.Services.ResolveAll<IPlayerToolbelt>();
            for (int i = 0; i < toolbelts.Count; i++)
            {
                if (toolbelts[i].PlayerIndex == playerIndex)
                {
                    return toolbelts[i];
                }
            }

            throw new InvalidOperationException("No player toolbelt is registered for player " + playerIndex + ".");
        }
    }

    public sealed class SelectToolCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "select_tool";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            ToolCommandPayload payload = Payload<ToolCommandPayload>(command, context);
            payload.Validate();
            IPlayerToolbelt toolbelt = UnlockToolCommandHandler.FindToolbelt(context, payload.PlayerIndex);
            return toolbelt.TrySelectTool(payload.Tool)
                ? SimulationCommandResult.Executed("Selected " + payload.Tool + ".")
                : SimulationCommandResult.Rejected("Tool is not unlocked or cannot be selected.");
        }
    }

    public sealed class SaveGameCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "save_game";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            SaveGameCommandPayload payload = Payload<SaveGameCommandPayload>(command, context);
            payload.Validate();
            ISaveGameService saves = context.Services.Resolve<ISaveGameService>();
            SaveOperationResult result = saves.Save(payload.SlotId, payload.DisplayName);
            return result.Success
                ? SimulationCommandResult.Executed("Saved slot " + payload.SlotId + ".")
                : SimulationCommandResult.Error("Save failed: " + result.ErrorMessage);
        }
    }

    public sealed class LoadGameCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "load_game";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            SaveGameCommandPayload payload = Payload<SaveGameCommandPayload>(command, context);
            payload.Validate();
            ISaveGameService saves = context.Services.Resolve<ISaveGameService>();
            SaveOperationResult result = saves.Load(payload.SlotId);
            return result.Success
                ? SimulationCommandResult.Executed("Loaded slot " + payload.SlotId + ".")
                : SimulationCommandResult.Error("Load failed: " + result.ErrorMessage);
        }
    }

    public sealed class SetTimeScaleCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "set_time_scale";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            TimeScaleCommandPayload payload = Payload<TimeScaleCommandPayload>(command, context);
            payload.Validate();
            context.Clock.SetTimeScale(payload.TimeScale);
            return SimulationCommandResult.Executed("Time scale set to " + payload.TimeScale + ".");
        }
    }

    public sealed class AssertInvariantsCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "assert_invariants";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            SimulationInvariantValidator validator = context.Services.Resolve<SimulationInvariantValidator>();
            InvariantValidationReport report = validator.Validate();
            return report.Passed
                ? SimulationCommandResult.Executed("Invariants passed.")
                : SimulationCommandResult.Error("Invariant failure: " + report.FirstViolation);
        }
    }

    public sealed class MarkerCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "marker";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            MarkerCommandPayload payload = Payload<MarkerCommandPayload>(command, context);
            if (string.IsNullOrWhiteSpace(payload.Marker))
            {
                return SimulationCommandResult.Error("Marker command requires a non-empty Marker value.");
            }

            context.Events.Publish(new QaMarkerEvent(payload.Marker, payload.Details, context.SimulationTime, context.Clock.TickIndex));
            return SimulationCommandResult.Executed(payload.Marker);
        }
    }

    public sealed class PresentationProbeCommandHandler : SimulationCommandHandlerBase
    {
        public override string Verb => "presentation_probe";

        public override SimulationCommandResult Execute(ScheduledSimulationCommand command, SimulationCommandContext context)
        {
            PresentationProbePayload payload = Payload<PresentationProbePayload>(command, context);
            payload.Validate();
            int seed = unchecked((int)(context.Seed ^ (ulong)context.Clock.TickIndex));
            context.Events.Publish(AudioCueRequestedEvent.NonSpatial(payload.ProbeId + ".audio", AudioCueBus.Effects, payload.Volume));
            context.Events.Publish(new VisualEffectRequestedEvent(
                payload.ProbeId + ".vfx",
                Vector3.zero,
                Vector3.up,
                payload.Scale,
                payload.Intensity,
                new Color32(255, 255, 255, 255),
                seed));
            context.Events.Publish(new CameraImpulseRequestedEvent(payload.ProbeId + ".camera", payload.Intensity, 0.1f));
            return SimulationCommandResult.Executed("Presentation probe emitted.");
        }
    }
}
