# Ruthless QA and Automation Plan — Vault-Scale Incremental Heist Recreation

Status: production-ready design brief for the integration lead. It is a plan only: no implementation, no copied art/audio/video/logos/assets. Facts marked **verified** are directly supported by the cited sources; facts marked **inference** are engineering judgments or calculations.

## 0. Executive position

Build the game as a deterministic, auditable ledger first and a visual game second. The winning QA strategy is:

1. **Never represent 111,000,000 logical gems as individual authoritative entities.** Use exact aggregate counts in deterministic spatial cells/layers, materialize only a bounded active set for interaction/rendering, and reconcile that set back to aggregate counts. Unity Entities documentation says chunks are 16 KiB and hold at most 128 entities; even before component overhead, 111M entities would require roughly 14.2 GB of chunk storage at theoretical perfect packing (**inference from verified Unity facts**). Fragmentation makes the real number far worse.
2. **Use one simulation implementation everywhere.** Live play, fast-forward, bot playtests, multiplayer authority, replay validation, save verification, and performance soak must execute the same deterministic simulation code. No test-only duplicate logic.
3. **Make every failure reproducible.** Every automated failure must emit a replay/seed/tick/hash, a machine-readable report, relevant screenshots/video/profiler data, and a one-command reproducer.
4. **Do not let implementers grade their own work.** Independent QA agents own adversarial validation. Integration merges only when evidence artifacts pass the gates.
5. **Exploit Bloodshot where it is strong, not as a runtime dependency.** Use it for deterministic cinematics/store visuals and its CPU-verify-then-render/QA discipline. Bloodshot is explicitly early `0.1.0`, targets Blood `0.0.30`, and warns of no backward compatibility before `1.0`.

## 1. Verified anchors and direct implications

| Verified fact | QA implication |
|---|---|
| Unity 7.0 is documented as `7000.0` beta; Unity warns beta releases may be less stable and recommends backups. | Pin exact editor and package revisions; require backup/snapshot before upgrades; isolate engine-upgrade validation from feature PRs. |
| Unity Test Framework is a core package using a custom NUnit 3.5 and supports EditMode/PlayMode tests in the Editor, command line, or code. | All gameplay logic gets NUnit/UnityTest coverage; CI uses command-line runs and NUnit XML artifacts. |
| Unity 7000.0 UTF command-line supports `-testPlatform`, `-testResults`, categories/filters, `-randomOrderSeed`, `-repeat`, `-retry`, and `-enable-alc-leak-detection each-reload`; `-quit` is unsupported during test runs. | Standardize CI commands; log random order seed; use repeat for flake discovery, never retry to hide failures in release gates; enable ALC leak detection. |
| Unity Input System `InputTestFixture` creates isolated input state and supports synthetic devices and input actions. | Player-facing tests must drive input like a user, not directly poke game state except for controlled scenario setup. |
| Unity Performance Testing package measures methods, frames, custom metrics, memory, and profiler markers in Editor and built players; docs recommend stable local deviation below 5%. | Performance tests produce comparable baseline metrics; regression gates use p95/p99 and memory, not only means. |
| Graphics Test Framework compares rendered images against references with `ImageAssert.AreEqual`, configurable sensitivity/thresholds, automatic scene test cases, and platform/API-specific reference images. | Screenshot tests can be first-class CI artifacts; reference images require per-platform governance and deterministic visual seeds. |
| Unity Entities fixed-step simulation defaults to 1/60s; `World.SetTime`, `PushTime`, and `PopTime` provide explicit control. | Use fixed-step authoritative simulation and explicit time control for fast-forward/replays. |
| Parallel ECB recording order is nondeterministic unless commands carry scheduling-independent sort keys. | Static and runtime tests must reject unsorted parallel ECB mutation in authoritative simulation. |
| Unity Burst supports `FloatMode.Deterministic` and `FloatPrecision.High` for cross-platform reproducibility. | Either use fixed-point/integer authoritative simulation or enforce deterministic Burst settings and canonical quantization. |
| Unity Netcode thin clients connect like clients and send commands/RPCs but do not render or apply snapshots; Unity recommends them for large-scale stress/soak testing. | Soak tests use one full client plus multiple thin clients; additional thin clients also attack the four-player cap and join/rejoin flows. |
| Unity Multiplayer Tools Network Simulator supports delay, jitter, loss, disconnects, and lag spikes through the UTP simulator pipeline. | Network test matrix includes realistic degradation and hard timeouts, not just LAN-perfect conditions. |
| Unity Accessibility module does not derive accessibility hierarchy automatically; developers must synchronize accessibility nodes, and behavior differs by platform/screen reader. | Static metadata checks are necessary but insufficient; platform screen-reader passes are release-required. |
| Unity Analytics custom events must match dashboard schemas or are rejected; events batch/upload every 60 seconds; consent must use the Developer Data `EndUserConsent` API in Unity 6.2+ / SDK 6.1+. | Telemetry schemas get EditMode validation, local capture in dev, privacy tests for revoked consent, and low-cardinality event design. |
| Bloodshot renders each frame independently and deterministically, verifies frames on CPU before GPU rendering, and provides lint/measure/qa/flash/flicker/seam tooling. | Cinematics and marketing visuals can be reproducibly verified; borrow the architecture pattern of pure scene evaluation plus pre-render verdicts. |
| Steam page verifies the reference game scope: 1M/10M/100M gems, 3 nested vaults, 15 gem types, 9 tools, geodes, hand tricks, FACETS boards, 44 loot bags, 6 phantoms, 6 drones, 9 rare gems, machine systems, 38 achievements, leaderboards, 31 interface languages, controller and keyboard/mouse, 4-player co-op with one shared wallet. | Regression coverage must be generated from content definitions and cover every named system and achievement, not just smoke-test early gameplay. |
| Steam text says “twenty gemstones on the FACETS light boards,” while the achievement text says “all ten stones.” | Treat this as a content-spec discrepancy to reconcile explicitly: twenty total across boards versus ten relevant to one achievement is plausible, but the implementation registry and tests must make the distinction unambiguous. |
| Steam achievement data retrieved 2027-01-01 showed drop-offs: first fence 95.2%, first-vault clear 87.3%, strongroom clear 73.0%, full-run clear 53.0%, four-player fencing 2.9%. | Treat late-game pacing and multiplayer validation as high-risk QA/product areas; do not interpret these as causal proof because the sample is small and global achievement rates are not cohort analytics. |
| External user reports mention facet-board lag/missing previews, unintended movement after backpack-vac upgrade, repeated reloads, black screen during localized loading, hidden Q/R facet-board navigation, and late-game upgrade fatigue. | Add explicit tests for UI preview correctness, input velocity reset after upgrades, boot framebuffer non-emptiness, localization completeness, discoverability telemetry, and late-game pacing. These reports are evidence of risk, not verified root causes. |

## 2. Testability architecture required before feature implementation

### 2.1 Assembly boundaries

Create these assemblies from day one:

- `Game.Sim` — pure deterministic authoritative simulation. No rendering, audio, file I/O, network, wall clock, `UnityEngine.Random`, `Time.deltaTime`, scene objects, or platform APIs. Unity math/fixed-point primitives are allowed only if deterministic.
- `Game.Commands` — immutable command/input envelopes: tick, player id, device-independent action, sequence number, payload.
- `Game.Replay` — command-stream serialization, state snapshots, canonical hashes, fast-forward runner, divergence inspection.
- `Game.Presentation` — rendering, animation, audio, particles, camera, cosmetic physics, interpolation. It may observe simulation but never mutate it.
- `Game.Net` — host authority, client input forwarding, state replication, session/reconnect logic. It does not invent gameplay rules.
- `Game.Persistence` — atomic save adapter, schema migrations, cloud-conflict logic, corruption recovery.
- `Game.Telemetry` — schema-safe events, local buffering, consent gates, debug dashboards.
- `Game.Tests.EditMode`, `Game.Tests.PlayMode`, `Game.Tests.Performance`, `Game.Tests.Graphics`, `Game.Tests.Soak` — separate test assemblies with explicit references.

### 2.2 Aggregate-first gem model

Represent logical gems as exact counts keyed by deterministic coordinates: `(vault, layer/material, cell/bin)`. A cell may store counts by gem type plus rare/geode payload descriptors. Materialize active interactive/render entities only inside tool/machinery/camera relevance. When they leave relevance, reconcile them into counts.

Authoritative conservation invariant per gem type:

```text
initial_spawned_count
= aggregate_cell_count
+ active_loose_count
+ player_bag_count
+ phantom/drone/machine_buffer_count
+ fenced_count
+ accounted_destroyed_or_converted_count
```

There is no unaccounted `lost_count` in normal play. Geode/facet conversions are explicit transformations, not leaks.

Use exact integer types for gem counts, money minor units, carat units, and inventory. Display formatting is presentation-only. Do not use floating-point currency or counts.

### 2.3 Deterministic rules

- Canonical authoritative tick: fixed 60 Hz unless performance/network measurements prove another rate. Presentation interpolates; it never changes rules.
- Every command has `(tick, player_id, stable_sequence, action_type, payload)`. The host assigns/validates sequence ordering. Multiplayer ordering is explicit, never arrival-order accidental.
- Master run seed derives independent substreams: `vault_layout`, `rare_distribution`, `geode_contents`, `cosmetic_particles`, `bot_behavior`, `network_jitter_test`. Substream draws are keyed by stable ids so call order cannot contaminate unrelated systems.
- Stable ids are independent of ECS entity indices. Entity indices are runtime addresses, not gameplay identity.
- Prefer integer/fixed-point simulation for positions and rules that affect pickups. If float is unavoidable, compile authoritative float code with deterministic Burst settings and quantize before hashing/replication.
- No unordered hash-map iteration, wall-clock calls, OS entropy, frame-rate-dependent logic, asynchronous asset availability, rendering state, or audio state in `Game.Sim`.
- Parallel ECB writes in authoritative systems must use scheduling-independent sort keys. Static validation flags unsorted parallel ECB mutations.
- Canonical hash: quick xxHash64/CRC64 per checkpoint plus SHA-256 for canonical snapshots. Hash only authoritative state after stable serialization; do not hash entity memory layout or presentation objects.

## 3. Core invariant oracle

Run these invariants in EditMode unit tests, every fast-forward checkpoint, bot runs, multiplayer soak, save/load validation, and development builds. Expensive deep checks may be sampled in release, never removed from CI.

### Economy/progression invariants

1. No negative gems, money, carats, capacity, upgrade level, facet count, or machine count.
2. Money and carats are exact integers; no NaN/Infinity anywhere.
3. Sale is atomic: gems leave bag once, money increases once, sale telemetry/achievement logic fires once.
4. Purchase is atomic: cost deducted once, unlock granted once, inventory capacity/stat changes match the preview exactly.
5. Upgrade stacking semantics are explicit: every multiplier/addend either stacks according to the design table or is rejected in content validation.
6. All prices/capacities/power values are finite, non-negative, and in declared unlock order unless an intentional tradeoff is documented.
7. Every upgrade preview shows the same cost/effect that purchase applies. This directly covers the externally reported facet-preview failure mode.
8. Speedrun/clear timers count authoritative simulation ticks under a documented pause/load rule, never wall-clock mutations.

### Gem/world invariants

9. Global and per-type gem conservation holds after every command batch, machine transfer, save/load, vault transition, and network snapshot.
10. Extraction obeys documented top-down/layer/lode rules; deeper/higher-value material cannot be extracted before obstructing material unless a tool explicitly says so.
11. Rare gems are unique, have valid case slots, and cannot duplicate across reloads/network snapshots.
12. Geode contents come only from the seeded loot table; probabilities sum exactly to 1; cracking consumes exactly one geode.
13. Hatches open iff authoritative remaining count is zero and required unlock/repair conditions are met.
14. No player, bag, drone, phantom, machine buffer, or active gem can end outside world bounds or inside collision without a recovery plan.
15. Teleports preserve a valid pose, cancel residual velocity/input impulses, and never trap the player. This covers the reported backpack-vac unintended-movement risk.
16. Active-entity materialization/dematerialization never changes aggregate totals.

### Content/UI/system invariants

17. All 15 gem types have value, depth/layer, color-independent identifier, icon/pattern, localization key, and accessibility label.
18. All 9 tools have unlock cost, capacity/power curve, input behavior, interaction radius, cancellation behavior, and tests against every relevant hand trick.
19. All 44 loot bags, 6 phantoms, 6 drones, 16 intake bells, 64 floor chutes, floor fences, lift, tube ports, teleport buttons, geodes, rare gems, and FACETS stones are generated/validated from data, not hand-tested once.
20. Every achievement has positive, negative, idempotence, offline/online-scope, save/load, and migration tests. Steam achievement names are implementation IDs, not copied assets.
21. Leaderboard submissions use authoritative host-validated results; client-reported values are never trusted blindly.
22. Multiplayer shared wallet operations serialize through host authority; simultaneous purchases cannot double-spend or duplicate unlocks.
23. Per-player bags remain distinct even though the wallet is shared.
24. UI focus never disappears; every modal has keyboard/controller escape; confirmation is required for irreversible or high-cost actions.
25. No localized string is missing, hard-coded, concatenated in grammar-breaking order, clipped at minimum/ maximum text size, or displayed in the wrong language. The external black-screen report showing only a localized loading word is exactly the kind of boot/localization interaction to test.

## 4. EditMode test catalog

EditMode tests are fast, deterministic, and run on every PR. Use categories so small loops stay fast.

### 4.1 Simulation unit/property tests

- `GemLedger_Conservation_*`: randomized extraction, deposit, fence, machine transfer, materialize/dematerialize, save/load round trips.
- `LayerRules_TopDown_*`: parameterized extraction order across mixed layers, slopes/lodes, boundary cells, and high-value deep gems.
- `Economy_Transactions_AreAtomic`: property-test every purchase/sale with injected failures between steps.
- `UpgradeMatrix_EveryToolEveryTrick`: full cartesian test of nine tools against Magpie/sticky fingers/the-knack style mechanics and upgrade levels.
- `RareGem_UniqueDistribution`: seeds produce exactly one of each rare, valid positions, no impossible overlap with geodes/machine anchors.
- `GeodeLootTable_ExactMass`: probabilities sum exactly; seeded outcomes match golden distribution within statistically valid tolerance over large samples.
- `FacetGraph_CostPreviewApplyEquality`: every preview transaction equals actual transaction; duplicate facet cuts rejected.
- `LargeNumber_NoPrecisionLoss`: values beyond 32-bit and beyond 111M units round-trip exactly; formatter never feeds back into logic.
- `CommandOrdering_HostTieBreaks`: simultaneous same-tick commands have deterministic total order independent of network arrival.
- `Hash_CanonicalSnapshotStable`: same state serialized repeatedly and across process launches produces identical hash.

### 4.2 Static validation tests

- Content definitions: no null/missing/duplicate ids; costs/capacities within finite ranges; unlock graph acyclic; achievement/machine/bag/facet/rare counts match design registry.
- Assembly dependency test: `Game.Sim` has no forbidden references to presentation, networking, file I/O, `UnityEngine.Random`, `System.Random`, wall-clock APIs, or scene objects.
- Determinism scan: no unsorted parallel ECB in sim; no unordered `NativeHashMap` iteration affecting output; no nondeterministic Burst mode in authoritative float code.
- ECS archetype lint: detect excessive unique archetypes, shared-component misuse, oversized components, and chunk fragmentation risk in active-entity definitions.
- Network configuration audit: ghost/prefab registration, duplicate ids, ownership rules, server/client-only component placement, session cap validation.
- Localization validation: key completeness, plural forms, font coverage, fallback rules, expansion budget, no concatenated variables.
- Telemetry validation: event names/properties match versioned schemas; no PII/free-form user text; high-cardinality fields rejected.
- Accessibility metadata validation: every interactable UI control has label, role, state, focus order, keyboard/controller path, and minimum target metadata.
- Asset provenance validation: every art/audio/font/particle/material asset has original-source/license metadata; scan hashes/filenames against prohibited reference-game extracts; no copied Steam/YouTube assets.
- Save schema validation: field ids stable, unknown fields tolerated, migration graph acyclic, schema hash changes only with a migration.

### 4.3 Balance/economy offline simulation

Data-driven economy tests simulate player-efficiency curves without rendering:

- novice, median, efficient, and optimal collection rates;
- time-to-first-fence, first upgrade, each tool, first rare, first geode, first facet completion, first hatch, strongroom entry, hoard entry, full completion;
- affordability gaps and dead zones where no meaningful upgrade is available;
- carat scarcity by vault and whether facet achievements remain possible after advancing;
- late-game meaningful-choice density. The external review complaint about late-game upgrade fatigue becomes a measurable pacing metric.

Fail if progression crosses hard pacing bounds. Warn — not initially fail — on subjective targets until enough bot/human data exists to calibrate.

## 5. PlayMode integration test catalog

PlayMode tests use real scenes, Input System synthetic input, actual UI, save system, and presentation integration. Setup may inject state only through a controlled debug API; after setup, bots/tests act through player input.

### 5.1 Input/mechanics integration

- Keyboard/mouse and gamepad full-loop tests for movement, extraction, depositing, opening black market, buying, equipping, canceling, teleporting, repairing, using every machine, opening/closing every UI.
- Input-buffering edge cases: press before pickup radius, hold across upgrade/teleport/scene transition, release during vacuum/net drag, rapid alternating inputs, controller disconnect/reconnect.
- Remapping persistence: bind, unbind, conflict resolution, duplicate prevention, reset defaults, reload, verify tutorial prompts use rebound labels.
- Negative input tests: no device, device disconnect mid-action, simultaneous keyboard/controller input, focus loss, OS window minimization.

### 5.2 System integration

- Tool matrix: hands, bucket, suitcase, gem vac, backpack vac, cargo net, net launcher, tube lance, laser pointer/drone swarm. For each: acquisition, capacity, extraction, cancellation, upgrade scaling, save/load mid-use.
- Machine matrix: tube ports, intake bells, floor chutes, floor fences, cargo lift. For each: construction/repair, activation, transfer accounting, failure mid-transfer, save/load mid-transfer.
- Automation matrix: phantoms copy correct tool, drones carry correct bags, caps enforced, ownership correct, no duplication across save/load/network.
- Rare/geode/facet matrix: spawn, discovery, bonus activation, case slot, cracking, carat credit, facet preview/purchase/completion.
- Hatch matrix: zero-count condition, animation/cinematic skipability, transition state, return navigation/discoverability, prior-board access.
- Achievement matrix: all 38 positive and negative paths; offline/online; solo/co-op scope; no double-unlock; correct reset behavior for a new run.

### 5.3 Boot/regression smoke tests

Automated boot smoke must catch black-screen failures:

1. Launch a clean development player with first-run settings.
2. Wait for a deterministic boot milestone.
3. Assert nonblank framebuffer using luminance/variance histogram, not merely process liveness.
4. Assert expected UI accessibility root exists and localized loading text matches selected locale.
5. Assert audio bus heartbeat or explicit muted-state metadata.
6. Capture screenshot and logs.

Run this matrix across fresh profile, existing save, corrupted save fallback, each supported graphics API, windowed/fullscreen, several resolutions, and first-run locale selection where applicable.

### 5.4 Save/load integration

Save/load at adversarial moments:

- mid-vacuum suction;
- mid-net drag;
- while bag is inside tube transport;
- while drone/phantom carries cargo;
- during geode crack animation;
- during facet purchase UI;
- during hatch transition;
- after zero-count but before hatch completion;
- during multiplayer client reconnect;
- immediately before/after achievement and leaderboard submission.

Assertions: exact conservation, stable ids, correct animation/state resumption or documented cancellation, no duplicated rewards, no missing input focus.

## 6. Simulation fast-forward/replay harness

### 6.1 Harness contract

Expose a headless deterministic runner with this conceptual interface:

```text
run_sim --seed <u64> --scenario <file> --ticks <n> --input <replay> \
        --checkpoint-every 600 --invariants full --hash-out <file> \
        --events-out <jsonl> --snapshot-out <file> --report-out <json>
```

The same runner must be callable inside Unity PlayMode tests and in a built player. Do not require rendering, audio, a scene camera, or wall-clock time.

Checkpoint artifacts:

- tick number;
- command-stream hash;
- canonical sim-state hash;
- gem conservation totals by type/vault;
- money/carats/upgrade/facet/achievement-relevant progression digest;
- active/aggregate entity reconciliation digest;
- first invariant failure with stable object ids and a compact state diff;
- replay file sufficient to reproduce from genesis or nearest snapshot.

### 6.2 Deterministic seed corpus

Maintain named seeds rather than only random seeds:

- `boot-empty-vault`;
- `first-fence-minimal`;
- `vacuum-stress`;
- `net-drag-corner`;
- `rare-boundary`;
- `geode-carat-scarcity`;
- `facet-softlock-probe`;
- `hatch-zero-count`;
- `strongroom-bells-max`;
- `hoard-chutes-max`;
- `laser-swarm-max`;
- `full-solo-accelerated`;
- `coop-contention`;
- `save-mid-transfer`;
- `chaos-longhaul`;
- plus generated seeds `fuzz-000001` onward.

Use `-randomOrderSeed` for test ordering too, and record both the test-order seed and gameplay seeds in reports.

### 6.3 Golden scenarios and fuzzing

Golden scenarios:

1. First 10 minutes novice play.
2. First-vault clear within the design target.
3. 75-minute speedrun path.
4. Strongroom machine build-out.
5. Hoard maximum automation.
6. Full-run completion compressed through fast-forward.
7. Four-player contention and shared-wallet race cases.
8. Long-run random fuzz at thousands to millions of ticks.

Property-based fuzz commands: move, extract, deposit, cancel, open/close UI, purchase affordable random upgrade, teleport, save, load, reconnect, trigger lag spike. Weights shift by progression phase. Every fuzz run validates invariants and progression liveness: if no meaningful progression occurs for a configurable tick budget, emit a stuck report rather than silently passing.

### 6.4 Hash governance

- Hash equality across repeated runs on one machine is mandatory.
- Hash equality across supported build configurations is mandatory for integer/fixed-point logic. If floating-point remains, define quantized equivalence explicitly.
- Any intentional simulation change bumps `SIM_VERSION`, updates golden baselines in a standalone PR, and includes before/after progression metrics.
- A hash mismatch report must identify first divergent tick, command, subsystem, and minimal canonical diff. “Hash differs” alone is not an acceptable failure artifact.
- Never use `-retry` to approve hash mismatches. Retry may diagnose flakes locally/nightly; release gate requires deterministic pass.

## 7. Bot playtest program

Bots are not proof of fun; they are relentless regression and discovery instruments. Each bot produces gameplay metrics, telemetry, replay, screenshots/video, and a verdict.

| Bot | Behavior | Primary oracles |
|---|---|---|
| First-time player | Follows only visible prompts; no hidden implementation knowledge; deliberately hesitates and explores. | Time to understand goal, first fence, black market, facet board, machine use, teleport/return navigation, stuck/discovery time. |
| Greedy optimizer | Always chooses highest expected value per cost using visible UI data. | Upgrade ordering, affordability dead zones, stacking defects, late-game choice density. |
| Completionist | Pursues achievements/rares/geodes/facets/machines. | All achievement paths remain reachable after advancing vaults; no content becomes permanently missable without explicit warning. |
| Edge-case abuser | Cancels tools, spams inputs, drags nets across corners, overloads vacuum, teleports mid-action, pauses at transitions. | Conservation, input state reset, animation cancellation, collision recovery, UI focus. |
| Chaos monkey | Random valid and invalid input sequences, random save/load, random settings changes. | No crash, NaN, invariant failure, lost input focus, or unrecoverable state. |
| Speedrunner | Uses optimized movement and sequence breaks. | Timer rules, hatch skip behavior, out-of-bounds recovery, leaderboard validation. |
| Network teammate | Uses thin/full clients to collect, purchase, reconnect, idle, rejoin, and collide in shared spaces. | Shared wallet atomicity, no double extraction, eventual hash consistency, session cap, reconnect recovery. |
| Accessibility personas | Keyboard-only, controller-only, large-text, high-contrast, reduced-motion, colorblind filters, screen-reader metadata navigation. | Every core loop is operable and understandable under enabled assists. |
| UX critic personas | Casual, hardcore incremental player, streamer, reviewer, critical designer. | Qualitative friction reports tied to concrete evidence; never substitutes for objective gates. |

Bot operating rules:

- Bots receive deterministic seeds and only player-observable state after scenario setup.
- Bots must use synthetic input for end-to-end validation; direct state inspection is allowed only for assertions and diagnostics.
- Each bot records input stream, observed milestones, screenshots at milestones, and periodic metrics.
- Milestones have timeouts: first movement, first extraction, first deposit, first sale, first purchase, first rare, first machine, first hatch, and so on.
- Track discovery metrics such as time-to-facet-board, time-to-return-navigation, number of unproductive inputs, idle time, backtracking distance, and purchase hesitation.
- Compare personas statistically. If optimizer progression is 10x novice progression because UI hides key mechanics, that is a UX defect even if no exception occurs.

## 8. Performance benchmark program

### 8.1 Provisional targets (inference; lock after hardware decision)

Use these as ruthless internal gates until the integration lead defines final min-spec hardware:

- Reference min PC: quad-core 3 GHz-class CPU, GTX 1660/RX 580-class GPU, 16 GB RAM, NVMe/SSD, Windows 10 64-bit.
- 1080p high: p50 frame time below 16.7 ms, p95 below 16.7 ms, p99 below 20 ms, no frame above 33 ms during steady-state benchmark.
- CPU main thread under 11 ms in worst canonical scene; render/GPU within the remaining frame budget.
- Authoritative simulation checkpoint under 2 ms per tick at maximum supported load.
- Steady-state RAM under 4 GB and peak under 5 GB on reference min PC; no unbounded growth in soak.
- Managed allocations in hot loop: zero for authoritative sim where practical; under 1 KB/frame average across full presentation benchmark; no per-frame large-object allocations.
- Boot to interactive menu under 10 s on SSD after first import/install; vault/hatch transition under 2 s excluding explicit cinematic.
- Save serialization/write causes no visible hitch; main-thread blocking save work under 5 ms.
- Network replication under 128 kbps/client average and 256 kbps/client burst in worst four-player automation scene. Adjust only with measured justification.
- Explicit active caps (inference starting envelope): up to 250k visible instanced gem representations, up to 10k interactive physical/active items in the local relevance bubble, and under 1k replicated network objects. Logical counts still cover all 111M gems. These caps must be enforced and measured, not aspirational comments.

### 8.2 Canonical benchmark scenes

Create synthetic and real benchmark scenes:

1. Boot/menu idle.
2. Initial vault dense-pile view.
3. Hand/bucket extraction at early game.
4. Vacuum maximum suction with dense relevance bubble.
5. Cargo-net maximum drag through mixed layers.
6. Strongroom with all 16 intake bells active plus geode burst cascade.
7. Hoard with all 64 floor chutes open, tube network active, maximum drones/phantoms, laser swarm max.
8. Worst-camera overview of the densest visible gem field.
9. Four-player co-op worst case with all clients interacting in separate cells and then the same cell.
10. Save/load at full-run completion.
11. Repeated hatch transitions and teleport loops for leak detection.
12. Long idle scene for memory/GPU leak and thermal stability.

### 8.3 Metrics and gates

Use the Performance Testing package plus custom counters:

- frame time p50/p90/p95/p99/max;
- CPU main/render/job worker time;
- authoritative sim tick time;
- GPU frame time where available;
- memory: total allocated/reserved, native, managed, graphics, per-archetype/chunk use;
- GC allocations/frame and collection count;
- draw calls/instances/shadow casters/particles/audio voices;
- active/aggregate gem counts and materialization/dematerialization rates;
- network bytes/messages per second and per message type;
- save/load duration and file size;
- shader compilation/hitches, loading stalls, streaming spikes.

Regression gates:

- fail at >5% p95 frame-time regression, >5% memory regression, any new periodic hitch, or new invariant violation;
- treat mean improvement as insufficient if p95/p99 regresses;
- baselines are per platform/graphics API/hardware class and include build SHA, editor/package hashes, settings, seed, scene, and warmup counts;
- update baselines only in a dedicated approved performance PR with before/after reports;
- nightly trend dashboard retains at least 90 days of results.

## 9. Screenshot, rendering, and Bloodshot QA

### 9.1 Unity screenshot comparison matrix

Canonical deterministic views:

- boot/menu/settings/accessibility/black market/FACETS/achievements/leaderboard/pause;
- each vault layer and each gem type close-up;
- each tool in use;
- hatch open/transition states;
- strongroom machine board and hoard chute board;
- max automation worst case;
- rare case, geode crack, drone/phantom operation;
- multiplayer host/client view;
- 16:9, 16:10, 21:9, 4:3 if supported; 720p/1080p/1440p/4K scaling;
- large text, high contrast, reduced motion, colorblind simulation modes;
- longest/shortest pseudo-localized strings plus representative real languages.

Rules:

- Freeze camera, tick, lighting, seed, time of day, cosmetic RNG, particles, and post-processing for canonical captures.
- Use exact hash only for diagnostic deterministic surfaces; use perceptual/pixel thresholds for GPU captures. `ImageAssert` thresholds must be documented per scene.
- Keep platform/API-specific references only when a real platform difference is proven; otherwise use base references.
- Save actual/expected/diff images and a montage in artifacts. A text-only screenshot failure is unacceptable.
- Reference updates require visual approval in PR and a note explaining whether change was intentional.

### 9.2 Bloodshot cinematic pipeline QA

Use Bloodshot for original cinematics, store trailers, motion graphics, and possibly pre-rendered visual proofs. Do not copy the reference game's art/audio/video/logos or frame compositions.

Bloodshot gates:

1. Pin Bloodshot/Blood/toolchain versions and record them in artifacts.
2. Run `./scripts/bloodshot verify <film> --json` or the direct `--lint --json` path before rendering; require `CLEAN`/`clean:true` for final gates.
3. Inspect stills/contact sheets before full render.
4. Render original delivery, decode it, and run `bloodshot qa` against actual video/audio, not just pre-render layout.
5. Check timestamps, stream count, dimensions, frame rate, color metadata, audio duration, seams, flicker, and flash safety.
6. Apply WCAG 2.3.1 as a hard safety gate: no content may flash more than three times in any one-second period unless below general/red flash thresholds; prefer the stricter Bloodshot guidance of aiming at two or fewer in a sliding second.
7. Validate loudness using the pipeline's BS.1770-oriented audio QA and inspect actual sound manually before release.
8. Keep raw lossless reference frames for deterministic comparisons and compressed-output QA separate; Bloodshot documentation correctly notes raw pixel hashes cannot verify compressed output.

Bloodshot is not a runtime dependency of the Unity game. The integration contract is file-based: original meshes/textures/video/audio exported into Unity or distribution assets, with provenance and hash manifests.

## 10. Save corruption and persistence test plan

### 10.1 Required save design

- Envelope: magic bytes, schema version, schema hash, game/sim version, created/updated timestamps as metadata only, uncompressed length, compressed length, payload checksum, canonical state digest.
- Write protocol: serialize complete payload to memory, validate invariants, write temp file on same volume, flush, close, validate readback, atomic replace, retain last-known-good backup, write recovery journal.
- Load protocol: read without mutating primary, validate envelope/checksum/schema, migrate a copy, validate domain invariants, reconcile active/aggregate counts, only then adopt state. If primary fails, try backup and report recovery.
- Checksum detects corruption; it is not anti-cheat. Any competitive inventory/leaderboard authority requires server/host validation.
- Keep migrations small, ordered, idempotent, and fixture-tested for every released schema version.

### 10.2 Corruption/failure matrix

Automate thousands of iterations over:

- truncation at every boundary and at random offsets;
- single-byte and multi-byte flips in header/payload/checksum;
- zeroed sectors, duplicated blocks, compressed-length mismatch;
- invalid UTF-8/JSON/binary variant, unknown fields, removed fields, future version;
- negative/overflowed money/count/carats, duplicate rare gems, duplicated facets, impossible machine states, inconsistent wallet/bag totals;
- missing backup, corrupted primary + valid backup, corrupted both, backup newer than primary;
- interrupted write before/after temp flush/replace;
- disk full, permission failure, path length/unicode path, cloud file locked;
- process kill/power-loss simulation during write;
- Steam Cloud conflict between two machines with divergent progress and same/different timestamps;
- migration chain from every release schema to current;
- save/load loop repeated 10k times checking no growth, no duplication, no count drift.

Pass criteria: no crash, no partial adoption, clear user-facing recovery path, backup use when available, telemetry event emitted once, original corrupt artifacts preserved for debugging in dev/test mode.

## 11. Multiplayer automation and soak plan

### 11.1 Networking stance (inference/recommendation)

For a four-player co-op game with one shared vault/wallet, use host-authoritative simulation. Clients send deterministic input commands; host validates/applies them and replicates compact aggregate diffs plus active interaction events. Do not replicate millions of gems as individual ghosts. Treat client prediction as cosmetic except for local movement feel.

A player-controlled host is still untrusted for global leaderboard integrity. If competitive leaderboard accuracy matters, either add a trusted validation service/replay audit path or explicitly scope leaderboards as client-trusted social boards and document the cheating limitation. QA should test tamper rejection and impossible-state rejection, but must not claim cryptographic anti-cheat that the topology cannot provide.

Decide explicitly whether host migration is supported. If not, test a clear host-disconnect flow that saves/ends gracefully. Do not silently claim migration support.

### 11.2 Automated multiplayer matrix

Use Unity Netcode thin clients for scale/stress and full clients for presentation/replication correctness. Since the design cap is four players, also use excess thin clients to verify rejection/waitlist behavior.

Scenarios:

- 1 host + 1/2/3 full or thin clients;
- late join before/during/after vault transitions;
- reconnect after kick, timeout, process kill, network dropout;
- simultaneous extraction from same cell and adjacent cells;
- simultaneous purchase attempts with insufficient shared funds;
- simultaneous bag deposit and machine pickup;
- simultaneous achievement-triggering final gem extraction;
- host pause/menu/save while clients act;
- client pause/menu/save while host advances simulation;
- host migration or explicit host-loss flow;
- leaderboards and achievement attribution across solo/co-op scopes.

Network degradation matrix using the simulator/CLI:

| Profile | Delay | Jitter | Loss | Events |
|---|---:|---:|---:|---|
| LAN clean | 0-5 ms | 0-1 ms | 0% | none |
| good broadband | 40 ms | 10 ms | 0.1% | none |
| average internet | 100 ms | 30 ms | 1% | periodic jitter changes |
| bad wifi | 180 ms | 60 ms | 3% | lag spikes |
| hostile/mobile | 250 ms | 100 ms | 5-10% | repeated lag spikes, timeout, reconnect |

Exact values are inference; implement as named presets and record them in artifacts.

### 11.3 Soak cadence and pass criteria

- PR smoke: 10-minute 4-client chaos run under average-internet profile.
- Nightly: 2-hour soak rotating network profiles and save/load/reconnect injection.
- Release/weekend: 12-hour soak with bot clients, periodic save/load, host pause, client churn, machine max-out, and invariant checkpoints.

Pass criteria:

- zero crashes/hangs/deadlocks;
- zero authoritative gem/wallet conservation mismatches;
- no persistent desync; client/host canonical hashes converge after quiet checkpoints;
- no memory growth above 5% after warmup or unbounded network/entity/message queues;
- no duplicate achievement/leaderboard submissions;
- bandwidth stays within budget or an approved budget exception exists;
- every injected disconnect is recovered according to specification.

## 12. Accessibility and localization QA

### 12.1 Automated checks

- UI navigation graph reaches every control by keyboard and controller; focus is visible and never trapped.
- Every interactive control has role, label, state, value text, and correct reading order. Because Unity does not derive the accessibility hierarchy automatically, validate synchronization coverage explicitly.
- Text contrast: target WCAG-style 4.5:1 for body text, 3:1 for large text and essential UI components; measure against actual backgrounds including dynamic plates, not flat design mockups.
- Text scaling: maximum setting causes no clipping/overlap/off-screen controls; minimum remains readable.
- Gem identification: never color-only. Pair color with shape, icon, pattern, brightness, label, depth cue, or audio/text cue. This is essential because gem type/layer identity is core gameplay.
- Subtitles/captions: caption meaningful non-speech audio cues such as machine activation, geode cracks, drone pickup/deposit, hatch opening, purchase success/failure.
- Independent volume controls for master/music/ambience/SFX/UI/caption-critical cues.
- Input remapping coverage, hold-versus-toggle options, sensitivity, no required button mashing or simultaneous complex input without alternatives.
- Reduced motion: screen shake, camera bob, FOV pulses, parallax, rapid zooms, particle flashes can be reduced/disabled.
- Photosensitivity scan of captures/cinematics; hard WCAG 2.3.1 gate.
- Error handling: clear confirmation/undo for purchases, destructive resets, overwrite save, leave multiplayer session.

### 12.2 Manual/assistive-tech passes required

Automated checks cannot prove accessibility. Before release:

- Windows Narrator pass on menu, black market, FACETS, settings, HUD-critical states;
- controller-only full first-vault completion;
- keyboard-only full first-vault completion;
- high-contrast/reduced-motion/large-text combined pass;
- color-vision-deficiency review of all gem types and UI states using simulation plus human review;
- at least one human first-time-player test observing discoverability of facet boards, return navigation, teleport buttons, machine boards, and upgrade effects.

### 12.3 Localization automation

If matching the reference scope of 31 interface languages:

- key coverage and fallback test for every locale;
- pseudo-localization expansion pass at +40% text length;
- font glyph coverage per locale;
- plural/gender/case rules driven by localization framework rather than concatenation;
- locale-aware number formatting as presentation only;
- screenshot matrix for longest strings in key UI;
- screen-reader language metadata;
- no mixed-language boot/loading screens unless explicitly selected/fallback-documented;
- human review requirement for AI-assisted translations. Do not ship unreviewed machine translations as authoritative content.

## 13. Telemetry and QA analytics

### 13.1 Event taxonomy

Versioned schemas, low cardinality, no free-form user text or PII:

- `client_boot` — build, platform, graphics API, locale, first_run flag, boot duration;
- `session_start/end` — mode, player count, seed id or anonymized run id, duration ticks;
- `vault_enter/clear` — vault id, clear ticks, gems remaining zero confirmation;
- `gem_collect_batch` — aggregated counts by type over interval, never one event per gem;
- `sale_completed` — total value, batch count, tool/machine source categories;
- `upgrade_viewed/purchased/abandoned` — id, level, cost bucket, preview-present flag;
- `facet_viewed/cut/completed` — board/stone/facet ids, carat cost bucket;
- `rare_found`, `geode_cracked`, `machine_repaired/activated`;
- `stuck_detected` — no progress duration bucket, position/cell bucket, last milestone;
- `save_write/recovery/migration` — outcome, schema versions, duration bucket;
- `performance_snapshot` — frame-time/memory buckets, scene id, active-count buckets;
- `network_session` — player count, reconnect count, loss/jitter buckets, desync/recovery outcome;
- `accessibility_setting_changed` — setting id and enabled state only;
- `achievement_unlocked` — achievement id, mode, tick.

### 13.2 Telemetry quality gates

- EditMode schema validation and local fake-endpoint integration tests.
- Revoked consent means no personal data collection/upload; test this path explicitly.
- Events batching/upload behavior must tolerate offline mode and process termination.
- High-volume collection events are aggregated locally before upload.
- Dashboards compare bot/persona progression and live telemetry: first fence, first purchase, first facet, machine adoption, hatch progression, late-game drop-off, stuck hotspots, crash-free sessions.
- QA reports include whether telemetry fired; missing telemetry is itself a release-warning because blind spots undermine live quality response.

## 14. CI/CD automation and cadence

### 14.1 Standard commands

Representative Unity test invocation; adapt executable path per OS:

```bash
Unity \
  -runTests \
  -batchmode \
  -projectPath "$PROJECT_PATH" \
  -testPlatform EditMode \
  -testResults "$ARTIFACTS/editmode-results.xml" \
  -enable-alc-leak-detection each-reload \
  -randomOrderSeed 123456 \
  -testSettingsFile "$PROJECT_PATH/CI/TestSettings.coreclr.json" \
  -logFile "$ARTIFACTS/editor-editmode.log"
```

```bash
Unity \
  -runTests \
  -batchmode \
  -projectPath "$PROJECT_PATH" \
  -testPlatform PlayMode \
  -testResults "$ARTIFACTS/playmode-results.xml" \
  -randomOrderSeed 123456 \
  -testCategory "Smoke" \
  -logFile "$ARTIFACTS/editor-playmode.log"
```

Notes:

- `-quit` is not supported while tests are running.
- `-runSynchronously` applies only to EditMode and filters out multi-frame tests; do not use it as the main gate.
- Run logic-only headless suites separately from graphics/player suites.
- Use `TestSettings.json` to matrix scripting backends/graphics APIs where supported. Current documented backends include IL2CPP and CoreCLR.
- Enable `fileCleanUpCheck` in test settings for suites that must not leak files.

### 14.2 Cadence

| Gate | Contents | Target duration | Blocking? |
|---|---|---:|---|
| Local pre-push | static validation, fastest EditMode tests, affected PlayMode smoke | <5 min | yes, developer-owned |
| PR quick | full EditMode, deterministic sim goldens, smoke PlayMode, boot smoke, content validation | <20 min | yes |
| PR full | input/mechanics matrix, save migration smoke, core screenshots, perf smoke | <60 min | yes for gameplay/system PRs |
| Nightly | full PlayMode, fuzz seeds, full perf matrix, save corruption fuzz, multiplayer 2h soak, accessibility screenshot matrix, localization matrix | overnight | yes next day |
| Weekly/release | built-player matrix, 12h multiplayer soak, migration chain all versions, clean install, final visual/cinematic QA, manual accessibility passes | scheduled | release-blocking |
| Engine/package upgrade | isolated upgrade branch, full test matrix, backup/snapshot, no feature changes | dedicated | merge-blocking |

### 14.3 Artifact contract

Every run writes a root `qa-report.json` containing:

- git SHA, branch, build/configuration, editor version, package manifest hash;
- platform, graphics API, CPU/GPU/OS/hardware id class;
- suite, categories, filters, random order seed, gameplay seeds, replay ids;
- pass/fail counts, invariant failures, first divergence, flake count;
- links/paths to NUnit XML, Unity logs, crash dumps, screenshots/diffs, profiler captures, performance JSON/CSV, replay files, telemetry JSONL, network stats, save artifacts;
- explicit environment deviations.

Artifact retention: PR failures 30 days, nightly 90 days, release candidates permanently.

### 14.4 Flake policy

- Any flaky test gets an issue, owner, seed, repro artifact, and expiry date.
- Nightly `-repeat` runs hunt flakes; release gates do not use `-retry` to mask them.
- A test that passes only on retry is counted as failed for release confidence.
- Quarantine is allowed only when the product code path is demonstrably unaffected and the test itself is defective; quarantine entries expire within two weeks.
- Track flake rate as a quality metric. Rising flake rate blocks release just like rising crash rate.

## 15. Independent QA agent swarm

Use independent agents aggressively, with clear ownership and non-overlapping artifact contracts. “Independent” means they validate through public behavior and did not implement the feature they are grading.

| Agent | Ownership | Required outputs |
|---|---|---|
| QA infrastructure agent | CI harness, artifact schema, test orchestration, flake tracker | repro commands, report schema, dashboards |
| Deterministic simulation agent | sim/replay/hash/invariant harness | golden seeds, divergence reports, static determinism scans |
| Economy/progression agent | balance simulation, pacing curves, upgrade/facet/carat economy | progression graphs, dead-zone findings, tuning recommendations |
| Mechanics integration agent | tools/tricks/machines/automation matrices | parameterized PlayMode coverage and failure evidence |
| Save/persistence adversary | corruption, migration, cloud conflict, power-loss tests | fuzz corpus, recovery matrix, reproduction artifacts |
| Multiplayer chaos agent | host/client/reconnect/network degradation/soak | soak reports, desync/conservation evidence, bandwidth profiles |
| Performance/scale agent | benchmark scenes, memory/chunk analysis, regression gates | trend dashboards, perf budgets, bottleneck reports |
| Visual/cinematic agent | screenshot comparisons, Bloodshot pipeline, photosensitivity | image diffs, Bloodshot QA JSON, contact sheets, flash/loudness verdicts |
| Input/UI/UX agent | keyboard/mouse/controller/remap/focus/discovery testing | input-driven evidence, UX friction report, black-screen boot validation |
| Accessibility/localization agent | automated accessibility, screen-reader matrix, localization screenshots | XAG/WCAG-informed gap list, language matrix, manual pass requirements |
| Telemetry/live-quality agent | schemas, consent, analytics dashboards, incident triage | event validation, dashboard definitions, privacy test evidence |
| Black-box breaker agent | adversarial play with no implementation knowledge | exploit/softlock/crash reports with replay/video |
| Persona critic panel | first-time/casual/hardcore/speedrunner/streamer/reviewer perspectives | ranked friction/fun/pacing critique tied to evidence |

Operating rules:

1. Feature agents must expose test hooks, deterministic seeds, milestone events, and stable ids as part of “done.”
2. QA agents may write tests but may not approve their own feature implementation.
3. QA agents receive the same reproduction contract and artifact schema; integration lead deduplicates findings.
4. Black-box agents start fresh after major integration passes so they are not biased by design intent.
5. Each discovered defect must be converted into an automated regression test or an explicit accepted-risk decision.

## 16. Release regression checklist

### Boot/build/install

- Clean install launches on target Windows configuration; no black screen; first-run locale correct.
- Existing save boots; corrupted save recovers; no save boots.
- Windowed/fullscreen/resolution/graphics settings apply and persist.
- Crash logs and `qa-report` artifacts generated on forced test failure.
- Correct editor/package/build hashes displayed in diagnostics.

### Core loop/progression

- First extraction, bag deposit, fence sale, money credit, first purchase all complete in correct order.
- All layers/gem types reachable according to extraction rules.
- Exact final gem triggers vault counter completion and hatch exactly once.
- Hatch/vault/strongroom/hoard transitions work forward and any intended return navigation is discoverable.
- Full-run completion state is reachable in one continuous run and across save/load sessions.

### Tools/tricks/automation

- All nine tools purchase/equip/use/upgrade/cancel correctly.
- Every hand trick works or is explicitly rejected with every tool according to the matrix.
- Cargo net/net launcher/tube lance/laser pointer/swarm behave at boundaries and maximum load.
- All phantoms/drones/bags/tube ports/intake bells/chutes/lift/floor fences/teleport buttons respect caps, ownership, conservation, and save/load.
- No automation item duplicates cargo or loses it during transitions/network disconnects.

### Economy/facets/rares/geodes

- Costs, capacities, effects, and previews match actual results.
- No unintended infinite-money/carats loop, stacking exploit, integer overflow, negative balance, or precision loss.
- Every rare gem is discoverable, unique, slotted, and bonus-correct.
- Geode probabilities and carat awards match tables.
- FACETS stones/facets cannot become impossible due to vault progression unless explicitly warned; prior-board access is clear.

### Achievements/leaderboards/stats

- All 38 achievements have positive/negative/idempotence tests and correct solo/co-op scope.
- Speedrun/clear timers follow documented rules.
- Leaderboard submissions are authoritative, deduplicated, and correct for global/friends/solo/co-op boards.
- Stats survive save/load/migration and do not double count after reconnect.

### Persistence/cloud

- Atomic write/backup/recovery passes corruption matrix.
- Migration chain from every released version passes.
- Cloud conflicts resolve deterministically and transparently.
- Save file size/write time within budget at full completion.

### Multiplayer

- 1-4 players join, play, reconnect, and complete vault/strongroom/hoard/full-run objectives.
- Fifth player is rejected or handled explicitly.
- Shared wallet cannot double-spend; individual bags never merge incorrectly.
- Final gem/achievement attribution correct under simultaneous actions.
- Soak passes conservation/hash/memory/bandwidth criteria.

### Performance/stability

- Canonical benchmarks meet p95/p99/memory/GC/network budgets.
- No leak growth across hatch loops, save/load loops, automation max-out, or overnight soak.
- No periodic frame spikes from save, garbage collection, shader compilation, streaming, or entity materialization.
- Boot/transition/load times meet budgets.

### Visual/audio/cinematics

- Screenshot matrix approved; no missing references or unexplained diffs.
- No placeholder/default-looking assets or unlicensed/copied assets.
- Bloodshot cinematic lint/QA/decode passes; flash/loudness/seam/flicker gates pass.
- Audio mix has correct prioritization, captions, independent sliders, and no clipping/repetition defects.

### Input/accessibility/localization

- Mouse/keyboard and controller pass core loops; remapping persists; prompts match bindings.
- Keyboard-only/controller-only completions pass at least first vault.
- High contrast, large text, reduced motion, color-independent identification, captions, volume controls, focus handling, confirmations, and screen narration meet acceptance criteria.
- All supported languages have key/font/plural/screenshot validation; no mixed-language boot leakage.

### Telemetry/privacy/store readiness

- Telemetry schemas valid; revoked consent stops collection; offline buffering does not corrupt gameplay.
- Accessibility features documented accurately.
- Steam achievements/cloud/leaderboards/controller support configured and tested in a Steam-like environment.
- No copyrighted reference assets, logos, audio, video, or extracted content are present; provenance manifest passes.

## 17. Implementation-ready backlog

### Phase 0 — testability foundation

1. Pin Unity 7000.0 beta editor and package versions; document backup/upgrade protocol. Acceptance: reproducible environment manifest and upgrade checklist exist.
2. Create assembly boundaries and static dependency validation. Acceptance: sim assembly compiles with no forbidden references and validation fails intentionally when violated.
3. Implement deterministic command/replay/time model. Acceptance: same seed/commands produce identical canonical hash across repeated process runs.
4. Implement aggregate gem ledger and conservation invariant. Acceptance: randomized property tests pass materialize/dematerialize/save/machine transformations.
5. Implement stable ids and RNG substreams. Acceptance: reordered independent systems do not alter unrelated outcomes.
6. Implement `qa-report.json` artifact contract. Acceptance: one intentional failing test produces complete artifacts and one-command reproduction.

### Phase 1 — CI smoke and harnesses

7. Add EditMode/PlayMode command-line CI scripts with ALC leak detection, random order seed logging, NUnit XML, and artifact upload.
8. Add InputTestFixture-based smoke path from boot through first sale using both keyboard/mouse and gamepad.
9. Add headless fast-forward runner callable in tests and built player.
10. Add canonical state snapshots, checkpoint hashes, first-divergence diff output.
11. Add boot black-screen detector and localized loading validation.
12. Add flake tracking policy and dashboards.

### Phase 2 — mechanics/content coverage

13. Generate parameterized tests from content registry for every gem/tool/trick/bag/drone/phantom/machine/rare/geode/facet/achievement.
14. Add full cartesian fast-sim tool×trick×upgrade matrix and input-level pairwise UI smoke matrix.
15. Add hatch/vault transition and return-navigation tests, including prior FACETS board access.
16. Add achievement/leaderboard positive/negative/idempotence harness with fake platform services.
17. Add economy pacing offline simulations and publish progression curves.

### Phase 3 — scale/performance/visual gates

18. Build canonical benchmark scenes and performance test suites using frame/method/profiler/memory measurements.
19. Add ECS archetype/chunk fragmentation reporting and active-cap enforcement telemetry.
20. Add screenshot comparison framework with deterministic capture scene, platform baselines, diff artifacts, and approval workflow.
21. Add Bloodshot pipeline manifest, lint/render/decode QA, photosensitivity and audio gates for original cinematics.
22. Add performance trend baselines and regression gates.

### Phase 4 — persistence and multiplayer adversarial testing

23. Implement atomic save envelope/write/backup/recovery/migration test fixtures.
24. Implement corruption fuzz generator and power-loss/interruption harness.
25. Implement multiplayer host-authoritative test scenarios, reconnect/session management, shared-wallet race tests.
26. Integrate Network Simulator/CLI degradation presets and thin-client soak runner.
27. Add 10-minute PR smoke, 2-hour nightly, 12-hour release multiplayer soak cadence.

### Phase 5 — accessibility/localization/telemetry

28. Implement accessibility metadata validators, UI navigation/focus audits, contrast/screenshot checks, remap persistence tests.
29. Add colorblind/high-contrast/reduced-motion/large-text end-to-end personas.
30. Add localization validation, pseudo-localization, font coverage, screenshot matrix, and human-review workflow.
31. Implement telemetry schema validation, local capture, consent tests, aggregation, dashboards.
32. Schedule manual assistive-technology passes before release candidates.

### Phase 6 — independent adversarial/release loop

33. Assign independent QA agents to the ownership table and require evidence artifacts for every verdict.
34. Run black-box breaker and persona critic passes after each major integration.
35. Convert every defect into a regression test or documented accepted risk.
36. Run final release regression checklist, migration chain, clean install, full soak, visual/cinematic QA, accessibility manual passes, legal/provenance scan.

## 18. Primary sources

- Unity 7 beta and known issues: https://unity.com/releases/editor/beta
- Unity 7000.0 manual/test framework: https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/test-framework-introduction
- UTF command-line reference: https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/test-framework-introduction/reference-command-line
- Input System testing: https://docs.unity3d.com/Packages/com.unity.inputsystem@6.7/manual/set-up-test-fixtures.html
- Performance Testing API: https://docs.unity3d.com/Packages/com.unity.test-framework.performance@7.1/manual/index.html and https://docs.unity3d.com/Packages/com.unity.test-framework.performance@7.1/manual/measure-frames.html
- Graphics Test Framework: https://docs.unity3d.com/Packages/com.unity.testframework.graphics@8.0/manual/index.html
- Entities time/chunks/ECB determinism: https://docs.unity3d.com/Packages/com.unity.entities@7.0/manual/systems-time.html, https://docs.unity3d.com/Packages/com.unity.entities@7.0/manual/performance-chunk-allocations.html, https://docs.unity3d.com/Packages/com.unity.entities@6.7/manual/systems-entity-command-buffer-playback.html
- Burst determinism: https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/script-compilation/burst/compilation/float-precision-determinism
- Unity ECS determinism sample: https://github.com/Unity-Technologies/ECSGalaxySample/blob/main/_Documentation/determinism.md
- Unity Netcode thin clients/ghost optimization: https://docs.unity3d.com/Packages/com.unity.netcode@7.3/manual/testing/thin-clients.html, https://docs.unity3d.com/Packages/com.unity.netcode@7.3/manual/optimization/optimize-ghosts.html
- Netcode for GameObjects CLI/local multiplayer testing: https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects@3.2/manual/unity-cli-commands.html, https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects%402.11/manual/tutorials/testing/testing_locally.html
- Network Simulator: https://docs.unity3d.com/Packages/com.unity.multiplayer.tools@2.2/manual/network-simulator.html
- Unity Accessibility module: https://docs.unity3d.com/6000.4/Documentation/Manual/accessibility/module-intro.html
- Xbox Accessibility Guidelines overview: https://docs.xbox.com/build/game-principles/accessibility/xbox-accessibility-guidelines
- Game Accessibility Guidelines: https://gameaccessibilityguidelines.com/full-list/
- WCAG 2.3.1: https://www.w3.org/WAI/WCAG22/Understanding/three-flashes-or-below-threshold
- Unity Analytics events/privacy: https://docs.unity.com/en-us/analytics/events/record-event, https://docs.unity.com/en-us/analytics/privacy-and-consent/manage-data-privacy
- Reference game page: https://store.steampowered.com/app/5601470/I_Found_A_Vault_Full_Of_Gems_So_Now_Im_Stealing_Every_Single_One/
- Reference game achievements/community evidence: https://steamcommunity.com/achievements/5601470, https://steamcommunity.com/app/5601470/reviews/, https://steamcommunity.com/app/5601470/discussions/
- Bloodshot repository/docs/QA: https://github.com/anomalyco/bloodshot, https://github.com/anomalyco/bloodshot/blob/dev/ARCHITECTURE.md, https://github.com/anomalyco/bloodshot/blob/dev/skills/bloodshot/references/qa.md
