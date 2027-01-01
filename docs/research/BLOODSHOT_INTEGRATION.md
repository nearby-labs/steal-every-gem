# Bloodshot + Unity 7 cinematic pipeline brief

Purpose: production guidance for an original, legally clean gem-vault heist game inspired only by the mechanics/experience of Steam app 5601470 and the cited playthrough. Do not copy reference art, audio, video, logos, text, model proportions, or assets. This is a research/design brief, not implementation.

## 1. Opinionated decisions

1. Pin Bloodshot `v0.1.2` for the first production pipeline: commit `51d990d40acee1a1f05b49c5e3b9806cad23548a`, tag `v0.1.2`, stable CLI manifest version `0.1`, release sequence `10`, published `2026-12-31T15:27:59Z`. Do not track floating `dev`.
2. Build and render inside a pinned Ubuntu 24.04 x86_64 Docker image. The Ubuntu 22.04 host cannot run these binaries: observed missing `GLIBC_2.38`, `GLIBC_ABI_DT_RELR`, plus system `libGLU`/`libexif` dependencies.
3. Use CPU tracing (`BLOODSHOT_TRACE=cpu`) as the CI/reference backend. On the validation VM there was no GPU; forced software Vulkan/wgpu paths were slower than CPU, while `auto` correctly fell back to CPU. Hardware acceleration is an optimization lane, not the correctness baseline.
4. Treat Bloodshot as a cinematic/key-art/material-reference renderer, not as the runtime world renderer. Unity owns interactive gameplay. Bloodshot outputs finished video, stills, glTF blockout meshes, and visual reference frames.
5. Use Bloodshot video only for noninteractive or weakly interactive presentation: boot/title/menu cinematics, campaign intro/outro, upgrade-screen ambience, animated UI plates, store/key art, and marketing captures. Do not use video as a substitute for gameplay-critical vacuuming, movement, collision, networking, or feedback.
6. Use glTF/GLB only for static geometry/material interchange and scale/blockout. It does not transfer Bloodshot cameras, lights, animation, simulation, grading, or path-traced appearance.
7. Build the first teaser as five short films totaling about 27 seconds, not a full 90-second trailer. CPU path tracing at 1080p60 is expensive; prove visual direction and Unity integration before scaling up.

## 2. Verified upstream facts

- Repository: `https://github.com/anomalyco/bloodshot/`; default branch observed as `dev`.
- `v0.1.2` uses Blood `0.0.23` pinned by `scripts/BLOOD_SHA` to `f3fc22cb0beab5bef698feaf274a7d472deb61af`.
- Current `dev` commit inspected was `ac83b8d8954307bd9f9a422d1a8dc7c485c01ee5` and used Blood `0.0.30`; do not mix films/toolchains across these pins.
- Bloodshot is MIT-licensed. Linux prebuilt archives bundle dynamically linked FFmpeg shared libraries with LGPL notices. Encoding shells out to an `ffmpeg` executable on `PATH`; bundled shared libraries alone are not a complete software-encoding solution.
- For software H.264/HEVC rendering, Bloodshot invokes `libx264`/`libx265`; use the GPL FFmpeg build in the renderer image. The LGPL build is redistribution-friendlier but does not provide those encoders.
- Linux films require Wayland/XCB/xkbcommon development headers even for headless renders, including `BLOODSHOT_TRACE=cpu`.
- Oldest verified FFmpeg for source Linux films is 6.1.1, but use FFmpeg 8.1+ in production because transparent ProRes/WebM conversion uses `setparams=alpha_mode` and `scale=in_transfer` behavior absent from FFmpeg 6.1.1. The optional `bloodshot frames` tool requires FFmpeg 8+.
- v0.1.2 docs pin wgpu-native `v29.0.1.1`; the validated Docker image used that exact zip, sha256 `95a4d90c071005a98d03eab348beaa6b07e16eb00d1dcdb9f8348f75eb97ec5a`.
- Validation host: Ubuntu 22.04.5 x86_64, Docker 29.10.0, no GPU, 8 CPU cores, 31 GiB RAM, AVX2/BMI2 present. Container: Ubuntu 24.04, glibc 2.39, clang-20 20.2, FFmpeg n8.3-1018-g945159fc5b, shaderc 2023.8, Mesa llvmpipe LLVM 20.2, no `/dev/dri`.

Standalone CLI lane:
- Install command documented upstream: `curl -fsSL https://anoma.ly/release/bloodshot/cli/stable/install | sh`.
- Stable Linux x64 tarball observed: sha256 `37a3842021b63577173ffcdda221608a6ac5f36ffa27f74e648754028fe73e2c`, size `72,162,343` bytes; install script sha256 `fc408c7b45d4fc534a6312385dc499cad100f97a9c698edea725ae2440562902`.
- The standalone CLI can render bundled demo films without the Blood compiler/assets, but it is not the custom-film authoring lane: its exposed help had no custom compile/build command. Authoring original shots requires a source checkout plus the pinned Blood/toolchain setup.
- Built v0.1.2 film binaries are native but not fully self-contained portable executables: observed size about 15 MiB each and dynamic links to system `libGLU`, `libexif`, and FFmpeg `libavformat.so.62`/`libavcodec.so.62`/`libavutil.so.60`. Copying film binaries to render nodes therefore requires the same dependency/container ABI, not just the binary file.

Validated in the Ubuntu 24.04 container against `v0.1.2`:
- `./scripts/bloodshot setup` completed and installed Blood `0.0.23-f3fc22cb0`.
- `./scripts/bloodshot verify copper_relay --json` exited 0 with `clean:true`, 150 frames, audio QA passed.
- `./scripts/bloodshot verify celadon --json` exited 0 with `clean:true`, 120 frames.
- `BLOODSHOT_TRACE=cpu BLOODSHOT_SPP=1 ./target/celadon --size 320x180 --scale 1 --stills target/stilltest --at f57 --json` wrote `target/stilltest/f57.png`.
- `BLOODSHOT_TRACE=cpu BLOODSHOT_SPP=1 ./target/celadon --export-glb target/glbtest/celadon.glb --at f57 --json` wrote a valid GLB: 3 nodes, 3 meshes, 19,108 triangles, 3 materials, 0 textures, 555,576 bytes.
- On the newer `dev` commit, repeated identical-environment Copper Relay renders produced identical raw frame hashes and byte-identical MP4s; `proof --against` validated exact full RGB hashes in a cold replay. Cross-machine and cross-architecture determinism remain unproven.

## 3. Docker image and launch

Use the validated image as the baseline. It deliberately includes the GPL FFmpeg build for software `libx264`/`libx265` encoding.

```dockerfile
FROM ubuntu:24.04
ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update -qq && apt-get install -y -qq --no-install-recommends \
  clang clang-20 lld zlib1g-dev rsync unzip curl xz-utils ca-certificates git sudo jq openssl file bc pkg-config patchelf \
  glslc mesa-vulkan-drivers libvulkan1 vulkan-tools util-linux \
  libwayland-dev libxkbcommon-dev libx11-dev libxcb1-dev libxcb-randr0-dev libdbus-1-dev \
  libfribidi-dev libfreetype-dev libharfbuzz-dev libfontconfig-dev \
  libpng-dev libcairo2-dev libexif-dev libglu1-mesa-dev libicu-dev \
  fonts-noto-core fonts-dejavu-core fonts-liberation \
  && rm -rf /var/lib/apt/lists/*
RUN cd /tmp \
  && curl -fsSL --retry 3 -o wgpu.zip https://github.com/gfx-rs/wgpu-native/releases/download/v29.0.1.1/wgpu-linux-x86_64-release.zip \
  && printf '%s  %s\n' 95a4d90c071005a98d03eab348beaa6b07e16eb00d1dcdb9f8348f75eb97ec5a wgpu.zip | sha256sum -c - \
  && mkdir -p /opt/wgpu-29 \
  && unzip -q wgpu.zip 'include/webgpu/*' 'lib/*' -d /opt/wgpu-29 \
  && cp -a /opt/wgpu-29/include/. /usr/local/include/ \
  && cp -a /opt/wgpu-29/lib/libwgpu_native.* /usr/local/lib/ \
  && ldconfig \
  && rm wgpu.zip
RUN cd /tmp \
  && curl -fsSL --retry 3 -o ffmpeg.tar.xz https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/download/autobuild-2026-11-30-12-45/ffmpeg-n8.3-1018-g945159fc5b-linux64-gpl-shared-8.tar.xz \
  && printf '%s  %s\n' e74164b65c9ea1487ace76af2c1ff7b3b1476bd4d62bd584b0fd986e0a8f3222 ffmpeg.tar.xz | sha256sum -c - \
  && mkdir -p /opt/ffmpeg-8.3 \
  && tar -xJf ffmpeg.tar.xz -C /opt/ffmpeg-8.3 --strip-components=1 --wildcards '*/include/*' '*/lib/*.so*' '*/bin/ffmpeg' '*/bin/ffprobe' '*/LICENSE.txt' \
  && cp -a /opt/ffmpeg-8.3/include/. /usr/local/include/ \
  && cp -a /opt/ffmpeg-8.3/lib/lib*.so* /usr/local/lib/ \
  && cp /opt/ffmpeg-8.3/bin/ffmpeg /opt/ffmpeg-8.3/bin/ffprobe /usr/local/bin/ \
  && ldconfig \
  && rm ffmpeg.tar.xz
ENV WGPU_HOME=/opt/wgpu-29 \
    CC=clang-20 \
    BLOOD_CC=clang-20 \
    SOURCE_DATE_EPOCH=1700000000
RUN (userdel -r ubuntu 2>/dev/null || true) && useradd -m -u 1000 -s /bin/bash dev && echo 'dev ALL=(ALL) NOPASSWD:ALL' > /etc/sudoers.d/dev
USER dev
WORKDIR /work/bloodshot
```

Build and run it with the checkout and cache bind-mounted. Run as the host UID to avoid root-owned files leaking onto the bind mount.

```sh
docker build -t bloodshot-u2404-v012 -f Dockerfile .
mkdir -p "$PWD/blood-cache" && chmod 700 "$PWD/blood-cache"
docker rm -f bloodshot-v012 >/dev/null 2>&1 || true
docker run -d --name bloodshot-v012 --user 1000:1000 \
  -e HOME=/home/dev \
  -e BLOOD_CACHE_DIR=/home/dev/blood-cache \
  -v "$PWD/blood-cache:/home/dev/blood-cache" \
  -v "$PWD/bloodshot:/work/bloodshot" \
  -w /work/bloodshot \
  bloodshot-u2404-v012 sleep infinity
```

Inside the container:

```sh
./scripts/bloodshot setup
./scripts/bloodshot verify copper_relay --json
./scripts/bloodshot verify celadon --json
mkdir -p target/stills target/glb
BLOODSHOT_TRACE=cpu ./target/celadon --stills target/stills --at f57 --json
BLOODSHOT_TRACE=cpu ./target/celadon --export-glb target/glb/celadon.glb --at f57 --json
./scripts/bloodshot render copper_relay target/relay.mp4 --from f60 --to f150
```

Pitfalls:
- Use a fresh `0700` `BLOOD_CACHE_DIR` outside the checkout. Do not reuse a root-owned or host-incompatible cache.
- Do not compile as root when the checkout is a host bind mount.
- Do not assume small renders are valid layout tests: `copper_relay` at `--size 320x180` failed pre-render verification with clip violations even with `--scale 1`. Use `--draft`/`--previs` or full HD for layout-heavy 2D films. The 320×180 celadon still succeeded because it is a 3D-only path-traced frame.
- `--frame-hashes` is a boolean flag, not an output-file option; hashes are printed/reported, so capture stdout/stderr or the invoking wrapper's JSON/log output.
- The direct Vulkan path requires Vulkan 1.2, compute, acceleration structure, ray query, buffer device address, and deferred host operations. A 1080p frame alone needs about 190 MiB of storage buffer. Do not assume containerized cloud CI has a usable GPU.

## 4. How to author original cinematic shots

Bloodshot films are pure functions `t_ns -> Frame`. Keep this invariant strict:

- no wall-clock reads;
- no unseeded randomness;
- no cross-frame mutable state in `draw`;
- all apparent randomness from deterministic hashes/noise/seeded recipes;
- picture and audio cues on one `BeatGrid`;
- hard cuts declared in scene cut metadata.

Start from two validated examples:
- `src/examples/flagship/celadon.blood`: model for path-traced 3D, controlled camera, physical materials, shuttered stills, GLB export. It uses a parametric CLI, a deterministic `sample_key`, finite `spp`/`bounces`, denoising, exposure, and camera poses computed from eased normalized time.
- `src/examples/flagship/copper_relay.blood`: model for beat-synchronized 2D/2.5D motion graphics, audio generation, `BeatGrid.new(120.0)`, shutter samples, and conditional score construction only when audio is requested.

Recommended original-film structure:
- One folder per shot under the project's cinematic tree, conceptually mirroring upstream `src/examples/<group>/<shot>/main.blood` conventions.
- Expose art-directable controls through the parametric CLI (`--params`, `--set`, `--params-json`): cut times, camera intensity, gem density, vacuum strength, light temperature, exposure, strata palette seed, and machine reveal timing.
- Use `bloodshot.run_parametric_cli(args, bind_controls, build_film)` or the exact equivalent in the pinned revision.
- Keep low-resolution lookdev loops separated from final 1080p60 renders.

Visual-density rule for gems: do not literally place millions of gems. Bloodshot uses a 104-float instance record per ordinary static 3D draw instance: 416 bytes per instance in the packed per-frame stream before meshes, BVH, tracing, denoising, and compositing. One million instances would be about 416 MB of instance records per frame before actual rendering work. Instead:
- foreground/contact gems: hundreds to a few thousand deterministic low-poly faceted mesh instances;
- moving vacuum stream: procedural/keyframed trajectories plus a limited hero subset;
- midground: merged gem-bed patches, clustered meshes, displacement/heightfield or terrain-like surfaces;
- background: procedural color strata, texture detail, haze, lighting, and parallax;
- use camera-frustum and screen-space density controls, not uniform density everywhere.

This is inference, but it is the only practical CPU cinematic path. It also matches the reference experience perceptually: the audience reads density, motion, color variety, and suction flow, not literal object count.

Materials and lighting direction:
- Use closed faceted gem meshes with OpenPBR-style transmission, IOR, absorption tint, dispersion/scatter where affordable, low roughness on hero gems, and controlled color variation by deterministic palette seed.
- Prefer physically meaningful brass/painted metal/ceramic/tile materials over flat gray boxes.
- Use `transparent_shadows` and appropriate split-glass settings for thin/transparent objects where supported; validate cost.
- Use haze/medium sparingly for depth and light shafts; enable light sampling if used.
- Grade with the built-in cinematic grade rather than ad hoc post-processing. Use `studio_neutral` or a restrained custom reference for material validation, then a stronger final look for marketing.

Audio direction:
- Build a sparse, musical extraction montage rather than thousands of literal gem collisions.
- Use deterministic seeded click/chime events, vacuum rumble, tube whoosh, intake impacts, and machinery servo layers.
- Keep silence silent; do not inject a room-tone bed by default.
- Master once to BS.1770-4 with AAC headroom. Do not master sparse foley alone to `-16 LUFS` or use single-pass `loudnorm`.

## 5. Export matrix and commands

| Output | Bloodshot support | Use in project | Caveat |
|---|---|---|---|
| PNG stills | `--still`, `--stills` | key art, lighting reference, UI cards | Display-sRGB; `deep:true` can write 16-bit straight-alpha PNG |
| Linear EXR plates | `--negative` with `--stills` | compositing/reference | Before optics/titles; scene-linear, not final graded look |
| MP4 H.264/AAC | `--render` / `-o x.mp4` | main desktop/master video | Requires GPL FFmpeg software encoding lane unless hardware backend used |
| MOV ProRes 4444 | `.mov`/prores preset | editorial master, alpha-capable plate | Not usable as a normal Linux Unity Editor import per Unity format matrix |
| WebM VP9/Opus | `.webm`/`web-vp9` | web-oriented master, alpha-capable source | Not Unity's documented VP8/Vorbis import pairing; transcode for Linux editor use |
| WAV | `--audio-out` | audio inspection/reuse | 48 kHz stereo PCM |
| GLB | `--export-glb` | static meshes/blockout/reference | static instances only; no camera, lights, animation, simulation, grade, or baked path-traced look |
| Texture packs | no simple “export all textures” CLI | direct procedural textures or custom bake | `Tex2D` can often be consumed directly inside Bloodshot; Unity interchange needs explicit bake/export design |

Core render patterns:

```sh
# final 1080p60 shot render
./scripts/bloodshot render <shot> target/<shot>.mp4 --preset master

# no-audio proof render for timing/layout
./scripts/bloodshot render <shot> target/<shot>-previs.mp4 --previs

# stills at exact frames
./target/<shot> --stills target/<shot>-stills --at f0,f30,f60,f90 --json

# linear plates beside display PNGs
./target/<shot> --stills target/<shot>-plates --at f30,f60 --negative --json

# audio-only inspection
./target/<shot> --audio-out target/<shot>.wav --from f0 --to f180

# static geometry interchange
BLOODSHOT_TRACE=cpu ./target/<shot> --export-glb target/<shot>.glb --at f60 --json
```

Alpha specifics:
- `--transparent` preserves alpha for ProRes 4444 MOV, VP9 WebM, and 2D PNG `--still/--stills` workflows.
- Bloodshot documentation states that `Scene3D` and linear EXR plates remain opaque (`alpha = 1.0`). Plan alpha overlays as 2D compositing layers or rendered graphics plates, not as transparent path-traced 3D scene output.
- FFmpeg's default VP9 decoder can ignore/report alpha incorrectly. Validate alpha WebM by decoding explicitly with `-c:v libvpx-vp9` or `-c:v libvpx` and checking decoded RGBA.

Unity Linux-editor WebM transcode, validated for opaque video:

```sh
ffmpeg -y -v error -xerror -nostdin \
  -i target/<shot>.mp4 \
  -map 0:v:0 -c:v libvpx -crf 8 -b:v 0 -pix_fmt yuv420p \
  -map 0:a:0? -c:a libvorbis -q:a 5 -ar 48000 \
  target/<shot>-unity.webm
```

Validated output characteristics: VP8 video, yuv420p, BT.709 tags, original frame rate preserved, Vorbis audio at 48 kHz stereo.

Unity Linux-editor alpha VP8 transcode, validated with generated alpha media:

```sh
ffmpeg -y -v error -xerror -nostdin \
  -c:v libvpx-vp9 -i target/<overlay>-vp9-alpha.webm \
  -c:v libvpx -pix_fmt yuva420p -auto-alt-ref 0 -crf 8 -b:v 0 \
  -map 0:a:0? -c:a libvorbis -q:a 5 -ar 48000 \
  target/<overlay>-unity-alpha.webm
```

Transcodes are lossy derivatives. Deterministic validation applies to raw Bloodshot frames before encoding; do not expect transcoded VP8 frames to hash-match the H.264 master.

## 6. Deterministic QA gate

Use a four-layer gate:

1. Static/verifier gate

```sh
./scripts/bloodshot verify <shot> --json
```

Must print/encode `clean:true`. Note: this validates layout, motion, audio, budgets, clipping, contrast, oscillation, and related film rules; it does not prove the path-traced final look.

2. Contact-sheet and still gate

```sh
./scripts/bloodshot beats <shot>
./scripts/bloodshot strip <shot>
./target/<shot> --stills target/<shot>-stills --at f0,f15,f30,f45,f60 --json
```

Inspect images before any long render. For 3D shots, include at least first/middle/last action frames plus one close crop.

3. Raw-frame determinism gate

```sh
./target/<shot> -o target/<shot>-proof-a.mp4 --from f0 --to f120 --frame-hashes
./target/<shot> -o target/<shot>-proof-b.mp4 --from f0 --to f120 --frame-hashes
```

Compare the printed/reported raw BGRA SHA-256 sequence. On the newer dev validation lane, identical repeated same-container output and `proof --against` cold replay were verified. Make same-environment exactness the CI requirement. Treat cross-machine/cross-architecture equality as a separate experiment before relying on render farms.

4. Delivery QA gate

```sh
./scripts/bloodshot qa target/<shot>.mp4 --video --check-audio
ffprobe -v error -show_entries stream=codec_name,profile,width,height,pix_fmt,color_range,color_space,color_transfer,color_primaries,avg_frame_rate,sample_rate,channels,duration -of json target/<shot>.mp4
```

Full-duration Copper Relay QA passed in validation; a deliberately chopped 30-frame excerpt failed loudness/edge gates because the ending was cut off. That failure is expected. QA final contiguous deliverables, not arbitrary excerpts.

Parallel rendering:
- Use `--chunk k/N` for GOP-aligned chunks and `./scripts/bloodshot movie join` only with identical codec/profile/size/SAR/pixel-format/color/rate/timebase/extradata/audio settings.
- Prefer frame-range parallelism with identical settings over heterogeneous hardware. Hardware encoders (`nvenc`, `vaapi`, OS backends) are throughput options, not correctness references.

## 7. Unity 7 integration

### VideoPlayer cinematics

Use a dedicated `CinematicPlayer` scene/prefab:

- `VideoPlayer.renderMode = RenderTexture` for integration into UGUI/world UI.
- Create `RenderTexture` at the exact video pixel size, initially 1920×1080, 0 depth, 8-bit color for H.264/VP8 sources.
- Display through UGUI `RawImage`; use `AspectRatioFitter` or explicit letterbox logic.
- Set `playOnAwake=false`; call `Prepare()` and wait for `prepareCompleted` before revealing the UI to avoid first-frame pop/black flash.
- Use `VideoAudioOutputMode.AudioSource` when the game's mixer, ducking, or spatial/control logic matters; use direct output only for simple fullscreen playback.
- Keep gameplay input active separately; never encode interactive feedback latency into a pre-rendered cinematic.

Codec/import plan:
- Windows/macOS editorial path: MP4 H.264/AAC is the safest normal VideoClip import and target path.
- Linux Unity Editor path: Unity's documented supported import matrix does not list MP4/MOV as supported on Linux; use VP8/Vorbis WebM derivatives for editor iteration.
- Web target: Unity documentation expects VP8/VP9 WebM handling, but StreamingAssets files are used directly rather than transcoded. Test the exact browser matrix before shipping.
- Alpha overlays: validate empirically in Unity. Use the VP8 alpha transcode above and a shader/UI material that actually multiplies alpha; codec support in ffmpeg does not prove Unity preserves alpha.

### Key art and stills

- Use normal 8-bit display-sRGB PNG for first-pass Unity UI/key art because it is the lowest-risk import path.
- Use EXR only when HDR/linear compositing is genuinely needed and the texture importer/color-space behavior has been validated.
- Keep one authored lighting/material reference frame per shot in source control or artifact storage beside the Unity scene/implementation task.
- Do not use copyrighted Steam/YouTube frames as textures, plates, UI backgrounds, or training inputs. They may be used internally as high-level visual analysis references only.

### GLB import and glTFast

Recommendation: use Unity glTFast stable `6.22.0` initially (`com.unity.cloud.gltfast`), not experimental `7.0.0-exp.2`, because only import is required. If Unity 7 package resolution or behavior demands it, evaluate `7.0.0-exp.2` in a smoke-test branch. Do not float versions.

Expected glTFast support relevant to Bloodshot GLBs: baseColor/metallicRoughness, occlusion, emissive, normal maps, transmission and clearcoat families are broadly supported; `KHR_materials_specular`, `KHR_materials_sheen`, `KHR_materials_dispersion`, and `KHR_materials_scatter` are documented as not supported. Therefore:
- GLB is not final material parity.
- Import GLB for dimensions, silhouette, kit pieces, collision proxies, and animation/blockout reference.
- Rebuild gem/vault materials in Unity shaders using Bloodshot stills as target frames.
- Validate units/handedness with a small asymmetric calibration mesh before batch conversion; do not assume transforms are correct merely because the GLB parses.

### Runtime/gameplay boundary

Bloodshot cinematic output must not drive gameplay truth. For vacuuming, gem movement, tools, tube networks, upgrades, co-op, and extraction machinery, implement runtime systems natively in Unity. Use the cinematic only to establish fantasy, pacing, camera language, lighting targets, sound direction, and composition.

## 8. First teaser shot list

Target: five original films, about 27 seconds total, 1080p60 final but first approved at still/contact-sheet level. Original title placeholder: `Hollow Vault`. No copied marks or typography.

1. `vault_reveal` — 6 s — path-traced 3D
   - Black-green vault throat, original brass radial hatch, checker floor abstracted into a new pattern.
   - Camera: slow lateral push-in, then subtle rise as hatch segments rotate open.
   - Beat: servo charge at 1.0 s, first slit of gem light at 2.5 s, full opening at 4.5 s.
   - Exports: final MP4, hero stills f0/f90/f150/f270, GLB hatch blockout at f150.
   - Purpose: establishes scale, material language, original vault identity.

2. `gem_macro` — 4 s — path-traced 3D
   - Macro lens glides over a small hero cluster of original faceted gems in emerald, cyan, magenta, amber, and violet.
   - Dense bed implied by merged/texture midground; only foreground individually modeled.
   - Beat: vacuum rumble begins at 3.0 s; outer gems tremble at 3.5 s.
   - Exports: key-art stills, negative EXR plates, no GLB unless hero meshes are reused.
   - Purpose: defines material/light quality bar.

3. `vacuum_stream` — 6 s — 3D plus light 2D overlay
   - First-person-inspired but original composition: wide suction cone lifts gems into a ribbed tube port.
   - 200–800 foreground trajectories, not millions; speed lines/mist/procedural motion blur carry the rest.
   - Camera: low angle, slight handheld spring, never copies reference framing exactly.
   - Beat: suction onset, first impact clink, stream saturates, cut on intake thump.
   - Exports: final MP4 and previs; no alpha requirement.
   - Purpose: core extraction fantasy.

4. `strata_flythrough` — 8 s — path-traced 3D
   - Continuous glide down a vast shaft with original colored gem strata, tube arteries, and an oversized extraction machine in the distance.
   - Foreground clusters real; mid/far density merged/procedural; haze and light shafts provide scale.
   - Camera: one continuous eased descent with a late banking move; no shaky-cam imitation of the reference.
   - Beat: machine lights sequence at 5 s, reveal hits at 7 s.
   - Exports: final MP4, GLB machine shell blockout, key stills.
   - Purpose: scope/depth/upgrade aspiration.

5. `hollow_vault_title` — 3 s — 2D/2.5D motion graphics
   - Original geometric logotype/title card built from vault-ring and gem-facet shapes, not the reference title treatment.
   - Transparent overlay master if needed for UI compositing; otherwise opaque final card.
   - Beat: title lockup hits on intake thump tail; sound resolves cleanly.
   - Exports: MP4, transparent VP9/ProRes overlay if 2D alpha path is required, PNG end card.
   - Purpose: trailer identity and Unity menu plate.

Expansion only after these pass: co-op multi-thief beat, black-market upgrade UI montage, geode cracking, tool-specific shots (net, tube lance, drone swarm), nested-vault depth progression, and a 60–90 second trailer assembly.

## 9. Implementation tasks for the integration lead

1. Create/pin the cinematic toolchain checkout at Bloodshot `v0.1.2` (`51d990d40acee1a1f05b49c5e3b9806cad23548a`) in the studio monorepo or as a controlled submodule/vendored tool checkout.
2. Add the Ubuntu 24.04 Dockerfile, pin all hashes, build `bloodshot-u2404-v012`, and run setup/verify in CI.
3. Add a cache bootstrap script enforcing `0700` cache outside checkout, UID/GID-safe bind mounts, `CC=clang-20`, `BLOOD_CC=clang-20`, and `SOURCE_DATE_EPOCH`.
4. Create the five-shot skeletons as original films, copied structurally—not visually—from `celadon`/`copper_relay` patterns.
5. Implement a deterministic procedural gem-kit generator: several original faceted meshes, palette seeds, scale/rotation distribution, merge/low/mid/high LOD export policy.
6. Implement vault/hatch/machine blockout meshes in Bloodshot first; export GLB calibration assets at fixed frames.
7. Build the QA wrapper that runs verify, beats/strip, selected stills, raw hash repeat, final render, full-video QA, and ffprobe metadata validation.
8. Create artifact layout: `master/mp4`, `master/prores`, `unity/webm`, `stills/png`, `plates/exr`, `glb`, `qa`, `hashes`, `logs`.
9. Add the FFmpeg VP8/Vorbis derivative step and alpha-aware variant; validate decoded alpha explicitly with libvpx decoders.
10. In Unity, add pinned `com.unity.cloud.gltfast` `6.22.0` and import one calibration GLB; document actual axis/unit/material behavior.
11. In Unity, build `CinematicPlayer` using RenderTexture + RawImage, prepare-before-reveal, audio routed through the mixer, and platform-specific asset selection.
12. Create a codec matrix test scene with one opaque clip, one alpha clip, one 24/30/60 fps clip, and one no-audio clip; test Windows/macOS/Linux editor behavior separately from runtime targets.
13. Establish art-direction approval on five key stills before rendering any full 1080p60 shot.
14. Only after the teaser passes, write a render-farm plan around identical containers/settings and empirically validate cross-machine raw-frame equality before depending on it.

## 10. Risks and unknowns

- CPU cost: high-spp path tracing at 1080p60 can dominate production time. No reliable final-render throughput estimate exists yet for the five original shots.
- Cross-machine determinism is unproven. Same-container repeatability and cold-replay proof were validated on dev, not a heterogeneous farm.
- Hardware VAAPI/NVENC and direct Vulkan ray tracing were not validated because the VM has no GPU/`/dev/dri`.
- Unity integration is documentation-based; no Unity 7 project import/runtime smoke test has yet been performed in this research lane.
- Unity alpha playback through VP8 is plausible and ffmpeg-validated but must be tested in Unity; importer/transcoder behavior may strip or ignore alpha depending on platform.
- Bloodshot `Scene3D` alpha remains opaque; transparent overlays need 2D/compositing design.
- GLB material parity is limited by glTFast extension support and by the exporter's static-instance scope.
- The exact YouTube playthrough was not deeply transcribed because subtitle download hit HTTP 429; visual design direction here relies on Steam page facts, Steam screenshots/trailer contact sheets, and high-level inference rather than a full playthrough transcript.
- Bloodshot is early/rapidly evolving (`v0.1.2` tag and next-day `dev` already diverge significantly). Version discipline is essential.
- Software encoding depends on a GPL FFmpeg build. Keep renderer images/internal tools distinct from redistributable game artifacts and consult release engineering before shipping any ffmpeg binary or library.

## 11. Sources inspected

- `https://github.com/anomalyco/bloodshot/` and local research clones at `/tmp/bloodshot-research` (`dev` commit `ac83b8d...`) and `/tmp/bloodshot-v012` (`v0.1.2` commit `51d990d...`)
- Bloodshot `README.md`, `AGENTS.md`, `docs/setup.md`, `docs/editing.md`, `skills/bloodshot/SKILL.md`, rendering/materials/geometry references, `src/examples/flagship/celadon.blood`, `src/examples/flagship/copper_relay.blood`, `src/geometry/io/glb_export.blood`, `src/host/encode/encode_ffmpeg.blood`, `LICENSE`, `THIRD-PARTY-NOTICES.md`
- Stable release manifest `https://anoma.ly/release/bloodshot/cli/stable.json`
- Unity 7000.0 VideoPlayer/video file format documentation and Unity glTFast documentation/changelog
- Steam app 5601470 official page and downloaded Steam screenshots/trailer contact sheets for non-copied visual analysis
- YouTube metadata for `https://www.youtube.com/watch?v=Z7eKZv9WO68` (title `I Played 100% of Steal 100 Million Gems`, duration 1:21:51, uploader FonFon, upload date 20261215); transcript unavailable due HTTP 429
