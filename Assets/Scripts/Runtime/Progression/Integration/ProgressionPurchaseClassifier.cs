#nullable enable

using System;
using System.Text;
using StealEveryGem.Core.Contracts;

namespace StealEveryGem.Progression.Integration
{
    public enum ProgressionPurchaseKind
    {
        Unknown = 0,
        Tool = 1,
        BagCapacity = 2,
        Machine = 3,
        Repair = 4,
        SwarmUpgrade = 5,
        Other = 6
    }

    public readonly struct ProgressionPurchaseKey
    {
        public ProgressionPurchaseKey(ProgressionPurchaseKind kind, string canonicalKey)
        {
            Kind = kind;
            CanonicalKey = canonicalKey ?? string.Empty;
        }

        public ProgressionPurchaseKind Kind { get; }
        public string CanonicalKey { get; }
        public bool IsKnown => Kind != ProgressionPurchaseKind.Unknown && CanonicalKey.Length > 0;
    }

    /// <summary>
    /// Maps stable black-market offer ids to progression unlock keys. The foundation purchase event currently only
    /// carries OfferId, so this accepts common delimiters/casing while documenting canonical ids for integration.
    /// </summary>
    public static class ProgressionPurchaseClassifier
    {
        public static bool TryClassify(string? offerId, out ProgressionPurchaseKey key)
        {
            string normalized = Normalize(offerId);
            if (normalized.Length == 0)
            {
                key = default;
                return false;
            }

            string toolKey = ClassifyTool(normalized);
            if (toolKey.Length > 0)
            {
                key = new ProgressionPurchaseKey(ProgressionPurchaseKind.Tool, toolKey);
                return true;
            }

            string swarmKey = ClassifySwarm(normalized);
            if (swarmKey.Length > 0)
            {
                key = new ProgressionPurchaseKey(ProgressionPurchaseKind.SwarmUpgrade, swarmKey);
                return true;
            }

            if (ContainsAny(normalized, "bag", "pouch", "haversack", "knapsack", "duffel", "satchel", "rucksack"))
            {
                key = new ProgressionPurchaseKey(ProgressionPurchaseKind.BagCapacity, "bag.capacity");
                return true;
            }

            string machineKey = ClassifyMachine(normalized);
            if (machineKey.Length > 0)
            {
                key = new ProgressionPurchaseKey(ProgressionPurchaseKind.Machine, machineKey);
                return true;
            }

            string repairKey = ClassifyRepair(normalized);
            if (repairKey.Length > 0)
            {
                key = new ProgressionPurchaseKey(ProgressionPurchaseKind.Repair, repairKey);
                return true;
            }

            key = new ProgressionPurchaseKey(ProgressionPurchaseKind.Unknown, string.Empty);
            return false;
        }

        public static bool TryClassify(PurchaseResult result, out ProgressionPurchaseKey key)
        {
            return TryClassify(result == null ? null : result.OfferId, out key);
        }

        public static string Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = char.ToLowerInvariant(value[i]);
                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(c);
                }
                else if (c == '.' || c == '/' || c == '-' || c == '_' || c == ':')
                {
                    builder.Append('.');
                }
            }

            return builder.ToString();
        }

        public static string MachineKindKey(MachineKind kind)
        {
            switch (kind)
            {
                case MachineKind.TubePort: return "machine.tubeport";
                case MachineKind.IntakeBell: return "machine.intakebell";
                case MachineKind.FloorChute: return "machine.floorchute";
                case MachineKind.TransportDrone: return "machine.drone";
                case MachineKind.Phantom: return "machine.phantom";
                case MachineKind.FloorFence: return "machine.floorfence";
                case MachineKind.CargoLift: return "machine.cargolift";
                case MachineKind.TeleportButton: return "machine.teleportbutton";
                default: return string.Empty;
            }
        }

        private static string ClassifyTool(string normalized)
        {
            if (ContainsAny(normalized, "barehands", "bare.hand")) return "tool.barehands";
            if (ContainsAny(normalized, "backpackvac", "backpack.vac")) return "tool.backpackvac";
            if (ContainsAny(normalized, "gemvac", "gem.vac")) return "tool.gemvac";
            if (ContainsAny(normalized, "cargonet", "cargo.net")) return "tool.cargonet";
            if (ContainsAny(normalized, "netlauncher", "net.launcher")) return "tool.netlauncher";
            if (ContainsAny(normalized, "tubelance", "tube.lance")) return "tool.tubelance";
            if (ContainsAny(normalized, "laserpointer", "laser.pointer", "swarmpointer", "swarm.pointer")) return "tool.laserpointer";
            if (ContainsAny(normalized, "suitcase", "carrycase", "carry.case")) return "tool.suitcase";
            if (ContainsAny(normalized, "bucket")) return "tool.bucket";
            return string.Empty;
        }

        private static string ClassifySwarm(string normalized)
        {
            if (!normalized.Contains("swarm"))
            {
                return string.Empty;
            }

            if (ContainsAny(normalized, "swarm.iv", "swarm.4", "swarm.max", "swarm.final", "colonymax", "colony.max")) return "upgrade.swarm.4";
            if (ContainsAny(normalized, "swarm.iii", "swarm.3")) return "upgrade.swarm.3";
            if (ContainsAny(normalized, "swarm.ii", "swarm.2")) return "upgrade.swarm.2";
            if (ContainsAny(normalized, "swarm.i", "swarm.1")) return "upgrade.swarm.1";
            return string.Empty;
        }

        private static string ClassifyMachine(string normalized)
        {
            if (ContainsAny(normalized, "intakebell", "intake.bell", "bell")) return "machine.intakebell";
            if (ContainsAny(normalized, "floorchute", "floor.chute", "chute")) return "machine.floorchute";
            if (ContainsAny(normalized, "tubeport", "tube.port")) return "machine.tubeport";
            if (ContainsAny(normalized, "phantom")) return "machine.phantom";
            if (ContainsAny(normalized, "drone", "courier")) return "machine.drone";
            return string.Empty;
        }

        private static string ClassifyRepair(string normalized)
        {
            if (!ContainsAny(normalized, "repair", "restore", "fix"))
            {
                return string.Empty;
            }

            if (ContainsAny(normalized, "floorfence", "floor.fence", "fence")) return "repair.floorfence";
            if (ContainsAny(normalized, "cargolift", "cargo.lift", "lift")) return "repair.cargolift";
            return string.Empty;
        }

        private static bool ContainsAny(string value, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (value.IndexOf(needles[i], StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
