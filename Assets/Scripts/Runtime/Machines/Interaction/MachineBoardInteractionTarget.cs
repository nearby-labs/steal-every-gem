#nullable enable

using System;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Machines.Interaction
{
    public enum MachineBoardKind
    {
        IntakeBellSwitchboard = 0,
        FloorChuteSluiceBoard = 1
    }

    /// <summary>
    /// Diegetic board adapter for bulk machine purchases/opening. Economy offers are resolved inside the owning
    /// machine service; this adapter only translates player interaction into board operations.
    /// </summary>
    public sealed class MachineBoardInteractionTarget : IInteractionTarget
    {
        private readonly MachineBoardKind _boardKind;
        private readonly IIntakeBellSwitchboard _bells;
        private readonly IFloorChuteSluiceBoard _chutes;

        public MachineBoardInteractionTarget(MachineBoardKind boardKind, IIntakeBellSwitchboard bells, IFloorChuteSluiceBoard chutes)
        {
            _boardKind = boardKind;
            _bells = bells ?? throw new ArgumentNullException(nameof(bells));
            _chutes = chutes ?? throw new ArgumentNullException(nameof(chutes));
        }

        public string InteractionId => _boardKind == MachineBoardKind.IntakeBellSwitchboard
            ? "machine-board.strongroom.intake-bells"
            : "machine-board.hoard.floor-chutes";

        public InteractionKind Kind => InteractionKind.Machine;

        public string GetPrompt(PlayerInteractionContext context)
        {
            if (_boardKind == MachineBoardKind.IntakeBellSwitchboard)
            {
                return "HANG NEXT INTAKE BELL (" + _bells.GetHungBellCount() + "/16)";
            }

            return "OPEN NEXT CHUTE ROW (" + _chutes.GetOpenChuteCount() + "/64)";
        }

        public InteractionAvailability Evaluate(PlayerInteractionContext context)
        {
            return context.PlayerIndex >= 0 && context.PlayerIndex < GameplayConstraints.MaxPlayers
                ? InteractionAvailability.Available
                : InteractionAvailability.Unavailable("Invalid thief index.");
        }

        public InteractionResult Interact(PlayerInteractionContext context)
        {
            MachineOperationResult result = _boardKind == MachineBoardKind.IntakeBellSwitchboard
                ? _bells.TryHangNextBell(context.PlayerIndex)
                : _chutes.TryOpenNextRow(context.PlayerIndex);
            return new InteractionResult(result.Completed, true, result.Completed ? string.Empty : result.FailureReason);
        }
    }
}
