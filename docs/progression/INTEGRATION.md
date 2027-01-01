# Progression and Content Integration

Lane branch: `feature/progression-content`  
Runtime ownership: `Assets/Scripts/Runtime/Progression`  
Composition root: `ProgressionBootstrapModule` (`BootstrapOrders.Simulation + 100`)  
Save section: `progression.lane`, version `1`

## Registered services

The bootstrap module auto-registers:

- `ProgressionContentCatalog`
- `ProgressionRuntimeService` as itself plus:
  - `IProgressionService`
  - `IObjectiveFeedService`
  - `IFacetBoardService`
  - `IRareGemCollectionService`
  - `IGeodeService`
  - `IHatchProgressionService`
- `AchievementBookService` as itself plus `IProgressionAchievementService` and `IAchievementService`
- `HeistStatisticsService` as itself plus `IHeistStatisticsService`
- `ProgressionSaveSection` as an `ISaveSectionSource`

`IWallet` is resolved optionally. Production composition should register the economy wallet before this module instantiates. Without a wallet the lane uses deterministic fallback carat/cash balances so isolated simulation tests remain functional; fallback cash is not a replacement for the economy lane.

## World-lane responsibilities

### Rare gems

Consume `IRareGemCollectionService.GetSpawnPlan()` during chamber generation. Each `RareGemSpawnDirective` is normalized and deterministic:

- `Chamber` and `LayerIndex` select the host stratum.
- `Depth01`, `AngleTurns`, and `Radius01` are normalized cylindrical placement parameters.
- `DeterministicSeed` is stable per rare gem for any local placement jitter or visual variation.

World generation owns conversion to exact chunk coordinates/rendering. When the authoritative pickup is collected, call `TryCollectRareGem(rareGemId, playerIndex, sourceCoordinate)`. The progression service emits `RareGemCollectedEvent` and `RareGemCaseChangedEvent`, updates objectives/achievements, and rebuilds passive modifiers.

### Geodes

Consume `IGeodeService.GetSpawnDirectives()` during Strongroom/Hoard generation. The current adaptation creates 120 deterministic Strongroom and 80 deterministic Hoard natural geodes. Those counts are original first-pass tuning; exact reference spawn rates/counts are unresolved by research.

Placement is normalized the same way as rare gems. The world lane must:

1. expose hidden geodes through `TryExposeGeode(geodeId, playerIndex, coordinate)` when excavation reveals them;
2. apply seam strikes through `TryStrikeGeode(geodeId, playerIndex, coordinate)`;
3. optionally use `CreateInteractionTarget(geodeId)` for the physical click interaction;
4. request post-clear refill batches through `GenerateRefillGeodes(chamber, count, seed)` when implementing refill contracts.

A geode is hidden -> exposed -> seam-struck -> cracked. Base strike energy is deterministic; `geode.crack_speed_percent` reduces the number of strikes. Rewards are granted centrally exactly once: carats through the wallet/fallback, cash through `IWallet` or fallback, and any temporary geode effect through the progression modifier set.

## Player/UI-lane responsibilities

- Objective feed: query `IObjectiveFeedService.GetFeedEntries()` or `GetActiveFeedEntries()`. Subscribe to `ObjectiveProgressedEvent` and `ObjectiveStatusChangedEvent` for animated feed updates. `SetObjectivePinned` is functional and affects activation priority.
- Hatch interaction: use `IHatchProgressionService.GetHatchInteractionTarget(chamber)` as the real interaction target. Do not duplicate hatch-open rules in presentation code.
- FACETS board: query `IFacetBoardService.Stones`, `EvaluateCut`, and `TryCutFacet`. Publish `FacetBoardOpenedEvent` when the player actually opens the board UI; the objective feed listens for that event.
- FACETS locking: later board tabs unlock after descent. Individual stones can also require canonical tool/machine unlock keys. `FacetCutEvaluation` explicitly distinguishes board locked, system locked, prerequisite missing, insufficient carats, already cut, and unknown facet.
- Golden/critical grabs and ranged snatches are player-tool mechanics. When implemented, publish `CriticalGrabPerformedEvent` and `RemoteSnatchPerformedEvent`; objectives, achievements, and statistics already consume them.

## Machine/economy-lane responsibilities

Machines should publish the foundation events exactly as they occur:

- `MachineStateChangedEvent` for repaired/idle/active/offline transitions and upgrade levels.
- `MachineProcessedGemsEvent` whenever a machine processes a batch.
- `FloorChuteRowOpenedEvent` when a complete floor-chute row opens.

`FloorChuteRowOpenedEvent` is the authoritative row hook. The lane has a fallback inference for Hoard machine indices `0..31` grouped as four chutes per row, but that exists only to keep isolated validation moving and should not be treated as the machine layout contract.

Purchases currently arrive as `PurchaseCompletedEvent` with only `OfferId`. Progression uses `ProgressionPurchaseClassifier` as a tolerant adapter. Canonical progression keys are:

- tools: `tool.bucket`, `tool.suitcase`, `tool.gemvac`, `tool.backpackvac`, `tool.cargonet`, `tool.netlauncher`, `tool.tubelance`, `tool.laserpointer`
- machines: `machine.intakebell`, `machine.floorchute`, `machine.tubeport`, `machine.drone`, `machine.phantom`
- repairs: `repair.floorfence`, `repair.cargolift`
- swarm: `upgrade.swarm.1` through `upgrade.swarm.4`
- bag capacity: `bag.capacity`

Recommended central-contract improvement: add shop-offer kind and target metadata to `PurchaseCompletedEvent` so this classifier becomes a compatibility path rather than the primary integration mechanism.

## Progression modifiers

Gameplay lanes consume progression effects through `IFacetBoardService.GetModifier`, `TryGetModifier`, or `GetAllModifiers`. `FacetModifiersChangedEvent` publishes sorted parallel key/value arrays whenever cut, rare-gem, or temporary geode effects change.

Semantics:

- percent keys use fractions (`0.25` means +25%);
- additive chained cuts contribute deltas, so consumers can apply the aggregate directly to base stats;
- `Highest`/`Lowest` keys aggregate absolute chain targets rather than deltas;
- modifiers are rebuilt deterministically after content changes, avoiding per-frame allocation in gameplay hot paths.

The effect registry is `ProgressionEffectCatalog`; all catalog content is validated at bootstrap. Unregistered keys throw rather than silently doing nothing.

## Chamber completion, hatches, and statistics

Chamber completion is fenced-ledger based, never excavation/render-count based. The progression service inspects completed `GemsFencedEvent` sale lines by gem chamber. A sale can complete multiple chambers; every completion emits its own `ChamberProgressionCompletedEvent` and, when applicable, `HatchOpenedEvent`.

`TryDescend` is one-way and stateful: source hatch open, unused, and current chamber must match. Successful descent emits `HatchDescentPerformedEvent` and `ChamberUnlockedEvent`, then unlocks the destination FACETS board.

`HeistStatisticsService` records scaled-time timers, per-player contribution, gross sale totals, geode/rare/carats/critical/snatch counts, and leaderboard-ready `LeaderboardRunSnapshot` values with deterministic SHA-256 receipts. Call `ConfigureRunMetadata(seed, gameVersion)` with the canonical run seed/version if the central runtime has a more explicit seed source than the mutable RNG state available at service initialization.

## Determinism and save behavior

- Rare/geode placement derives from the root RNG state captured when the progression service is constructed during bootstrap. Central integration must instantiate progression before consuming root randomness if byte-for-byte placement consistency matters.
- Temporary geode effects use scaled simulation seconds and expire in `Tick`; no wall-clock time is used.
- `ProgressionSaveSection` composes detailed progression, achievement, and statistics state. It is the authoritative save path.
- `IProgressionService.RestoreState(ProgressionSnapshot)` remains best-effort because the foundation contract snapshot omits carat progress, seam progress, machine states, temporary effects, and several counters. Use the detailed save section for real saves.

## Foundation mismatches to resolve centrally

1. `VaultComplexDefinition` still exposes `facetBoardCount = 2` and `facetStonesPerBoard = 10`. Deep research and this lane implement three pages split 10/6/4 across 20 stones and 416 total cuts. Do not consume those two foundation fields as authoritative until corrected.
2. `CurrencyTransactionReason` has no passive-carat-accrual reason. Passive carat deposits currently use `Restore`; geode and rare rewards use their specific existing reasons.
3. `PurchaseCompletedEvent` lacks canonical target metadata; see the purchase-key section above.
