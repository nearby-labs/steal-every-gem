#nullable enable

using System;
using StealEveryGem.Data;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Deterministic fixed-size zone interest table. Co-op has no hidden-information constraint, so this controls
    /// timeliness/bandwidth priority rather than access. Previous zones remain elevated for a hysteresis window
    /// to avoid boundary oscillation and repeated baseline churn.
    /// </summary>
    public sealed class CoopInterestManager
    {
        private readonly CoopZone[] _currentZones;
        private readonly CoopZone[] _previousZones;
        private readonly long[] _transitionTicks;
        private readonly long _hysteresisTicks;

        public CoopInterestManager(int maxPlayers = CoopNetworkConstants.MaxPlayers, long hysteresisTicks = 30)
        {
            if (maxPlayers != CoopNetworkConstants.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPlayers));
            }

            if (hysteresisTicks < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(hysteresisTicks));
            }

            _currentZones = new CoopZone[maxPlayers];
            _previousZones = new CoopZone[maxPlayers];
            _transitionTicks = new long[maxPlayers];
            _hysteresisTicks = hysteresisTicks;
            for (int i = 0; i < maxPlayers; i++)
            {
                _currentZones[i] = CoopZone.Lobby;
                _previousZones[i] = CoopZone.Lobby;
                _transitionTicks[i] = long.MinValue;
            }
        }

        public void SetPlayerZone(int playerSlot, CoopZone zone, long serverTick)
        {
            ValidateSlot(playerSlot);
            if (_currentZones[playerSlot] == zone)
            {
                return;
            }

            _previousZones[playerSlot] = _currentZones[playerSlot];
            _currentZones[playerSlot] = zone;
            _transitionTicks[playerSlot] = serverTick;
        }

        public CoopZone GetPlayerZone(int playerSlot)
        {
            ValidateSlot(playerSlot);
            return _currentZones[playerSlot];
        }

        public CoopInterestPriority GetChamberPriority(int playerSlot, ChamberId chamber, long serverTick)
        {
            ValidateSlot(playerSlot);
            CoopZone chamberZone = ZoneForChamber(chamber);
            if (_currentZones[playerSlot] == chamberZone)
            {
                return CoopInterestPriority.High;
            }

            bool recentPrevious = _previousZones[playerSlot] == chamberZone &&
                                  serverTick - _transitionTicks[playerSlot] <= _hysteresisTicks;
            if (recentPrevious)
            {
                return CoopInterestPriority.High;
            }

            int currentOrdinal = ChamberOrdinal(ZoneToChamber(_currentZones[playerSlot]));
            int targetOrdinal = ChamberOrdinal(chamber);
            if (currentOrdinal >= 0 && targetOrdinal >= 0 && Math.Abs(currentOrdinal - targetOrdinal) == 1)
            {
                return CoopInterestPriority.Medium;
            }

            return CoopInterestPriority.Low;
        }

        public CoopInterestPriority GetSnapshotBlockPriority(int playerSlot, CoopSnapshotBlockKind kind, ChamberId chamber, long serverTick)
        {
            if (kind == CoopSnapshotBlockKind.RunMetadata || kind == CoopSnapshotBlockKind.Players ||
                kind == CoopSnapshotBlockKind.TeamEconomy || kind == CoopSnapshotBlockKind.Inventory ||
                kind == CoopSnapshotBlockKind.EconomyService || kind == CoopSnapshotBlockKind.GemLedgerSummary ||
                kind == CoopSnapshotBlockKind.AutomationOwnership)
            {
                return CoopInterestPriority.Critical;
            }

            if (kind == CoopSnapshotBlockKind.MachineAutomation)
            {
                return CoopInterestPriority.High;
            }

            return GetChamberPriority(playerSlot, chamber, serverTick);
        }

        public static CoopZone ZoneForChamber(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.Vault: return CoopZone.Vault;
                case ChamberId.Strongroom: return CoopZone.Strongroom;
                case ChamberId.Hoard: return CoopZone.Hoard;
                default: return CoopZone.Lobby;
            }
        }

        public static ChamberId ZoneToChamber(CoopZone zone)
        {
            switch (zone)
            {
                case CoopZone.Vault: return ChamberId.Vault;
                case CoopZone.Strongroom: return ChamberId.Strongroom;
                case CoopZone.Hoard: return ChamberId.Hoard;
                default: return ChamberId.None;
            }
        }

        private static int ChamberOrdinal(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.Vault: return 0;
                case ChamberId.Strongroom: return 1;
                case ChamberId.Hoard: return 2;
                default: return -1;
            }
        }

        private void ValidateSlot(int playerSlot)
        {
            if (playerSlot < 0 || playerSlot >= _currentZones.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(playerSlot));
            }
        }
    }
}
