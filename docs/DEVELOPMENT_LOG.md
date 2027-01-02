# Development Log and Prioritized Backlog

## 2027-01-02 — Integrated multi-chamber vertical-slice checkpoint

### Completed in this checkpoint

- Merged all 12 specialist implementation lanes into the playable integration branch: modular core services, exact economy, world ledger, player input/tools, machine automation topology, progression/achievements, advanced audio, UI, VFX, world generation, co-op netcode foundations, and Bloodshot cinematic integration sources.
- Merged the full functional FACETS implementation: 3 boards, 20 stones, 416 cuts, exact documented carat budgets, chamber-gated Strongroom/Hoard boards, permanent deterministic effects, board UI, and exact save validation.
- Merged the adversarial multi-chamber QA harness and two integrity waves. Unity EditMode is currently 316/316 after merging modular runtime composition.
- Implemented chamber descent through the rope anchor, one-way Vault → Strongroom → Hoard progression, chamber-specific gem populations/colors/density, hatch gating from fenced rather than merely extracted ledgers, and final completion only after all three chambers are fenced.
- Hardened save integrity: exact per-gem conservation, chamber ownership of gem types, capacity bounds, future-chamber exclusion, malformed burst arrays, legacy visual snapshots, cross-chamber visual metadata, and duplicated unfenced gems in completed chambers are rejected atomically.
- Implemented click-tool independent cooldowns and fractional carry, hold-tool stream extraction, exact burst/cooldown persistence, and accumulator reset on bag fill/extraction interruption.
- Merged procedural vault presentation upgrade: Forward+-aware custom lighting, vault dressing geometry, stained glass/architectural detail, station silhouette improvements, per-gem visual variation, and CPU-renderer quality scaling.
- Merged modular vertical-slice composition: foundation catalog/event runtime, toolbelt adapter, audio event adapter, camera-feel adapter, HUD presenter, vault layout anchor adapter, and tool-use bridge while preserving `PlayableCore.GameSimulation` as authoritative.
- Prevented the isolated UI lane from starting a second title-menu runtime beneath the integrated playable player.
- Linux player build succeeds after the runtime-composition merge at roughly 407 MiB uncompressed; live player validation is the next gate.

### Active integration lanes not yet merged

- Bloodshot cinematic production/package validation (`feature/bloodshot-cinematic-pipeline`).
- First machine automation gameplay loop (`feature/machine-automation-gameplay`).
- Objective/rare-content progression slice (`feature/progression-content-slice`).
- Advanced adaptive audio integration (`feature/adaptive-audio-integration`).
- FACETS balance fast-forward pass (`feature/facets-balance-pass`).

### Current honest risks

- The merged presentation upgrade is compile/test green but has not yet been visually validated in the actual Unity player on this machine.
- The modular runtime composition is EditMode green but still needs real input/audio/save/play validation in the Linux player.
- Advanced specialist services are present and tested in isolation, but many remain dormant until machine/progression/audio/cinematic integration lanes land.
- Strongroom/Hoard share the same room architecture rather than distinct physical chambers.
- Machine cargo is not yet part of the playable-core save invariant; when machine transport becomes active, its in-transit payload state must be represented explicitly in save validation.
- llvmpipe input latency and presentation cost remain the central performance threats; no GPU is attached to this environment.

## 2027-01-01 — Session kickoff

### Completed

- Established repository and initial ownership architecture.
- Downloaded and analyzed ten Steam screenshots, the 30-second official gameplay trailer, and four official Steam gameplay loops.
- Extracted all 38 achievement names/descriptions and high-confidence mechanics evidence into `docs/TARGET_MECHANICS_MATRIX.md`.
- Confirmed core structure: three chambers (1M/10M/100M), fifteen gem types, nine tools, 44 loot bags, FACETS carat upgrades, rare gems, geodes, intake bells, floor chutes, phantoms/drones, floor fences, lift, teleport buttons, solo/coop leaderboards, and 38 achievements.
- Unity Hub sign-in/deep-link was repaired by registering the AppImage `unityhub://` handler; Unity Personal entitlement/license is now provisioned locally.
- Unity 7000.0.0b2 batchmode compile now exits 0.
- Linux development player build now succeeds through `Tools/unity_batch.sh build-linux`; output is `Builds/Linux/StealEveryGem.x86_64` and the player data payload is about 423 MB before compression/packaging.
- Bloodshot `verify copper_relay` is CLEAN in the pinned Ubuntu 24.04/Clang 20/FFmpeg 8.1/wgpu-native Docker environment.
- Launched 12 independent research/design subagents covering mechanics, economy, visuals, UI, Unity architecture, large-scale rendering, Bloodshot, audio, multiplayer, content, QA, and creative direction.
- Launched 8 targeted deep-research agents for community/video evidence, economy inference, FACETS, machine systems, Unity 7 beta APIs, procedural art, and procedural audio.
- Launched 8 independent implementation-spike agents for gem rendering, vault architecture, player feel, economy, audio synthesis, cinematics, UI, and QA harness on isolated branches.
- Core-foundation implementation is in progress on its own branch ahead of the staged 12-lane implementation fan-out.
- Targeted deep research completed 8/8 and is integrated under `docs/research/deep`; it corrected FACETS structure to 3 boards / 20 stones / 416 cuts, refined exact bag/tool/economy anchors, machine behavior, video-derived pacing, procedural art direction, audio architecture, and Unity 7 Linux constraints.
- `feature/core-playable-prototype` now contains a deterministic pure-C# economy/ledger oracle with exact 15-gem, 9-tool, 44-bag, 1M/10M/100M structure and 10/10 passing Unity EditMode tests. It is an independent correctness oracle, not the final service architecture.
- `integration/core-foundation` merges the foundation contracts into current main, moves foundation tests into Unity-visible `Assets/Tests`, corrects first-pass data anchors from deep research, compiles in Unity 7000.0b2, and passes 20/20 Unity EditMode tests.

- `feature/vault-presentation-v2` adds the procedural vault dressing (`VaultPresentation`, `VaultDressingGeometry`, `VaultSurfacePalette`). `SEG_ProceduralSimpleLit` now uses URP's Forward+ light loop; before this, station, pendant and skylight lights had no effect on it in the PC renderer. Hardware and software-renderer budgets live in `VaultPresentationProfile`. It was authored without a Unity license: Unity batch compile, EditMode/PlayMode runs and a player build are still required.

### Current priorities

1. Use validated `integration/core-foundation` as the integration base, validate compile/tests/build, and repair contract issues immediately.
2. Integrate the best implementation-spike branches into a coherent first playable rather than accepting every spike wholesale.
3. Implement deterministic virtual-gem ledger and scalable visual-density prototype.
4. Implement first playable loop: move/look → gather → fill bag → fence → money → black-market upgrade.
5. Build first-pass vault environment matching the observed fantasy without copying assets.
6. Produce original Bloodshot cinematic/media source and verify it in Docker.
7. Integrate research outputs into balance/content backlog.

### Brutally honest initial risk register

| Risk | Severity | Mitigation |
|---|---:|---|
| Unity Personal licensing may block headless/Linux validation | Critical | Install first, attempt normal editor activation, request Unity Hub credentials only if unavoidable |
| Unity 7 beta APIs/package versions may be unstable | High | Pin exact beta, keep packages minimal, isolate API use, document breakage |
| 100M gem fantasy cannot be literal realtime objects | Critical | hybrid exact ledger + bounded instanced visual density |
| Parallel agents may conflict in shared files | High | strict folder/namespace ownership and integration-lead merges |
| Bloodshot Linux dependency chain is fragile | High | Dockerized Ubuntu 24.04 environment with pinned FFmpeg/wgpu/Clang |
| Procedural audio/art may feel cheap | High | iterative screenshots/playtests, art direction agents, Bloodshot cinematics, strong feedback systems |
| Multiplayer may consume disproportionate time | Medium | isolate behind interfaces; ship single-player first, then co-op prototype |
| Long incremental progression is hard to test | High | deterministic simulation fast-forward, cheatless bot harness, milestone soak tests |

## Living backlog

### P0 — required for first playable

- Unity project settings, URP, input, assembly definitions, editor build hooks.
- Deterministic clock/RNG, event bus, save envelopes, game bootstrap.
- Vault profile data: chamber definitions, gem definitions, layer ordering, starting balance.
- Virtual gem ledger with exact count tracking and chunked spatial density.
- First-person controller and interaction targeting.
- Bare hands and bucket collection implementations.
- Bag capacity/inventory abstraction.
- Fence sale flow and wallet.
- Black market with first upgrades.
- Basic HUD: money, carats, bag, prompt, objective, hotbar.
- Basic circular vault pit, upper lobby, railing, lighting, procedural gem surface.
- Save/load.
- EditMode simulation tests.

### P1 — required for faithful recreation

- Suitcase, gem vac, backpack vac, cargo net.
- Layer/lode terrain transitions and excavation craters.
- Quests/objective feed and achievement service.
- FACETS board + carats economy.
- Rare gems and display case.
- Hatch opening, rope descent, strongroom generation.
- Procedural gem shaders, color scripting, light/rail/architecture dressing.
- Collection arcs/streams, sparkles, impact sounds, screen feedback.
- Main menu/pause/settings/accessibility.
- Adaptive audio and source-clean generated foley/music.
- Performance benchmark for dense gem rendering.

### P2 — full scope

- Net launcher, tube lance, laser pointer/drone targeting.
- Tube ports, 16 intake bells, 64 floor chutes.
- Six drones, six phantoms, floor fences, cargo lift.
- Geodes and cracking interactions.
- Hoard generation and late-game automation scale.
- All 38 adapted achievements.
- Leaderboards/local offline ghosts.
- Online co-op prototype for up to four players.
- Bloodshot intro cinematic, completion cinematic, trailer/key art.
- Speedrun timer/whole-heist mode.

### P3 — quality beyond recreation

- Dynamic events/lodes and secret interactions.
- New Game Plus/challenge mutators.
- Advanced accessibility and remapping.
- Photo mode/storefront capture mode.
- Spectacular chain reactions and signature viral moments.
- Multiple independent critique passes and bug-hunt passes.
