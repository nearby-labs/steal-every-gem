# Bloodshot Cinematic Pipeline — ZERO COUNT working title

This is the production plan and integration contract for the original cinematic/media lane. It uses Bloodshot only as an offline deterministic renderer. Unity remains the runtime engine. No frame, audio, logo, typography, texture, model, or store copy from the reference game or video is used as source material.

## 1. Locked pipeline posture

- **Working title:** `ZERO COUNT` (replaceable through the title film's `title_choice` control; not a final trademark clearance).
- **Toolchain:** the supplied sibling checkout `/home/ubuntu/repos/bloodshot` at commit `ac83b8d8954307bd9f9a422d1a8dc7c485c01ee5` (`dev`, Blood `0.0.30-c28f09053`). This lane intentionally targets the validated checkout rather than mixing syntax across the older `v0.1.2` research pin.
- **Container:** `gem-heist-bloodshot:u24`, built from `Tools/Dockerfile.bloodshot`; CPU tracing is the correctness backend (`BLOODSHOT_TRACE=cpu`). GPU rendering is an optimization only.
- **Deterministic rule:** every film is a pure function of frame time, explicit controls, and fixed noise seeds. There are no wall-clock reads, unseeded randomness, or cross-frame mutable simulation state.
- **Output use:** noninteractive cinematics, menu/store/key-art plates, lighting/material reference, and static GLB blockout. Bloodshot output never drives gameplay truth or substitutes for runtime collection feedback.

## 2. Film inventory

Canonical metadata lives in `BloodshotFilms/manifests/cinematic-manifest.json`. The initial teaser is six original shots, 29 seconds total before editorial trims.

| Film | Seconds | Type | Production purpose | Primary deliverables |
|---|---:|---|---|---|
| `vault_reveal` | 6.0 | path-traced 3D | Intro reveal: original radial hatch opens over a luminous gem reservoir | MP4, stills, GLB hatch blockout |
| `gem_macro` | 4.0 | path-traced 3D | Material quality bar for original faceted gem shapes and lighting | key-art/detail stills, EXR plates |
| `vacuum_stream` | 6.0 | path-traced 3D | Core extraction fantasy: bounded hero gems plus procedural flow, never millions of objects | MP4, previs, stills |
| `layer_transition` | 5.0 | path-traced 3D | Descent through five color-separated original strata bands | MP4, stills, GLB shaft blockout |
| `vault_completion` | 5.0 | path-traced 3D | Final counter hush, zero state, hatch release, empty-space reveal | MP4, stills |
| `zero_count_title` | 3.0 | 2D/2.5D motion graphics | Original trailer end card and printable key-art composition | MP4, PNG end card, optional alpha overlay |

Editorial trailer assembly is deliberately not a giant monolithic render. Render the shots, inspect stills, then assemble approved masters with `assemble_trailer.sh`; the manifest-owned teaser order is vault reveal, macro material beat, vacuum stream, layer transition, vault completion, and title card. Expansion candidates after approval: co-op multi-thief beat, black-market montage, geode crack, machine automation scale, and a 60–90 second trailer.

## 3. Deep-research alignment

- Chamber completion imagery is fenced-ledger completion, not merely excavation: `vault_completion` shows the final visible gem entering the counting aperture before the hatch releases.
- Vault strata are five exact gameplay layers per chamber. `layer_transition` uses five color-separated collars as cinematic shorthand, not six or a generic mine shaft.
- Logical chamber scales remain exact ledger quantities (1M/10M/100M). Films never imply that every ledger gem is an individually rendered mesh; density is a bounded perceptual treatment.
- FACETS is intentionally not depicted in this first teaser because deep research corrects the board to three pages (10+6+4 stones, 20 total) while the foundation contract still exposes an older two-board shape. Depicting it now would bake in a known integration mismatch.

## 4. Visual rules

1. Gem density is perceptual, not literal. Foreground uses hundreds of deterministic faceted mesh instances at most; midground uses merged/scalloped beds; background uses color, haze, light, and parallax.
2. Gem meshes are original low-side lathe/shard forms with macro silhouette variation. They are not copied or traced from reference frames.
3. Architecture uses an original midnight-blue enamel/alabaster/copper counting-vault language rather than the reference green-gold checkerboard composition.
4. Cameras are slow, legible, and physically motivated. No frame-by-frame imitation of reference compositions.
5. Audio is sparse synthesized caper/machinery material: ticks, risers, servo impacts, and completion hush. Silence stays intentional; no synthetic room bed by default.
6. Every art-directable value that affects reproducibility is exposed through `FilmParams` or documented constants.

## 5. Bloodshot source layout

`BloodshotFilms/films/` is the canonical source of truth. Bloodshot's current CLI discovers films only inside its own `src/examples` tree, so `BloodshotFilms/tools/sync_to_bloodshot.sh` copies the canonical sources into the sibling checkout as uncommitted build inputs under `src/examples/flagship/`. Generated copies are never canonical and must not be edited.

```text
BloodshotFilms/
  films/                  canonical .blood sources
  manifests/              machine-readable shot/artifact/QA manifest
  tools/                  sync, validation, render, transcode, and C# test harnesses
  UnityIntegration/       embedded-package-ready Unity integration source
Artifacts/Cinematics/     local generated media, intentionally gitignored
```

## 6. Exact local commands

From the repository root:

```sh
# One-time container/toolchain setup. The sibling checkout must exist at ../bloodshot.
./Tools/bloodshot_docker.sh build-image
./Tools/bloodshot_docker.sh setup

# Copy canonical film sources into the Bloodshot checkout and validate source/manifest hygiene.
./BloodshotFilms/tools/sync_to_bloodshot.sh
./BloodshotFilms/tools/validate_static.sh

# Compile and verifier-check every film. CPU is the reference backend.
./BloodshotFilms/tools/verify_all.sh

# Single-film examples after syncing:
./Tools/bloodshot_docker.sh build vault_reveal
./Tools/bloodshot_docker.sh verify vault_reveal --json

# Inspect parametric controls without rebuilding or rendering:
docker run --rm --user "$(id -u):$(id -g)" \
  -e HOME="$HOME/bloodshot-docker-home" \
  -v "$HOME/bloodshot-docker-home:$HOME/bloodshot-docker-home" \
  -v "$(cd .. && pwd):/work" \
  -w /work/bloodshot gem-heist-bloodshot:u24 \
  ./target/vault_reveal --params --json
```

### Still/contact-sheet approval loop

Use low-sample stills before any full 1080p60 render. Frames below are the manifest approval frames. The scripts default to Bloodshot's `--layout-size` mode, which preserves the authored 960×540-point composition (including 2D typography) instead of accidentally expanding the logical canvas.

```sh
./BloodshotFilms/tools/render_stills.sh vault_reveal
./BloodshotFilms/tools/render_stills.sh all
```

Equivalent direct command shape inside the Bloodshot checkout/container:

```sh
BLOODSHOT_TRACE=cpu BLOODSHOT_SPP=1 \
  ./target/vault_reveal --layout-size \
  --stills ../steal-every-gem/Artifacts/Cinematics/stills/vault_reveal \
  --at f0,f90,f180,f270,f330 --json
```

### Final render, audio, GLB, and Unity derivatives

```sh
# Final contiguous master for one shot or all shots (expensive; run only after still approval).
./BloodshotFilms/tools/render_all.sh master vault_reveal
./BloodshotFilms/tools/render_all.sh master all

# Optional hardware acceleration when the host has NVIDIA Container Toolkit configured.
# Output settings are unchanged; the GPU only replaces the CPU tracing backend.
BLOODSHOT_DOCKER_GPU=1 ./BloodshotFilms/tools/render_all.sh master all

# No-audio timing/layout previs.
./BloodshotFilms/tools/render_all.sh previs vacuum_stream

# Preview-resolution gameplay cinematics: 60 fps master-preset picture/audio at
# reduced pixel dimensions and sample count. These are integration unblockers,
# not replacements for the full-resolution masters.
BLOODSHOT_PREVIEW_SIZE=960x540 BLOODSHOT_PREVIEW_SPP=12 \
  ./BloodshotFilms/tools/render_all.sh preview vault_reveal
BLOODSHOT_PREVIEW_SIZE=960x540 BLOODSHOT_PREVIEW_SPP=12 \
  ./BloodshotFilms/tools/transcode_unity.sh vault_reveal preview
BLOODSHOT_PREVIEW_SIZE=960x540 BLOODSHOT_PREVIEW_SPP=12 \
  ./BloodshotFilms/tools/qa_delivery.sh vault_reveal preview

# Static geometry interchange at the documented approval frames.
./BloodshotFilms/tools/export_blockout_glbs.sh all

# Key-art PNG at the documented title-card approval frame.
./BloodshotFilms/tools/export_keyart.sh zero_count_title

# Unity Linux-editor opaque derivatives: VP8/Vorbis WebM.
./BloodshotFilms/tools/transcode_unity.sh vault_reveal
./BloodshotFilms/tools/transcode_unity.sh all

# Strict six-shot teaser assembly after every referenced master exists.
./BloodshotFilms/tools/assemble_trailer.sh

# Container metadata plus Bloodshot picture/audio QA for completed deliverables.
./BloodshotFilms/tools/qa_delivery.sh zero_count_title
```

`render_all.sh` intentionally renders only on explicit invocation and writes logs beside the artifacts. Master and preview-master renders pass Bloodshot `--resume`, staging frames atomically under `<out>.resume/` so interrupted long path-traced renders can continue without changing deterministic output settings. Preview mode keeps the master preset's 60 fps rate, shutter, and audio while overriding only output dimensions, backing scale, and `BLOODSHOT_SPP`; it writes below `Artifacts/Cinematics/preview/<size>-spp<samples>/` so it cannot overwrite final masters. `transcode_unity.sh` uses FFmpeg `-bitexact` on input and output so a fixed master produces a byte-repeatable WebM in the same toolchain/container environment. Nothing under `Artifacts/` is committed.

## 7. Deterministic QA gate

Run all four layers before delivery.

1. **Static/verifier:** `./BloodshotFilms/tools/verify_all.sh`; every film JSON must contain `"clean":true`.
2. **Stills/contact:** `./BloodshotFilms/tools/render_stills.sh all`; inspect first/middle/last action frames and one detail crop. Do not render full shots until stills are approved.
3. **Raw-frame repeat determinism:** `./BloodshotFilms/tools/check_frame_determinism.sh <film>` performs two same-container short renders with `--frame-hashes` and compares the captured hash sequences byte-for-byte. Same-environment equality is required; heterogeneous render-farm equality is a separate experiment.
4. **Delivery QA:** `./BloodshotFilms/tools/qa_delivery.sh <film> [master|preview]` validates MP4/WebM codec, resolution, frame rate, duration, channel/sample-rate metadata with `ffprobe`, then runs Bloodshot WCAG/picture-health and audio QA on the contiguous master. QA only final deliverables, not arbitrary excerpts.

## 8. Unity integration contract

The integration-ready local package source is in `BloodshotFilms/UnityIntegration` and is installed by `Packages/manifest.json` as `file:../BloodshotFilms/UnityIntegration`. Keeping the package at that path avoids a copied parallel integration source.

Integration lead steps:

1. Place validated WebM derivatives in `Assets/Video/Cinematics` for Linux-editor iteration or `StreamingAssets/Cinematics` for platform-direct playback. Keep MP4 masters outside runtime when targeting Linux editor.
2. Add a `CinematicPlayer` object using `CinematicPlaybackController`: `VideoPlayer.renderMode = RenderTexture`, exact 1920×1080 render texture, prepare-before-reveal, audio routed through `AudioSource` when mixer ducking matters.
3. Display the render texture through UGUI `RawImage` or a world-space unlit material. The UI lane owns layout/letterbox presentation; this lane supplies `CinematicLetterbox` aspect-fit math and the playback controller.
4. Central gameplay/progression integration resolves `ICinematicCueAdapter` and calls `PlayIntroReveal`, `PlayChamberLayerTransition`, or `PlayFinalCompletion` after the corresponding simulation transition is committed. The cinematic service never mutates simulation state, and missing media returns explicit `MediaMissing` acceptance rather than fake playback.
5. Required scene hooks are documented in `docs/cinematic/UNITY_INTEGRATION.md`; no shared scene file or `VerticalSliceGameController` rewrite is owned by this lane.

## 9. Acceptance criteria for this lane

- Six canonical `.blood` film sources compile and pass `verify` in the pinned container.
- Static validation covers manifest consistency, forbidden copied-media references, exact artifact paths, required approval frames, deterministic seeds, command coverage, and C# integration logic.
- C# pure logic compiles and its console tests pass with the local Unity Mono toolchain; exact uGUI runtime sources, the cinematic package, its bootstrap dependency closure, editor validation, and package tests compile against Unity 7 assemblies with the editor's bundled dotnet Roslyn compiler.
- GLB/key-art/full renders are generated artifacts, not committed binaries. The zero-count title master/WebM path has been used as the end-to-end smoke render; longer path-traced shots are rendered only after still approval because CPU cost is significant.
- Integration gaps are reported explicitly rather than editing foundation contracts or shared project files.
