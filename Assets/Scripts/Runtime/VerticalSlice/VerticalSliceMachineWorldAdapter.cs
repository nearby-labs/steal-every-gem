#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Machines;
using UnityEngine;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// Vertical-slice world binding for machine anchors and authored extraction cells. The simulation remains exact and
    /// aggregate; these bindings only connect deterministic machine cells to the physical pit presented to the player.
    /// </summary>
    public sealed class VerticalSliceMachineWorldAdapter : IMachineWorldAnchorResolver, IMachineExcavationTargetResolver
    {
        public bool TryGetMachineAnchor(MachineInstanceId machine, out Vector3 worldPosition)
        {
            switch (machine.Kind)
            {
                case MachineKind.TubePort when machine.Index >= 0 && machine.Index < 4:
                    worldPosition = VerticalSliceMachineLayout.GetTubePortPosition(machine.Index);
                    return true;
                case MachineKind.TransportDrone when machine.Index >= 0 && machine.Index < 6:
                    worldPosition = VerticalSliceMachineLayout.GetTransportDronePosition(machine.Index);
                    return true;
                case MachineKind.IntakeBell when machine.Index >= 0 && machine.Index < 16:
                case MachineKind.FloorChute when machine.Index >= 0 && machine.Index < 64:
                    worldPosition = VerticalSliceMachineLayout.GetExtractionCellWorldPosition(machine);
                    return true;
                default:
                    worldPosition = Vector3.zero;
                    return false;
            }
        }

        public bool TryResolveMachineTarget(MachineInstanceId machine, out GemChunkCoordinate center, out float radius)
        {
            switch (machine.Kind)
            {
                case MachineKind.IntakeBell when machine.Index >= 0 && machine.Index < 16:
                    center = VerticalSliceMachineLayout.GetIntakeBellTarget(machine.Index, out radius);
                    return true;
                case MachineKind.FloorChute when machine.Index >= 0 && machine.Index < 64:
                    center = VerticalSliceMachineLayout.GetFloorChuteTarget(machine.Index, out radius);
                    return true;
                default:
                    center = default;
                    radius = 0.0f;
                    return false;
            }
        }

        public bool TryGetExtractionWorldPosition(MachineInstanceId machine, out Vector3 worldPosition)
        {
            if ((machine.Kind == MachineKind.IntakeBell && machine.Index >= 0 && machine.Index < 16) ||
                (machine.Kind == MachineKind.FloorChute && machine.Index >= 0 && machine.Index < 64))
            {
                worldPosition = VerticalSliceMachineLayout.GetExtractionCellWorldPosition(machine);
                return true;
            }

            worldPosition = Vector3.zero;
            return false;
        }
    }
}
