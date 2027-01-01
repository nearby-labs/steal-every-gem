#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Player.Tools
{
    /// <summary>One-time lookup table for all tool interaction shells; no per-frame allocation or reflection.</summary>
    public sealed class PlayerToolShellSet
    {
        private readonly IPlayerToolShell[] _shellsByToolId;

        public PlayerToolShellSet(PlayerToolTuning tuning)
        {
            if (tuning == null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            if (!tuning.Validate())
            {
                throw new InvalidOperationException("Player tool tuning is invalid.");
            }

            _shellsByToolId = new IPlayerToolShell[(int)ToolId.LaserPointer + 1];
            Register(new BareHandsToolShell());
            Register(new BucketToolShell());
            Register(new SuitcaseToolShell());
            Register(new VacuumToolShell(ToolId.GemVac, tuning));
            Register(new VacuumToolShell(ToolId.BackpackVac, tuning));
            Register(new CargoNetToolShell());
            Register(new NetLauncherToolShell());
            Register(new TubeLanceToolShell(tuning));
            Register(new LaserPointerToolShell(tuning));
        }

        public IPlayerToolShell Get(ToolId tool)
        {
            int index = (int)tool;
            if (index <= 0 || index >= _shellsByToolId.Length || _shellsByToolId[index] == null)
            {
                throw new ArgumentOutOfRangeException(nameof(tool), "No player tool shell exists for " + tool + ".");
            }

            return _shellsByToolId[index];
        }

        public bool IsNetOperationActive(ToolId tool, PlayerToolState state)
        {
            return Get(tool) is NetToolShell netShell && netShell.IsOperationActive(state);
        }

        private void Register(IPlayerToolShell shell)
        {
            _shellsByToolId[(int)shell.ToolId] = shell;
        }
    }
}
