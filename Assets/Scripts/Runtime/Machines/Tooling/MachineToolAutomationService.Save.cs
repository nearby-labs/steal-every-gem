#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;
using StealEveryGem.Machines.Automation;

namespace StealEveryGem.Machines.Tooling
{
    public sealed partial class MachineToolAutomationService
    {
        public string SaveSectionKey => "machines.tool_automation";

        public int SaveSectionVersion => 1;

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            var data = new MachineToolAutomationSaveData
            {
                SwarmTier = _swarmTier,
                ToolRateMultipliers = CaptureToolMultipliers(),
                Players = CapturePlayers()
            };
            return serializer.Serialize(data);
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != SaveSectionVersion)
            {
                throw new ArgumentException("Unsupported machines.tool_automation save version " + version + ".", nameof(version));
            }

            MachineToolAutomationSaveData data = serializer.Deserialize<MachineToolAutomationSaveData>(json);
            if (data == null)
            {
                throw new SaveSerializationException("machines.tool_automation payload is empty.");
            }

            _swarmTier = Math.Max(1, Math.Min(MachineAutomationTuning.LaserSwarmMaximumTier, data.SwarmTier));
            RestoreToolMultipliers(data.ToolRateMultipliers ?? Array.Empty<double>());
            RestorePlayers(data.Players ?? Array.Empty<PlayerToolAutomationSaveEntry>());
        }

        private double[] CaptureToolMultipliers()
        {
            var copy = new double[_toolRateMultipliers.Length];
            Array.Copy(_toolRateMultipliers, copy, copy.Length);
            return copy;
        }

        private PlayerToolAutomationSaveEntry[] CapturePlayers()
        {
            var entries = new PlayerToolAutomationSaveEntry[_players.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                PlayerAutomationState player = _players[i];
                entries[i] = new PlayerToolAutomationSaveEntry
                {
                    PlayerIndex = i,
                    ActiveTool = player.ActiveTool,
                    CargoNet = CaptureNet(player.CargoNet),
                    NetLauncher = CaptureNet(player.NetLauncher),
                    TubeLance = CaptureLance(player.TubeLance),
                    Laser = CaptureLaser(player.Laser)
                };
            }

            return entries;
        }

        private static NetToolSaveEntry CaptureNet(NetRuntime runtime)
        {
            return new NetToolSaveEntry
            {
                Stage = (int)runtime.Stage,
                StageElapsedSeconds = runtime.StageElapsedSeconds,
                HasTarget = runtime.HasTarget,
                Target = MachineSaveConversion.Capture(runtime.Target),
                Excavated = runtime.Excavated,
                Payload = MachineSaveConversion.Capture(runtime.Payload.ToArray()),
                LastHaul = MachineSaveConversion.Capture(runtime.LastHaul.ToArray())
            };
        }

        private static TubeLanceSaveEntry CaptureLance(TubeLanceRuntime runtime)
        {
            return new TubeLanceSaveEntry
            {
                IsConnected = runtime.IsConnected,
                ConnectedPort = MachineSaveConversion.Capture(runtime.ConnectedPort),
                IsExtractionHeld = runtime.IsExtractionHeld,
                HasTarget = runtime.HasTarget,
                Target = MachineSaveConversion.Capture(runtime.Target),
                ExtractionAccumulator = runtime.ExtractionAccumulator,
                BatchAccumulator = runtime.BatchAccumulator,
                Hopper = MachineSaveConversion.Capture(runtime.Hopper.ToArray())
            };
        }

        private static LaserSwarmSaveEntry CaptureLaser(LaserRuntime runtime)
        {
            return new LaserSwarmSaveEntry
            {
                HasTarget = runtime.HasTarget,
                IsActivelyPainted = runtime.IsActivelyPainted,
                Target = MachineSaveConversion.Capture(runtime.Target),
                Radius = runtime.Radius,
                LingerRemainingSeconds = runtime.LingerRemainingSeconds,
                ExtractionAccumulator = runtime.ExtractionAccumulator,
                BatchAccumulator = runtime.BatchAccumulator,
                SaleAccumulator = runtime.SaleAccumulator,
                Hopper = MachineSaveConversion.Capture(runtime.Hopper.ToArray())
            };
        }

        private void RestoreToolMultipliers(double[] multipliers)
        {
            for (int i = 0; i < _toolRateMultipliers.Length; i++)
            {
                double value = i < multipliers.Length ? multipliers[i] : 1.0;
                ValidateFinite(value, "ToolRateMultipliers");
                _toolRateMultipliers[i] = Math.Max(0.0, value);
            }
        }

        private void RestorePlayers(PlayerToolAutomationSaveEntry[] entries)
        {
            for (int i = 0; i < _players.Length; i++)
            {
                ResetPlayer(_players[i]);
            }

            for (int i = 0; i < entries.Length; i++)
            {
                PlayerToolAutomationSaveEntry entry = entries[i];
                if (entry == null || !MachineAutomationService.IsValidPlayerIndex(entry.PlayerIndex))
                {
                    continue;
                }

                PlayerAutomationState player = _players[entry.PlayerIndex];
                player.ActiveTool = Enum.IsDefined(typeof(ToolId), entry.ActiveTool) ? entry.ActiveTool : ToolId.BareHands;
                RestoreNet(player.CargoNet, entry.CargoNet ?? new NetToolSaveEntry());
                RestoreNet(player.NetLauncher, entry.NetLauncher ?? new NetToolSaveEntry());
                RestoreLance(player.TubeLance, entry.TubeLance ?? new TubeLanceSaveEntry());
                RestoreLaser(player.Laser, entry.Laser ?? new LaserSwarmSaveEntry());
            }
        }

        private static void ResetPlayer(PlayerAutomationState player)
        {
            player.ActiveTool = ToolId.BareHands;
            ResetNet(player.CargoNet);
            ResetNet(player.NetLauncher);
            player.TubeLance.IsConnected = false;
            player.TubeLance.IsExtractionHeld = false;
            player.TubeLance.HasTarget = false;
            player.TubeLance.ExtractionAccumulator = 0.0;
            player.TubeLance.BatchAccumulator = 0.0;
            player.TubeLance.Hopper.Clear();
            player.Laser.HasTarget = false;
            player.Laser.IsActivelyPainted = false;
            player.Laser.Radius = 0.0f;
            player.Laser.LingerRemainingSeconds = 0.0;
            player.Laser.ExtractionAccumulator = 0.0;
            player.Laser.BatchAccumulator = 0.0;
            player.Laser.SaleAccumulator = 0.0;
            player.Laser.Hopper.Clear();
        }

        private static void ResetNet(NetRuntime net)
        {
            net.Stage = NetAutomationStage.Idle;
            net.StageElapsedSeconds = 0.0;
            net.HasTarget = false;
            net.Excavated = false;
            net.Payload.Clear();
            net.LastHaul.Clear();
        }

        private static void RestoreNet(NetRuntime runtime, NetToolSaveEntry entry)
        {
            ValidateFinite(entry.StageElapsedSeconds, nameof(entry.StageElapsedSeconds));
            runtime.Stage = Enum.IsDefined(typeof(NetAutomationStage), entry.Stage) ? (NetAutomationStage)entry.Stage : NetAutomationStage.Idle;
            runtime.StageElapsedSeconds = Math.Max(0.0, entry.StageElapsedSeconds);
            runtime.HasTarget = entry.HasTarget;
            runtime.Target = MachineSaveConversion.Restore(entry.Target);
            runtime.Excavated = entry.Excavated;
            runtime.Payload.CopyFrom(MachineSaveConversion.Restore(entry.Payload));
            runtime.LastHaul.CopyFrom(MachineSaveConversion.Restore(entry.LastHaul));
        }

        private static void RestoreLance(TubeLanceRuntime runtime, TubeLanceSaveEntry entry)
        {
            ValidateFinite(entry.ExtractionAccumulator, nameof(entry.ExtractionAccumulator));
            ValidateFinite(entry.BatchAccumulator, nameof(entry.BatchAccumulator));
            runtime.IsConnected = entry.IsConnected;
            runtime.ConnectedPort = RestoreConnectedPort(entry.ConnectedPort);
            runtime.IsExtractionHeld = entry.IsExtractionHeld;
            runtime.HasTarget = entry.HasTarget;
            runtime.Target = MachineSaveConversion.Restore(entry.Target);
            runtime.ExtractionAccumulator = Math.Max(0.0, entry.ExtractionAccumulator);
            runtime.BatchAccumulator = Math.Max(0.0, entry.BatchAccumulator);
            runtime.Hopper.CopyFrom(MachineSaveConversion.Restore(entry.Hopper));
        }

        private static void RestoreLaser(LaserRuntime runtime, LaserSwarmSaveEntry entry)
        {
            ValidateFinite(entry.Radius, nameof(entry.Radius));
            ValidateFinite(entry.LingerRemainingSeconds, nameof(entry.LingerRemainingSeconds));
            ValidateFinite(entry.ExtractionAccumulator, nameof(entry.ExtractionAccumulator));
            ValidateFinite(entry.BatchAccumulator, nameof(entry.BatchAccumulator));
            ValidateFinite(entry.SaleAccumulator, nameof(entry.SaleAccumulator));
            runtime.HasTarget = entry.HasTarget;
            runtime.IsActivelyPainted = entry.IsActivelyPainted;
            runtime.Target = MachineSaveConversion.Restore(entry.Target);
            runtime.Radius = Math.Max(0.0f, entry.Radius);
            runtime.LingerRemainingSeconds = Math.Max(0.0, entry.LingerRemainingSeconds);
            runtime.ExtractionAccumulator = Math.Max(0.0, entry.ExtractionAccumulator);
            runtime.BatchAccumulator = Math.Max(0.0, entry.BatchAccumulator);
            runtime.SaleAccumulator = Math.Max(0.0, entry.SaleAccumulator);
            runtime.Hopper.CopyFrom(MachineSaveConversion.Restore(entry.Hopper));
        }

        private static MachineInstanceId RestoreConnectedPort(MachineSaveMachineId entry)
        {
            try
            {
                return MachineSaveConversion.Restore(entry);
            }
            catch (ArgumentException ex)
            {
                throw new SaveSerializationException("machines.tool_automation contains an invalid tube-port identifier.", ex);
            }
        }

        private static void ValidateFinite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new SaveSerializationException("machines.tool_automation field " + name + " is not finite.");
            }
        }

        private static void ValidateFinite(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new SaveSerializationException("machines.tool_automation field " + name + " is not finite.");
            }
        }
    }

    [Serializable]
    public sealed class MachineToolAutomationSaveData
    {
        public int SwarmTier = 1;
        public double[] ToolRateMultipliers = Array.Empty<double>();
        public PlayerToolAutomationSaveEntry[] Players = Array.Empty<PlayerToolAutomationSaveEntry>();
    }

    [Serializable]
    public sealed class PlayerToolAutomationSaveEntry
    {
        public int PlayerIndex;
        public ToolId ActiveTool;
        public NetToolSaveEntry CargoNet = new NetToolSaveEntry();
        public NetToolSaveEntry NetLauncher = new NetToolSaveEntry();
        public TubeLanceSaveEntry TubeLance = new TubeLanceSaveEntry();
        public LaserSwarmSaveEntry Laser = new LaserSwarmSaveEntry();
    }

    [Serializable]
    public sealed class NetToolSaveEntry
    {
        public int Stage;
        public double StageElapsedSeconds;
        public bool HasTarget;
        public MachineSaveGemChunk Target = new MachineSaveGemChunk();
        public bool Excavated;
        public MachineSaveGemStack[] Payload = Array.Empty<MachineSaveGemStack>();
        public MachineSaveGemStack[] LastHaul = Array.Empty<MachineSaveGemStack>();
    }

    [Serializable]
    public sealed class TubeLanceSaveEntry
    {
        public bool IsConnected;
        public MachineSaveMachineId ConnectedPort = new MachineSaveMachineId();
        public bool IsExtractionHeld;
        public bool HasTarget;
        public MachineSaveGemChunk Target = new MachineSaveGemChunk();
        public double ExtractionAccumulator;
        public double BatchAccumulator;
        public MachineSaveGemStack[] Hopper = Array.Empty<MachineSaveGemStack>();
    }

    [Serializable]
    public sealed class LaserSwarmSaveEntry
    {
        public bool HasTarget;
        public bool IsActivelyPainted;
        public MachineSaveGemChunk Target = new MachineSaveGemChunk();
        public float Radius;
        public double LingerRemainingSeconds;
        public double ExtractionAccumulator;
        public double BatchAccumulator;
        public double SaleAccumulator;
        public MachineSaveGemStack[] Hopper = Array.Empty<MachineSaveGemStack>();
    }
}
