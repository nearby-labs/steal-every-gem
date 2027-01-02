#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    public struct AutomationOwnershipEntry
    {
        public MachineInstanceId Unit;
        public CoopPlayerKey Owner;
        public int OwnerSlot;
        public uint AuthorityEpoch;
        public long AssignedAtTick;
        public long LeaseExpiresTick;
        public bool Parked;

        public bool IsAssigned => Owner.IsValid;
    }

    /// <summary>
    /// Server-authoritative logical ownership for player-associated phantoms and bag-hauling drones.
    /// Ownership is keyed by MachineInstanceId plus stable player key; volatile NetworkIds are never persisted.
    /// ChamberId.None is used for player/team-mobile units because they are not fixed to one chamber machine cell.
    /// </summary>
    public sealed class AutomationOwnershipRegistry
    {
        private readonly AutomationOwnershipEntry[] _entries;
        private int _count;

        public AutomationOwnershipRegistry(int capacity = 12)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            _entries = new AutomationOwnershipEntry[capacity];
        }

        public int Capacity => _entries.Length;

        public int Count => _count;

        public bool RegisterUnit(MachineInstanceId unit)
        {
            ValidateSupportedUnit(unit);
            if (IndexOf(unit) >= 0)
            {
                return true;
            }

            if (_count >= _entries.Length)
            {
                return false;
            }

            _entries[_count++] = new AutomationOwnershipEntry
            {
                Unit = unit,
                Owner = CoopPlayerKey.Invalid,
                OwnerSlot = -1,
                AuthorityEpoch = 0U,
                AssignedAtTick = 0L,
                LeaseExpiresTick = 0L,
                Parked = false
            };
            return true;
        }

        public int RegisterPlayerUnits(int phantomCount, int droneCount)
        {
            int registered = 0;
            for (int i = 0; i < phantomCount; i++)
            {
                if (RegisterUnit(new MachineInstanceId(MachineKind.Phantom, ChamberId.None, i)))
                {
                    registered++;
                }
            }

            for (int i = 0; i < droneCount; i++)
            {
                if (RegisterUnit(new MachineInstanceId(MachineKind.TransportDrone, ChamberId.None, i)))
                {
                    registered++;
                }
            }

            return registered;
        }

        public bool TryAssign(MachineInstanceId unit, CoopPlayerKey owner, int ownerSlot, uint authorityEpoch, long serverTick, long leaseTicks)
        {
            int index = IndexOf(unit);
            if (index < 0 || !owner.IsValid || leaseTicks <= 0)
            {
                return false;
            }

            AutomationOwnershipEntry entry = _entries[index];
            if (entry.IsAssigned && entry.Owner != owner && entry.LeaseExpiresTick > serverTick)
            {
                return false;
            }

            entry.Owner = owner;
            entry.OwnerSlot = ownerSlot;
            entry.AuthorityEpoch = authorityEpoch;
            entry.AssignedAtTick = serverTick;
            entry.LeaseExpiresTick = serverTick + leaseTicks;
            entry.Parked = false;
            _entries[index] = entry;
            return true;
        }

        public bool TryRelease(MachineInstanceId unit, CoopPlayerKey owner)
        {
            int index = IndexOf(unit);
            if (index < 0)
            {
                return false;
            }

            AutomationOwnershipEntry entry = _entries[index];
            if (!entry.IsAssigned || entry.Owner != owner)
            {
                return false;
            }

            entry.Owner = CoopPlayerKey.Invalid;
            entry.OwnerSlot = -1;
            entry.AssignedAtTick = 0L;
            entry.LeaseExpiresTick = 0L;
            entry.Parked = false;
            _entries[index] = entry;
            return true;
        }

        public bool TryGet(MachineInstanceId unit, out AutomationOwnershipEntry entry)
        {
            int index = IndexOf(unit);
            if (index < 0)
            {
                entry = default;
                return false;
            }

            entry = _entries[index];
            return true;
        }

        public bool CanControl(MachineInstanceId unit, CoopPlayerKey owner, uint authorityEpoch, long serverTick)
        {
            if (!TryGet(unit, out AutomationOwnershipEntry entry) || !entry.IsAssigned)
            {
                return false;
            }

            return entry.Owner == owner && entry.AuthorityEpoch == authorityEpoch && entry.LeaseExpiresTick > serverTick && !entry.Parked;
        }

        public bool RenewLease(MachineInstanceId unit, CoopPlayerKey owner, long serverTick, long leaseTicks)
        {
            int index = IndexOf(unit);
            if (index < 0)
            {
                return false;
            }

            AutomationOwnershipEntry entry = _entries[index];
            if (!entry.IsAssigned || entry.Owner != owner)
            {
                return false;
            }

            entry.LeaseExpiresTick = serverTick + leaseTicks;
            _entries[index] = entry;
            return true;
        }

        public void MarkOwnerDisconnected(CoopPlayerKey owner)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_entries[i].IsAssigned && _entries[i].Owner == owner)
                {
                    _entries[i].Parked = true;
                }
            }
        }

        public void MarkOwnerReconnected(CoopPlayerKey owner, uint authorityEpoch, long serverTick, long leaseTicks)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_entries[i].IsAssigned && _entries[i].Owner == owner)
                {
                    AutomationOwnershipEntry entry = _entries[i];
                    entry.Parked = false;
                    entry.AuthorityEpoch = authorityEpoch;
                    entry.LeaseExpiresTick = serverTick + leaseTicks;
                    _entries[i] = entry;
                }
            }
        }

        public void Tick(long serverTick)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_entries[i].IsAssigned && _entries[i].LeaseExpiresTick <= serverTick)
                {
                    AutomationOwnershipEntry entry = _entries[i];
                    entry.Owner = CoopPlayerKey.Invalid;
                    entry.OwnerSlot = -1;
                    entry.AssignedAtTick = 0L;
                    entry.LeaseExpiresTick = 0L;
                    entry.Parked = false;
                    _entries[i] = entry;
                }
            }
        }

        public int CopyEntries(AutomationOwnershipEntry[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            int count = Math.Min(_count, destination.Length);
            Array.Copy(_entries, destination, count);
            return count;
        }

        public void RestoreEntries(AutomationOwnershipEntry[] entries, int count)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (count < 0 || count > entries.Length || count > _entries.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            Array.Clear(_entries, 0, _entries.Length);
            Array.Copy(entries, _entries, count);
            _count = count;
        }

        private int IndexOf(MachineInstanceId unit)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_entries[i].Unit.Equals(unit))
                {
                    return i;
                }
            }

            return -1;
        }

        private static void ValidateSupportedUnit(MachineInstanceId unit)
        {
            if (unit.Index < 0 || (unit.Kind != MachineKind.Phantom && unit.Kind != MachineKind.TransportDrone))
            {
                throw new ArgumentException("Ownership registry only supports non-negative phantom and transport-drone units.", nameof(unit));
            }
        }
    }
}
