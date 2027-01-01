# Architecture and Parallel-Agent Ownership

## Product targets

- Unity `7000.0.0b2` or newer Unity 7 beta.
- Linux editor/player validation first; Windows/macOS portability preserved.
- URP realtime rendering.
- Deterministic, data-driven gameplay simulation that can be fast-forwarded for tests.
- Bloodshot-generated original cinematics/key art integrated as game/media assets.
- No copyrighted reference assets.

## High-level design

The game is split into a deterministic simulation core and presentation adapters.

- **Simulation core** owns gem counts, lodes, bag contents, money, tools, upgrades, progression, achievements, geodes, facets, machines, drones, save data, and time acceleration. It must be testable without rendering.
- **World presentation** owns chunked visual representation, instancing, procedural meshes, lighting, excavation animation, particles, audio triggers, camera feedback, and interactive props.
- **UI** observes simulation state through events/snapshots. It never owns progression rules.
- **Netcode** synchronizes simulation commands and compressed world-state deltas. Rendering remains client-side.
- **Bloodshot** is an offline media pipeline, not the runtime engine. It produces original cinematic MP4/still/key-art assets and possibly GLB/reference meshes for Unity consumption.

## Critical technical constraint: millions of gems

Do not create one GameObject per gem.

Use a hybrid statistical + explicit representation:

1. **Virtual gem ledger** tracks exact counts per chamber, layer, lode, and spatial chunk. This is the source of truth for completion and economy.
2. **Chunked visual density fields** decide how many gems are visible in each surface chunk and where.
3. **GPU-instanced/procedural gem clusters** render a bounded visible subset (target tens of thousands, not millions) using indirect instancing, LOD, frustum culling, and density-aware respawning.
4. **Explicit interactive props** are used only for rare gems, geodes, drones, nets, machine parts, and hero pickups.
5. Excavation converts virtual counts into visible localized craters/erosion and collection streams. As chunks empty, they permanently lower/remove density.
6. The exact completion counter can reach 100M while draw instances stay bounded.

## Namespace and folder ownership

Parallel agents must stay inside their assigned namespace/folder unless integrating through documented interfaces.

| Area | Folder / namespace | Owns | Must not own |
|---|---|---|---|
| Core | `Assets/Scripts/Runtime/Core`, `StealEveryGem.Core` | service locator, event bus, deterministic clock, save envelopes, game bootstrap | gameplay tuning, rendering |
| Data | `Assets/Scripts/Runtime/Data`, `StealEveryGem.Data` | ScriptableObject definitions for gems, tools, bags, upgrades, vaults, achievements | runtime state mutation |
| World simulation | `Assets/Scripts/Runtime/World`, `StealEveryGem.World` | vault generation, lodes, gem ledger, chunked density, excavation logic | UI, player input |
| Player | `Assets/Scripts/Runtime/Player`, `StealEveryGem.Player` | first-person controller, camera, interaction targeting, tool handling/feel | economy rules |
| Economy | `Assets/Scripts/Runtime/Economy`, `StealEveryGem.Economy` | wallet, fence, black market, prices, upgrades, bags | visuals/UI widgets |
| Progression | `Assets/Scripts/Runtime/Progression`, `StealEveryGem.Progression` | layers, vault transitions, quests, achievements, facets, rares, geodes | low-level rendering |
| Machines | `Assets/Scripts/Runtime/Machines`, `StealEveryGem.Machines` | tube ports, intake bells, chutes, drones, phantoms, lift, floor fences | basic player controller |
| UI | `Assets/Scripts/Runtime/UI`, `StealEveryGem.UI` | HUD, menus, boards, prompts, accessibility presentation | simulation source of truth |
| Audio | `Assets/Scripts/Runtime/Audio`, `StealEveryGem.Audio` | music/adaptive audio, mixer, procedural/source-clean clips, foley triggering | progression rules |
| VFX | `Assets/Scripts/Runtime/VFX`, `StealEveryGem.VFX` | gem streams, sparkles, impact feedback, screen shake, hatch reveal | economy state |
| Netcode | `Assets/Scripts/Runtime/Netcode`, `StealEveryGem.Netcode` | co-op protocol, authority, synchronization, session shell | single-player rules duplication |
| Testing | `Assets/Scripts/Runtime/Testing`, `Tests` | bots, simulation fast-forward, benchmarks, validation utilities | shipping gameplay cheats |
| Editor tooling | `Assets/Scripts/Editor`, `StealEveryGem.Editor` | scene bootstrap, validation, build commands, asset generation | runtime rules |

## Integration contracts

- State changes flow through typed simulation events; presentation layers subscribe but do not mutate.
- Every system must expose a serializable snapshot or explicit non-save rationale.
- Every numeric tuning value belongs in data assets or a clearly documented constants file.
- All random world variation uses seeded deterministic RNG.
- Runtime code must not depend on editor assemblies.
- Public APIs use XML documentation only where behavior is non-obvious.
- No fake controls, dead buttons, or placeholder-only implementations.

## Parallel implementation lanes

The first implementation wave should use these independent branches:

1. `feature/core-foundation` — bootstrap, events, save, deterministic time, game state shell.
2. `feature/data-tuning` — gem/tool/bag/vault/upgrade definitions and initial balance tables.
3. `feature/world-ledger` — vault generator, chunk/lode model, exact gem ledger, excavation simulation.
4. `feature/player-feel` — first-person controller, interaction, tool viewmodels, camera feedback.
5. `feature/economy-shop` — fence, black market, bags/upgrades, wallet.
6. `feature/progression-content` — quests, achievements, layers, facets, rare gems, geodes.
7. `feature/machines-automation` — drones, phantoms, bells, chutes, tube ports, lift/floor fences.
8. `feature/ux-hud` — HUD, menus, boards, prompts, settings/accessibility.
9. `feature/art-rendering` — procedural gem meshes/materials, instanced rendering, vault environment, lighting.
10. `feature/audio-identity` — procedural/source-clean music/foley and adaptive audio shell.
11. `feature/vfx-feedback` — collection streams, particles, impacts, reveals, screen feedback.
12. `feature/netcode-coop` — co-op architecture/prototype isolated behind interfaces.
13. `feature/qa-automation` — fast-forward harness, tests, benchmarks, validation bots.
14. `feature/bloodshot-cinematic` — original intro/trailer/key-art pipeline and generated media integration.

## Merge rules

- Each lane opens a focused PR or pushes a branch with a machine-readable completion report.
- Integration lead reviews, compiles, resolves conflicts, and merges in dependency order: core/data → world/economy/player → progression/machines → art/UI/audio/VFX → netcode/QA/media.
- Shared files (`manifest.json`, bootstrap, scene, project settings) are integration-lead-owned unless a task explicitly says otherwise.
- Agents must avoid editing another lane's folder. If they need a contract changed, report it in structured output instead of silently editing it.

## Validation gates

Minimum before merge:

- Unity batchmode/import compile succeeds (once licensing permits).
- EditMode tests pass.
- No compiler warnings introduced unless pre-existing and documented.
- Fast-forward simulation smoke test reaches first sale without rendering.
- Performance capture or rationale for high-cost systems.

Release gate adds:

- Full playable loop: start → gather → sell → upgrade → deeper layer → vault completion → hatch → strongroom.
- Menus/settings/save/load tested.
- Recorded gameplay evidence.
- Profiling at heavy automation scale.
- Bloodshot cinematic still/video inspected visually.
