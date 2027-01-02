#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Bounded machine feedback tracker. It reacts to authoritative machine state/process events, emits kind-specific
    /// pooled effects, and rate-limits persistent active-machine pulses so full automation cannot create unbounded VFX.
    /// </summary>
    public sealed class MachineVfxVisualSystem : MonoBehaviour
    {
        private struct MachineSlot
        {
            public bool Active;
            public MachineInstanceId Id;
            public MachineOperationalState State;
            public Vector3 Position;
            public Vector3 Normal;
            public double NextPulseTime;
            public float Intensity;
            public int Seed;
        }

        private VfxTuning _tuning = null!;
        private VfxBurstVisualSystem _bursts = null!;
        private MachineSlot[] _slots = Array.Empty<MachineSlot>();
        private readonly List<MachineVfxBinding> _bindings = new List<MachineVfxBinding>(96);
        private float _pulseBudget;
        private int _replacementIndex;
        private bool _initialized;

        public int TrackedMachineCount { get; private set; }

        public void Initialize(VfxTuning tuning, VfxBurstVisualSystem bursts)
        {
            if (_initialized)
            {
                return;
            }

            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            _bursts = bursts != null ? bursts : throw new ArgumentNullException(nameof(bursts));
            _slots = new MachineSlot[Math.Max(1, tuning.MaxTrackedMachines)];
            _pulseBudget = tuning.MachinePulseBudgetPerSecond;
            _initialized = true;
        }

        public void RegisterBinding(MachineVfxBinding binding)
        {
            if (binding == null || _bindings.Contains(binding))
            {
                return;
            }

            _bindings.Add(binding);
        }

        public void UnregisterBinding(MachineVfxBinding binding)
        {
            if (binding != null)
            {
                _bindings.Remove(binding);
            }
        }

        public void HandleState(in VfxCommand command, double scaledTime)
        {
            if (!_initialized)
            {
                return;
            }

            int slotIndex = Upsert(command.Machine, command.Position, command.Normal, command.Intensity, command.Seed, scaledTime);
            if (slotIndex >= 0)
            {
                _slots[slotIndex].State = command.MachineState;
            }

            VfxBurstKind burstKind = StateBurstKind(command.Machine.Kind, command.MachineState);
            EmitMachineBurst(burstKind, command.Machine.Kind, command.Position, command.Normal, 0.55f, command.Intensity, command.Tint, 0L, command.Seed);
            MachineVfxBinding? binding = FindBinding(command.Machine);
            if (binding != null)
            {
                binding.HandleState(command.MachineState, command.Intensity, command.Seed);
            }
        }

        public void HandleProcessed(in VfxCommand command, double scaledTime)
        {
            if (!_initialized)
            {
                return;
            }

            int slotIndex = Upsert(command.Machine, command.Position, command.Normal, command.Intensity, command.Seed, scaledTime);
            if (slotIndex >= 0)
            {
                _slots[slotIndex].NextPulseTime = scaledTime + PulseInterval(command.Seed, command.Machine.Index) * 0.35f;
                if (_slots[slotIndex].State == MachineOperationalState.Locked || _slots[slotIndex].State == MachineOperationalState.Broken)
                {
                    _slots[slotIndex].State = MachineOperationalState.Active;
                }
            }

            VfxBurstKind burstKind = ProcessBurstKind(command.Machine.Kind);
            float scale = command.Machine.Kind == MachineKind.FloorChute ? 1.2f : 0.7f;
            EmitMachineBurst(burstKind, command.Machine.Kind, command.Position, command.Normal, scale, command.Intensity, command.Tint, command.GemCount, command.Seed);
            MachineVfxBinding? binding = FindBinding(command.Machine);
            if (binding != null)
            {
                binding.HandleProcessed(command.GemCount, command.Intensity, command.Seed);
            }
        }

        public void UpdateVisuals(double scaledTime, double deltaSeconds)
        {
            if (!_initialized)
            {
                return;
            }

            _pulseBudget = Mathf.Min(_tuning.MachinePulseBudgetPerSecond, _pulseBudget + (float)deltaSeconds * _tuning.MachinePulseBudgetPerSecond);
            if (_pulseBudget < 1.0f)
            {
                return;
            }

            for (int i = 0; i < _slots.Length && _pulseBudget >= 1.0f; i++)
            {
                if (!_slots[i].Active || _slots[i].State != MachineOperationalState.Active || scaledTime < _slots[i].NextPulseTime)
                {
                    continue;
                }

                MachineSlot slot = _slots[i];
                _pulseBudget -= 1.0f;
                _slots[i].NextPulseTime = scaledTime + PulseInterval(slot.Seed, slot.Id.Index);
                VfxBurstKind kind = IdlePulseKind(slot.Id.Kind);
                float intensity = Mathf.Min(0.38f, slot.Intensity * 0.35f);
                Color32 tint = IdleTint(slot.Id.Kind);
                EmitMachineBurst(kind, slot.Id.Kind, slot.Position, slot.Normal, 0.42f, intensity, tint, 0L, slot.Seed + i * 17);
            }
        }

        public void ClearTracked()
        {
            Array.Clear(_slots, 0, _slots.Length);
            TrackedMachineCount = 0;
        }

        private int Upsert(MachineInstanceId id, Vector3 position, Vector3 normal, float intensity, int seed, double scaledTime)
        {
            int empty = -1;
            int activeCount = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active)
                {
                    if (empty < 0)
                    {
                        empty = i;
                    }

                    continue;
                }

                activeCount++;
                if (_slots[i].Id.Equals(id))
                {
                    _slots[i].Position = position;
                    _slots[i].Normal = VfxMath.SanitizeNormal(normal);
                    _slots[i].Intensity = Mathf.Max(_slots[i].Intensity, intensity);
                    _slots[i].Seed = seed;
                    return i;
                }
            }

            int index = empty >= 0 ? empty : _replacementIndex;
            if (empty < 0)
            {
                _replacementIndex = (_replacementIndex + 1) % _slots.Length;
            }
            else
            {
                activeCount++;
            }

            _slots[index] = new MachineSlot
            {
                Active = true,
                Id = id,
                State = MachineOperationalState.Idle,
                Position = position,
                Normal = VfxMath.SanitizeNormal(normal),
                NextPulseTime = scaledTime + PulseInterval(seed, id.Index),
                Intensity = intensity,
                Seed = seed
            };
            TrackedMachineCount = activeCount;
            return index;
        }

        private void EmitMachineBurst(VfxBurstKind kind, MachineKind machineKind, Vector3 position, Vector3 normal, float scale, float intensity, Color32 tint, long count, int seed)
        {
            if (tint.a == 0)
            {
                tint = IdleTint(machineKind);
            }

            VfxCommand command = VfxCommand.SpawnBurst(kind, position, normal, scale, intensity, tint, count, seed, VfxCommandPriority.Low);
            _bursts.Emit(command);
        }

        private MachineVfxBinding? FindBinding(MachineInstanceId id)
        {
            for (int i = 0; i < _bindings.Count; i++)
            {
                MachineVfxBinding binding = _bindings[i];
                if (binding != null && binding.Id.Equals(id))
                {
                    return binding;
                }
            }

            return null;
        }

        private double PulseInterval(int seed, int index)
        {
            return _tuning.MachineActivePulseInterval * (0.55f + VfxMath.Hash01(seed, index) * 0.9f);
        }

        private static VfxBurstKind StateBurstKind(MachineKind kind, MachineOperationalState state)
        {
            if (state == MachineOperationalState.Broken || state == MachineOperationalState.Repaired)
            {
                return VfxBurstKind.MachineSparks;
            }

            if (state == MachineOperationalState.Active)
            {
                return kind == MachineKind.IntakeBell || kind == MachineKind.FloorChute ? VfxBurstKind.MachineSteam : VfxBurstKind.MachineSparks;
            }

            return VfxBurstKind.MachineSteam;
        }

        private static VfxBurstKind ProcessBurstKind(MachineKind kind)
        {
            switch (kind)
            {
                case MachineKind.IntakeBell:
                    return VfxBurstKind.MachineSteam;
                case MachineKind.FloorChute:
                    return VfxBurstKind.ExcavationDust;
                case MachineKind.TubePort:
                case MachineKind.TransportDrone:
                case MachineKind.FloorFence:
                    return VfxBurstKind.SalePour;
                case MachineKind.Phantom:
                    return VfxBurstKind.Vacuum;
                default:
                    return VfxBurstKind.MachineSparks;
            }
        }

        private static VfxBurstKind IdlePulseKind(MachineKind kind)
        {
            switch (kind)
            {
                case MachineKind.IntakeBell:
                    return VfxBurstKind.MachineSteam;
                case MachineKind.FloorChute:
                    return VfxBurstKind.ExcavationDust;
                case MachineKind.TransportDrone:
                    return VfxBurstKind.MachineSparks;
                case MachineKind.Phantom:
                    return VfxBurstKind.Sparkle;
                default:
                    return VfxBurstKind.MachineSteam;
            }
        }

        private static Color32 IdleTint(MachineKind kind)
        {
            switch (kind)
            {
                case MachineKind.IntakeBell:
                    return new Color32(255, 212, 105, 255);
                case MachineKind.FloorChute:
                    return new Color32(157, 123, 92, 255);
                case MachineKind.TransportDrone:
                    return new Color32(124, 220, 255, 255);
                case MachineKind.Phantom:
                    return new Color32(194, 151, 255, 255);
                default:
                    return new Color32(255, 190, 96, 255);
            }
        }
    }
}
