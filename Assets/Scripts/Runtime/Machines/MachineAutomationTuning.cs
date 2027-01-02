#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Machines
{
    /// <summary>
    /// First-pass machine tuning constants. These values intentionally live in one documented place until the
    /// data/economy lanes replace them with authored catalog assets.
    /// </summary>
    public static class MachineAutomationTuning
    {
        public const int TubePortCount = 4;
        public const int TeleportButtonsPerChamber = 4;
        public const int IntakeBellGridWidth = 4;
        public const int FloorChuteRowWidth = 8;
        public const double ProcessingBatchSeconds = 0.25;
        public const double MachineDeliveryRetrySeconds = 0.5;

        public const double TubePortBaseTransferSeconds = 5.0;
        public const double TubePortMinimumTransferSeconds = 2.0;
        public const float TubeLanceBaseConnectRange = 42.0f;
        public const float TubeLanceMaximumConnectRange = 55.0f;

        public const double TransportDroneBaseCooldownSeconds = 12.0;
        public const double TransportDroneMinimumCooldownSeconds = 5.0;
        public const double TransportDroneBaseOneWaySeconds = 8.0;
        public const double TransportDroneMinimumOneWaySeconds = 3.0;
        public const double TransportDroneBaseCarryFraction = 0.45;
        public const double TransportDroneMaximumCarryFraction = 1.10;

        public const double PhantomBaseEfficiency = 0.12;
        public const double PhantomMaximumEfficiency = 0.42;
        public const double PhantomSquadContributionCap = 1.65;
        public const double PhantomBaseStrikeIntervalSeconds = 0.93;
        public const double PhantomMinimumStrikeIntervalSeconds = 0.40;

        public const double CargoLiftBaseTravelSeconds = 8.0;
        public const double CargoLiftMinimumTravelSeconds = 3.5;
        public const double CargoLiftArrivalRetrySeconds = 0.5;

        public const double LaserLingerSeconds = 2.5;
        public const int LaserSwarmBaseDroneCount = 32;
        public const int LaserSwarmMaximumTier = 4;
        public const double LaserSwarmMaximumEfficiencyMultiplier = 1.13;

        private const long MillionCents = 1000000L * 100L;
        private const long BillionCents = 1000000000L * 100L;

        public static readonly long[] TubePortUnlockCostCents =
        {
            0L,
            25L * MillionCents,
            75L * MillionCents,
            180L * MillionCents
        };

        public static readonly long[] TransportDroneUnlockCostCents =
        {
            13L * MillionCents / 10L,
            44L * MillionCents / 10L,
            8L * MillionCents,
            14L * MillionCents,
            88L * MillionCents,
            200L * MillionCents
        };

        public static readonly long[] PhantomUnlockCostCents =
        {
            260000L * 100L,
            650000L * 100L,
            1600000L * 100L,
            120L * MillionCents,
            500L * MillionCents,
            540L * MillionCents
        };

        public static readonly long[] IntakeBellUnlockCostCents =
        {
            96L * MillionCents / 10L, 12L * MillionCents, 15L * MillionCents, 19L * MillionCents,
            24L * MillionCents, 30L * MillionCents, 38L * MillionCents, 48L * MillionCents,
            60L * MillionCents, 74L * MillionCents, 92L * MillionCents, 115L * MillionCents,
            145L * MillionCents, 180L * MillionCents, 225L * MillionCents, 280L * MillionCents
        };

        public static readonly long[] FloorChuteRowUnlockCostCents =
        {
            68L * BillionCents / 10L,
            8L * BillionCents,
            11L * BillionCents,
            18L * BillionCents,
            19L * BillionCents,
            25L * BillionCents,
            26L * BillionCents,
            68L * BillionCents
        };

        public static readonly long[] FloorFenceRepairCostCents =
        {
            22000L * 100L,
            320000L * 100L,
            750000L * 100L,
            2500000L * 100L
        };

        public const long CargoLiftRepairCostCents = 120000L * 100L;

        public static readonly long[] SwarmExpansionCostCents =
        {
            0L,
            25L * BillionCents,
            60L * BillionCents,
            140L * BillionCents
        };

        public static MachineInstanceId CreateTubePortId(int index)
        {
            return new MachineInstanceId(MachineKind.TubePort, ChamberId.Strongroom, index);
        }

        public static MachineInstanceId CreateIntakeBellId(int index)
        {
            return new MachineInstanceId(MachineKind.IntakeBell, ChamberId.Strongroom, index);
        }

        public static MachineInstanceId CreateFloorChuteId(int index)
        {
            return new MachineInstanceId(MachineKind.FloorChute, ChamberId.Hoard, index);
        }

        public static MachineInstanceId CreateTransportDroneId(int index)
        {
            return new MachineInstanceId(MachineKind.TransportDrone, ChamberId.None, index);
        }

        public static MachineInstanceId CreatePhantomId(int index)
        {
            return new MachineInstanceId(MachineKind.Phantom, ChamberId.None, index);
        }

        public static MachineInstanceId CreateFloorFenceId(int index)
        {
            return new MachineInstanceId(MachineKind.FloorFence, GetFloorFenceChamber(index), index);
        }

        public static MachineInstanceId CreateCargoLiftId()
        {
            return new MachineInstanceId(MachineKind.CargoLift, ChamberId.Vault, 0);
        }

        public static MachineInstanceId CreateTeleportButtonId(ChamberId chamber, int index)
        {
            return new MachineInstanceId(MachineKind.TeleportButton, chamber, index);
        }

        /// <summary>
        /// Original adaptation topology: the four repairable brokers are distributed down the shaft so repaired
        /// infrastructure remains useful after the first chamber instead of becoming obsolete.
        /// </summary>
        public static ChamberId GetFloorFenceChamber(int index)
        {
            switch (index)
            {
                case 0: return ChamberId.Vault;
                case 1: return ChamberId.Strongroom;
                case 2: return ChamberId.Strongroom;
                case 3: return ChamberId.Hoard;
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        public static int GetMaximumUpgradeLevel(MachineKind kind)
        {
            switch (kind)
            {
                case MachineKind.TubePort: return 3;
                case MachineKind.TransportDrone: return 4;
                case MachineKind.Phantom: return 4;
                case MachineKind.IntakeBell: return 3;
                case MachineKind.FloorChute: return 2;
                case MachineKind.FloorFence: return 3;
                case MachineKind.CargoLift: return 3;
                default: return 0;
            }
        }

        public static long GetUpgradeCostCents(MachineKind kind, int currentLevel)
        {
            if (currentLevel < 0 || currentLevel >= GetMaximumUpgradeLevel(kind))
            {
                return -1L;
            }

            switch (kind)
            {
                case MachineKind.TubePort:
                    return new[] { 40L * MillionCents, 120L * MillionCents, 300L * MillionCents }[currentLevel];
                case MachineKind.TransportDrone:
                    return new[] { 5L * MillionCents, 12L * MillionCents, 28L * MillionCents, 64L * MillionCents }[currentLevel];
                case MachineKind.Phantom:
                    return new[] { 2L * MillionCents, 8L * MillionCents, 40L * MillionCents, 160L * MillionCents }[currentLevel];
                case MachineKind.IntakeBell:
                    return new[] { 50L * MillionCents, 150L * MillionCents, 400L * MillionCents }[currentLevel];
                case MachineKind.FloorChute:
                    return new[] { 6L * BillionCents, 18L * BillionCents }[currentLevel];
                case MachineKind.FloorFence:
                    return new[] { 100000L * 100L, 500000L * 100L, 2000000L * 100L }[currentLevel];
                case MachineKind.CargoLift:
                    return new[] { 250000L * 100L, 1000000L * 100L, 4000000L * 100L }[currentLevel];
                default:
                    return -1L;
            }
        }

        public static double GetTubePortTransferSeconds(int upgradeLevel)
        {
            return Math.Max(TubePortMinimumTransferSeconds, TubePortBaseTransferSeconds - (0.85 * upgradeLevel));
        }

        public static float GetTubeLanceConnectRange(int tubePortUpgradeLevel)
        {
            return Math.Min(TubeLanceMaximumConnectRange, TubeLanceBaseConnectRange + (3.0f * tubePortUpgradeLevel));
        }

        public static double GetTransportDroneCooldownSeconds(int upgradeLevel)
        {
            return Math.Max(TransportDroneMinimumCooldownSeconds, TransportDroneBaseCooldownSeconds - (1.75 * upgradeLevel));
        }

        public static double GetTransportDroneOneWaySeconds(int upgradeLevel)
        {
            return Math.Max(TransportDroneMinimumOneWaySeconds, TransportDroneBaseOneWaySeconds - (1.25 * upgradeLevel));
        }

        public static double GetTransportDroneCarryFraction(int upgradeLevel)
        {
            return Math.Min(TransportDroneMaximumCarryFraction, TransportDroneBaseCarryFraction + (0.10 * upgradeLevel));
        }

        public static double GetPhantomEfficiency(int upgradeLevel)
        {
            return Math.Min(PhantomMaximumEfficiency, PhantomBaseEfficiency + (0.075 * upgradeLevel));
        }

        public static double GetPhantomStrikeIntervalSeconds(int upgradeLevel)
        {
            double t = Math.Max(0, Math.Min(GetMaximumUpgradeLevel(MachineKind.Phantom), upgradeLevel)) /
                       (double)GetMaximumUpgradeLevel(MachineKind.Phantom);
            return PhantomBaseStrikeIntervalSeconds + ((PhantomMinimumStrikeIntervalSeconds - PhantomBaseStrikeIntervalSeconds) * t);
        }

        public static double GetIntakeBellBaseRate(int bellIndex)
        {
            int row = Math.Max(0, Math.Min(3, bellIndex / IntakeBellGridWidth));
            return 15.0 + (5.0 * row);
        }

        public static double GetIntakeBellRate(int bellIndex, int upgradeLevel)
        {
            return GetIntakeBellBaseRate(bellIndex) * (1.0 + (upgradeLevel / 3.0));
        }

        public static double GetFloorChuteRate(int upgradeLevel)
        {
            switch (Math.Max(0, upgradeLevel))
            {
                case 0: return 25.0;
                case 1: return 40.0;
                default: return 60.0;
            }
        }

        public static double GetCargoLiftTravelSeconds(int upgradeLevel)
        {
            return Math.Max(CargoLiftMinimumTravelSeconds, CargoLiftBaseTravelSeconds - (1.5 * upgradeLevel));
        }

        public static double GetFloorFenceRoutingSeconds(MachineInstanceId endpoint, int upgradeLevel)
        {
            double baseSeconds = endpoint.Chamber == ChamberId.Vault ? 0.5 : endpoint.Chamber == ChamberId.Strongroom ? 1.5 : 2.5;
            return Math.Max(0.25, baseSeconds - (0.25 * upgradeLevel));
        }

        public static long GetIntakeBellUnlockCost(int index)
        {
            return IntakeBellUnlockCostCents[Math.Max(0, Math.Min(IntakeBellUnlockCostCents.Length - 1, index))];
        }

        public static long GetFloorChuteRowUnlockCost(int row)
        {
            return FloorChuteRowUnlockCostCents[Math.Max(0, Math.Min(FloorChuteRowUnlockCostCents.Length - 1, row))];
        }
    }
}
