# Machines and automation integration notes

Branch: `feature/machines-automation`
Ownership: `Assets/Scripts/Runtime/Machines`

## Composition

`MachinesModule` is reflection-discovered through `[GameBootstrapModule]` at `BootstrapOrders.Simulation`; no bootstrapper edit is required when auto-discovery is enabled. It registers:

- `MachineAutomationService` and foundation `IMachineAutomationService`
- lane facades `IMachineUpgradeService`, `ITubePortLogistics`, `ITransportDroneFleet`, `IPhantomCrewControl`, `IIntakeBellSwitchboard`, `IFloorChuteSluiceBoard`, `IRepairLogisticsService`, and `ITeleportButtonService`
- `MachineToolAutomationService` / `IMachineToolAutomationService` for cargo net, net launcher, tube lance, and laser swarm
- save sections `machines.automation` v1 and `machines.tool_automation` v1
- `MachineInteractionCatalog` / `IMachineInteractionCatalog`, containing all machine targets plus the intake-bell switchboard and floor-chute sluice board

Machine simulation is deterministic fixed-tick logic. Gem movement uses ordered aggregate `GemStack` payloads, never one object per gem. Payload composition is preserved through bags, tube ports, drones, cargo lift freight, machine cargo buffers, save/load, and sale delivery.

## Machine inventory

The deterministic topology contains 113 machines:

- 4 tube ports in the Strongroom; port 0 starts unlocked, ports 1-3 locked
- 16 intake bells in a 4x4 Strongroom cell layout
- 64 floor chutes in an 8x8 Hoard layout, purchased/opened one row at a time
- 6 transport drones and 6 phantoms, stored as global crew machines (`ChamberId.None`)
- 4 floor fences, initially broken
- 1 cargo lift, initially broken
- 12 teleport buttons, four per chamber

World positions are deliberately not hard-coded. The world lane should implement `IMachineWorldAnchorResolver` for physical anchors and `IMachineExcavationTargetResolver` for authored extraction cells. Without a target resolver, bells use deterministic Strongroom `(x=z index grid)` fallback cells and chutes use deterministic Hoard row/column fallback cells; this keeps simulation testable before world generation lands.

## Economy/shop integration

The economy lane should populate its shop catalog from `MachineOfferCatalog.CreateOffers()` during composition. The manifest currently contains 298 unique offers:

- tube-port, transport-drone, phantom, intake-bell, and chute-row unlocks
- floor-fence/cargo-lift repairs
- all sequential per-machine upgrades
- laser swarm expansions

Machine services never treat a missing offer as a free unlock. They return explicit failure text naming the missing stable offer ID. Economy may either call the lane purchase methods directly or purchase through its own shop and then call the corresponding apply/unlock method.

Important stable offer ID forms:

- `machines.tube-port.unlock.{index}`
- `machines.transport-drone.unlock.{index}`
- `machines.phantom.unlock.{index}`
- `machines.intake-bell.unlock.{index}`
- `machines.floor-chute-row.unlock.{row}`
- `machines.floor-fence.repair.{index}`
- `machines.cargo-lift.repair.0`
- `machines.{kind}.upgrade.{chamber}.{index}.{targetLevel}`
- `machines.laser-swarm.expansion.{targetTier}`

Upgrade application is sequential and level-clamped. Foundation `MachineCommandType` intentionally has no upgrade command; use `IMachineUpgradeService` instead of editing core contracts in downstream lanes.

## Player-lane wiring

The player lane should drive these exact hooks:

- publish `ActiveToolChangedEvent` or call `IPhantomCrewControl.SetPlayerActiveTool`
- call `IPhantomCrewControl.SetCrewFocus(player, chunk, radius)` whenever the player's excavation focus changes; clear it when no valid gem surface is focused
- call `IMachineToolAutomationService.SetTubeLanceTarget(player, chunk)` with the current exact chunk target while the lance is equipped
- call `SetTubeLanceExtractionHeld(player, isHeld)` for primary hold state
- call `PaintLaserTarget` / `ClearLaserTarget` for committed swarm targeting
- call `BeginCargoNetThrow` / `FireNetLauncher` only if central integration chooses machine-owned high-tier tool controllers

`feature/player-feel` currently also contains high-tier tool shell behavior. Do not run both extraction paths at once. Central integration should choose one authority; recommended wiring is:

- low-tier manual/scoop/vacuum tools remain player-lane tools
- machine lane owns industrial automation state/rates for tube lance and laser swarm
- cargo net/net launcher authority must be explicitly assigned; either player shells call the machine methods or the machine methods are not invoked

Adapter mapping for the player-lane contracts documented in `docs/player/INTEGRATION.md` on `feature/player-feel`:

- `ITubeLanceConnectionProvider.TryGetConnection` -> `ITubePortLogistics.TryFindTubeLanceConnection`
- `IAutomatedExtractionSink.Extract` -> `ITubePortLogistics.ExtractRoutedToTubePort`
- `IDroneSwarmDesignationSink` commit -> `IMachineToolAutomationService.PaintLaserTarget`
- `IDroneSwarmDesignationSink` clear -> `IMachineToolAutomationService.ClearLaserTarget`

Those player interfaces live in the player lane and are intentionally not duplicated here. The small adapter belongs in central integration after both branches merge.

## Automation semantics

- Tube ports accept whole bags through `TryDepositBag`; queued freight has a travel delay and retries sale without losing payload.
- `ExtractRoutedToTubePort` performs one exact ledger excavation and atomically places the extracted aggregate into the port stream after validating the port. It is the bag-bypassing industrial hook.
- Tube-lance plugged rate uses catalog `UpgradedGemsPerSecond` (baseline 3900/s) plus port-upgrade scaling; unplugged rate uses catalog base rate (baseline 750/s) into the bag.
- Transport drones are logistics only. They automatically dispatch on a full assigned bag or on manual dispatch, remove a proportional mixed-gem carry fraction, travel, sell, return, and cool down.
- Phantoms copy the assigned player's active tool rate at fractional efficiency. Squad contribution is capped to avoid six phantoms invalidating tool progression.
- Intake bells and floor chutes extract from fixed cells into bounded aggregate cargo buffers and automatically route output to sale endpoints.
- Floor fences are equal-price local sale endpoints/travel conveniences, not price multipliers.
- Cargo lift accepts whole-bag freight after repair.
- Teleport buttons emit `TeleportRequestedEvent`; player movement remains owned by the player/world lanes.
- Laser swarm tiers are 32/64/128/256 drones. Swarm output is routed directly through `IEconomyService.FenceGems` in aggregate batches.

Fractional production accumulators are fixed-tick, finite, and capped when downstream capacity is blocked. They are suitable for fast-forward simulation because simulation time advances by more fixed steps rather than wall-clock coroutines or random catch-up rolls.

## Save/load

`machines.automation` v1 stores operational state, upgrade levels, assignments, open flags, cooldowns, transfer phases, cargo/hopper composition, queued batch owners, stream timers, lifetime counts, active tools, and phantom focus. `machines.tool_automation` v1 stores net state machines, tube-lance connection/target/hopper, laser target/linger/hopper, swarm tier, and rare-bonus tool multipliers.

Transient presentation state is not stored. Invalid versions, unknown machines, duplicate machines, and non-finite accumulators fail restore explicitly.

## Presentation/events

Presentation lanes can subscribe to exact events rather than polling:

- `MachineStateChangedEvent`
- `MachineUpgradeChangedEvent`
- `MachinePayloadQueuedEvent` / `MachinePayloadDeliveredEvent`
- `MachineProcessedGemsEvent`
- `TubePortBagAcceptedEvent`
- `TransportDroneDispatchedEvent`
- `CargoLiftBatchAcceptedEvent`
- `TeleportRequestedEvent`
- `NetThrowStartedEvent` / `NetHaulCompletedEvent`
- `TubeLanceConnectionChangedEvent`
- `LaserTargetChangedEvent`
- `ToolAutomationProcessedGemsEvent`
- `SwarmExpansionChangedEvent`

Events carry aggregate stacks. Renderers must instance representative visuals rather than instantiate every gem.

## Known central integration decisions/gaps

1. Foundation `MachineStateSnapshot` does not expose open state or payload composition. Use lane save sections and events for detailed state; do not rewrite foundation in this branch.
2. There is no counting-house machine kind. Sale fallback currently uses the delivering machine as endpoint metadata while actual sale/counting goes through `IEconomyService.FenceGems`. Central integration may add a first-class counting-house endpoint without changing payload logic.
3. Autonomous machine sale ownership currently falls back to player 0 when a machine has no assigned owner. Currency is shared in the foundation economy model; if per-player statistics matter, progression should consume payload events rather than sale ownership alone.
4. Floor-fence distribution and some upgrade costs are original first-pass tuning where deep research only supplies sparse anchors. They are centralized in `MachineAutomationTuning` and `MachineOfferCatalog` for data-lane replacement.
5. Licensed Unity EditMode execution is still required. This branch was statically compiled with Unity reference assemblies and behavior-smoked in a license-free dotnet harness because the VM has no Unity editor entitlement.
