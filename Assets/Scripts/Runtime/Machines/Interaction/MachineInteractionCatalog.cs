#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Machines.Interaction
{
    public interface IMachineInteractionCatalog
    {
        IReadOnlyList<IInteractionTarget> Targets { get; }

        bool TryGetTarget(string interactionId, out IInteractionTarget target);
    }

    /// <summary>
    /// Stable catalog of machine interaction adapters. The player lane can register these targets without learning
    /// machine command details or duplicating machine rules.
    /// </summary>
    public sealed class MachineInteractionCatalog : IMachineInteractionCatalog
    {
        private readonly List<IInteractionTarget> _targets;
        private readonly Dictionary<string, IInteractionTarget> _targetsById;

        public MachineInteractionCatalog(
            IMachineAutomationService machines,
            ITubePortLogistics tubePorts,
            IRepairLogisticsService repairs,
            ITeleportButtonService teleports,
            ITransportDroneFleet droneFleet,
            IIntakeBellSwitchboard bells,
            IFloorChuteSluiceBoard chutes)
        {
            if (machines == null)
            {
                throw new ArgumentNullException(nameof(machines));
            }

            _targets = new List<IInteractionTarget>();
            _targetsById = new Dictionary<string, IInteractionTarget>(StringComparer.Ordinal);
            foreach (MachineKind kind in Enum.GetValues(typeof(MachineKind)))
            {
                IReadOnlyList<MachineStateSnapshot> states = machines.GetStates(kind);
                for (int i = 0; i < states.Count; i++)
                {
                    Add(new MachineInteractionTarget(states[i].Id, machines, tubePorts, repairs, teleports, droneFleet));
                }
            }

            Add(new MachineBoardInteractionTarget(MachineBoardKind.IntakeBellSwitchboard, bells, chutes));
            Add(new MachineBoardInteractionTarget(MachineBoardKind.FloorChuteSluiceBoard, bells, chutes));
        }

        public IReadOnlyList<IInteractionTarget> Targets => _targets;

        public bool TryGetTarget(string interactionId, out IInteractionTarget target)
        {
            if (interactionId != null && _targetsById.TryGetValue(interactionId, out target))
            {
                return true;
            }

            target = null!;
            return false;
        }

        private void Add(IInteractionTarget target)
        {
            _targets.Add(target);
            _targetsById[target.InteractionId] = target;
        }
    }
}
