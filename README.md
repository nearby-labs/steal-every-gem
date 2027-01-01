# Steal Every Gem

An original Unity 7 first-person incremental heist game inspired by the mechanics of vault-scale gem collection: excavate impossible treasure chambers, fence the loot, upgrade from bare hands to industrial machines, and automate the theft of every last gem.

Unity 7 powers the realtime game. [Bloodshot](https://github.com/anomalyco/bloodshot) is used as the offline code-first cinematic/procedural media pipeline for original trailers, key art, and rendered story moments.

This project does not copy reference game assets, video, audio, logos, or store artwork.

## Current status

Early production skeleton. Read:

- `docs/REFERENCE_AUDIT.md` — mechanics/visual facts and originality constraints
- `docs/ARCHITECTURE.md` — implementation architecture and parallel-agent ownership
- `docs/DEVELOPMENT_LOG.md` — current progress, risks, and prioritized backlog

## Toolchain targets

- Unity `7000.0.0b2` beta, Linux-first validation
- Universal Render Pipeline `17.7.0`
- Input System `7.0.0`
- Bloodshot `0.1.x` inside the pinned Ubuntu 24.04 Docker environment

## Repository layout

- `Assets/` — Unity project content and runtime/editor code
- `Tests/` — EditMode and PlayMode tests
- `BloodshotFilms/` — original Bloodshot film sources and production notes
- `Tools/` — local validation/build scripts
- `docs/` — direction, architecture, audit, backlog, and integration records

## Important development rules

1. Never create one GameObject per gem. Exact counts live in the virtual ledger; rendering uses bounded chunked/instanced density.
2. Keep gameplay simulation deterministic and fast-forwardable.
3. Stay inside assigned ownership lanes when working in parallel.
4. Do not ship placeholders, dead buttons, copied assets, or nonfunctional controls.
5. Validate with actual builds/playtests before claiming completion.
