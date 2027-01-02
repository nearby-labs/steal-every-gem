#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
status=0

fail() {
  echo "validate_static: $*" >&2
  status=1
}

echo "static validation: shell syntax"
while IFS= read -r script; do
  bash -n "$script" || fail "bash syntax error in $script"
done < <(find "$ROOT/BloodshotFilms/tools" -maxdepth 1 -name '*.sh' -print | sort)
bash -n "$ROOT/Tools/bloodshot_docker.sh" || fail "bash syntax error in Tools/bloodshot_docker.sh"

echo "static validation: manifest shape"
jq empty "$MANIFEST" || fail "manifest is invalid JSON"
duplicate="$(jq -r '.films[].id' "$MANIFEST" | sort | uniq -d | head -1)"
[[ -z "$duplicate" ]] || fail "duplicate film id $duplicate"

while IFS= read -r film_json; do
  id="$(jq -r '.id' <<<"$film_json")"
  file="$(jq -r '.file' <<<"$film_json")"
  frames="$(jq -r '.frames' <<<"$film_json")"
  seconds="$(jq -r '.durationSeconds' <<<"$film_json")"
  seed="$(jq -r '.deterministicSeed' <<<"$film_json")"
  src="$ROOT/$file"

  [[ -f "$src" ]] || { fail "missing film source $file"; continue; }
  grep -q "^namespace bloodshot.$id\$" "$src" || fail "$file does not declare namespace bloodshot.$id"
  grep -q "$seed" "$src" || fail "$file does not use deterministic seed $seed"

  expected_frames="$(awk -v s="$seconds" 'BEGIN { printf "%d", s * 60.0 + 0.5 }')"
  [[ "$frames" == "$expected_frames" ]] || fail "$id frames=$frames but durationSeconds=$seconds implies $expected_frames"

  approval_count="$(jq -r '.approvalFrames | length' <<<"$film_json")"
  [[ "$approval_count" -ge 5 ]] || fail "$id has only $approval_count approval frames"
  max_approval="$(jq -r '.approvalFrames | max' <<<"$film_json")"
  [[ "$max_approval" -lt "$frames" ]] || fail "$id approval frame $max_approval outside frame count $frames"

  while IFS= read -r control; do
    grep -q "name: \"$control\"" "$src" || fail "$id manifest control '$control' is not a FilmParams control in $file"
  done < <(jq -r '.controls[]' <<<"$film_json")
done < <(jq -c '.films[]' "$MANIFEST")

python3 - "$MANIFEST" <<'PY' || fail "trailer assembly metadata is invalid"
import json
import sys

manifest = json.load(open(sys.argv[1]))
errors = []
trailer = manifest.get("trailer")
films = {film["id"]: film for film in manifest["films"]}
if not isinstance(trailer, dict):
    errors.append("missing trailer object")
else:
    if trailer.get("width") != 1920 or trailer.get("height") != 1080 or trailer.get("fps") != 60:
        errors.append("trailer must be 1920x1080 at 60 fps")
    if not str(trailer.get("output", "")).endswith(".mp4"):
        errors.append("trailer output must be an mp4 path")
    segments = trailer.get("segments", [])
    if len(segments) != len(films):
        errors.append(f"trailer has {len(segments)} segments for {len(films)} films")
    for segment in segments:
        film = films.get(segment.get("film"))
        if film is None:
            errors.append(f"unknown trailer film {segment.get('film')!r}")
            continue
        start = float(segment.get("sourceInSeconds", -1))
        end = float(segment.get("sourceOutSeconds", -1))
        duration = float(film["durationSeconds"])
        if start < 0 or end <= start or end > duration + 0.0001:
            errors.append(f"invalid source range {start}..{end} for {film['id']} duration {duration}")
if errors:
    print("\n".join(errors), file=sys.stderr)
    sys.exit(1)
print("trailer metadata PASS")
PY

echo "static validation: originality/media hygiene"
if grep -RniE 'Z7eKZv9WO68|fonfon|youtube\.com|steampowered|steam app' "$ROOT/BloodshotFilms/films" "$ROOT/BloodshotFilms/manifests" 2>/dev/null; then
  fail "copied/reference-source identifiers found in film sources or manifest"
fi
if find "$ROOT/BloodshotFilms" -type f \( -iname '*.png' -o -iname '*.jpg' -o -iname '*.jpeg' -o -iname '*.mp4' -o -iname '*.mov' -o -iname '*.webm' -o -iname '*.wav' -o -iname '*.exr' -o -iname '*.glb' -o -iname '*.gltf' \) | grep -q .; then
  find "$ROOT/BloodshotFilms" -type f \( -iname '*.png' -o -iname '*.jpg' -o -iname '*.jpeg' -o -iname '*.mp4' -o -iname '*.mov' -o -iname '*.webm' -o -iname '*.wav' -o -iname '*.exr' -o -iname '*.glb' -o -iname '*.gltf' \) >&2
  fail "generated or copied media binaries must not be committed under BloodshotFilms"
fi
grep -q '^Artifacts/' "$ROOT/.gitignore" || fail ".gitignore does not ignore Artifacts/"

echo "static validation: package metadata"
jq empty "$ROOT/BloodshotFilms/UnityIntegration/package.json" || fail "package.json is invalid"
package_ref="$(jq -r '.dependencies["com.stealeverygem.cinematic"] // empty' "$ROOT/Packages/manifest.json")"
[[ "$package_ref" == "file:../BloodshotFilms/UnityIntegration" ]] || fail "Packages/manifest.json does not install the local cinematic package"
package_name="$(jq -r '.name' "$ROOT/BloodshotFilms/UnityIntegration/package.json")"
[[ "$package_name" == "com.stealeverygem.cinematic" ]] || fail "local cinematic package name is $package_name"
jq empty "$ROOT/BloodshotFilms/UnityIntegration/Runtime/StealEveryGem.Cinematic.asmdef" || fail "runtime asmdef is invalid"
jq empty "$ROOT/BloodshotFilms/UnityIntegration/Editor/StealEveryGem.Cinematic.Editor.asmdef" || fail "editor asmdef is invalid"
jq empty "$ROOT/BloodshotFilms/UnityIntegration/Tests/Editor/StealEveryGem.Cinematic.Tests.asmdef" || fail "test asmdef is invalid"
for cue_method in PlayIntroReveal PlayChamberLayerTransition PlayFinalCompletion; do
  grep -q "$cue_method" "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicCueAdapter.cs" || fail "cue adapter lacks $cue_method"
done
for package_dir in Runtime Editor Tests Tests/Editor; do
  [[ -f "$ROOT/BloodshotFilms/UnityIntegration/$package_dir.meta" ]] || fail "missing Unity folder meta for package $package_dir"
done
while IFS= read -r package_file; do
  [[ -f "$package_file.meta" ]] || fail "missing Unity meta for package file ${package_file#$ROOT/}"
done < <(find "$ROOT/BloodshotFilms/UnityIntegration/Runtime" "$ROOT/BloodshotFilms/UnityIntegration/Editor" "$ROOT/BloodshotFilms/UnityIntegration/Tests" -type f ! -name '*.meta' -print; printf '%s\n' "$ROOT/BloodshotFilms/UnityIntegration/package.json")
meta_guids="$(find "$ROOT/BloodshotFilms/UnityIntegration" -name '*.meta' -type f -print0 | xargs -0 awk '/^guid: / {print $2}' | sort)"
[[ "$(printf '%s\n' "$meta_guids" | uniq | wc -l)" == "$(printf '%s\n' "$meta_guids" | wc -l)" ]] || fail "duplicate Unity package meta guid"
[[ -f "$ROOT/docs/CINEMATIC_PIPELINE.md" ]] || fail "missing docs/CINEMATIC_PIPELINE.md"
[[ -f "$ROOT/docs/cinematic/UNITY_INTEGRATION.md" ]] || fail "missing docs/cinematic/UNITY_INTEGRATION.md"
grep -q 'render_all.sh master' "$ROOT/docs/CINEMATIC_PIPELINE.md" || fail "pipeline doc lacks exact render commands"
grep -q 'qa_delivery.sh' "$ROOT/docs/CINEMATIC_PIPELINE.md" || fail "pipeline doc lacks delivery QA commands"
grep -q 'VP8/Vorbis WebM' "$ROOT/BloodshotFilms/manifests/cinematic-manifest.json" || fail "manifest lacks Linux editor codec decision"

echo "static validation: catalog mirrors manifest"
python3 - "$ROOT" <<'PY' || fail "CinematicMediaCatalog does not mirror cinematic-manifest.json"
import json
import re
import sys
from pathlib import Path

root = Path(sys.argv[1])
manifest = json.loads((root / "BloodshotFilms/manifests/cinematic-manifest.json").read_text())
source = (root / "BloodshotFilms/UnityIntegration/Runtime/CinematicMediaCatalog.cs").read_text()
rows = re.findall(
    r'new CinematicMediaAsset\(CinematicCueId\.(\w+), "([^"]+)", "([^"]+)", "([^"]+)", ([0-9.]+), (true|false), (true|false)\)',
    source,
)
errors = []
films = {film["id"]: film for film in manifest["films"]}
if len(rows) != len(films):
    errors.append(f"catalog rows {len(rows)} != manifest films {len(films)}")
for cue, film_id, master, unity, duration, has_audio, required in rows:
    film = films.get(film_id)
    if film is None:
        errors.append(f"catalog film id {film_id} absent from manifest")
        continue
    if film["exports"]["mp4"] != master:
        errors.append(f"{film_id} master mismatch: {master} != {film['exports']['mp4']}")
    if film["exports"]["webm"] != unity:
        errors.append(f"{film_id} unity mismatch: {unity} != {film['exports']['webm']}")
    if abs(float(duration) - float(film["durationSeconds"])) > 0.0001:
        errors.append(f"{film_id} duration mismatch")
    if (has_audio == "true") != bool(film["audio"]):
        errors.append(f"{film_id} audio mismatch")
for film_id in films:
    if film_id not in {row[1] for row in rows}:
        errors.append(f"manifest film {film_id} absent from catalog")
if errors:
    print("\n".join(errors), file=sys.stderr)
    sys.exit(1)
print(f"catalog rows match manifest ({len(rows)} entries)")
PY

echo "static validation: generated Bloodshot copies"
if [[ -d "$ROOT/../bloodshot/src/examples/flagship" ]]; then
  "$ROOT/BloodshotFilms/tools/sync_to_bloodshot.sh" check >/dev/null || fail "Bloodshot example copies are out of sync; run sync_to_bloodshot.sh"
else
  echo "  sibling Bloodshot checkout absent; skipped sync drift check"
fi

echo "static validation: C# harness and Unity-facing compile"
"$ROOT/BloodshotFilms/tools/test_csharp.sh" || fail "C# validation failed"

if [[ "$status" -eq 0 ]]; then
  echo "Static validation PASS"
fi
exit "$status"
