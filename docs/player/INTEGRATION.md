# Player lane integration notes

Branch: `feature/player-feel`

## Composition

- `PlayerBootstrapModule` is reflection-discovered through `[GameBootstrapModule]` at `BootstrapOrders.Presentation`; no bootstrapper edit is required. Keep `GameBootstrapper.autoDiscoverModules` enabled.
- The module registers `PlayerRuntimeService`, `IPlayerInteractionService`, `IPlayerToolbeltProvider`, an `ISaveSectionSource` facade for save section `player.runtime` version 1, and `IPlayerToolEnvironment` implemented by `ContractPlayerToolEnvironment`.
- Scene minimum: one `GameBootstrapper` plus one `FirstPersonPlayerRig` per local player. The rig requires its `CharacterController` (enforced by `RequireComponent`) and can auto-create a functional eye, camera, camera-feel adapter, input source, and procedural tool-viewmodel hierarchy when no custom hierarchy is assigned.
- The player lane intentionally did not edit the shared `.inputactions` asset. `PlayerInputActionSet` creates a `PlayerFeel` action map programmatically and is still compatible with ordinary InputSystem rebinding.

## Runtime/input contracts

- Gameplay fixed-step order is input sample -> deterministic motor/collision -> interaction scan -> tool switching/context interaction -> active tool shell.
- Primary input is mouse left / gamepad right trigger or west button. Secondary input is mouse right / gamepad left trigger. Interact is keyboard E / gamepad north. Tool slots 1-9, mouse scroll, and shoulder/keyboard previous-next all use the same fixed-memory input buffer.
- Input buffering is newest-press-per-lane and consume-once. Tests, replay, and bots can drive `QueuedPlayerInputSource` without Unity devices.
- `FirstPersonPlayerRig.SetInputSourceForTesting` is the supported seam for deterministic validation rigs.

## Services other lanes should implement or consume

The player lane consumes, but does not implement:

- `IPlayerGemWorldTargeting`: world lane maps a surface hit position to an exact `GemChunkCoordinate`; without it tools run but report extraction integration unavailable.
- `IPlayerToolModifierProvider`: progression/FACETS/rare-gem lane supplies rate, burst, radius, range, and continuous-momentum multipliers. The null provider is x1/no momentum.
- `ITubeLanceConnectionProvider`: machines lane reports whether a tube-lance coupling is available for player position/target point.
- `IDroneSwarmDesignationSink`: machines/swarm lane accepts preview, committed beacon, and clear commands.
- `IAutomatedExtractionSink`: machine/economy integration owns bag-bypassing extraction and sale routing.
- Foundation `IGemLedger` and `IInventoryService`: environment glue excavates exact ledger stacks and deposits them into bags.
- Optional `VaultComplexDefinition`: supplies the initial bag capacity; fallback is the research anchor 30.

Economy/progression should resolve `IPlayerToolbeltProvider` and call `GetOrCreateToolbelt(playerIndex).UnlockTool(tool)` when purchases/unlocks occur. Do not resolve a single `IPlayerToolbelt`; toolbelt state is per player and up to four players are supported.

## Tool behavior semantics

- Bare hands, bucket, and suitcase use click burst extraction with catalog cooldown/burst values.
- GemVac and BackpackVac use hold-to-extract continuous accumulation, batched at 0.10 seconds to avoid per-fixed-step request allocations.
- Cargo net and net launcher use a ready/deployed/completing state machine and volume extraction at the stored target after catalog interaction time.
- Tube lance unplugged extraction uses `ToolDefinition.NominalBaseGemsPerSecond` into the bag. A connected tube uses `ToolDefinition.UpgradedGemsPerSecond` and calls `IAutomatedExtractionSink`, bypassing bag deposit. Central integration should confirm this is the intended mapping of the catalog's base/upgraded fields to the deep-research unplugged/plugged rates.
- Laser pointer primary-hold emits preview designation at most every 0.20 seconds; secondary commits the beacon; release/deselect clears the preview. This implements the deep-research correction that right-click drops a swarm beacon.
- Non-gem `IInteractionTarget` objects take priority over tool excavation for primary/interact input. Gem surfaces use the active tool.

## Feedback/viewmodels

- `PlayerToolActionEvent` is the exact simulation-to-presentation event consumed by the procedural viewmodel rig; audio/VFX lanes may also subscribe.
- Foundation one-way presentation events emitted: audio cues, visual effects, gem collection streams, floating text, camera impulses.
- Procedural viewmodels are original primitive-generated silhouettes. They are functional and replaceable, not copied reference assets.
- Camera feel uses base FOV 80 from video evidence, deterministic stable-hash impulse seeds, speed FOV, walk bob, crouch scaling, jump/landing impulses.
- Foundation `CameraImpulseRequestedEvent` has no player index, so multiplayer camera routing needs either a central contract extension or a local-player-only presentation filter outside this lane.

## Save/loading

- `player.runtime` v1 stores per-player motor state, active/unlocked tools, and deterministic tool state.
- Continuous engagement and laser preview flags are sanitized off during restore because their external presentation/designation effects are transient.
- Input buffer contents and sticky interaction target identity are intentionally not persisted.

## Known central integration constraints

1. `ContractPlayerToolEnvironment` preclamps ledger extraction to current free bag capacity before excavation. Foundation has no rollback/transaction contract if `IInventoryBag.Add` partially rejects after a synchronous ledger extraction; inventory implementations must honor exact preclamped additions or central integration must add a transactional transfer contract.
2. `VaultComplexDefinition` in the foundation branch still describes two equal ten-stone FACETS boards, while deep research says three board pages totaling 20 stones/416 facets. Player code does not consume board layout; resolve centrally in progression/UI lanes.
3. Root `Tests/` is outside Unity asset import. Player lane tests live in `Assets/Tests/EditMode` under `StealEveryGem.Player.EditModeTests`.
4. Unity editor execution was unavailable in this VM because no Unity entitlement is installed. Static compile validation used Unity's Roslyn/compiler reference assemblies; licensed editor EditMode execution is still required for final verification.
