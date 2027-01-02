#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Optional scene hook for machine/art lanes. Attach to a real machine prop and register it with
    /// MachineVfxVisualSystem so state/process feedback lands on authored geometry instead of fallback positions.
    /// </summary>
    public sealed class MachineVfxBinding : MonoBehaviour
    {
        [SerializeField] private MachineKind kind = MachineKind.TubePort;
        [SerializeField] private ChamberId chamber = ChamberId.Vault;
        [SerializeField] private int index;
        [SerializeField] private Transform? effectAnchor = null;
        [SerializeField] private ParticleSystem? statusParticles = null;
        [SerializeField] private Light? statusLight = null;

        public MachineInstanceId Id => new MachineInstanceId(kind, chamber, index);

        public Vector3 Position => effectAnchor != null ? effectAnchor.position : transform.position;

        public Vector3 Normal => effectAnchor != null ? effectAnchor.up : transform.up;

        public void Configure(MachineInstanceId id)
        {
            kind = id.Kind;
            chamber = id.Chamber;
            index = id.Index;
        }

        public void HandleState(MachineOperationalState state, float intensity, int seed)
        {
            bool active = state == MachineOperationalState.Active || state == MachineOperationalState.Repaired || state == MachineOperationalState.Idle;
            if (statusLight != null)
            {
                statusLight.enabled = active;
                statusLight.intensity = active ? Mathf.Lerp(0.35f, 1.6f, Mathf.Clamp01(intensity)) : 0.0f;
            }

            if (statusParticles != null && state == MachineOperationalState.Active)
            {
                statusParticles.randomSeed = unchecked((uint)VfxMath.NonZeroSeed(seed));
                statusParticles.Emit(Mathf.Clamp(Mathf.RoundToInt(8.0f + intensity * 12.0f), 4, 32));
            }
        }

        public void HandleProcessed(long gemCount, float intensity, int seed)
        {
            if (statusLight != null)
            {
                statusLight.intensity = Mathf.Max(statusLight.intensity, Mathf.Lerp(0.5f, 2.2f, Mathf.Clamp01(intensity)));
            }

            if (statusParticles != null)
            {
                statusParticles.randomSeed = unchecked((uint)VfxMath.NonZeroSeed(seed));
                int count = Mathf.Clamp(Mathf.RoundToInt(6.0f + intensity * 18.0f), 4, 48);
                statusParticles.Emit(count);
            }
        }
    }
}
