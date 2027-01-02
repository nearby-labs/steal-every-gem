#nullable enable

using System;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Machines.Interaction
{
    /// <summary>
    /// Thin player-interaction adapter over authoritative machine services. It contains no economy or simulation rules;
    /// every action delegates to the machine lane interfaces.
    /// </summary>
    public sealed class MachineInteractionTarget : IInteractionTarget
    {
        private readonly MachineInstanceId _machine;
        private readonly IMachineAutomationService _machines;
        private readonly ITubePortLogistics _tubePorts;
        private readonly IRepairLogisticsService _repairs;
        private readonly ITeleportButtonService _teleports;
        private readonly ITransportDroneFleet _droneFleet;

        public MachineInteractionTarget(
            MachineInstanceId machine,
            IMachineAutomationService machines,
            ITubePortLogistics tubePorts,
            IRepairLogisticsService repairs,
            ITeleportButtonService teleports,
            ITransportDroneFleet droneFleet)
        {
            _machine = machine;
            _machines = machines ?? throw new ArgumentNullException(nameof(machines));
            _tubePorts = tubePorts ?? throw new ArgumentNullException(nameof(tubePorts));
            _repairs = repairs ?? throw new ArgumentNullException(nameof(repairs));
            _teleports = teleports ?? throw new ArgumentNullException(nameof(teleports));
            _droneFleet = droneFleet ?? throw new ArgumentNullException(nameof(droneFleet));
        }

        public string InteractionId => "machine." + _machine.Chamber + "." + _machine.Kind + "." + _machine.Index;

        public InteractionKind Kind => InteractionKind.Machine;

        public MachineInstanceId Machine => _machine;

        public string GetPrompt(PlayerInteractionContext context)
        {
            MachineStateSnapshot state;
            if (!_machines.TryGetState(_machine, out state))
            {
                return "MACHINE OFFLINE";
            }

            switch (_machine.Kind)
            {
                case MachineKind.TubePort:
                    return state.OperationalState == MachineOperationalState.Locked ? "TUBE PORT LOCKED" : "DROP BAG INTO TUBE PORT";
                case MachineKind.IntakeBell:
                    return state.OperationalState == MachineOperationalState.Locked ? "INTAKE CELL EMPTY" : "TOGGLE INTAKE BELL";
                case MachineKind.FloorChute:
                    if (state.OperationalState == MachineOperationalState.Locked)
                    {
                        return "CHUTE LOCKED AT SLUICE BOARD";
                    }

                    return state.OperationalState == MachineOperationalState.Active ? "CLOSE FLOOR CHUTE" : "OPEN FLOOR CHUTE";
                case MachineKind.TransportDrone:
                    return state.AssignedPlayerIndex < 0 ? "ASSIGN HAULING DRONE" : "DISPATCH HAULING DRONE";
                case MachineKind.Phantom:
                    return state.AssignedPlayerIndex < 0 ? "ASSIGN PHANTOM" : "PHANTOM READY";
                case MachineKind.FloorFence:
                    return state.OperationalState == MachineOperationalState.Broken ? "REPAIR FLOOR FENCE" : "FENCE GEMS HERE";
                case MachineKind.CargoLift:
                    return state.OperationalState == MachineOperationalState.Broken ? "REPAIR CARGO LIFT" : "SEND BAG BY CARGO LIFT";
                case MachineKind.TeleportButton:
                    return "TELEPORT TO THE TOP";
                default:
                    return "USE MACHINE";
            }
        }

        public InteractionAvailability Evaluate(PlayerInteractionContext context)
        {
            MachineStateSnapshot state;
            if (!_machines.TryGetState(_machine, out state))
            {
                return InteractionAvailability.Unavailable("Machine is not registered.");
            }

            if (state.OperationalState == MachineOperationalState.Locked &&
                _machine.Kind != MachineKind.TransportDrone &&
                _machine.Kind != MachineKind.Phantom)
            {
                return InteractionAvailability.Unavailable("Machine is locked.");
            }

            if (state.OperationalState == MachineOperationalState.Disabled)
            {
                return InteractionAvailability.Unavailable("Machine is disabled.");
            }

            return InteractionAvailability.Available;
        }

        public InteractionResult Interact(PlayerInteractionContext context)
        {
            if (!MachineAutomationServiceAccess.IsValidPlayerIndex(context.PlayerIndex))
            {
                return new InteractionResult(false, true, "Invalid thief index.");
            }

            MachineOperationResult result;
            switch (_machine.Kind)
            {
                case MachineKind.TubePort:
                    result = _tubePorts.TryDepositBag(context.PlayerIndex, _machine);
                    break;
                case MachineKind.FloorFence:
                case MachineKind.CargoLift:
                    MachineStateSnapshot state;
                    if (!_machines.TryGetState(_machine, out state))
                    {
                        result = MachineOperationResult.Failed("Machine is not registered.");
                        break;
                    }

                    if (state.OperationalState == MachineOperationalState.Broken)
                    {
                        result = _repairs.TryPurchaseAndRepair(_machine, context.PlayerIndex);
                    }
                    else
                    {
                        result = _machine.Kind == MachineKind.FloorFence
                            ? _repairs.TryFenceBagAtFloorFence(context.PlayerIndex, _machine)
                            : _repairs.TryLoadBagOnCargoLift(context.PlayerIndex);
                    }

                    break;
                case MachineKind.TeleportButton:
                    result = _teleports.TryUseTeleportButton(context.PlayerIndex, _machine);
                    break;
                case MachineKind.IntakeBell:
                    result = ToggleMachine();
                    break;
                case MachineKind.FloorChute:
                    result = ToggleChute();
                    break;
                case MachineKind.TransportDrone:
                    result = UseTransportDrone(context.PlayerIndex);
                    break;
                case MachineKind.Phantom:
                    result = AssignCrewMachine(context.PlayerIndex);
                    break;
                default:
                    result = MachineOperationResult.Failed("Machine has no direct interaction.");
                    break;
            }

            return new InteractionResult(result.Completed, true, result.Completed ? string.Empty : result.FailureReason);
        }

        private MachineOperationResult ToggleMachine()
        {
            MachineStateSnapshot state;
            if (!_machines.TryGetState(_machine, out state))
            {
                return MachineOperationResult.Failed("Machine is not registered.");
            }

            MachineCommandType command = state.OperationalState == MachineOperationalState.Disabled ? MachineCommandType.Enable : MachineCommandType.Disable;
            MachineCommandResult result = _machines.Execute(new MachineCommand(_machine, command));
            return result.Accepted ? MachineOperationResult.Success : MachineOperationResult.Failed(result.FailureReason);
        }

        private MachineOperationResult ToggleChute()
        {
            MachineStateSnapshot state;
            if (!_machines.TryGetState(_machine, out state))
            {
                return MachineOperationResult.Failed("Machine is not registered.");
            }

            MachineCommandType command = state.OperationalState == MachineOperationalState.Active ? MachineCommandType.Close : MachineCommandType.Open;
            MachineCommandResult result = _machines.Execute(new MachineCommand(_machine, command));
            return result.Accepted ? MachineOperationResult.Success : MachineOperationResult.Failed(result.FailureReason);
        }

        private MachineOperationResult UseTransportDrone(int playerIndex)
        {
            MachineStateSnapshot state;
            if (!_machines.TryGetState(_machine, out state))
            {
                return MachineOperationResult.Failed("Machine is not registered.");
            }

            if (state.OperationalState == MachineOperationalState.Locked)
            {
                return MachineOperationResult.Failed("Purchase this hauling drone at the drone dock first.");
            }

            if (state.AssignedPlayerIndex != playerIndex)
            {
                MachineCommandResult assign = _machines.Execute(new MachineCommand(_machine, MachineCommandType.AssignPlayer, playerIndex));
                if (!assign.Accepted)
                {
                    return MachineOperationResult.Failed(assign.FailureReason);
                }
            }

            return _droneFleet.TryDispatchNow(_machine);
        }

        private MachineOperationResult AssignCrewMachine(int playerIndex)
        {
            MachineStateSnapshot state;
            if (!_machines.TryGetState(_machine, out state))
            {
                return MachineOperationResult.Failed("Machine is not registered.");
            }

            if (state.OperationalState == MachineOperationalState.Locked)
            {
                return MachineOperationResult.Failed("Purchase this crew machine at the black market first.");
            }

            if (state.AssignedPlayerIndex == playerIndex)
            {
                return MachineOperationResult.Failed("Already assigned to this thief.");
            }

            MachineCommandResult result = _machines.Execute(new MachineCommand(_machine, MachineCommandType.AssignPlayer, playerIndex));
            return result.Accepted ? MachineOperationResult.Success : MachineOperationResult.Failed(result.FailureReason);
        }
    }

    internal static class MachineAutomationServiceAccess
    {
        public static bool IsValidPlayerIndex(int playerIndex)
        {
            return playerIndex >= 0 && playerIndex < GameplayConstraints.MaxPlayers;
        }
    }
}
