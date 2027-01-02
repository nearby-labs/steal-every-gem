using System;
using System.Text.Json;

namespace StealEveryGem.PlayableCore
{
    public sealed class PlayerSaveTransform
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float YawDegrees { get; set; }
        public float PitchDegrees { get; set; }
    }

    public sealed class GameSaveData
    {
        public int Version { get; set; } = 1;
        public int CurrentChamber { get; set; }
        public long ElapsedMicroseconds { get; set; }
        public long WalletCents { get; set; }
        public long LifetimeFencedCents { get; set; }
        public ulong LifetimeExtractedGems { get; set; }
        public ulong CaratBalance { get; set; }
        public ulong LifetimeCaratsEarned { get; set; }
        public ulong CaratProgressGems { get; set; }
        public int DiggingCaratBonusBasisPoints { get; set; }
        public string[] CutFacetIds { get; set; } = Array.Empty<string>();
        public int BagIndex { get; set; }
        public int EquippedTool { get; set; }
        public bool[] OwnedTools { get; set; } = Array.Empty<bool>();
        public ulong[] BagCounts { get; set; } = Array.Empty<ulong>();
        public ulong[] FencedCounts { get; set; } = Array.Empty<ulong>();
        public ulong[] VaultRemaining { get; set; } = Array.Empty<ulong>();
        public ulong[] StrongroomRemaining { get; set; } = Array.Empty<ulong>();
        public ulong[] HoardRemaining { get; set; } = Array.Empty<ulong>();
        public long[] VisualCellRemaining { get; set; } = Array.Empty<long>();
        public long[] BurstAccumulatorMicroGems { get; set; } = Array.Empty<long>();
        public long[] NextBurstUseMicroseconds { get; set; } = Array.Empty<long>();
        public PlayerSaveTransform? PlayerTransform { get; set; }
    }

    public static class SaveGameSerializer
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
        };

        public static string CaptureJson(GameSimulation simulation)
        {
            return CaptureJson(simulation, null);
        }

        public static string CaptureJson(GameSimulation simulation, PlayerSaveTransform? playerTransform)
        {
            return CaptureJson(simulation, playerTransform, null);
        }

        public static string CaptureJson(GameSimulation simulation, PlayerSaveTransform? playerTransform, long[]? visualCellRemaining)
        {
            if (simulation == null)
            {
                throw new ArgumentNullException(nameof(simulation));
            }

            var ownedTools = new bool[EconomyCatalog.ToolCount];
            for (int i = 0; i < ownedTools.Length; i++)
            {
                ownedTools[i] = simulation.Economy.OwnsTool((ToolId)i);
            }

            var data = new GameSaveData
            {
                CurrentChamber = (int)simulation.CurrentChamber,
                ElapsedMicroseconds = simulation.ElapsedMicroseconds,
                WalletCents = simulation.Economy.WalletCents,
                LifetimeFencedCents = simulation.Economy.LifetimeFencedCents,
                LifetimeExtractedGems = simulation.LifetimeExtractedGems,
                CaratBalance = simulation.CaratBalance,
                LifetimeCaratsEarned = simulation.LifetimeCaratsEarned,
                CaratProgressGems = simulation.CaratProgressGems,
                DiggingCaratBonusBasisPoints = simulation.DiggingCaratBonusBasisPoints,
                CutFacetIds = simulation.Facets.CaptureCutIds(),
                BagIndex = simulation.Economy.BagIndex,
                EquippedTool = (int)simulation.Economy.EquippedTool,
                OwnedTools = ownedTools,
                BagCounts = simulation.Economy.BagCounts.ToArray(),
                FencedCounts = simulation.Economy.FencedCounts.ToArray(),
                VaultRemaining = simulation.Vault.Snapshot(ChamberId.Vault).ToArray(),
                StrongroomRemaining = simulation.Vault.Snapshot(ChamberId.Strongroom).ToArray(),
                HoardRemaining = simulation.Vault.Snapshot(ChamberId.Hoard).ToArray(),
                VisualCellRemaining = visualCellRemaining != null ? (long[])visualCellRemaining.Clone() : Array.Empty<long>(),
                BurstAccumulatorMicroGems = simulation.SnapshotBurstAccumulatorMicroGems(),
                NextBurstUseMicroseconds = simulation.SnapshotNextBurstUseMicroseconds(),
                PlayerTransform = playerTransform,
            };

            return JsonSerializer.Serialize(data, JsonOptions);
        }

        public static GameSimulation RestoreJson(string json)
        {
            GameSaveData data = JsonSerializer.Deserialize<GameSaveData>(json)
                ?? throw new InvalidOperationException("Save data is empty.");
            return Restore(data);
        }

        public static GameSimulation Restore(GameSaveData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (data.Version != 1)
            {
                throw new InvalidOperationException($"Unsupported save version {data.Version}.");
            }

            if (!Enum.IsDefined(typeof(ChamberId), data.CurrentChamber))
            {
                throw new InvalidOperationException($"Invalid chamber id {data.CurrentChamber}.");
            }

            if (!Enum.IsDefined(typeof(ToolId), data.EquippedTool))
            {
                throw new InvalidOperationException($"Invalid tool id {data.EquippedTool}.");
            }

            var simulation = new GameSimulation();
            simulation.RestoreProgression(
                (ChamberId)data.CurrentChamber,
                data.ElapsedMicroseconds,
                data.LifetimeExtractedGems,
                data.CaratBalance,
                data.LifetimeCaratsEarned,
                data.CaratProgressGems,
                data.DiggingCaratBonusBasisPoints,
                data.BurstAccumulatorMicroGems,
                data.NextBurstUseMicroseconds);

            simulation.Economy.RestoreWallet(data.WalletCents, data.LifetimeFencedCents);
            simulation.Economy.RestoreProgress(data.BagIndex, data.OwnedTools, (ToolId)data.EquippedTool);
            simulation.Facets.Restore(
                data.CutFacetIds ?? Array.Empty<string>(),
                simulation.Economy,
                simulation.CurrentChamber,
                simulation.LifetimeCaratsEarned);
            simulation.Economy.BagCounts.LoadArray(data.BagCounts);
            simulation.Economy.FencedCounts.LoadArray(data.FencedCounts);

            RestoreChamber(simulation, ChamberId.Vault, data.VaultRemaining);
            RestoreChamber(simulation, ChamberId.Strongroom, data.StrongroomRemaining);
            RestoreChamber(simulation, ChamberId.Hoard, data.HoardRemaining);
            return simulation;
        }

        private static void RestoreChamber(GameSimulation simulation, ChamberId chamber, ulong[] counts)
        {
            var set = new GemCountSet();
            set.LoadArray(counts);
            simulation.Vault.Restore(chamber, set);
        }
    }
}
