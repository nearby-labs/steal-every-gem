# Cinematic spike: Escalation

This document is the integration handoff for the first Bloodshot media spike. The implementation
lives only in `BloodshotFilms/escalation/`; this lane intentionally makes no Unity runtime,
bootstrap, manifest, scene, package, or shared `.meta` changes.

## Deliverable

- Film source: `BloodshotFilms/escalation/steal_every_gem_escalation.blood`
- Validation utility: `BloodshotFilms/escalation/validate_escalation.sh`
- Bloodshot build/copy instructions: `BloodshotFilms/README.md`
- Production notes and validation summary: `BloodshotFilms/escalation/README.md`

The source implements a complete 18-second original cinematic rather than a static moodboard:
vault reveal, bare-hand extraction, four escalating tool beats, industrial automation, a three-chamber
descent with exact ledger counts, and an original title mark/card.

## Relationship to the Bloodshot integration brief

`docs/research/BLOODSHOT_INTEGRATION.md` recommends production-pinning Bloodshot `v0.1.2`
(`51d990d40acee1a1f05b49c5e3b9806cad23548a`). This spike now treats that as the canonical
reproduction target. The same unmodified film source was also verified against the newer inspected
`dev` revision `ac83b8d8954307bd9f9a422d1a8dc7c485c01ee5`, so the integration lead has a measured
upgrade path rather than an untested version jump.

The validation utility refuses any other Bloodshot revision. That is deliberate: upstream is moving
quickly, and a floating `dev` checkout would make the cinematic pipeline non-reproducible.

## Why this fits the game pillars

The film translates the target mechanics escalation into readable cinematic cause and effect:

1. **Scale contrast** — the thief remains small against a chamber of impossible density.
2. **Tactile first theft** — hands and individual stones establish the fantasy before abstraction.
3. **Tool multiplication** — bucket, vacuum, net, and tube lance increase throughput without changing
   the core action language of arcs, suction, and flowing stones.
4. **Automation fantasy** — sixteen intake bells, floor chutes, colored streams, and courier drones make
   the machine feel industrial rather than magical.
5. **Ledger pressure** — the exact counts `1,000,000`, `10,000,000`, and `100,000,000` make the
   long-term objective explicit.

## Exact local validation performed

The film source was copied byte-for-byte into local Bloodshot checkouts as
`src/examples/studies/steal_every_gem_escalation.blood` and compiled in the pinned Ubuntu 24.04
Docker image already defined by the game repo.

Verifier results for the final source:

```text
Bloodshot v0.1.2 / Blood 0.0.23: CLEAN (1080 frames, 0 findings, 326 ms)
Bloodshot dev ac83b8d / Blood 0.0.30: CLEAN (1080 frames, 0 findings, 248 ms)
```

Canonical `v0.1.2` render and delivery validation:

- full render completed: 1080 frames, 1920×1080 at 60 fps, 18.000 seconds
- encoded streams inspected with `ffprobe`: H.264 video, AAC audio, 48 kHz stereo, 1080/1080 frames
- repeated 120-frame raw-frame determinism runs produced identical BGRA SHA-256 hashes for every
  frame and byte-identical proof MP4s
- Bloodshot delivery QA passed picture and audio checks with 0 flash violations, 0 clipped samples,
  and 0 clicks
- embedded verifier audio QA passed with integrated loudness `-20.52 LUFS`, true peak `-2.60 dBTP`
- decoded audio inspection reported mean volume `-25.1 dB` and max volume `-2.5 dB`

Visual inspection actually performed:

- 12-frame contact sheet across all major acts
- targeted shuttered stills at the bare-hand, gem-vac, cargo-net, and tube-lance beats
- final encoded-MP4 tile extraction after render

Repository hygiene validation:

```bash
python3 Tools/validate_repository.py
```

was also run. It failed for 18 pre-existing orphan Unity folder `.meta` files under `Assets/`
(for example `Assets/Art/Materials.meta` and `Assets/Scripts/Runtime/Core.meta`). Those files are
outside this lane's ownership, are present in the shared base branch, and were not introduced by this
spike. No Unity files were changed here.

## Integration notes for the core/media lead

- Treat the `.blood` file as an offline media source, not gameplay code.
- Do not import `BloodshotFilms` into Unity assemblies. There is no C# API surface in this lane.
- Follow `docs/research/BLOODSHOT_INTEGRATION.md` for the eventual `CinematicPlayer` implementation:
  prepared `VideoPlayer`, `RenderTexture`, UGUI `RawImage`, mixer-routed audio, and platform-specific
  codec selection.
- If a rendered video is needed inside Unity later, render it from the Bloodshot source and then decide
  whether the integration lead wants a committed compressed proxy, a StreamingAssets copy step, or an
  external build artifact. This spike deliberately does not commit rendered media.
- Linux Unity Editor iteration may need the VP8/Vorbis WebM derivative described in the integration
  brief; the canonical master here is H.264/AAC MP4.
- The cinematic has no dependency on the coming core contracts. Any future runtime trigger can be a
  plain wrapper that plays the rendered asset or links to the external media build.
- If the core contracts define a canonical aspect ratio other than 16:9, adjust the film's composition
  rather than cropping the current 1080p60 master blindly.
- The title text and invented crystalline mark are original to this project and can be replaced later
  by a canonical brand pass without affecting the first five acts.

## Exact reproduction layout

The Docker wrapper expects sibling checkouts:

```text
<repos-root>/steal-every-gem
<repos-root>/bloodshot
```

Canonical clone:

```bash
cd <repos-root>
git clone --depth 1 --branch v0.1.2 https://github.com/anomalyco/bloodshot bloodshot
```

Minimal reproduction from `steal-every-gem`:

```bash
Tools/bloodshot_docker.sh build-image
Tools/bloodshot_docker.sh setup
BloodshotFilms/escalation/validate_escalation.sh verify
```

Optional inspection/render:

```bash
BloodshotFilms/escalation/validate_escalation.sh strip
BloodshotFilms/escalation/validate_escalation.sh render
```

For delivery QA on a rendered file inside the Bloodshot checkout, the working v0.1.2 syntax is:

```bash
./scripts/bloodshot qa --video target/steal_every_gem_escalation.mp4 --check-audio --json
```

## Risks and follow-ups

- Bloodshot is an external pre-1.0 toolchain; exact revision and container pinning are required.
- Cross-machine or cross-architecture render determinism remains unproven. Same-container repeatability
  was validated only for the first 120 frames plus full local render/QA.
- The current film is stylized 2D vector motion graphics, not a Unity in-engine cinematic. It can be used
  as key media, a trailer animatic, or a reference for later in-engine cinematic blocking.
- The film has not been playtested in Unity; no Unity integration or playtesting is claimed.
- The shared repository hygiene gate currently fails outside this lane because of orphan Unity folder
  `.meta` files in `Assets/`; the core/integration owner should resolve that independently.
