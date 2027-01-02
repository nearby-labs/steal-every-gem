# World ledger integration notes

Branch: `feature/world-ledger`

## Composition

- `WorldLedgerModule` is reflection-discovered through `[GameBootstrapModule]` at `BootstrapOrders.Simulation`; no bootstrapper edit is required. Keep `GameBootstrapper.autoDiscoverModules` enabled.
- The module registers `GemWorldLedger`, `IWorldLedger`, foundation `IGemLedger`, and `ISaveSectionSource` for save section `world.ledger` version 1.
- The generation seed is derived from the root deterministic seed during module configuration without consuming the root random stream. A run with the same `GameRuntimeOptions.RandomSeed` produces the same layout, counts, and deterministic digest.

## Coordinates and units

- `GemChunkCoordinate.Y` is the logical layer index, not a world-space voxel height. Layers are numbered `0..4`; `0` is uppermost.
- `GemChunkCoordinate.X/Z` are integer logical columns. Columns are active only inside each chamber's elliptical footprint.
- `GemExcavationRequest.Radius` is a logical horizontal chunk radius, not metres. Tool/economy data should convert physical range through `IWorldLedger.ConvertMetersToChunkRadius` before constructing requests.
- Use `GetChunkCoordinateAtLocalPosition` for exact hit-to-column mapping. `TryGetColumnLocalCenter` is the inverse mapping for rendering/interaction targeting.
- Spatial profiles are currently vertical-slice gameplay mappings, not final authored chamber meshes: Vault 32x28 columns at 19x16 m, Strongroom 40x34 at 27x22 m, Hoard 48x40 at 38x30 m.

## Extraction semantics

- `ExcavationMode.Surface` is the physically conservative gameplay mode: each affected column is removed top-down; higher layers cannot be skipped.
- `ExcavationMode.Volume` is a deterministic proportional volume allocation biased toward `Center.Y`. It is intended for coarse machine/area requests and can remove lower-layer material without simulating lateral collapse.
- `ExcavationMode.SpecificGem` is a deterministic proportional allocation for a single gem across the requested horizontal area and layer filter.
- `ExcavateBulk` is the fast-forward-friendly API. It deterministically advances column/layer cursors and does not require callers to fabricate spatial centers.
- `PreviewExcavation` allocates no more per-operation than mutation and does not modify ledger state. Use it for UI/preview readouts.
- `RemoveExact` is an explicit correction/administrative removal path and emits the same exact removal event semantics.

## Discovery and events

- Surface extraction marks every layer it removes as discovered; if it clears a column down to a lower layer, that newly exposed layer is marked even when no gems were removed from it.
- Volume, specific-gem, bulk, and exact administrative removals do not treat arbitrary extracted lower-layer material as physical discovery. They still expose the current topmost remaining layer of an affected column when it becomes exposed.
- `GemLayerExposedEvent` ordering is deterministic, but multi-layer/multi-column events are grouped by affected columns rather than globally sorted by layer.
- `ExactGemsRemovedEvent` is a world-lane event with exact per-gem composition. Economy/progression lanes can use it for extraction accounting without deserializing result objects.

## Persistence

- `world.ledger` stores the generation seed, flat column-major counts, and exact discovery flags. It is the authoritative save path.
- Foundation `GemLedgerSnapshot` round-trips exact per-chunk counts for tests and fast simulation state transfer, but it has no generation seed or discovery-history fields. Restoring it into a differently seeded ledger is intentionally rejected; use `world.ledger` for save/load.
- Counts are stored flat as `columnIndex * 5 + layerIndex`; inactive footprint slots are always zero.
- `ComputeDeterministicDigest` is SHA-256 over chamber identities and exact flat counts. It is suitable for cross-process determinism checks, not for security-sensitive equality of presentation state.

## Player/machine integration gaps

- The player lane can implement its `IPlayerGemWorldTargeting` adapter by forwarding surface hit positions to `IWorldLedger.GetChunkCoordinateAtLocalPosition` on the active chamber.
- `playerIndex -1` is accepted as "no player" so machine, bulk, and simulation sources can use the same foundation request shape. Human player lanes should pass non-negative indices.
- Chamber completion must not be inferred solely from `IsChamberEmpty`: deep research says completion is fenced-ledger/economy-based. This lane intentionally reports excavation truth only.

## Vertical-slice limitations

- No lateral cave-in/collapse propagation is simulated. Surface extraction is column-local top-down only.
- No mesh, density texture, heightmap texture, particle, audio, or rendering binding is implemented here; consume `GetDensityWeights`, `GetColumnSummary`, and spatial conversion methods from presentation lanes.
- Exact allocation uses bounded 64-bit arithmetic sized for the authored 111M-gem vault. It is not an arbitrary-scale BigInteger ledger.
