# Foundation Contracts

This document is the machine-readable-in-spirit integration contract for lanes consuming `feature/core-foundation`. It supplements `docs/ARCHITECTURE.md`; ownership boundaries there still apply.

## Composition and lifecycle

- `GameBootstrapper` is the only Unity scene adapter. New lanes should not edit it.
- Add a parameterless class implementing `IGameBootstrapModule`, mark it `[GameBootstrapModule]`, and register services in `ConfigureServices`.
- Module order comes from `IGameBootstrapModule.Order`; use `BootstrapOrders.FoundationData`, `Simulation`, or `Presentation` as anchor points. Ties sort by full type name for deterministic startup.
- `FoundationDataModule` demonstrates the pattern and registers `GameCatalogSet`, `GemCatalog`, `ToolCatalog`, and `VaultComplexDefinition`.
- Lifecycle order is deterministic registration order: initialize once, start once, fixed steps then variable ticks, shutdown in reverse order.
- `GameRuntime.Tick(double)` is explicit. The MonoBehaviour adapter can call it from `Update`, while tests/fast-forward may disable auto-tick and drive it manually.

## Events

- `IEventBus` is synchronous, type-safe, and exact-type based. A `DerivedEvent` publication does not invoke handlers subscribed to `BaseEvent`.
- Handlers run in subscription order. Subscription and unsubscription are safe during publication because publication uses a copy-on-write snapshot.
- Handler exceptions propagate to the publisher. Presentation subscribers must not mutate authoritative simulation state.
- Core tick notifications are `FixedSimulationStepEvent` and `GameTickedEvent`; lifecycle notifications are `RuntimeInitializedEvent`, `RuntimeStartedEvent`, and `RuntimeShutdownEvent`.

## Deterministic time and randomness

- `IGameClock` advances only through explicit `Advance` calls. It tracks tick index, scaled/unscaled time, fixed-step index, time scale, fixed delta, and fixed accumulator in a serializable state.
- `XorShift64Random` is xorshift64* with a non-zero 64-bit state. It provides unbiased bounded integers, floating-point values, byte streams, state capture/restore, and stable stream derivation through `DeterministicRandomUtility.DeriveSeed`.
- Do not use `UnityEngine.Random`, wall-clock time, or unseeded GUID generation inside simulation rules.

## Save model

- Save files are `SaveEnvelope` JSON documents with format version, metadata, and independent versioned sections.
- Each authoritative system implements `ISaveSectionSource` using a stable dotted key such as `world.ledger` or `economy.wallet`.
- Payloads should be concrete `[Serializable]` DTOs with public fields because the default serializer is Unity `JsonUtility`; polymorphic graphs and dictionaries are not supported.
- Sections carry SHA-256 checksums. `JsonSaveGameService` validates all sections and resolves migrations before applying restores in deterministic key order.
- Register `ISaveMigration` implementations when a section version changes.
- `ISaveSlotStore` abstracts persistence. `FileSaveSlotStore` writes one file per constrained slot id; `InMemorySaveSlotStore` supports tests.
- The built-in `core.runtime` section saves clock and root RNG state.

## Catalogs

`GameCatalogSet.CreateDefault()` is the initial data baseline, not final balance. Later tuning should prefer data assets or generated tables over editing consumers.

- 15 gems in exact chamber order:
  - Vault: sapphire, emerald, amethyst, ruby, diamond.
  - Strongroom: topaz, aquamarine, garnet, tanzanite, alexandrite.
  - Hoard: peridot, spinel, fire opal, black diamond, red diamond.
- Gem definitions expose base fence value in cents, hardness tier, layer, lode weight, color guidance, and shape hint. Verified anchors include sapphire `$10`, emerald `$19`, amethyst `$33`, diamond `$90`, alexandrite `$1,260`, and red diamond `$27,720` first-pass inferred base-scale values.
- Nine tools in exact escalation order. Verified price anchors are bucket `$4,200`, suitcase `$19,000`, gem vac `$190K`, backpack vac `$1M`, cargo net `$7M`, net launcher `$160M`, tube lance `$680M`, laser pointer `$1.9B`.
- Tool definitions expose interaction verb, collection model, power, sustained/peak rates, burst guidance, radius/range, and hand-trick support.
- Chambers total exactly 1M/10M/100M gems. Default layer shares are 30/25/20/15/10 percent per chamber and sum exactly.
- Vault structure constants include 44 bag upgrades, 9 rare gems, 3 FACETS boards with 20 stones split 10/6/4 and 416 total cuts, 38 achievements, 16 intake bells, 64 floor chutes, 6 drones, 6 phantoms, 4 floor fences, 4 max players, and initial bag capacity 30.

## Simulation-facing lane contracts

All exact gem quantities are `long` counts in `GemStack`; never infer completion from rendered objects.

### World / gem ledger

`IGemLedger` owns exact original/remaining counts and accepts `GemExcavationRequest` objects with integer `GemChunkCoordinate`, mode, source, player, tool, radius, maximum count, and optional preferred gem. It returns `GemExcavationResult` containing exact extracted composition, chamber remaining count, empty/layer transition flags, and satisfaction status. Snapshot DTOs preserve per-chamber and per-chunk exact counts.

### Inventory / bags

`IInventoryService` owns one `IInventoryBag` per player. Bags expose exact capacity, contents, partial transfer results, capacity changes, emptying, and snapshots. The shared-wallet/individual-bag co-op invariant is explicit.

### Economy

`IWallet` uses fixed-point minor units: cents for dollars and milli-carats for carats. `IEconomyService` quotes/fences exact gem compositions, exposes shop offers by stable id, and executes purchases. Sale lines carry deterministic integer unit and subtotal cents.

### Progression / achievements

`IProgressionService` is a query/snapshot surface for chamber state, objectives, FACETS stones, rare gems, and geodes. `IAchievementService` exposes progress and unlock snapshots. Mutation rules belong to the progression lane and should consume authoritative simulation events.

### Machines

`IMachineAutomationService` addresses machines by typed `MachineInstanceId` (kind, chamber, index), executes small commands, and snapshots operational state/throughput/payload. Machine gem processing is aggregate-count based, never per-gem objects.

### Player interaction

Player code targets `IInteractionTarget` through prompts, availability, and `Interact` results. `IPlayerToolbelt` owns unlocked/active tool state per player. Input/presentation code must not implement economy or progression rules.

### Presentation events

`AudioCueRequestedEvent`, `VisualEffectRequestedEvent`, `GemCollectionStreamRequestedEvent`, `CameraImpulseRequestedEvent`, and `FloatingTextRequestedEvent` are one-way presentation requests. Audio/VFX/UI subscribe through the event bus and do not mutate simulation state.

### Fast-forward / QA

`IFastForwardSimulation.Run` accepts seed, duration, fixed delta, maximum steps, stop conditions, and time-scheduled generic commands. Results include elapsed simulation time, fixed steps, aggregate totals, furthest chamber, and a deterministic digest. Implementations must not use rendering, wall-clock time, or player input.

## Required invariants for downstream lanes

1. Exact logical gem counts remain integer and auditable even when visual density is statistical.
2. Every simulation state change is reconstructable from snapshots and deterministic replay/fast-forward.
3. Presentation may subscribe to events but must never become source of truth.
4. Numeric tuning belongs in catalog/data definitions or documented constants, not scattered system code.
5. Co-op extensions must preserve one shared wallet and individual bags for up to four players.
6. Reference facts guide mechanics; expressive assets/text/art/audio remain original.
