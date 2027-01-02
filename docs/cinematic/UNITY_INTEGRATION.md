# Unity Cinematic Integration Guide

This lane supplies an integration-ready local package at `BloodshotFilms/UnityIntegration`. The project installs it in the Unity-standard local-package form through `Packages/manifest.json`:

```json
"com.stealeverygem.cinematic": "file:../BloodshotFilms/UnityIntegration"
```

The relative `file:` path is resolved from the project's `Packages` folder, so the canonical package source remains in `BloodshotFilms/UnityIntegration`; no copy or symlink is needed. Do not commit generated MP4/WebM media inside the package.

The runtime assembly references `StealEveryGem.Runtime` and `UnityEngine.UI`; the editor assembly references the cinematic runtime assembly. No foundation file needs modification.

## 2. Media placement and codecs

Bloodshot editorial masters are H.264/AAC MP4 for review. Unity Linux-editor playback derivatives must be VP8/Vorbis WebM:

```sh
./BloodshotFilms/tools/render_all.sh master all
./BloodshotFilms/tools/transcode_unity.sh all
./BloodshotFilms/tools/qa_delivery.sh vault_reveal   # repeat per completed film
```

Generated files land in:

```text
Artifacts/Cinematics/master/mp4/<film>.mp4   # editorial/review only, not runtime-required
Artifacts/Cinematics/unity/webm/<film>.webm  # Unity Linux-editor derivative
```

For editor iteration copy required WebM files to either:

```text
Assets/Video/Cinematics/                     # imported VideoClip workflow
Assets/StreamingAssets/Cinematics/           # URL/streaming workflow
```

`CinematicPlaybackController.ClipBinding` supports both: assign an imported `VideoClip`, or leave it empty and set `StreamingAssetsRelativePath` such as `Cinematics/vault_reveal.webm`. A binding with neither a clip nor a URL, or a filesystem StreamingAssets URL whose file is absent, returns `MediaMissing` rather than pretending to play.

## 3. Required scene objects

The cinematic lane does not edit shared scenes. The scene/integration owner should create:

1. `GameBootstrapper` (foundation-owned, already expected).
2. `CinematicPlayer` GameObject with:
   - `VideoPlayer` (added automatically by `RequireComponent` if absent),
   - `CinematicPlaybackController`,
   - optional `AudioSource` routed into the project mixer,
   - optional world-space `Renderer`,
   - optional `CanvasGroup` for fades.
3. If using UGUI, a `RawImage` object with `CinematicRawImageView`; call `Bind` or assign the controller in the inspector.
4. Clip bindings for at least the required cues:
   - `IntroReveal` -> `vault_reveal.webm`
   - `LayerTransition` -> `layer_transition.webm`
   - `VaultCompletion` -> `vault_completion.webm`
   - `TitleCard` -> `zero_count_title.webm`

`CinematicBootstrapModule` is reflection-discovered by the foundation bootstrapper. It registers `CinematicPlaybackService`, `ICinematicPlaybackService`, `CinematicCueAdapter`, and `ICinematicCueAdapter` at presentation order without editing `GameBootstrapper`.

## 4. Runtime behavior contract

`CinematicPlaybackController` configures the `VideoPlayer` as follows:

- `renderMode = VideoRenderMode.RenderTexture`
- exact owned `RenderTexture`, default 1920×1080, depth buffer 0, no mipmaps, no dynamic scaling
- `playOnAwake = false`
- `waitForFirstFrame = true`
- `aspectRatio = VideoAspectRatio.NoScaling`
- `Prepare()` before display reveal
- audio routed through `AudioSource` when one is assigned, direct audio otherwise
- optional unscaled-time fade through a `CanvasGroup`

The UI lane owns layout. Use `CinematicLetterbox.Fit(containerWidth, containerHeight, 16f/9f)` for aspect-fit rectangles. `Cover` is available only for intentional cropped key-art/menu usage.

## 5. Calling cinematics from gameplay/progression

Presentation requests must remain one-way. Gameplay truth stays in foundation simulation services and exact ledgers.

```csharp
using StealEveryGem.Cinematic;

public void PlayCompletion(ICinematicCueAdapter cinematics)
{
    // Returns MediaMissing, NoSink, or InvalidRequest explicitly; it never pretends playback started.
    cinematics.PlayFinalCompletion(fadeInSeconds: 0.20f, audioEnabled: true);
}
```

`ICinematicCueAdapter` is the minimal gameplay-facing API registered by `CinematicBootstrapModule`:

- `PlayIntroReveal(...)` -> `CinematicCueId.IntroReveal`
- `PlayChamberLayerTransition(...)` -> `CinematicCueId.LayerTransition`
- `PlayFinalCompletion(...)` -> `CinematicCueId.VaultCompletion`

Central integration can resolve `ICinematicCueAdapter` and wire these calls to session start, committed chamber/layer transitions, and fenced-ledger completion events. `VerticalSliceGameController` is intentionally not rewritten by this package.

Recommended triggers:

| Cue | Trigger owner | Timing rule |
|---|---|---|
| `IntroReveal` | menu/session presentation | before first interactive control is shown |
| `LayerTransition` | progression/presentation adapter | after chamber transition is already committed in simulation |
| `VaultCompletion` | progression/presentation adapter | only after the final gem is fenced into the ledger, matching deep-research completion behavior |
| `TitleCard` | trailer/menu/end screen | noninteractive presentation only |
| `ToolVacuumStream` | optional trailer/menu/reward presentation | never as a substitute for runtime collection feedback |
| `KeyArtMacro` | optional menu/key-art plate | noninteractive presentation only |

If a central progression event is added later, map that event to these cues in a presentation adapter. Do not make this package publish simulation-mutating events.

## 6. Validation available now

Without relying on Unity editor licensing:

```sh
./BloodshotFilms/tools/validate_static.sh
./BloodshotFilms/tools/test_csharp.sh
```

The C# harness validates service lifecycle, single-sink attachment, stop/fade forwarding, event emission, catalog consistency, gameplay cue mapping, and letterbox math. The compile harness additionally compiles exact uGUI runtime sources, the cinematic package, its Core/Data bootstrap dependency closure, editor validation, and package tests against Unity 7 assemblies using the editor's bundled dotnet Roslyn compiler.

After package integration, run the package EditMode tests in `BloodshotFilms/UnityIntegration/Tests/Editor`. Root-level `Tests/` is not a valid Unity test location in Unity 7; central test templates belong under `Assets/Tests`, while package-local tests remain valid for this embedded package.

## 7. Known integration decisions for the central merge

1. Copy or import generated WebM derivatives into the project's chosen runtime video location; artifacts are generated locally and gitignored.
2. Create scene objects/bindings in an integration-owned scene; this lane intentionally did not edit shared scenes.
3. Wire session/progression events to `ICinematicCueAdapter` in central integration; this lane deliberately does not rewrite `VerticalSliceGameController`.
4. The title is still a working title. `zero_count_title` exposes the approved `title_choice` parameter with `ZERO COUNT`, `ZERO GEMS LEFT`, and `THE LAST STONE`; choose one before key-art lock.
