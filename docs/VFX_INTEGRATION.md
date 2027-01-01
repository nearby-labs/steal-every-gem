# VFX and Game Feel Integration

This document is the integration contract for `Assets/Scripts/Runtime/VFX` (`StealEveryGem.VFX`). The lane implements presentation feedback only. It does not own excavation, economy, inventory, progression, machine, or player rules.

## Runtime composition

`VfxBootstrapModule` is reflection-discovered as a foundation bootstrap module at `BootstrapOrders.Presentation + 20`. It registers:

- `VfxTuning`
- `FallbackVfxSpatialBinding` only when no other `IVfxSpatialBinding` is already registered
- `VfxEventDirector`
- `IVfxCommandSource`
- `VfxRuntimeHostService`

No scene or bootstrap script edits are required. When `Application.isPlaying` and `VfxTuning.AutoCreateRuntimeHost` are true, `VfxRuntimeHostService` creates a scene-independent runtime host containing:

- `VfxBurstVisualSystem` pooled particle systems
- `GemStreamVisualSystem` pooled instanced gem streams
- `ShockwaveRingVisualSystem` pooled expanding rings
- `HatchRevealVisualSystem` pooled reveal shafts/lights
- `MachineVfxVisualSystem` machine state/process feedback
- `GameFeelCameraRig` additive camera feedback adapter

For integration tests or a hand-authored presentation scene, set `AutoCreateRuntimeHost=false` and instantiate/compose these systems explicitly.

## Required spatial integration

`VfxEventDirector` resolves world-space positions through `IVfxSpatialBinding`. World/machine/player integration should register a production implementation before presentation bootstrap order (`BootstrapOrders.Presentation + 20`):

```csharp
public interface IVfxSpatialBinding
{
    bool TryResolveChunk(GemChunkCoordinate coordinate, out Vector3 position, out Vector3 normal);
    bool TryResolveMachine(MachineInstanceId machine, out Vector3 position, out Vector3 normal);
    bool TryResolvePlayerAnchor(int playerIndex, VfxPlayerAnchorKind anchor, out Vector3 position, out Vector3 forward);
    bool TryResolveLayerCenter(ChamberId chamber, int layerIndex, out Vector3 position, out Vector3 normal);
    bool TryResolveChamberLandmark(ChamberId chamber, VfxChamberLandmark landmark, out Vector3 position, out Vector3 normal);
}
```

`FallbackVfxSpatialBinding` is deterministic and keeps smoke tests functional, but it is not spatial truth. A production binding should implement:

- chunk positions from the world/excavation voxel or mesh representation
- machine positions from machine scene placement
- tool/bag/player anchors from per-player rigs
- layer centers and chamber landmarks from chamber geometry

If no binding is registered, effects still occur at deterministic fallback coordinates, which is useful for isolated validation but incorrect for final play.

## Events consumed

`VfxEventDirector` subscribes through the exact-type synchronous event bus and emits allocation-light commands into a fixed ring buffer. It never mutates simulation state.

| Simulation/presentation event | VFX result |
| --- | --- |
| `VisualEffectRequestedEvent` | typed burst/crater/layer/hatch effect when the ID is known |
| `GemCollectionStreamRequestedEvent` | begin/end instanced gem stream plus destination clatter |
| `CameraImpulseRequestedEvent` | camera shake/FOV/hit-stop-style impulse |
| `GemsExcavatedEvent` | crater ring, excavation dust, and scoop/vacuum burst |
| `GemLayerExposedEvent` | layer spectacle ring/burst, camera thump, FOV surge |
| `ChamberEmptiedEvent` | anticipation camera impulse only |
| `HatchOpenedEvent` | signature hatch shaft (tinted toward the destination chamber), ring/dust, shake, FOV, presentation slowdown |
| `MachineStateChangedEvent` | machine state flash and kind-specific feedback |
| `MachineProcessedGemsEvent` | machine process burst plus optional transfer stream |
| `BagFilledEvent` / `BagEmptiedEvent` | bag-full sparkle/nudge or non-sale clatter at the bag anchor |
| `GemsFencedEvent` | sale pour and sale camera kick |
| `PurchaseCompletedEvent` | purchase flash/camera punch |
| `RareGemCollectedEvent` | rare reveal and camera impulse |
| `GeodeCrackedEvent` | geode crack burst and camera impulse |
| `FacetCutCompletedEvent` | facet glint and camera impulse |
| `AchievementUnlockedEvent` | generic sparkle/text-supporting presentation punctuation |
| `ActiveToolChangedEvent` | tool switch flash |

`ChamberEmptiedEvent` is deliberately not treated as the final completion spectacle. Deep research says chamber completion is fenced-ledger based; `HatchOpenedEvent` is the true descent/reveal signature moment.

## Explicit presentation IDs

Use these stable IDs instead of ad-hoc strings when a lane needs direct presentation punctuation:

- `vfx.generic.burst`
- `vfx.scoop.burst`
- `vfx.vacuum.burst`
- `vfx.sparkle`
- `vfx.gem.clatter`
- `vfx.excavation.crater`
- `vfx.excavation.dust`
- `vfx.sale.pour`
- `vfx.machine.sparks`
- `vfx.machine.steam`
- `vfx.layer.transition`
- `vfx.hatch.reveal`
- `vfx.rare.reveal`
- `vfx.geode.crack`
- `vfx.facet.glint`
- `vfx.purchase.flash`
- `vfx.tool.switch`

Camera impulse IDs:

- `camera.shake.small`
- `camera.shake.medium`
- `camera.shake.large`
- `camera.hitstop`
- `camera.fov.punch`
- `camera.fov.surge`
- `camera.layer.thump`
- `camera.hatch.slam`
- `camera.bag.full`
- `camera.sale.kick`

IDs are stable constants; translation comparisons happen only when presentation events are received, not in per-frame visual loops.

## Stream semantics and visual density

Exact gem counts remain authoritative only in simulation ledgers. Rendered stream gems are representative visual quanta:

- one stream renders at most `VfxTuning.MaxStreamGemInstances` instances (default 96)
- active streams are bounded by `VfxTuning.MaxConcurrentStreams` (default 32)
- visual density is logarithmic in exact count through `VfxMath.EstimateStreamInstanceCount`
- instancing uses preallocated `Matrix4x4[]` arrays and `Graphics.DrawMeshInstanced`
- stream completion emits a bounded clatter burst at the destination

Do not infer economy or inventory state from the number of rendered gem instances.

## Machine integration

Machine lanes can do either or both of the following:

1. Publish the foundation machine events normally; `MachineVfxVisualSystem` receives translated feedback automatically.
2. Attach `MachineVfxBinding` beside machine art and call `Configure(machineId)` during machine spawn/initialization.

`MachineVfxBinding` is optional scene glue. It supplies a better effect anchor, status particles, and status light. If it is absent, the visual system uses `IVfxSpatialBinding.TryResolveMachine` or fallback coordinates.

Machine transfer streams are emitted automatically when `VfxTuning.EmitMachineTransferStreams=true`. If machine lanes explicitly publish their own `GemCollectionStreamRequestedEvent` for machine transfers, disable this tuning value or do not publish duplicate stream events.

`feature/machines-automation` documents richer lane-specific events (`MachinePayloadQueuedEvent`, `TransportDroneDispatchedEvent`, `NetThrowStartedEvent`, `TubeLanceConnectionChangedEvent`, `ToolAutomationProcessedGemsEvent`, and others). This VFX branch intentionally depends only on foundation contracts, so it currently reacts to the foundation-level `MachineStateChangedEvent` and `MachineProcessedGemsEvent`. Central integration should add a small adapter that translates selected machine-lane events into the stable presentation IDs above or into explicit `GemCollectionStreamRequestedEvent` payloads; do not make the VFX assembly depend on the machines assembly. The same central adapter can bridge `IMachineWorldAnchorResolver` into `IVfxSpatialBinding.TryResolveMachine` so machine feedback lands on authored anchors rather than fallback coordinates.

## Camera integration

`GameFeelCameraRig` is additive: it applies positional shake, rotational noise, FOV offsets, and hit-stop-style visual slowdown while preserving/restoring the base camera transform and FOV.

The player lane currently contains its own camera-feel implementation that subscribes directly to `CameraImpulseRequestedEvent`. This is an integration conflict to resolve centrally: exactly one system should own camera-transform impulse application.

Current mitigation in this lane:

- `GameFeelCameraRig` scans for `StealEveryGem.Player.CameraFeel` and refuses auto-binding if that adapter exists.
- the VFX controller still tracks impulses for presentation particle slowdown even when it does not move the camera.

Recommended central resolution:

- keep player camera locomotion/input ownership in the player lane
- use one shared additive impulse evaluator for event-driven feedback
- either wire `CameraImpulseController` output into the player camera adapter, or use `GameFeelCameraRig` and remove the player lane's duplicate event-impulse application
- do not enable both impulse consumers simultaneously

Hit-stop in this lane is presentation-local only. `CameraImpulseSample.VisualSimulationSpeed` scales particle playback; the authoritative `IGameClock` is never changed.

## Performance invariants

Default bounded budgets:

- command ring capacity: 512
- concurrent streams: 32
- rendered stream instances per stream: 96
- shockwave rings: 14
- hatch shafts: 2
- camera impulses: 24
- machine records: 128
- persistent machine pulse budget: 8/second
- pooled burst systems: 91 across all typed kinds at default tuning

Hot paths avoid LINQ, events, lambdas, managed arrays created per frame, and per-frame `GetComponent` calls. Particle systems, line positions, instance matrices, stream slots, ring slots, machine slots, and command records are preallocated.

High/critical commands overwrite the oldest queued command when the ring is full; normal commands drop first. Stream end commands are high priority so visual streams cannot leak merely because low-priority burst traffic saturated the queue.

## Validation

Static validation performed in this lane:

- Unity Mono Roslyn compile of all runtime sources with netstandard/Unity module references: zero errors
- Unity Mono Roslyn compile of `Assets/Tests/EditMode/VFX`: zero errors
- pre-existing warnings remain in foundation `SaveNaming.cs`; no new VFX compile warnings

EditMode coverage under `Assets/Tests/EditMode/VFX` includes:

- fixed command-ring FIFO/drop/overwrite behavior
- deterministic stream begin/end/clatter translation
- excavation crater/tool burst translation
- layer/hatch spectacle and camera impulse translation
- machine transfer stream translation
- typed visual effect ID routing
- hit-stop recovery, FOV recovery, deterministic seeded shake, reduced-effects behavior
- tuning/ID/density validation

The tests compile statically but were not executed in the Unity editor in this environment because the VM has no Unity Editor entitlement. Run them with Unity Test Framework once a licensed editor is available.
