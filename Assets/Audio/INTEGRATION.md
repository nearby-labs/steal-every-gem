# Audio lane integration notes

Branch: `feature/audio-identity`

## Composition

- `AudioBootstrapModule` is reflection-discovered through `[GameBootstrapModule]` at `BootstrapOrders.Presentation`; no bootstrapper edit is required when module auto-discovery is enabled.
- The module registers `AudioRuntimeService`, `IAudioPresentationService`, and save section source `presentation.audio` version 1.
- `AudioRuntimeService` creates its own `AudioRuntime` GameObject, voice/loop pools, procedural clip cache, adaptive music player, ambience player, listener helper, and mono-downmix filter.
- `Steal Every Gem/Audio/Generate Mixer Asset` creates `Assets/Audio/Resources/StealEveryGemMixer.mixer` in a licensed editor. If the asset is absent, the deterministic `AudioBusMatrix` fallback applies the same bus hierarchy, user gain cascade, creative trims, and dynamic mix.

## Event surfaces already consumed

The service subscribes to foundation presentation/gameplay events including audio cue requests, gem collection streams, excavation, chamber emptying, layer exposure, bag fill/empty, fencing, purchases, machine state/processed events, active tool changes, chamber unlock/hatch opening, objective/achievement completion, facet completion, rare gems, and geode cracks.

Foundation `AudioCueRequestedEvent` is fully supported. Unknown cue ids intentionally use a quiet original missing-cue fallback rather than throwing in presentation code.

## Player lane compatibility

The cue literals emitted by `feature/player-feel` are already in the catalog: `player.tool.grab`, `player.tool.scoop`, `player.tool.vacuum`, `player.tool.net_throw`, `player.tool.net_fill`, `player.tool.lance`, `player.tool.pointer`, `player.bag.full`, `player.land`, `player.jump`, and `player.denied`.

The player lane also defines `PlayerToolActionEvent`, but that exact type is not in the foundation branch and is therefore not referenced here. During central merge either:
1. audio may subscribe to `PlayerToolActionEvent` once both lanes compile together, or
2. player/tool integration may resolve `IAudioPresentationService` and start/stop loops directly for continuous digging.

Direct continuous-tool hook pattern:
- `StartLoop(new AudioLoopRequest(AudioCueIds.GetToolLoopCue(tool), position, true, 1f, 1f, 0.08f))` when hold-to-dig begins
- `SetLoopPosition`, `SetLoopParameters` while digging
- `StopLoop(handle, 0.12f)` when digging ends or the tool changes
- pass `AudioBusId.ToolsCoop` as the optional loop bus override, or call `TryPlayCueOnBus`, for remote-player tool voices; omit the override for local/player-authored routing

## Machine/world integration requirements

Foundation machine events do not carry world positions. Machine or world presentation integration must call:
- `IAudioPresentationService.RegisterMachineAnchor(machineId, transform)` when a machine instance is spawned or loaded
- `IAudioPresentationService.UnregisterMachineAnchor(machineId)` when it is destroyed

Without anchors, machine one-shots/loops still function but are non-spatial. Anchors make machine loops positional and update moving machines each tick. On the machines branch, world physical placement is intentionally abstracted behind `IMachineWorldAnchorResolver`; central/world integration should use that resolver to create or locate each machine `Transform` and then register it here. The audio lane cannot reference that machines-lane type before the branches merge.

## Adaptive music and ambience inputs

Audio derives useful defaults from ledger/events, but richer producers should push exact presentation context each frame or whenever values change:
- `SetMusicContext(in AdaptiveMusicContext)` with chamber, active tool tier, collection rate, automation density, remaining-gem fraction, reward intensity, menu/pause flags, and completion hush
- `SetAmbienceContext(in AmbienceContext)` with chamber, depth/activity values, hatch state, and pause/menu context
- `PrepareMusicChamber(chamber)` before entering the next chamber to pre-render six stems in parallel
- `SetListenerTransform(transform)` once from the active camera/player rig; otherwise the service uses the first `AudioListener` it can find and creates one only if none exists

## UI integration

UI should use the existing cue ids (`ui.hover`, `ui.confirm`, `ui.back`, `ui.deny`, `ui.purchase`, and sale/achievement stingers) through `AudioCueRequestedEvent.NonSpatial` or `IAudioPresentationService.TryPlayCue`. Captions are emitted as `AudioCaptionRequestedEvent`; the UI lane should subscribe and render caption text/importance/world anchoring according to accessibility settings.

## Accessibility/settings

`presentation.audio` persists master/music/ambience/effects/UI/machinery/drone volumes, mono downmix, reduced audio intensity, and captions enabled. UI settings controls should call `SetVolume`, `SetMonoDownmixEnabled`, `SetReducedAudioIntensity`, and `SetCaptionsEnabled`; those changes apply immediately and are saved through the normal save system.

## Validation

- Runtime and test sources compile license-free with Unity reference assemblies.
- `Steal Every Gem/Audio/Validate Catalog Structure` performs fast structural checks.
- `Steal Every Gem/Audio/Render and Validate All Audio` renders every recipe and writes `Assets/Audio/audio_validation_report.txt`.
- EditMode tests live in `Assets/Tests/EditMode/Audio` under assembly `StealEveryGem.Audio.EditModeTests`; root `Tests/` is intentionally unused.

## Central contract gaps to resolve

1. Foundation has no typed tool-use begin/end event. Continuous tool loops need either direct `IAudioPresentationService` calls or a central exact-type event extension.
2. Foundation `AudioCueRequestedEvent` carries no player index. Multiplayer local/remote voice routing currently relies on emitter volume/priority and the separate `ToolsPlayer`/`ToolsCoop` bus chosen by integration, not automatic player-index routing.
3. Machine events carry identity/state but no transform; use the explicit anchor registration hooks above.
4. `GemsExcavatedEvent` has no world position. Audio intentionally ignores `ExcavationSourceKind.PlayerTool` ledger echoes and expects the player/world lane to emit the richer positional `GemCollectionStreamRequestedEvent` for accepted player actions; otherwise player extraction would be doubled. Non-player excavation sources still use the ledger event as non-spatial fallback audio.
5. The mixer asset is generated in-editor by reflection because Unity's mixer controller authoring API is internal. Runtime remains functional without it, but the asset should be generated once in a licensed editor and committed by central asset integration if desired.
6. `feature/machines-automation` adds richer exact events (payload queued/delivered, drone dispatched, tube connection, laser target, net haul, swarm expansion). Foundation machine state/processed events already produce functional audio; after central merge, audio may subscribe to those richer types for more specific machine-detail cues without changing gameplay contracts.
7. `GemCollectionStreamRequestedEvent` has total count but no gem composition. Audio currently chooses a chamber-appropriate dominant gem timbre; central integration may extend or supplement the presentation event with exact gem stacks if per-gem mixed-stream timbre is required.
