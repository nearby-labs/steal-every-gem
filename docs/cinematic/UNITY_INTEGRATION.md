# Unity Cinematic Integration Guide

This lane supplies an integration-ready embedded package at `BloodshotFilms/UnityIntegration`. It is intentionally not yet referenced by `Packages/manifest.json`, because package/project settings are outside this lane's ownership scope.

## 1. Install the package during integration

Choose one of these Unity-standard forms:

```text
Packages/com.stealeverygem.cinematic/      <- copy or symlink BloodshotFilms/UnityIntegration here
```

Then add a local dependency to `Packages/manifest.json` during central integration:

```json
"com.stealeverygem.cinematic": "file:com.stealeverygem.cinematic"
```

Alternatively copy `BloodshotFilms/UnityIntegration` under `Assets/Packages/com.stealeverygem.cinematic`. Do not commit generated MP4/WebM media inside either package form.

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

`CinematicPlaybackController.ClipBinding` supports both: assign an imported `VideoClip`, or leave it empty and set `StreamingAssetsRelativePath` such as `Cinematics/vault_reveal.webm`. A binding with neither a clip nor a URL returns `MediaMissing` rather than pretending to play.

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

`CinematicBootstrapModule` is reflection-discovered by the foundation bootstrapper. It registers both `CinematicPlaybackService` and `ICinematicPlaybackService` at presentation order without editing `GameBootstrapper`.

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

public void PlayCompletion(ICinematicPlaybackService cinematics)
{
    var request = new CinematicPlaybackRequest(
        CinematicCueId.VaultCompletion,
        fadeInSeconds: 0.20f,
        loop: false,
        audioEnabled: true);
    cinematics.TryPlay(request);
}
```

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

The C# harness validates service lifecycle, single-sink attachment, stop/fade forwarding, event emission, catalog consistency, and letterbox math. The compile harness additionally compiles foundation runtime sources plus the cinematic controller/module against Unity 7 assemblies using the editor's bundled compiler.

After package integration, run the package EditMode tests in `BloodshotFilms/UnityIntegration/Tests/Editor`. Root-level `Tests/` is not a valid Unity test location in Unity 7; central test templates belong under `Assets/Tests`, while package-local tests remain valid for this embedded package.

## 7. Known integration decisions for the central merge

1. Add the local package reference in `Packages/manifest.json`; this lane intentionally did not edit it.
2. Copy or import generated WebM derivatives into the project's chosen runtime video location; artifacts are generated locally and gitignored.
3. Create scene objects/bindings in an integration-owned scene; this lane intentionally did not edit shared scenes.
4. The title is still a working title. `zero_count_title` exposes the approved `title_choice` parameter with `ZERO COUNT`, `ZERO GEMS LEFT`, and `THE LAST STONE`; choose one before key-art lock.
5. `UnityEngine.UI` is a source package in this environment, so the small RawImage adapter could not be included in the standalone compile harness. It is isolated in one file and uses only `RawImage.texture` plus `RawImage.enabled`.
