#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Services;
using StealEveryGem.Data;

namespace StealEveryGem.Testing.Invariants
{
    /// <summary>
    /// Ruthless checkpoint oracle for authoritative simulation state. It validates exact counts, capacity, currency,
    /// progression, machine state, catalog consistency, duplicate stable ids, and per-chunk ledger reconciliation.
    /// The validator allocates only when invoked; it is intended for checkpoints, tests, and failure triage rather
    /// than per-frame presentation work.
    /// </summary>
    public sealed class SimulationInvariantValidator
    {
        private readonly IServiceResolver _services;

        public SimulationInvariantValidator(IServiceResolver services)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
        }

        public InvariantValidationReport Validate()
        {
            var violations = new List<InvariantViolation>(16);
            Validate(violations);
            return new InvariantValidationReport
            {
                Passed = violations.Count == 0,
                Violations = violations.ToArray(),
                FirstViolation = violations.Count == 0 ? string.Empty : violations[0].ToString()
            };
        }

        public int Validate(List<InvariantViolation> violations)
        {
            if (violations == null)
            {
                throw new ArgumentNullException(nameof(violations));
            }

            int initialCount = violations.Count;
            ValidateCatalogs(violations);
            ValidateLedger(violations);
            ValidateInventory(violations);
            ValidateEconomy(violations);
            ValidateProgression(violations);
            ValidateAchievements(violations);
            ValidateMachines(violations);
            return violations.Count - initialCount;
        }

        private void ValidateCatalogs(List<InvariantViolation> violations)
        {
            GameCatalogSet catalogs;
            if (!_services.TryResolve(out catalogs) || catalogs == null)
            {
                return;
            }

            var errors = new List<string>();
            catalogs.Validate(errors);
            for (int i = 0; i < errors.Count; i++)
            {
                Add(violations, "catalog.invalid", "data", "catalogs", errors[i]);
            }
        }

        private void ValidateLedger(List<InvariantViolation> violations)
        {
            IReadOnlyList<IGemLedger> ledgers = _services.ResolveAll<IGemLedger>();
            GameCatalogSet catalogs;
            bool hasCatalogs = _services.TryResolve(out catalogs) && catalogs != null;
            for (int ledgerIndex = 0; ledgerIndex < ledgers.Count; ledgerIndex++)
            {
                GemLedgerSnapshot snapshot = ledgers[ledgerIndex].CaptureState();
                if (snapshot == null)
                {
                    Add(violations, "ledger.snapshot-null", "world", ledgerIndex.ToString(), "Ledger returned a null snapshot.");
                    continue;
                }

                ChamberLedgerSnapshot[] chambers = snapshot.Chambers ?? Array.Empty<ChamberLedgerSnapshot>();
                var seenChambers = new HashSet<ChamberId>();
                for (int chamberIndex = 0; chamberIndex < chambers.Length; chamberIndex++)
                {
                    ChamberLedgerSnapshot chamber = chambers[chamberIndex];
                    if (chamber == null)
                    {
                        Add(violations, "ledger.chamber-null", "world", "index-" + chamberIndex, "Ledger contains a null chamber snapshot.");
                        continue;
                    }

                    string objectId = chamber.Chamber.ToString();
                    if (!IsDefined(chamber.Chamber) || chamber.Chamber == ChamberId.None)
                    {
                        Add(violations, "ledger.invalid-chamber", "world", objectId, "Chamber id is not valid.");
                    }

                    if (!seenChambers.Add(chamber.Chamber))
                    {
                        Add(violations, "ledger.duplicate-chamber", "world", objectId, "Duplicate chamber snapshot.");
                    }

                    if (chamber.OriginalCount < 0 || chamber.RemainingCount < 0)
                    {
                        Add(violations, "ledger.negative-count", "world", objectId, "Original and remaining counts must be non-negative.");
                    }

                    if (chamber.RemainingCount > chamber.OriginalCount)
                    {
                        Add(violations, "ledger.remaining-exceeds-original", "world", objectId, "Remaining count exceeds original count.");
                    }

                    long gemSum = ValidateGemStacks(violations, chamber.RemainingByGem, "world", objectId + ".gems");
                    if (gemSum != chamber.RemainingCount)
                    {
                        Add(violations, "ledger.gem-sum-mismatch", "world", objectId,
                            "Per-gem remaining sum " + gemSum + " does not equal chamber remaining " + chamber.RemainingCount + ".");
                    }

                    if (hasCatalogs)
                    {
                        ChamberDefinition definition;
                        if (catalogs!.VaultComplex.TryGetChamber(chamber.Chamber, out definition) && definition.TotalGemCount != chamber.OriginalCount)
                        {
                            Add(violations, "ledger.original-count-mismatch", "world", objectId,
                                "Ledger original count " + chamber.OriginalCount + " does not match catalog total " + definition.TotalGemCount + ".");
                        }
                    }

                    ValidateLedgerChunks(violations, chamber, objectId);
                }
            }
        }

        private void ValidateLedgerChunks(List<InvariantViolation> violations, ChamberLedgerSnapshot chamber, string objectId)
        {
            GemChunkLedgerState[] chunks = chamber.Chunks ?? Array.Empty<GemChunkLedgerState>();
            long chunkSum = 0L;
            var coordinates = new HashSet<GemChunkCoordinate>();
            for (int i = 0; i < chunks.Length; i++)
            {
                GemChunkLedgerState chunk = chunks[i];
                if (chunk == null)
                {
                    Add(violations, "ledger.chunk-null", "world", objectId, "Ledger contains a null chunk snapshot.");
                    continue;
                }

                string chunkId = objectId + ".chunk-" + i;
                if (chunk.Coordinate.Chamber != chamber.Chamber)
                {
                    Add(violations, "ledger.chunk-wrong-chamber", "world", chunkId, "Chunk coordinate chamber does not match its parent chamber.");
                }

                if (!coordinates.Add(chunk.Coordinate))
                {
                    Add(violations, "ledger.duplicate-chunk", "world", chunkId, "Duplicate chunk coordinate.");
                }

                if (chunk.OriginalCount < 0 || chunk.RemainingCount < 0 || chunk.RemainingCount > chunk.OriginalCount)
                {
                    Add(violations, "ledger.chunk-count-invalid", "world", chunkId, "Chunk counts must be non-negative and remaining must not exceed original.");
                }

                long stackSum = ValidateGemStacks(violations, chunk.RemainingByGem, "world", chunkId + ".gems");
                if (stackSum != chunk.RemainingCount)
                {
                    Add(violations, "ledger.chunk-sum-mismatch", "world", chunkId,
                        "Chunk per-gem sum " + stackSum + " does not equal chunk remaining " + chunk.RemainingCount + ".");
                }

                chunkSum = checked(chunkSum + chunk.RemainingCount);
            }

            if (chunks.Length > 0 && chunkSum != chamber.RemainingCount)
            {
                Add(violations, "ledger.chunk-total-mismatch", "world", objectId,
                    "Chunk remaining sum " + chunkSum + " does not equal chamber remaining " + chamber.RemainingCount + ".");
            }
        }

        private void ValidateInventory(List<InvariantViolation> violations)
        {
            IReadOnlyList<IInventoryService> inventories = _services.ResolveAll<IInventoryService>();
            for (int serviceIndex = 0; serviceIndex < inventories.Count; serviceIndex++)
            {
                InventoryServiceSnapshot snapshot = inventories[serviceIndex].CaptureState();
                InventoryBagSnapshot[] bags = snapshot == null ? Array.Empty<InventoryBagSnapshot>() : snapshot.Bags ?? Array.Empty<InventoryBagSnapshot>();
                var players = new HashSet<int>();
                for (int i = 0; i < bags.Length; i++)
                {
                    InventoryBagSnapshot bag = bags[i];
                    if (bag == null)
                    {
                        Add(violations, "inventory.bag-null", "inventory", "index-" + i, "Inventory contains a null bag snapshot.");
                        continue;
                    }

                    string objectId = "player-" + bag.PlayerIndex;
                    if (bag.PlayerIndex < 0 || bag.PlayerIndex >= GameplayConstraints.MaxPlayers)
                    {
                        Add(violations, "inventory.invalid-player", "inventory", objectId, "Bag player index is outside the supported range.");
                    }

                    if (!players.Add(bag.PlayerIndex))
                    {
                        Add(violations, "inventory.duplicate-bag", "inventory", objectId, "Player has duplicate bags.");
                    }

                    if (bag.Capacity < 0)
                    {
                        Add(violations, "inventory.negative-capacity", "inventory", objectId, "Bag capacity cannot be negative.");
                    }

                    long used = ValidateGemStacks(violations, bag.Contents, "inventory", objectId);
                    if (used > bag.Capacity)
                    {
                        Add(violations, "inventory.over-capacity", "inventory", objectId,
                            "Bag content count " + used + " exceeds capacity " + bag.Capacity + ".");
                    }
                }
            }
        }

        private void ValidateEconomy(List<InvariantViolation> violations)
        {
            IReadOnlyList<IWallet> wallets = _services.ResolveAll<IWallet>();
            for (int i = 0; i < wallets.Count; i++)
            {
                WalletSnapshot snapshot = wallets[i].CaptureState();
                ValidateWalletSnapshot(violations, snapshot, "wallet-" + i);
            }

            IReadOnlyList<IEconomyService> economies = _services.ResolveAll<IEconomyService>();
            for (int economyIndex = 0; economyIndex < economies.Count; economyIndex++)
            {
                EconomySnapshot snapshot = economies[economyIndex].CaptureState();
                if (snapshot == null)
                {
                    Add(violations, "economy.snapshot-null", "economy", "economy-" + economyIndex, "Economy returned a null snapshot.");
                    continue;
                }

                ValidateWalletSnapshot(violations, snapshot.Wallet, "economy-" + economyIndex);
                string[] offers = snapshot.PurchasedOfferIds ?? Array.Empty<string>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < offers.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(offers[i]))
                    {
                        Add(violations, "economy.empty-offer-id", "economy", "economy-" + economyIndex, "Purchased offer id is empty.");
                    }
                    else if (!seen.Add(offers[i]))
                    {
                        Add(violations, "economy.duplicate-purchase", "economy", offers[i], "Purchased offer id is duplicated.");
                    }
                }
            }
        }

        private void ValidateWalletSnapshot(List<InvariantViolation> violations, WalletSnapshot? wallet, string objectId)
        {
            if (wallet == null)
            {
                Add(violations, "economy.wallet-null", "economy", objectId, "Wallet snapshot is missing.");
                return;
            }

            if (wallet.DollarCents < 0 || wallet.CaratMilliUnits < 0)
            {
                Add(violations, "economy.negative-balance", "economy", objectId, "Wallet balances cannot be negative.");
            }
        }

        private void ValidateProgression(List<InvariantViolation> violations)
        {
            IReadOnlyList<IProgressionService> progressionServices = _services.ResolveAll<IProgressionService>();
            for (int serviceIndex = 0; serviceIndex < progressionServices.Count; serviceIndex++)
            {
                ProgressionSnapshot snapshot = progressionServices[serviceIndex].CaptureState();
                if (snapshot == null)
                {
                    Add(violations, "progression.snapshot-null", "progression", "service-" + serviceIndex, "Progression returned a null snapshot.");
                    continue;
                }

                if (!IsDefined(snapshot.CurrentChamber))
                {
                    Add(violations, "progression.invalid-current-chamber", "progression", snapshot.CurrentChamber.ToString(), "Current chamber is not a defined value.");
                }

                if (snapshot.GeodesCracked < 0)
                {
                    Add(violations, "progression.negative-geodes", "progression", "geodes", "Geode count cannot be negative.");
                }

                ValidateProgressionChambers(violations, snapshot);
                ValidateObjectives(violations, snapshot);
                ValidateFacetStones(violations, snapshot);
                ValidateRareGems(violations, snapshot);
            }
        }

        private void ValidateProgressionChambers(List<InvariantViolation> violations, ProgressionSnapshot snapshot)
        {
            ChamberProgressSnapshot[] chambers = snapshot.Chambers ?? Array.Empty<ChamberProgressSnapshot>();
            var seen = new HashSet<ChamberId>();
            for (int i = 0; i < chambers.Length; i++)
            {
                ChamberProgressSnapshot chamber = chambers[i];
                if (chamber == null)
                {
                    Add(violations, "progression.chamber-null", "progression", "index-" + i, "Progression contains a null chamber.");
                    continue;
                }

                string objectId = chamber.Chamber.ToString();
                if (!IsDefined(chamber.Chamber) || chamber.Chamber == ChamberId.None || !IsDefined(chamber.State))
                {
                    Add(violations, "progression.invalid-chamber-state", "progression", objectId, "Chamber id/state is invalid.");
                }

                if (!seen.Add(chamber.Chamber))
                {
                    Add(violations, "progression.duplicate-chamber", "progression", objectId, "Duplicate chamber progression entry.");
                }

                if (chamber.HighestExposedLayer < -1 || chamber.HighestExposedLayer >= 5)
                {
                    Add(violations, "progression.invalid-layer", "progression", objectId, "Highest exposed layer must be -1 or a valid five-layer index.");
                }

                if (chamber.GemsFencedFromChamber < 0)
                {
                    Add(violations, "progression.negative-fenced", "progression", objectId, "Fenced count cannot be negative.");
                }
            }
        }

        private void ValidateObjectives(List<InvariantViolation> violations, ProgressionSnapshot snapshot)
        {
            ObjectiveSnapshot[] objectives = snapshot.Objectives ?? Array.Empty<ObjectiveSnapshot>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < objectives.Length; i++)
            {
                ObjectiveSnapshot objective = objectives[i];
                if (objective == null || string.IsNullOrWhiteSpace(objective.ObjectiveId))
                {
                    Add(violations, "progression.invalid-objective-id", "progression", "index-" + i, "Objective id is missing.");
                    continue;
                }

                if (!seen.Add(objective.ObjectiveId))
                {
                    Add(violations, "progression.duplicate-objective", "progression", objective.ObjectiveId, "Duplicate objective id.");
                }

                if (!IsDefined(objective.Status) || objective.Progress < 0 || objective.TargetProgress < 0)
                {
                    Add(violations, "progression.invalid-objective-values", "progression", objective.ObjectiveId, "Objective status/progress values are invalid.");
                }
            }
        }

        private void ValidateFacetStones(List<InvariantViolation> violations, ProgressionSnapshot snapshot)
        {
            FacetStoneSnapshot[] stones = snapshot.FacetStones ?? Array.Empty<FacetStoneSnapshot>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int totalRequiredCuts = 0;
            for (int i = 0; i < stones.Length; i++)
            {
                FacetStoneSnapshot stone = stones[i];
                if (stone == null || string.IsNullOrWhiteSpace(stone.StoneId))
                {
                    Add(violations, "progression.invalid-facet-stone-id", "progression", "index-" + i, "Facet stone id is missing.");
                    continue;
                }

                if (!seen.Add(stone.StoneId))
                {
                    Add(violations, "progression.duplicate-facet-stone", "progression", stone.StoneId, "Duplicate FACETS stone id.");
                }

                if (stone.BoardIndex < 0 || stone.CompletedCuts < 0 || stone.RequiredCuts < 0 || stone.InvestedCaratMilliUnits < 0)
                {
                    Add(violations, "progression.negative-facet-values", "progression", stone.StoneId, "FACETS board/cut/carats values cannot be negative.");
                }

                if (stone.CompletedCuts > stone.RequiredCuts)
                {
                    Add(violations, "progression.facet-over-complete", "progression", stone.StoneId, "Completed cuts exceed required cuts.");
                }

                if (stone.IsComplete && stone.CompletedCuts != stone.RequiredCuts)
                {
                    Add(violations, "progression.facet-completion-mismatch", "progression", stone.StoneId, "Complete stone does not have all required cuts.");
                }

                totalRequiredCuts = checked(totalRequiredCuts + stone.RequiredCuts);
            }

            // Deep evidence correction: FACETS has 20 stones across three boards and 416 total cuts.
            if (stones.Length > 0 && stones.Length != 20)
            {
                Add(violations, "progression.facet-stone-count", "progression", "facets",
                    "FACETS should expose 20 stones across three boards; found " + stones.Length + ".");
            }

            if (totalRequiredCuts > 0 && totalRequiredCuts != 416)
            {
                Add(violations, "progression.facet-cut-total", "progression", "facets",
                    "FACETS total required cuts should be 416; found " + totalRequiredCuts + ".");
            }
        }

        private void ValidateRareGems(List<InvariantViolation> violations, ProgressionSnapshot snapshot)
        {
            RareGemSnapshot[] rares = snapshot.RareGems ?? Array.Empty<RareGemSnapshot>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var slots = new HashSet<int>();
            for (int i = 0; i < rares.Length; i++)
            {
                RareGemSnapshot rare = rares[i];
                if (rare == null || string.IsNullOrWhiteSpace(rare.RareGemId))
                {
                    Add(violations, "progression.invalid-rare-id", "progression", "index-" + i, "Rare gem id is missing.");
                    continue;
                }

                if (!ids.Add(rare.RareGemId))
                {
                    Add(violations, "progression.duplicate-rare", "progression", rare.RareGemId, "Duplicate rare gem id.");
                }

                if (rare.Collected)
                {
                    if (rare.DisplayCaseIndex < 0)
                    {
                        Add(violations, "progression.rare-missing-case-slot", "progression", rare.RareGemId, "Collected rare gem has no display case slot.");
                    }
                    else if (!slots.Add(rare.DisplayCaseIndex))
                    {
                        Add(violations, "progression.duplicate-rare-case-slot", "progression", rare.RareGemId, "Two collected rares share a display case slot.");
                    }
                }
            }
        }

        private void ValidateAchievements(List<InvariantViolation> violations)
        {
            IReadOnlyList<IAchievementService> services = _services.ResolveAll<IAchievementService>();
            for (int serviceIndex = 0; serviceIndex < services.Count; serviceIndex++)
            {
                AchievementBookSnapshot snapshot = services[serviceIndex].CaptureState();
                AchievementSnapshot[] achievements = snapshot == null ? Array.Empty<AchievementSnapshot>() : snapshot.Achievements ?? Array.Empty<AchievementSnapshot>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < achievements.Length; i++)
                {
                    AchievementSnapshot achievement = achievements[i];
                    if (achievement == null || string.IsNullOrWhiteSpace(achievement.AchievementId))
                    {
                        Add(violations, "achievement.invalid-id", "progression", "index-" + i, "Achievement id is missing.");
                        continue;
                    }

                    if (!seen.Add(achievement.AchievementId))
                    {
                        Add(violations, "achievement.duplicate-id", "progression", achievement.AchievementId, "Duplicate achievement id.");
                    }

                    if (achievement.Progress < 0 || achievement.TargetProgress < 0)
                    {
                        Add(violations, "achievement.negative-progress", "progression", achievement.AchievementId, "Achievement progress cannot be negative.");
                    }

                    if (achievement.IsUnlocked)
                    {
                        if (achievement.UnlockedAtTick < 0)
                        {
                            Add(violations, "achievement.invalid-unlock-tick", "progression", achievement.AchievementId, "Unlocked achievement has no valid unlock tick.");
                        }

                        if (achievement.TargetProgress > 0 && achievement.Progress < achievement.TargetProgress)
                        {
                            Add(violations, "achievement.unlock-progress-mismatch", "progression", achievement.AchievementId, "Unlocked achievement does not meet target progress.");
                        }
                    }
                }
            }
        }

        private void ValidateMachines(List<InvariantViolation> violations)
        {
            IReadOnlyList<IMachineAutomationService> services = _services.ResolveAll<IMachineAutomationService>();
            for (int serviceIndex = 0; serviceIndex < services.Count; serviceIndex++)
            {
                MachineAutomationSnapshot snapshot = services[serviceIndex].CaptureState();
                MachineStateSnapshot[] machines = snapshot == null ? Array.Empty<MachineStateSnapshot>() : snapshot.Machines ?? Array.Empty<MachineStateSnapshot>();
                var ids = new HashSet<MachineInstanceId>();
                for (int i = 0; i < machines.Length; i++)
                {
                    MachineStateSnapshot machine = machines[i];
                    if (machine == null)
                    {
                        Add(violations, "machine.null-state", "machines", "index-" + i, "Machine snapshot is null.");
                        continue;
                    }

                    string objectId = machine.Id.ToString();
                    if (!IsDefined(machine.Id.Kind) || !IsDefined(machine.Id.Chamber) || !IsDefined(machine.OperationalState))
                    {
                        Add(violations, "machine.invalid-enum", "machines", objectId, "Machine kind/chamber/state enum is invalid.");
                    }

                    if (machine.Id.Index < 0 || machine.UpgradeLevel < 0 || machine.QueuedGemCount < 0)
                    {
                        Add(violations, "machine.negative-values", "machines", objectId, "Machine index/upgrade/queued counts cannot be negative.");
                    }

                    if (!ids.Add(machine.Id))
                    {
                        Add(violations, "machine.duplicate-id", "machines", objectId, "Duplicate machine instance id.");
                    }

                    if (machine.AssignedPlayerIndex < -1 || machine.AssignedPlayerIndex >= GameplayConstraints.MaxPlayers)
                    {
                        Add(violations, "machine.invalid-assigned-player", "machines", objectId, "Assigned player index must be -1 or in the supported range.");
                    }

                    if (float.IsNaN(machine.NominalGemsPerSecond) || float.IsInfinity(machine.NominalGemsPerSecond) || machine.NominalGemsPerSecond < 0.0f)
                    {
                        Add(violations, "machine.invalid-rate", "machines", objectId, "Machine throughput must be finite and non-negative.");
                    }
                }
            }
        }

        private static long ValidateGemStacks(List<InvariantViolation> violations, GemStack[]? stacks, string system, string objectId)
        {
            long sum = 0L;
            var gems = new HashSet<GemId>();
            GemStack[] safeStacks = stacks ?? Array.Empty<GemStack>();
            for (int i = 0; i < safeStacks.Length; i++)
            {
                GemStack stack = safeStacks[i];
                if (!stack.IsValid)
                {
                    Add(violations, system + ".invalid-gem-stack", system, objectId, "Gem stack has GemId.None or a negative count at index " + i + ".");
                    continue;
                }

                if (!gems.Add(stack.Gem))
                {
                    Add(violations, system + ".duplicate-gem", system, objectId, "Duplicate gem id " + stack.Gem + " in stack list.");
                }

                sum = checked(sum + stack.Count);
            }

            return sum;
        }

        private static bool IsDefined<TEnum>(TEnum value) where TEnum : struct
        {
            return Enum.IsDefined(typeof(TEnum), value);
        }

        private static void Add(List<InvariantViolation> violations, string code, string system, string objectId, string message)
        {
            violations.Add(new InvariantViolation(code, system, objectId, message));
        }
    }
}
