# Unity 7 beta architecture brief — gem-vault extraction game

Audience: integration lead and implementation agents. This is a production architecture, not source code. `VERIFIED` marks facts checked against official/current documentation or local artifacts; `INFERENCE` marks an architectural decision or interpretation that must be validated in production.

## 1. Product and technical constraints

### 1.1 Reference experience

VERIFIED from the Steam page and official store media for app `5601470`:

- First-person extraction game with no guards/alarms/enemies; the gem pit is the opponent.
- Three vertically unlocked chambers: vault 1,000,000 gems, strongroom 10,000,000, hoard 100,000,000.
- Solo and online co-op for up to four Steam friends; one shared vault/wallet, individual bags.
- Loop: extract gems → fill bag → return to lobby/fence → convert to cash → buy black-market tools/machines/facets → extract faster.
- Tool examples shown in official media: hands, buckets, suitcases, gem vacuum/backpack vacuum, tube/lance, net launcher/cargo net, laser drone swarm, gem machine.
- Black-market stock rotates; tools occupy limited inventory slots; gem geodes/rare finds exist.
- HUD shows bag capacity/count and rapid extraction feedback; progression board uses carats/facets; end-of-chamber counter reaches exact totals.
- Steam features: achievements, cloud, leaderboards, stats, controller support; Windows minimum Windows 10.
- Store review state is early/Mixed, so the recreation should treat performance, late-game pacing, UI clarity, and multiplayer robustness as architecture-level quality gates rather than copying assumed implementation details.

INFERENCE: the central technical risk is representing logical counts up to 100,000,000 while showing a dense, deformable jewel surface. Do not represent every logical gem as a GameObject, Entity, rigid body, network object, or saved object.

### 1.2 Engine/pipeline baseline

VERIFIED:

- The newest public Unity beta found on 2027-01-01 is Unity `7000.0.0b2`, changeset `60b2a45256de`, released 2026-12-17. URLs for b3/b4 returned 404 on that date.
- Unity 7's CoreCLR Editor and Windows/macOS/Linux players expose .NET 10 and C# 14 on desktop targets; some other targets are still .NET Standard 2.1/C# 9.
- CoreCLR uses JIT/tiered compilation; IL2CPP uses AOT. Unity documentation recommends IL2CPP where predictable performance/startup matters and CoreCLR where faster iteration, newer runtime APIs, or dynamic loading matter.
- CoreCLR code reload uses `AssemblyLoadContext`; by default Unity does not reload code when entering Play mode, so static variables/events can persist unless explicitly reset.
- `BinaryFormatter` is obsolete/unsafe in .NET 10.
- URP is the core Scriptable Render Pipeline in Unity 7; non-RenderGraph URP rendering paths are no longer being developed. Use RenderGraph-compatible custom passes.
- Unity 7000.0b2 lists Entities 1.7.3 known issues (players crash, missing multi-world support, baking scene references broken). Full ECS is therefore a poor bet for this beta production.
- Unity 7000.0b2 has a known crash involving Content Directory Play Mode when a content root references URP Global Settings (UUM-166252).
- Content directories are local-only, incremental content builds. Root assets are auto-loaded when registered, so they must not directly reference large assets. Scenes in the Build Profile cannot use `Loadable` fields; those fields become null in the player. `BuildPipeline.BuildContentDirectory(BuildContentDirectoryParameters)` builds them.
- Unity headless Linux containers require Ubuntu x86_64, Docker 23+, at least 8 CPU/16 GiB, and floating-license activation; Personal/named-user/serial activation is unsupported. Windows/macOS build modules in that environment are CoreCLR-only.
- Input System 7.0 supports action maps, control schemes, interactions/processors, initial state check, runtime rebinding, and `InputTestFixture`; initial state check does not work with input buffering.
- `UnityEngine.Pool` APIs are not thread-safe and must be called on the main thread.
- Unity Performance Testing package 7.0.0 is compatible with Unity 7000.0 and can measure frames, methods, memory, and profiler markers in editor and built players.
- Netcode for GameObjects `3.2.1`, Unity Transport `7.0.0`, Multiplayer Services `2.4.1`, Authentication `3.9.1`, and Multiplayer Play Mode `2.1.0` appear in Unity 7000.0b2's verified package list.
- Platform Toolkit supports account management, achievements, and atomic multi-file save commits. The Steam integration requires Unity Pro. Platform Toolkit was tested with Steamworks SDK 1.64; the native Steamworks libraries are not redistributed and must be imported from the licensee's SDK. It does not support the Steamworks Stats API, which limits progressive achievements; Steam Cloud's per-save maximum is 100 MiB.
- Unity Authentication supports Steam session-ticket sign-in; Unity Multiplayer Services sessions can coordinate lobby/relay/Netcode connection.
- glTFast 6.21.0 imports `.gltf`/`.glb` in the Editor through `ScriptedImporter` and can also load at runtime.

VERIFIED Bloodshot facts:

- Bloodshot is early (`0.1.x`) and explicitly has no backward-compatibility guarantee before 1.0; it targets Blood `0.0.30`.
- Bloodshot is a code-first deterministic film/procedural pipeline: each frame renders independently and can be verified/split across machines with the same output.
- It can create 3D meshes, path-traced imagery, simulations, motion graphics, edit timelines, sound mixes, procedural 16-bit PBR textures/HDR environments, and import/export glTF/GLB. It exports H.264, HEVC, ProRes, EXR/stills and WAV audio depending on host support.
- Its architecture is directional: `core < scene < verify < host < leaf`; it has a CPU verifier before GPU rendering.
- For Bloodshot 0.1.x, films are added inside a Bloodshot checkout; a Git dependency on `src/` alone is insufficient because local workspace packages are required.
- Bloodshot is MIT-licensed, but bundled fonts and some example/data assets have their own notices. Do not assume every example asset is safe to reuse wholesale.
- Stable CLI 0.1.2 downloaded successfully on this VM but cannot execute on Ubuntu 22.04 because it requires newer glibc symbols plus libGLU/libexif. Build/run Bloodshot in an Ubuntu 24.04 container with clang-20/C23 `#embed`, FFmpeg 8.x development/runtime libraries, wgpu-native, Vulkan tooling, and font/graphics dependencies.

INFERENCE: Bloodshot must be an offline authoring/generation pipeline. It must not become a Unity runtime dependency and no Bloodshot/FFmpeg binaries should ship inside the game player.

## 2. Opinionated architecture decision

Use a hybrid architecture:

1. GameObjects/MonoBehaviours for player rig, machines, interactive props, UI hosting, scene composition, audio emitters, and network avatars.
2. A custom data-oriented, jobified gem-mass simulation for logical gems.
3. Instanced/procedural rendering for visible gem surfaces and pooled cosmetic debris for feedback.
4. Manual service orientation/composition root rather than a third-party DI container.
5. ScriptableObjects as immutable design data, never as live mutable singleton state.
6. Additive scenes and feature-folder ownership so parallel agents integrate through versioned contracts.
7. Server-authoritative co-op, even when the server is a player host.
8. Windows x64 first, CoreCLR primary development target, IL2CPP validation build as a contingency. Steam Deck/native Linux is a validation target only after the known Unity beta pointer-performance issue is resolved or mitigated.

Why not full ECS: INFERENCE from beta instability and team parallelism. A full Entities migration would couple gameplay, rendering, networking, and tooling decisions while beta ECS issues are active. The gem simulation can still be data-oriented and Burst-compiled without adopting ECS everywhere.

## 3. Repository/project layout

Recommended top-level layout:

```text
/Assets
  /Game
    /App                       # Bootstrap, composition root, application lifetime
    /Contracts                 # pure interfaces, DTOs, IDs, errors, events
    /Config                    # ScriptableObject class definitions only
    /Content
      /Definitions             # data assets: gems, tools, bags, upgrades, vaults, machines
      /Catalogs                # root catalogs and content-directory root assets
      /Localization            # tables and locale assets
      /Input                   # .inputactions and binding metadata
    /Features
      /GemField
        /Runtime               # authoritative mass simulation and queries
        /Presentation          # chunk renderer, LOD, cosmetic extraction effects
        /Editor
        /Tests
      /Player
      /Tools
      /Economy
      /Progression
      /Machines
      /Coop
      /Save
      /PlatformSteam
      /SceneFlow
      /UI
      /Audio
      /Accessibility
    /Scenes
      00_Bootstrap.unity
      10_MainMenu.unity
      20_RunShell.unity
      21_Vault_Environment.unity
      21_Vault_Markup.unity
      21_Vault_Lighting.unity
      22_Strongroom_Environment.unity
      22_Strongroom_Markup.unity
      22_Strongroom_Lighting.unity
      23_Hoard_Environment.unity
      23_Hoard_Markup.unity
      23_Hoard_Lighting.unity
      30_HUD_UI.unity
      31_Menu_UI.unity
      /TestGyms
    /Art
      /Original
      /Generated/Bloodshot     # checked-in generated outputs plus provenance manifests
    /Audio
    /Cinematics                # original rendered cinematic videos/stills only
    /Settings
      /URP
      /Quality
      /BuildProfiles
  /Tests
    /EditMode
    /PlayMode
    /Performance
    /Validation
/Packages/manifest.json
/ProjectSettings
/Tools
  /Bloodshot                   # submodule or pinned external checkout, never under Assets
  /CI
/Docs
  /Architecture
  /AssetProvenance
/Builds                      # ignored
```

Rules:

- `Tools/Bloodshot` may be a submodule or sibling checkout, but generated outputs imported into Unity live under `Assets/Game/Art/Generated/Bloodshot` with a machine-readable provenance file.
- No downloaded Steam/YouTube/reference media is ever placed under `Assets`.
- Test gyms are not shipping content-directory roots unless explicitly marked.
- Each feature owns its runtime/editor/tests folder. Shared scenes, catalogs, Contracts, project settings, and bootstrap are integration-lead-owned.

## 4. Assembly definition architecture

Use explicit asmdefs and forbid circular dependencies. Recommended graph:

```text
VaultGame.Contracts
  no feature dependencies; preferably noEngineReferences=true
  stable IDs, DTOs, service interfaces, commands, snapshots, errors, capability flags

VaultGame.Config
  -> Contracts
  ScriptableObject definition types and validation hooks; no live runtime mutation

VaultGame.Simulation
  -> Contracts
  Unity.Collections/Jobs/Burst/Mathematics only; no GameObject/UI/Netcode/Audio

VaultGame.Feature.GemField
  -> Contracts, Config, Simulation

VaultGame.Feature.Player
VaultGame.Feature.Tools
VaultGame.Feature.Economy
VaultGame.Feature.Progression
VaultGame.Feature.Machines
VaultGame.Feature.Coop
VaultGame.Feature.Save
VaultGame.Feature.SceneFlow
VaultGame.Feature.Audio
  -> Contracts, Config, and Simulation only where strictly needed
  no direct feature-to-feature assembly references

VaultGame.Presentation
  -> Contracts, Simulation, URP/VFX-facing APIs
  consumes immutable snapshots; never mutates authoritative state

VaultGame.UI
  -> Contracts, Config, Unity UI Toolkit/Localization
  no direct simulation mutation; sends commands through services

VaultGame.Networking
  -> Contracts, Simulation DTOs, Netcode/Transport/Multiplayer Services
  network adapter layer only; gameplay rules remain server-side domain logic

VaultGame.Platform
  -> Contracts, Platform Toolkit/Steamworks/Authentication APIs

VaultGame.Infrastructure
  -> Contracts, Config
  content loading, save serialization, input wrappers, logging, time, telemetry

VaultGame.App
  -> all concrete runtime assemblies
  composition root; the only assembly allowed to wire implementations together

VaultGame.Editor
  -> App/runtime assemblies plus UnityEditor APIs
  includePlatforms=Editor

VaultGame.Tests.*
  test-only assemblies with internals visible where necessary
```

Assembly rules:

- Feature implementations communicate through Contracts interfaces and DTOs. A feature may not `FindObjectOfType`, use static singleton locators, or reference another feature assembly.
- `allowUnsafeCode` only in Simulation/Presentation assemblies that prove the need.
- Editor code must be in Editor assemblies/folders; runtime assemblies must compile in player builds without `UnityEditor`.
- No third-party precompiled DLL unless it targets a compatible .NET profile and passes CoreCLR/IL2CPP CI. Prefer source/package dependencies.
- Static mutable state is forbidden except explicitly reviewed caches with reset hooks. Static events are forbidden. This is essential because fast Play mode without code reload is the default.
- Use `InternalsVisibleTo` for test assemblies rather than making implementation details public.

## 5. Service orientation and composition

Use manual dependency injection in `VaultGame.App`. Do not add VContainer/Extenject/Reflex during beta development; they add reflection/static-state/version risk without solving the hard problem.

Core service categories:

- Application lifetime: `IGameClock`, `IEventDispatcher`, `IConfigCatalog`, `IContentCatalog`, `ISceneFlowService`, `ISaveService`, `ITelemetryService`
- Platform: `IPlatformIdentityService`, `IAchievementService`, `ILeaderboardService`, `ICloudSaveBackend`
- Network: `INetworkSessionService`, `ICommandTransport`, `IReplicationService`
- Gameplay: `IGemWorldService`, `IGemSurfaceSampler`, `IBagService`, `IWalletService`, `IExtractionService`, `IToolInventoryService`, `IMachineService`, `IProgressionService`
- Presentation: `IGemVisualService`, `IAudioPlaybackService`, `IUINavigationService`, `IAccessibilityService`
- Input: `IInputCommandSource`, `IInputRebindingService`

Composition rules:

- Bootstrap constructs services in explicit dependency order and exposes scoped registration through a non-static composition object passed to scene systems.
- Scene systems receive services via a scene-scope installer MonoBehaviour or explicit initialization call; they do not locate services globally.
- Use explicit lifetime interfaces (`IInitializableAsync`, `ITickable`, `IFixedTickable`, `IDisposable`) where useful; avoid magic initialization order.
- Commands mutate state (`SubmitExtractionIntent`, `SellBag`, `PurchaseTool`); queries return immutable snapshots or copy-out structs; events are batched and ordered per simulation tick.
- Input/camera/render can update every frame; authoritative gem/economy simulation uses a fixed timestep. INFERENCE: start at 30 Hz simulation, interpolate visuals, and tune after benchmarks.
- Telemetry/validation must count allocations, dirty chunks, queued visual rebuilds, network bytes, save bytes, and command latency.

## 6. Gem simulation architecture — central design

### 6.1 Logical representation

INFERENCE, but strongly recommended:

- Treat a gem unit as indivisible logical mass with a gem type/value, not as an individual transform.
- Partition each chamber into 2D grid columns and fixed-size chunks. Start with 0.25 m columns and 32×32-column chunks; tune after art scale/perf validation.
- Store mass as per-layer height/mass arrays in chunked `NativeArray`s. Total count is the sum of mass units, not a list of instances.
- Generate pristine chambers deterministically from `(vaultDefinitionId, generationVersion, seed)`. Validation tests must sum exactly 1,000,000 / 10,000,000 / 100,000,000 logical units.
- Keep rare gems/geodes as sparse authoritative records: stable ID, chunk/cell, type, state, value/modifier. These are few enough to individualize.
- Maintain per-chunk revision counters and dirty queues. Rendering, saving, and replication consume revisions rather than scanning the world.

### 6.2 Layer and settling model

- Colored strata/lodes are data in `VaultDefinition`; do not hard-code exactly three flat color bands.
- INFERENCE from observed footage/comments: enforce configurable strata ordering so a unit cannot fall past its own color/layer when that chamber definition forbids it. Make this a `StrataRule` rather than universal truth.
- Extraction modifies only exposed/accessible mass according to tool footprint, rate, angle, and depth rules.
- Slumping/collapse propagates mass laterally under configurable angle-of-repose rules. Use deterministic fixed-point/integer arithmetic where cross-platform determinism matters.
- Do not write directly across chunk boundaries from arbitrary parallel jobs. Use two-pass or red-black boundary processing: compute deltas into separate buffers, synchronize, then apply in deterministic order.

### 6.3 Jobs/Burst rules

- Simulation data is blittable structs in `NativeContainer`s owned by `GemWorldState`; no managed objects in jobs.
- Burst jobs implement generation validation, extraction footprints, settling, compaction, chunk checksums, visual surface extraction, and network/save serialization preprocessing.
- Main thread allocates/disposes persistent containers. Job handles are explicitly completed/disposed; never leak across scene unload.
- Do not throw normal gameplay exceptions in Burst code. Return error/result codes; debug-only checks must be compiled out of player builds because Burst `throw` can abort players.
- Burst function-pointer delegates and signature types must be public/internal; avoid function pointers unless the abstraction pays for itself.
- Target zero managed allocations in steady-state simulation ticks after warm-up; measure this rather than assuming it.

### 6.4 Surface interaction and rendering

- The player controller queries `IGemSurfaceSampler` for height/normal at position. Do not regenerate MeshColliders for the gem field every frame.
- Static lobby/walkway geometry uses normal colliders; dynamic gem surface uses analytic heightfield collision plus local support constraints.
- Rendering consumes surface data, not hidden mass. A logical unit below the surface has no visual instance.
- Use chunked LOD:
  - near: GPU-instanced original gem-chip meshes with deterministic placement derived from `(seed, cell, layer, revision)`;
  - mid: lower-density aggregate chips or displaced surface mesh;
  - far: heightfield/color/material surface without individual chips.
- Use `Graphics.RenderMeshIndirect`/`RenderMeshInstanced` with SRP-batcher-compatible shaders. `RenderMeshIndirect` requires compute-shader support; provide a CPU instancing fallback for low-end/validation devices.
- Per-instance variation (gem type, color, sparkle, orientation) belongs in structured buffers/instanced properties, not thousands of materials.
- Rebuild only dirty chunks and cap rebuild work per frame. Keep one-frame extraction feedback responsive even if full surface settle catches up over subsequent frames.

### 6.5 Cosmetic feedback

- Loose flying/sucked gems, dust, sparkles, cloth/net motion, and impact debris are cosmetic pooled objects or particles. They never carry authoritative value.
- Initial INFERENCE budgets, to be benchmarked: ≤1024 active loose-gem cosmetic proxies total, ≤64 new cosmetic proxies/frame, ≤32 simultaneous tool-loop voices, ≤8 heavy machine cloth/net sims. Expose budgets in quality definitions.
- Pool warm-up happens during scene load. Pool exhaustion must degrade gracefully and emit telemetry, never allocate in the hot path.

## 7. Data-driven ScriptableObject design

Definition assets should be immutable after load. Use stable numeric IDs plus localization keys; never use asset names as runtime identity.

Minimum definitions:

- `GemTypeDefinition`: id, display key, base value, mass/volume, color/PBR parameters, rarity, audio/vfx references, icon
- `GemLayerDefinition` / `LodeDefinition`: ordering, thickness/mass distribution, generation noise parameters
- `VaultDefinition`: stable id, target total, dimensions, seed policy, layer set, strata/settling rules, unlock/next chamber, leaderboard/achievement ids
- `ToolDefinition`: id, slot class, extraction footprint shape, units/sec, reach, energy/stamina rules, animation/audio/vfx, upgrade tier, black-market rarity/price
- `BagDefinition`: capacity, mass/encumbrance modifiers, visual tier
- `MachineDefinition`: placement footprint, extraction pattern, power/upkeep, automation rate, network authority behavior
- `FacetNodeDefinition` / progression track: costs, prerequisites, effects as data-driven modifiers
- `BlackMarketOfferDefinition` and rotation tables
- `AudioCueDefinition`, `VisualEffectDefinition`, `InputCommandDefinition`, `QualityPresetDefinition`
- `AchievementDefinition` / leaderboard mapping, isolated from Steam native IDs

Validation tests must detect duplicate IDs, missing localization keys, dangling `Loadable` references, invalid enum/asset references, non-power-of-two chunking mistakes, totals mismatch, excessive root-asset direct references, circular content references, missing provenance files, and save-definition hash changes without migration.

## 8. Scene composition and content loading

### 8.1 Scene strategy

Only `00_Bootstrap.unity` is in the initial Build Profile. It is intentionally tiny: composition root, loading/error UI, platform initialization, content registration.

Everything else loads through the scene-flow abstraction as additive/single scene groups:

- Main menu group: `10_MainMenu`, menu UI, menu lighting/audio.
- Run shell group: `20_RunShell`, shared lobby/fence/black-market markup, persistent player spawn, HUD.
- Chamber groups: environment, gameplay markup, lighting/audio per chamber.
- Co-op overlay: session/avatar/avatar-spawn markup, only when online.
- Test gyms: editor/CI-only validation scenes.

Because chambers are vertically connected, do not assume an upper chamber can unload when the next unlocks. Split static shell geometry from dense/deformable chamber content; visual gem chunks stream by proximity independently of scene loading.

### 8.2 Content directories

Adopt Unity 7 content directories, but contain the risk:

- `IContentCatalog` and `ISceneFlowService` hide all content-directory specifics from gameplay.
- One primary local content root is enough initially; add optional roots only for large independent art/cinematic packs.
- Root assets reference lightweight catalogs and `Loadable<T>`/`LoadableSceneId` entries, not large meshes/textures directly.
- Do not reference URP Global Settings directly from a content root while the Unity 7000.0b2 UUM-166252 crash exists.
- Do not put `Loadable` fields on objects in the Build Profile Bootstrap scene; Unity nulls them in players. Resolve root assets through `ContentLoadManager` after registration.
- Additive scene loads must track handles/load IDs; duplicate `LoadableSceneId` loads can instantiate the same scene twice.
- Preserve a fallback path that can compile the same scenes into Build Profiles if content directories block production in beta. Gameplay code must not notice the switch.

## 9. Input architecture

Use Input System 7.0 with one checked-in `.inputactions` asset and data-driven command mapping.

Initial action maps:

- `Player`: Move (Vector2), Look (Vector2), Sprint, Jump, Interact, PrimaryUse (fire/suck), SecondaryUse/Point, DeployNet, Drop/StoreBag, OpenShop, OpenFacets, Ping/Communicate, Pause
- `UI`: Navigate, Submit, Cancel, Point, Click, MiddleClick, ScrollWheel, Close/Back
- `Spectate/Debug` development-only: debug camera, simulation inspection, chunk overlay, deterministic replay controls

Control schemes: `KeyboardMouse` and `Gamepad`; validate automatic switching and glyph display.

Rules:

- Gameplay consumes high-level timestamped intents from `IInputCommandSource`, not raw `InputAction` callbacks scattered across features.
- Implement a small input-buffer wrapper for interact/primary use/jump. Do not use Input System's initial-state-check option where it conflicts with buffering.
- Persist runtime rebindings separately from run saves, with conflict detection and reset-to-default.
- UI uses Input System UI input integration; gameplay input disables cleanly in menus/shop/fence dialogs without losing buffered pause/cancel behavior.
- Controller support includes dead zones, look sensitivity, aim assist only if design requires it, and complete UI navigation.
- Write `InputTestFixture` tests for extraction hold/cancel, menu pause, rebinding persistence, and control-scheme switching.

## 10. Economy, progression, and authority

Use integer arithmetic everywhere:

- Gem counts: `ulong` logical units.
- Money: integer minor currency units, never float/double.
- Rates: fixed-point or rational units/tick in simulation; floating point is acceptable only in presentation.
- Purchases/sales/pickups are server-authoritative commands with idempotency keys in co-op.
- Shared vault wallet; individual bags. Fencing atomically converts bag contents to wallet value and emits one transaction event.
- Black-market offers are deterministic per run/seed or server-generated; clients never invent stock/prices.
- Facets/carats progression is server-authoritative and saved as earned/spent totals plus node IDs, not as derived mutable duplicates.
- Leaderboard timing starts/stops through explicit authoritative events. Record solo/co-op separately and per chamber/all-three as reference behavior indicates.

## 11. Multiplayer architecture

Use host/server-authoritative Netcode for GameObjects 3.2.1 with Unity Transport 7.x. Use Unity Authentication + Multiplayer Services sessions only behind `INetworkSessionService`; gameplay must not depend directly on Unity Gaming Services or Steam lobby details.

Recommended session model:

- Steam identity/session ticket authenticates the user.
- Unity Sessions/Relay can establish connections initially; Steam friend presence/invites are platform UI concerns behind `IPlatformIdentityService`.
- Four players maximum. Host acts as server. V1 does not promise host migration; if host leaves, end the session cleanly and save host-side state. INFERENCE: host migration can be added later because compressed gem chunks are compact, but do not make it a launch dependency.
- Clients send extraction/tool/purchase intents. Server validates reach, rate, inventory, capacity, and timing.
- Server replicates dirty chunk revisions/patches, wallet/bag snapshots, machine state, rare-gem events, timer, and avatar transforms. It never replicates one object per logical gem.
- Client-side cosmetic prediction may show suction/debris instantly, but authoritative counts/values reconcile from server snapshots.
- Use interest management by chamber/chunk proximity. A player in the lobby need not receive every distant hoard revision.
- Multiplayer Play Mode tests 1 host + 3 clients using parrellel editor instances; CI should cover at least host+1 automated client and performance/pass integration should cover four.

## 12. Save system

Use a versioned binary envelope; do not use `BinaryFormatter`.

Recommended envelope:

```text
magic[8] = "VGEMSAVE"
formatVersion u16
schemaVersion u16
flags u32
createdUnixUtc i64
buildId fixed-length utf8 or hash
contentDefinitionHash u64
payloadLength u32
payloadCrc32 u32
headerCrc32 u32
payload = compressed binary save document
```

Payload contents:

- profile/slot identity and save timestamp
- run mode (solo/co-op), authoritative seed, generation version
- per-vault: definition id/hash, target total, remaining total, mutated chunk records, sparse rare-gem records, unlock state
- shared wallet, transaction ledger hash, black-market stock state, owned tools/machines
- per-player bag/capacity/progression for co-op participants where design requires persistence
- facets/carats earned/spent, statistics, timer/leaderboard eligibility
- migration metadata

Chunk persistence strategy:

- Regenerate pristine vaults deterministically on load.
- Persist only mutated chunk arrays/revisions plus sparse entities. Initially unmodified chunks cost nothing.
- Prefer chunked compression/RLE/delta encoding; exact compression codec must be stdlib/portable unless a dependency is justified. GZip/Deflate is acceptable initial INFERENCE because save payloads should be small.
- Capture an immutable snapshot at a fixed simulation tick, copy it to managed/native serialization buffers, then compress/write off the rendering hot path. Do not access Unity objects from background threads.

Reliability:

- Platform Toolkit save commits are atomic; use them where available. Local/dev fallback writes temp file + checksum + atomic replace and retains one previous backup.
- Detect corruption/truncation/hash mismatch and recover to backup or a clean-state prompt; never silently erase progress.
- Migration chain is pure functions `vN -> vN+1` with golden binary fixtures tested in CI.
- Steam Cloud is an backend implementation detail behind `ICloudSaveBackend`; its 100 MiB per-save cap is far above expected compressed size.
- Autosave on bag deposit, purchase, chamber unlock, periodic dirty threshold/time interval, and graceful quit. Separate user settings/rebindings from run saves.

## 13. URP/rendering, UI, and audio architecture

### Rendering

- Use one URP asset per quality tier, RenderGraph-compatible custom passes, and centralized quality application.
- Use SRP Batcher-compatible materials. Avoid per-instance `MaterialPropertyBlock` patterns that break batching at scale; prefer structured buffers/instancing-aware shaders.
- Small-mesh culling is appropriate for gem chips, but validate threshold so visible surface does not pop.
- Do not build final look around beta-only rendering behavior; isolate custom passes and shader includes so URP beta upgrades are reversible.
- Gem sparkle/depth: use original shader treatment emphasizing transmission-like color, glints, dust motes, ambient occlusion in crevices, and scale cues. Do not imitate exact copyrighted textures/meshes.
- Start with Shuriken/pooled simple particles for broad compatibility. Add VFX Graph only behind a quality/feature flag after GPU profiling proves benefit.

### UI

- HUD/menus/shop/facets/leaderboards: UI Toolkit runtime with data binding and localization.
- Keep view models immutable and presentation-only; UI sends commands to services.
- UI Toolkit has no lit world-space UI support. For lit diegetic boards/screens, use custom generated meshes or TextMeshPro/uGUI world-space components deliberately isolated in presentation.
- Accessibility is architecture, not polish: scalable text, high-contrast mode, colorblind-safe gem-type iconography, remapping, controller navigation, photosensitivity-reduced flash/sparkle option, screen-space shake toggle.
- Build a UI testbed scene and use UITK Test Framework evidence/screenshot comparison where practical.

### Audio

- Central `IAudioPlaybackService` with mixer groups Master/Music/Ambience/SFX/Tools/UI/Voice.
- Tool loops are continuous parameterized audio sources, not one-shot spam; extraction intensity controls pitch/filter/layering.
- Audio listener management is centralized for scene additive loading and multiplayer avatars.
- Bloodshot may generate original foley/music beds offline, but shipped assets must have provenance/licensing records. Do not copy the reference game's audio.

## 14. Bloodshot integration boundary

Recommended production flow:

1. Pin a Bloodshot commit/version and Blood `0.0.30` in `Tools/Bloodshot/README` or lock file.
2. Build Bloodshot in an Ubuntu 24.04 container. Include clang-20, C23 `#embed` support, FFmpeg 8.x + libavfilter dev/runtime libraries, FreeType/font dependencies, Vulkan/glslc/wgpu-native, libGLU, libexif, and pinned `SOURCE_DATE_EPOCH`/cache settings as needed. VERIFIED operational gotchas from parallel Bloodshot setup work: run the container as the host UID/GID rather than root so bind-mounted `pkg/`/`.toolchain` ownership does not break Blood cache checks, and use a clang shim if FFmpeg lives outside system include/link paths because Blood strips `CPATH`/`C_INCLUDE_PATH` when invoking clang.
3. Author original films/procedural assets inside that checkout because 0.1.x requires local workspace packages.
4. Run `./scripts/bloodshot check` and film-specific `verify` before rendering. Treat `CLEAN` verification and deterministic output hashes as gate evidence.
5. Export approved runtime-ready artifacts: GLB meshes/scenes, PNG/EXR textures/HDRs, WAV audio, and platform-appropriate video files.
6. Import GLB through glTFast 6.21.0 or convert offline if importer validation fails. Textures/materials are remapped to URP materials through a documented importer/validator; do not rely on automatic material fidelity.
7. Copy only final artifacts and provenance manifests into `Assets/Game/...`. Do not copy Bloodshot source, toolchains, FFmpeg, native viewer binaries, cache folders, or examples wholesale.
8. Record generator commit, command, input hash, output hash, license/creator, and intended usage in a provenance JSON sidecar. CI rejects generated assets without it.
9. Use Bloodshot for original cinematics, procedural gem/environment studies, motion-graphic stingers, textures/HDRs, and audio experiments. Unity remains the runtime compositor/simulator.
10. Cache rendered artifacts in CI and regenerate only when inputs change; most implementation agents should never need a Bloodshot-capable machine.

## 14.1 Package baseline

Use the versions Unity resolves for `7000.0.0b2` as the lock baseline; commit `Packages/manifest.json` and upgrade packages only in isolated integration PRs. Recommended direct dependencies:

| Package | Baseline/version policy | Role |
|---|---:|---|
| `com.unity.render-pipelines.universal` | `18.0.0` core | URP/RenderGraph rendering |
| `com.unity.inputsystem` | `7.0.0` core | input actions, rebinding, control schemes |
| `com.unity.localization` | `1.7.0` core | UI/string localization and pseudo-localization tests |
| `com.unity.test-framework` | `2.2.0` core | EditMode/PlayMode tests |
| `com.unity.test-framework.performance` | `7.0.0` core | benchmark measurements |
| `com.unity.multiplayer.playmode` | `2.1.0` core, dev/test use | local multi-instance multiplayer testing |
| `com.unity.memoryprofiler` | `1.5.1` core, diagnostic use | memory regression capture/analysis |
| `com.unity.ugui` | `2.1.1` core, only if needed | TextMeshPro/world-space text fallback; not primary HUD |
| `com.unity.netcode.gameobjects` | `3.2.1` released | server-authoritative co-op replication |
| `com.unity.services.multiplayer` | `2.4.1` released | sessions/lobby/relay coordination behind adapter |
| `com.unity.services.authentication` | `3.9.1` released | Steam identity/session ticket behind adapter |
| `com.unity.cloud.gltfast` | `6.21.0` released | Editor import of Bloodshot GLB artifacts |
| `com.unity.platformtoolkit` | `1.3.0` if Unity Pro is available | cross-platform account/achievement/save abstraction |
| `com.unity.platformtoolkit.steam` | `1.3.0` if Unity Pro is available | Steam platform implementation |
| `com.unity.steamworks-api` | version resolved by Platform Toolkit | low-level Steam callbacks/leaderboards/native bridge |

Do not initially depend on full Entities, VFX Graph, third-party DI, or arbitrary Asset Store plugins. Entities can be re-evaluated after beta stabilization; VFX Graph is optional only after profiling; Shuriken/pooled meshes cover the first vertical slice. Unity Transport is normally resolved through Netcode rather than pinned independently. Platform Toolkit/Steam package versions must be validated as a set because documentation currently mentions both Steamworks SDK 1.64 compatibility for Platform Toolkit and SDK 1.65 support for Steamworks API 1.1.0.

## 15. Automated testing strategy

### EditMode tests

- generation totals exact for all three chambers and deterministic across repeated runs/platforms
- layer mass conservation: extraction + remaining + invalid/rejected mass accounting never creates/destroys units except documented sink rules
- chunk boundary settling determinism and stable checksums
- bag/fence/purchase arithmetic, capacity, overflow, shared-wallet transaction idempotency
- progression prerequisites and modifier calculation
- save roundtrip, migration chain, corruption recovery, content-hash mismatch behavior
- catalog validation: duplicate IDs, missing localization, dangling assets, invalid input bindings
- content validation: no large direct root references, circular references, forbidden URP Global Settings root path, missing provenance
- static-state scan or approved-reset audit for fast Play mode

### PlayMode tests

- bootstrap → menu → solo run scene-flow smoke
- player walks on static geometry and generated gem heightfield without tunneling/jitter
- hands/vacuum/net extraction changes exact logical count and dirty chunks
- visual proxy revision catches up with authoritative revision; cosmetic prediction reconciles
- fence transaction and black-market purchase through real UI/input path
- save/autosave/reload mid-run preserves exact remaining totals and economy state
- multiplayer host+client: join, extract, reconcile bag/wallet, disconnect cleanly
- pause/menu input mode transitions and rebind persistence

### Performance tests

Use Performance Testing API 7.0.0 in editor and development players. Scenarios:

- bare hands at vault start
- upgraded vacuum + machines in strongroom
- four players, cargo nets/drones/machines in hoard endgame
- large collapse propagation across chunk boundaries
- chamber unlock transition and content streaming
- autosave snapshot/compression
- menu/HUD with rapidly changing counters
- steady-state allocation test for simulation/presentation loop

Do not claim rendering performance from `-nographics` runs. Use a GPU-capable benchmark runner for real frame capture; use headless CI for logic/build correctness.

### Validation gates

Every integration PR should run: compile, EditMode tests, validation tests, fast smoke scene load, and formatting/static checks. Nightly: player PlayMode tests, performance baseline, content build, Bloodshot verify for changed generated assets, packaging smoke. Release candidate: Windows CoreCLR + IL2CPP builds, Steam backend smoke, cloud-save roundtrip, achievements/leaderboards, four-player soak.

## 16. CI/batchmode build

Use a pinned editor install and committed project settings/manifest. Minimum commands conceptually:

```sh
unity-editor -batchmode -quit -projectPath "$PROJECT" \
  -runTests -testPlatform EditMode \
  -testResults "$RESULTS/editmode.xml" -logFile "$LOGS/editmode.log"

unity-editor -batchmode -quit -projectPath "$PROJECT" \
  -runTests -testPlatform PlayMode \
  -testResults "$RESULTS/playmode.xml" -logFile "$LOGS/playmode.log"

unity-editor -batchmode -quit -projectPath "$PROJECT" \
  -executeMethod VaultGame.Editor.BuildCommand.BuildAll \
  -logFile "$LOGS/build.log"
```

`BuildAll` should be explicit project code that:

- validates catalogs/content/provenance first
- builds the content directory with `BuildPipeline.BuildContentDirectory`
- builds the Windows player through a named Build Profile/`BuildPipeline.BuildPlayer`
- copies content output beside the player exactly as runtime registration expects
- emits machine-readable build report, artifact hashes, version/changeset, editor version, scripting backend, and test status

CI matrix recommendation:

1. Linux headless compile + EditMode + validation; fast gate.
2. Linux headless PlayMode where graphics/input caveats are understood; no visual performance claims.
3. Windows self-hosted runner: build and launch smoke, input/Steam integration, performance captures.
4. Optional GPU benchmark runner: render/performance tests.
5. Bloodshot asset job: Ubuntu 24.04 container, only when pipeline inputs change.

Licensing/environment caveat: Unity's official headless Linux editor container path requires a floating license and Ubuntu x86_64; do not design CI around Personal/named-user activation. Windows/macOS cross-build modules there are CoreCLR-only, so IL2CPP validation needs suitable native runners/modules.

## 17. Parallel-agent integration boundaries

Ownership matrix:

| Area | Owning agent/team | May edit | Must not edit without integration lead |
|---|---|---|---|
| Contracts/catalogs/bootstrap/project settings | Integration lead | Contracts, Config types, App, Build | — |
| Gem mass simulation | Simulation agent | GemField/Runtime, simulation tests | Presentation/UI/Netcode assemblies |
| Gem rendering/VFX | Rendering agent | GemField/Presentation, URP shader/pass assets | Authoritative simulation state |
| Player/controller/input | Player agent | Player feature, input wrappers/tests | Raw input use in unrelated features |
| Tools/machines | Tools agent | Tools/Machines features | Economy wallet internals |
| Economy/facets/black market | Progression agent | Economy/Progression features | Gem simulation internals |
| Save/cloud/platform | Platform agent | Save/PlatformSteam/Infrastructure save | Gameplay command semantics |
| Multiplayer/session/replication | Network agent | Coop/Networking | Authoritative rules hidden inside NetworkBehaviours |
| UI/HUD/accessibility | UI agent | UI/Accessibility/features and UI scenes | Direct simulation mutation |
| Audio | Audio agent | Audio feature/mixers/cues | Asset provenance policy |
| Environment/art | Art agent | Environment scenes/art prefabs | Gameplay markup/contracts |
| Bloodshot assets | Pipeline agent | Tools/Bloodshot, generated artifacts/provenance | Unity runtime dependencies |
| QA/performance/build | QA/build agent | Tests, CI, benchmark harness | Feature implementation ownership |

Hard rules for parallel implementation:

- Contracts are append-only during a milestone. Breaking changes require integration-lead approval and a migration note.
- No direct cross-feature compile-time references. Compose through `VaultGame.App` and Contracts.
- One owner per scene/prefab root. Cross-discipline changes happen through nested prefab variants or clearly owned markup objects.
- No global statics, singletons, `FindObjectOfType`, scene-name stringly-typed coupling, or asset-name runtime identity.
- Feature flags belong in data/capability definitions, not `#if` branches scattered through gameplay.
- Every feature lands with EditMode tests and at least one integration/PlayMode proof for its public contract.
- If an agent needs a shared service that does not exist, it proposes a Contracts addition rather than implementing a private global workaround.
- Agents may not copy reference-media assets. Mechanics inspiration is allowed; expression/branding/assets are not.

## 18. Implementation order

1. Integration lead creates empty Unity 7000.0b2 project, pins editor/build profiles/packages, establishes asmdef skeleton and Contracts freeze process.
2. Build validation + CI compile/test harness before gameplay implementation.
3. Gem generation model and exact-count validation for all three chambers.
4. Minimal graybox player + gem surface sampler + hands extraction + exact count UI.
5. Chunked instanced renderer and cosmetic feedback proof at hoard scale.
6. Save snapshot/load proof with mutated chunks and migrations.
7. Economy/fence/bags/black-market data loop.
8. Co-op host/client authority proof with 2 then 4 players.
9. Chamber unlock/vertical scene composition and content-directory build.
10. Steam platform abstraction: identity, cloud saves, achievements, leaderboards.
11. UI/accessibility/audio/art vertical slice.
12. Bloodshot-generated original assets integrated behind provenance validation.
13. Performance soak, beta-upgrade contingency validation, release-candidate hardening.

## 19. Key unresolved decisions for integration lead

- Whether Unity Pro/Platform Toolkit is available. If not, implement the same platform interfaces with Steamworks API/Steamworks.NET and local cloud fallback; do not let this choice leak into gameplay.
- Whether Unity Sessions/Relay is acceptable as a dependency for Steam-friend co-op, or whether direct Steam networking is required. Keep `INetworkSessionService` narrow enough to swap.
- Exact visual target device and frame-rate budget. Recommended initial INFERENCE: 1080p60 on a mid-range Windows GPU and playable Steam Deck-class performance, with scalability rather than fixed ultra settings.
- Whether content directories survive beta validation. If UUM-166252 or successor issues block progress, use the abstraction fallback to Build Profile scenes without changing gameplay.
- Host migration: explicitly out of V1 unless parent studio overrides.

## 20. Primary sources

- Steam reference page: https://store.steampowered.com/app/5601470/I_Found_A_Vault_Full_Of_Gems_So_Now_Im_Stealing_Every_Single_One/
- Reference video supplied by user: https://www.youtube.com/watch?v=Z7eKZv9WO68
- Unity 7000.0.0b2 beta release notes: https://unity.com/releases/editor/beta/7000.0.0b2
- Unity CoreCLR scripting backend: https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/scripting-backends/coreclr
- Unity .NET profile support: https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-profile-support
- Unity CoreCLR upgrade/incompatibility guide: https://discussions.unity.com/t/path-to-coreclr-2026-upgrade-guide/1714279
- Unity CoreCLR/.NET status update: https://discussions.unity.com/t/coreclr-scripting-and-net-update-october-2026/1738338
- Unity content directories: https://docs.unity.com/en-us/engine/7000.0/manual/assets-and-media/assets-managing-runtime/content-directories/introduction
- BuildContentDirectory API: https://docs.unity.com/en-us/engine/7000.0/script-reference/unityeditor/buildpipeline/buildcontentdirectory
- Unity headless editor/container requirements: https://docs.unity3d.com/7000.0/Documentation/Manual/headless-editor/docker-requirements-reference.html
- Unity Input System 7.0: https://docs.unity3d.com/Packages/com.unity.inputsystem@7.0/manual/setting-up-input.html
- Unity object pooling: https://docs.unity.com/en-us/engine/7000.0/manual/analysis/performance-memory/managed-memory/optimizing-code-managed-memory/reusable-code
- Unity Performance Testing 7.0: https://docs.unity3d.com/Packages/com.unity.test-framework.performance@7.0/manual/index.html
- Graphics.RenderMeshIndirect: https://docs.unity.com/en-us/engine/7000.0/script-reference/unityengine/graphics/rendermeshindirect
- Unity modular ScriptableObject architecture guidance: https://unity.com/how-to/architect-game-code-scriptable-objects
- Unity Authentication Steam sign-in: https://docs.unity.com/en-us/authentication/platform-signin/steam
- Unity Multiplayer Services sessions: https://docs.unity.com/en-us/mps-sdk/sessions
- Platform Toolkit overview/saving/Steam details: https://docs.unity3d.com/Packages/com.unity.platformtoolkit@1.2/manual/index.html and https://docs.unity3d.com/Packages/com.unity.platformtoolkit.steam@1.3/manual/platform-details.html
- glTFast editor import: https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.21/manual/ImportEditor.html
- Bloodshot repository/docs: https://github.com/anomalyco/bloodshot
- Enter Play mode without code reload/static state: https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/code-reload-serialization/code-reload/code-reloading-editor/domain-reloading
- Burst HPC# support/exceptions: https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/script-compilation/burst/csharp-language-support/csharp-hpc-overview and https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/script-compilation/burst/compilation/warnings
- Platform Toolkit atomic save files: https://docs.unity3d.com/Packages/com.unity.platformtoolkit%401.0/manual/savedata/manage-save-files.html
- Content-directory scene loading: https://docs.unity.com/en-us/engine/7000.0/manual/assets-and-media/assets-managing-runtime/content-directories/scenes
