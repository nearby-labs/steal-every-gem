# Research Integration Decisions

This file is the integration lead's current decision filter for the specialist research in this directory. It resolves conflicts before implementation lanes consume the research.

## Binding decisions

1. **Fidelity target remains the reference structure.** Use exactly 1,000,000 / 10,000,000 / 100,000,000 gems, five layers per chamber, nine tools, 44 bags, FACETS, geodes, rare gems, machines, achievements, and one shared wallet/individual bags. Do not adopt the creative-direction proposal to restructure the game to 1M/9M/90M; that proposal is useful for original surface ideas, not progression structure.
2. **Original expressive identity, faithful mechanics.** Mechanics, counts, tuning facts, and system behavior may be recreated. Names, characters, architecture, UI art, audio, cinematics, and all assets must be original and must not copy the reference game's expressive content.
3. **Economy starting point.** `ECONOMY_PROGRESSION.md` is the primary tuning source. Treat its `[V]` anchors as target constraints and its `[I]`/`[D]` values as first-pass tuning subject to fast-forward telemetry and playtests.
4. **Scale architecture.** Never represent every logical gem as a GameObject, entity, network object, or audio voice. The authoritative model is exact aggregate counts in deterministic spatial chunks; rendering materializes only visible surfaces/clusters.
5. **Runtime architecture.** Use GameObjects/MonoBehaviours for actors, tools, UI, machines, and composition; use custom Burst/Jobs/native collections only for dense gem simulation/rendering hot paths. Do not make full ECS the foundation on Unity `7000.0.0b2`.
6. **Multiplayer posture.** Single-player must work first. Co-op is isolated behind server-authoritative interfaces and must replicate extraction events/chunk deltas, never individual gems. Do not commit the main loop to a Netcode package until the single-player simulation is stable.
7. **Bloodshot posture.** Bloodshot is an offline deterministic media/cinematic/procedural-generation pipeline. It is not a runtime dependency of the Unity player.
8. **Audio posture.** `AUDIO_DIRECTION.md` is the primary audio reference. Use original procedural/generated variations and strict voice aggregation; do not rip or clone reference audio.
9. **QA posture.** `QA_AUTOMATION.md` is binding for test strategy: deterministic replay, fast-forward simulation, save-fuzzing, screenshot/performance gates, and independent bug-hunt passes are required before final delivery.

## Corrections and cautions

- `UNITY7_ARCHITECTURE.md` contains useful architecture guidance but at least one package-version claim is wrong for the installed editor: the local Unity `7000.0.0b2` installation ships built-in URP `17.7.0`, Input System `7.0.0`, uGUI `7.0.0`, and Timeline `7.0.0`; the project compiles and builds with those versions. Verify package claims against `Packages/packages-lock.json` and the local editor before acting on them.
- The creative-director brief's original antagonist/title/tool-skin ideas are optional expressive-layer inspiration. They must not displace the user's requested full recreation scope or exact progression facts.
- Observed reference prices/rates are incomplete. Implementation may start from inferred values, but every inferred value must be easy to tune in data rather than hard-coded across systems.

## Immediate implementation consequences

- Foundation contracts must expose exact integer gem counts and deterministic chunk/cell coordinates.
- Economy data should be generated from tables close to `ECONOMY_PROGRESSION.md`, including all 44 bags and tool price anchors.
- The first playable does not need co-op, Bloodshot cinematics, all machines, or final art; it does need movement, collection, exact bag/fence/wallet loop, black-market upgrade, save/load, and measurable performance.
- Research documents are inputs, not excuses to delay implementation. When research conflicts with working playtest evidence, playtest evidence wins and this file must be updated.
