#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Machines
{
    /// <summary>
    /// Deterministic offer manifest consumed by the economy/shop lane. Machine services purchase only these stable
    /// offer ids; costs are centralized here so downstream catalog authors do not duplicate tuning knowledge.
    /// </summary>
    public static class MachineOfferCatalog
    {
        public static ShopOffer[] CreateOffers()
        {
            var offers = new List<ShopOffer>(320);
            AddUnlocks(offers);
            AddRepairs(offers);
            AddUpgrades(offers);
            AddSwarmExpansions(offers);
            return offers.ToArray();
        }

        public static bool ValidateOffers(IReadOnlyList<ShopOffer> offers, out string error)
        {
            if (offers == null)
            {
                error = "Offer list is null.";
                return false;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < offers.Count; i++)
            {
                ShopOffer offer = offers[i];
                if (offer == null)
                {
                    error = "Offer at index " + i + " is null.";
                    return false;
                }

                if (!seen.Add(offer.OfferId))
                {
                    error = "Duplicate machine offer id '" + offer.OfferId + "'.";
                    return false;
                }

                if (offer.CostCents < 0L)
                {
                    error = "Machine offer '" + offer.OfferId + "' has a negative cost.";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        private static void AddUnlocks(List<ShopOffer> offers)
        {
            for (int i = 1; i < MachineAutomationTuning.TubePortCount; i++)
            {
                Add(offers, MachineOfferIds.UnlockTubePort(i), "Tube Port " + (i + 1), ShopOfferKind.MachineUnlock,
                    MachineAutomationTuning.CreateTubePortId(i).ToString(), MachineAutomationTuning.TubePortUnlockCostCents[i]);
            }

            for (int i = 0; i < MachineAutomationTuning.TransportDroneUnlockCostCents.Length; i++)
            {
                Add(offers, MachineOfferIds.UnlockTransportDrone(i), "Hauling Drone " + (i + 1), ShopOfferKind.MachineUnlock,
                    MachineAutomationTuning.CreateTransportDroneId(i).ToString(), MachineAutomationTuning.TransportDroneUnlockCostCents[i]);
            }

            for (int i = 0; i < MachineAutomationTuning.PhantomUnlockCostCents.Length; i++)
            {
                Add(offers, MachineOfferIds.UnlockPhantom(i), "Phantom " + (i + 1), ShopOfferKind.MachineUnlock,
                    MachineAutomationTuning.CreatePhantomId(i).ToString(), MachineAutomationTuning.PhantomUnlockCostCents[i]);
            }

            for (int i = 0; i < MachineAutomationTuning.IntakeBellUnlockCostCents.Length; i++)
            {
                Add(offers, MachineOfferIds.UnlockIntakeBell(i), "Intake Bell Cell " + (i + 1), ShopOfferKind.MachineUnlock,
                    MachineAutomationTuning.CreateIntakeBellId(i).ToString(), MachineAutomationTuning.IntakeBellUnlockCostCents[i]);
            }

            for (int row = 0; row < MachineAutomationTuning.FloorChuteRowUnlockCostCents.Length; row++)
            {
                Add(offers, MachineOfferIds.UnlockFloorChuteRow(row), "Sluice Row " + (row + 1), ShopOfferKind.MachineUnlock,
                    "floor-chute-row/" + row, MachineAutomationTuning.FloorChuteRowUnlockCostCents[row]);
            }
        }

        private static void AddRepairs(List<ShopOffer> offers)
        {
            for (int i = 0; i < MachineAutomationTuning.FloorFenceRepairCostCents.Length; i++)
            {
                Add(offers, MachineOfferIds.RepairFloorFence(i), "Floor Fence Repair " + (i + 1), ShopOfferKind.Repair,
                    MachineAutomationTuning.CreateFloorFenceId(i).ToString(), MachineAutomationTuning.FloorFenceRepairCostCents[i]);
            }

            Add(offers, MachineOfferIds.RepairCargoLift(), "Cargo Lift Repair", ShopOfferKind.Repair,
                MachineAutomationTuning.CreateCargoLiftId().ToString(), MachineAutomationTuning.CargoLiftRepairCostCents);
        }

        private static void AddUpgrades(List<ShopOffer> offers)
        {
            AddMachineUpgrades(offers, MachineKind.TubePort, MachineAutomationTuning.TubePortCount, MachineAutomationTuning.CreateTubePortId, "Tube Port");
            AddMachineUpgrades(offers, MachineKind.TransportDrone, MachineAutomationTuning.TransportDroneUnlockCostCents.Length, MachineAutomationTuning.CreateTransportDroneId, "Hauling Drone");
            AddMachineUpgrades(offers, MachineKind.Phantom, MachineAutomationTuning.PhantomUnlockCostCents.Length, MachineAutomationTuning.CreatePhantomId, "Phantom");
            AddMachineUpgrades(offers, MachineKind.IntakeBell, MachineAutomationTuning.IntakeBellUnlockCostCents.Length, MachineAutomationTuning.CreateIntakeBellId, "Intake Bell");
            AddMachineUpgrades(offers, MachineKind.FloorChute, 64, MachineAutomationTuning.CreateFloorChuteId, "Floor Chute");
            AddMachineUpgrades(offers, MachineKind.FloorFence, MachineAutomationTuning.FloorFenceRepairCostCents.Length, MachineAutomationTuning.CreateFloorFenceId, "Floor Fence");
            AddMachineUpgrades(offers, MachineKind.CargoLift, 1, _ => MachineAutomationTuning.CreateCargoLiftId(), "Cargo Lift");
        }

        private static void AddMachineUpgrades(
            List<ShopOffer> offers,
            MachineKind kind,
            int count,
            Func<int, MachineInstanceId> createId,
            string displayName)
        {
            int maximum = MachineAutomationTuning.GetMaximumUpgradeLevel(kind);
            for (int index = 0; index < count; index++)
            {
                MachineInstanceId id = createId(index);
                for (int targetLevel = 1; targetLevel <= maximum; targetLevel++)
                {
                    long cost = MachineAutomationTuning.GetUpgradeCostCents(kind, targetLevel - 1);
                    Add(offers, MachineOfferIds.UpgradeMachine(id, targetLevel), displayName + " " + (index + 1) + " Upgrade " + targetLevel,
                        ShopOfferKind.MachineUpgrade, id.ToString(), cost);
                }
            }
        }

        private static void AddSwarmExpansions(List<ShopOffer> offers)
        {
            for (int tier = 2; tier <= MachineAutomationTuning.LaserSwarmMaximumTier; tier++)
            {
                int droneCount = MachineAutomationTuning.LaserSwarmBaseDroneCount;
                for (int i = 1; i < tier; i++)
                {
                    droneCount *= 2;
                }

                Add(offers, MachineOfferIds.SwarmExpansion(tier), "Laser Swarm Expansion " + droneCount, ShopOfferKind.Other,
                    "laser-swarm/" + tier, MachineAutomationTuning.SwarmExpansionCostCents[tier - 1]);
            }
        }

        private static void Add(List<ShopOffer> offers, string offerId, string displayName, ShopOfferKind kind, string targetId, long costCents)
        {
            offers.Add(new ShopOffer(offerId, displayName, kind, targetId, Math.Max(0L, costCents)));
        }
    }
}
