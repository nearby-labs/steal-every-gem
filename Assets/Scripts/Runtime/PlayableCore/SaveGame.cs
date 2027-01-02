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
        public int VisualCellChamber { get; set; } = -1;
        public ulong VisualCellTotalVirtualGems { get; set; }
        public long[] BurstAccumulatorMicroGems { get; set; } = Array.Empty<long>();
        public long[] NextBurstUseMicroseconds { get; set; } = Array.Empty<long>();
        public PlayerSaveTransform? PlayerTransform { get; set; }
    }

    public enum SaveValidationMode
    {
        Standard = 0,
        StrictProduction = 1,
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
                VisualCellChamber = visualCellRemaining is { Length: > 0 } ? (int)simulation.CurrentChamber : -1,
                VisualCellTotalVirtualGems = visualCellRemaining is { Length: > 0 } ? GemCatalog.GetChamber(simulation.CurrentChamber).TotalGems : 0UL,
                BurstAccumulatorMicroGems = simulation.SnapshotBurstAccumulatorMicroGems(),
                NextBurstUseMicroseconds = simulation.SnapshotNextBurstUseMicroseconds(),
                PlayerTransform = playerTransform,
            };

            return JsonSerializer.Serialize(data, JsonOptions);
        }

        public static GameSimulation RestoreJson(string json)
        {
            return RestoreJson(json, SaveValidationMode.Standard);
        }

        public static GameSimulation RestoreJson(string json, SaveValidationMode validationMode)
        {
            GameSaveData data = JsonSerializer.Deserialize<GameSaveData>(json)
                ?? throw new InvalidOperationException("Save data is empty.");
            return Restore(data, validationMode);
        }

        public static GameSimulation Restore(GameSaveData data)
        {
            return Restore(data, SaveValidationMode.Standard);
        }

        public static GameSimulation Restore(GameSaveData data, SaveValidationMode validationMode)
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

            ValidatePlayerTransform(data.PlayerTransform);
            ValidateOptionalBurstArray(data.BurstAccumulatorMicroGems, nameof(data.BurstAccumulatorMicroGems));
            ValidateOptionalBurstArray(data.NextBurstUseMicroseconds, nameof(data.NextBurstUseMicroseconds));
            ValidateBurstArrayValues(data, validationMode);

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
            ValidateRestoredProgression(simulation, validationMode);
            ValidateVisualSnapshotMetadata(data, simulation, validationMode);
            return simulation;
        }

        private static void RestoreChamber(GameSimulation simulation, ChamberId chamber, ulong[] counts)
        {
            var set = new GemCountSet();
            set.LoadArray(counts);
            ValidateChamberCounts(chamber, set);
            simulation.Vault.Restore(chamber, set);
        }

        private static void ValidateChamberCounts(ChamberId chamber, GemCountSet counts)
        {
            foreach (GemDefinition definition in GemCatalog.All)
            {
                ulong count = counts[definition.Id];
                if (definition.Chamber != chamber)
                {
                    if (count != 0UL)
                    {
                        throw new InvalidOperationException($"Gem type {definition.Id} cannot remain in {chamber}.");
                    }

                    continue;
                }

                if (count > definition.Count)
                {
                    throw new InvalidOperationException($"{chamber} contains {count:N0} {definition.Id}, above its {definition.Count:N0} initial count.");
                }
            }
        }

        private static void ValidateRestoredProgression(GameSimulation simulation, SaveValidationMode validationMode)
        {
            if (simulation.Economy.BagTotal > simulation.Economy.BagCapacity)
            {
                throw new InvalidOperationException(
                    $"Bag carries {simulation.Economy.BagTotal:N0} gems, above its {simulation.Economy.BagCapacity:N0} capacity.");
            }

            ulong totalExtracted = 0UL;
            foreach (GemDefinition gem in GemCatalog.All)
            {
                ulong remaining = simulation.Vault.Remaining(gem.Chamber, gem.Id);
                ulong inBag = simulation.Economy.BagCounts[gem.Id];
                ulong fenced = simulation.Economy.FencedCounts[gem.Id];
                ulong accounted;
                try
                {
                    accounted = checked(remaining + inBag + fenced);
                }
                catch (OverflowException)
                {
                    throw new InvalidOperationException($"Gem count overflow for {gem.Id} in {gem.Chamber}.");
                }

                if (accounted != gem.Count)
                {
                    throw new InvalidOperationException(
                        $"{gem.Id} conservation violated: vault ({remaining:N0}) + bag ({inBag:N0}) + fenced ({fenced:N0}) != {gem.Count:N0}.");
                }

                if (gem.Chamber > simulation.CurrentChamber && remaining != gem.Count)
                {
                    throw new InvalidOperationException(
                        $"Unreached chamber {gem.Chamber} cannot already have extracted or fenced {gem.Id} gems.");
                }

                totalExtracted = checked(totalExtracted + (gem.Count - remaining));
            }

            for (ChamberId chamber = ChamberId.Vault; chamber < simulation.CurrentChamber; chamber++)
            {
                if (!simulation.Economy.IsChamberFenced(chamber))
                {
                    throw new InvalidOperationException($"Cannot load {simulation.CurrentChamber} before {chamber} is completely fenced.");
                }

                foreach (GemDefinition layer in GemCatalog.GetChamber(chamber).Layers)
                {
                    if (simulation.Vault.Remaining(chamber, layer.Id) != 0UL || simulation.Economy.BagCounts[layer.Id] != 0UL)
                    {
                        throw new InvalidOperationException($"Fenced chamber {chamber} contains duplicated unfenced {layer.Id} gems.");
                    }
                }
            }

            if (validationMode == SaveValidationMode.StrictProduction)
            {
                ValidateStrictProductionInvariants(simulation, totalExtracted);
            }
        }

        private static void ValidateStrictProductionInvariants(GameSimulation simulation, ulong totalExtracted)
        {
            if (simulation.Economy.WalletCents > simulation.Economy.LifetimeFencedCents)
            {
                throw new InvalidOperationException(
                    $"Wallet balance ({simulation.Economy.WalletCents:N0}c) exceeds lifetime fenced earnings ({simulation.Economy.LifetimeFencedCents:N0}c).");
            }

            ulong totalCaratsAccounted;
            try
            {
                totalCaratsAccounted = checked(simulation.CaratBalance + simulation.Facets.CaratsSpent);
            }
            catch (OverflowException)
            {
                throw new InvalidOperationException("Carat balance plus spent carats overflowed.");
            }

            if (totalCaratsAccounted > simulation.LifetimeCaratsEarned)
            {
                throw new InvalidOperationException(
                    $"Carat balance ({simulation.CaratBalance:N0}) + spent ({simulation.Facets.CaratsSpent:N0}) exceeds lifetime carats earned ({simulation.LifetimeCaratsEarned:N0}).");
            }

            if (simulation.LifetimeExtractedGems != totalExtracted)
            {
                throw new InvalidOperationException(
                    $"Lifetime extracted gems ({simulation.LifetimeExtractedGems:N0}) does not match ledger extracted total ({totalExtracted:N0}).");
            }

            if (simulation.LifetimeCaratsEarned > simulation.LifetimeExtractedGems)
            {
                throw new InvalidOperationException(
                    $"Lifetime carats earned ({simulation.LifetimeCaratsEarned:N0}) cannot exceed lifetime extracted gems ({simulation.LifetimeExtractedGems:N0}).");
            }

            if (simulation.CaratProgressGems > simulation.LifetimeExtractedGems)
            {
                throw new InvalidOperationException(
                    $"Carat progress gems ({simulation.CaratProgressGems:N0}) cannot exceed lifetime extracted gems ({simulation.LifetimeExtractedGems:N0}).");
            }

            if (!simulation.Economy.OwnsTool(ToolId.BareHands))
            {
                throw new InvalidOperationException("Strict save validation requires BareHands ownership.");
            }

            for (int i = 0; i < EconomyCatalog.ToolCount; i++)
            {
                var toolId = (ToolId)i;
                if (!simulation.Economy.OwnsTool(toolId))
                {
                    continue;
                }

                if (i > 0 && !simulation.Economy.OwnsTool((ToolId)(i - 1)))
                {
                    throw new InvalidOperationException($"Tool {toolId} cannot be owned without prerequisite tool {(ToolId)(i - 1)}.");
                }

                ToolDefinition definition = EconomyCatalog.GetTool(toolId);
                if (definition.UnlockChamber > simulation.CurrentChamber)
                {
                    throw new InvalidOperationException($"Tool {toolId} requires {definition.UnlockChamber} and cannot be owned in {simulation.CurrentChamber}.");
                }
            }
        }

        private static void ValidatePlayerTransform(PlayerSaveTransform? transform)
        {
            if (transform == null)
            {
                return;
            }

            if (!float.IsFinite(transform.X)
                || !float.IsFinite(transform.Y)
                || !float.IsFinite(transform.Z)
                || !float.IsFinite(transform.YawDegrees)
                || !float.IsFinite(transform.PitchDegrees))
            {
                throw new InvalidOperationException("Player transform contains non-finite coordinates.");
            }
        }

        private static void ValidateBurstArrayValues(GameSaveData data, SaveValidationMode validationMode)
        {
            if (data.BurstAccumulatorMicroGems is { Length: > 0 })
            {
                for (int i = 0; i < data.BurstAccumulatorMicroGems.Length; i++)
                {
                    long acc = data.BurstAccumulatorMicroGems[i];
                    if (acc >= GameSimulation.MicroGemsPerGem)
                    {
                        throw new InvalidOperationException(
                            $"Burst accumulator for {(ToolId)i} ({acc}) must be strictly less than {GameSimulation.MicroGemsPerGem}.");
                    }

                    if (validationMode == SaveValidationMode.StrictProduction)
                    {
                        if (acc < 0L)
                        {
                            throw new InvalidOperationException($"Burst accumulator for {(ToolId)i} cannot be negative.");
                        }

                        if (EconomyCatalog.GetTool((ToolId)i).UseMode != ToolUseMode.Click && acc != 0L)
                        {
                            throw new InvalidOperationException($"Hold tool {(ToolId)i} cannot have a non-zero burst accumulator.");
                        }
                    }
                }
            }

            if (data.NextBurstUseMicroseconds is { Length: > 0 } && validationMode == SaveValidationMode.StrictProduction)
            {
                for (int i = 0; i < data.NextBurstUseMicroseconds.Length; i++)
                {
                    long nextUse = data.NextBurstUseMicroseconds[i];
                    if (nextUse < 0L)
                    {
                        throw new InvalidOperationException($"Next burst cooldown for {(ToolId)i} cannot be negative.");
                    }

                    ToolDefinition tool = EconomyCatalog.GetTool((ToolId)i);
                    if (tool.UseMode != ToolUseMode.Click)
                    {
                        if (nextUse != 0L)
                        {
                            throw new InvalidOperationException($"Hold tool {(ToolId)i} cannot have a click cooldown.");
                        }

                        continue;
                    }

                    long maxRecharge = (long)(tool.InteractionSeconds * GameSimulation.MicrosecondsPerSecond);
                    long maxAllowedNextUse;
                    try
                    {
                        maxAllowedNextUse = checked(data.ElapsedMicroseconds + maxRecharge);
                    }
                    catch (OverflowException)
                    {
                        throw new InvalidOperationException("Elapsed time plus tool recharge overflowed.");
                    }

                    if (nextUse > maxAllowedNextUse)
                    {
                        throw new InvalidOperationException(
                            $"Next burst cooldown for {(ToolId)i} ({nextUse}) exceeds elapsed time plus maximum recharge ({maxAllowedNextUse}).");
                    }
                }
            }
        }

        private static void ValidateVisualSnapshotMetadata(GameSaveData data, GameSimulation simulation, SaveValidationMode validationMode)
        {
            if (data.VisualCellRemaining == null || data.VisualCellRemaining.Length == 0)
            {
                return;
            }

            var currentChamber = (ChamberId)data.CurrentChamber;
            ulong expectedTotal = GemCatalog.GetChamber(currentChamber).TotalGems;
            if (data.VisualCellChamber >= 0)
            {
                if (!Enum.IsDefined(typeof(ChamberId), data.VisualCellChamber))
                {
                    throw new InvalidOperationException($"Invalid visual-cell chamber id {data.VisualCellChamber}.");
                }

                if ((ChamberId)data.VisualCellChamber != currentChamber)
                {
                    throw new InvalidOperationException("Visual-cell state belongs to a different chamber.");
                }

                if (data.VisualCellTotalVirtualGems != expectedTotal)
                {
                    throw new InvalidOperationException("Visual-cell state does not match the chamber gem population.");
                }
            }
            else if (currentChamber != ChamberId.Vault)
            {
                throw new InvalidOperationException("Legacy visual-cell state is only valid for the Vault chamber.");
            }

            ulong visualSum = 0UL;
            for (int i = 0; i < data.VisualCellRemaining.Length; i++)
            {
                long count = data.VisualCellRemaining[i];
                if (count < 0L)
                {
                    throw new InvalidOperationException("Visual-cell state cannot contain negative gem counts.");
                }

                try
                {
                    visualSum = checked(visualSum + (ulong)count);
                }
                catch (OverflowException)
                {
                    throw new InvalidOperationException("Visual-cell state gem sum overflowed.");
                }

                if (visualSum > expectedTotal)
                {
                    throw new InvalidOperationException("Visual-cell state exceeds the chamber gem population.");
                }
            }

            if (validationMode == SaveValidationMode.StrictProduction)
            {
                ulong authoritativeRemaining = simulation.Vault.Remaining(currentChamber);
                if (visualSum != authoritativeRemaining)
                {
                    throw new InvalidOperationException(
                        $"Visual-cell remaining total ({visualSum:N0}) does not match authoritative {currentChamber} ledger remaining ({authoritativeRemaining:N0}).");
                }
            }
        }

        private static void ValidateOptionalBurstArray(long[]? values, string name)
        {
            if (values == null || values.Length == 0 || values.Length == EconomyCatalog.ToolCount)
            {
                return;
            }

            throw new InvalidOperationException($"{name} must be empty for a legacy save or contain exactly {EconomyCatalog.ToolCount} entries.");
        }
    }
}
