#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
IMAGE="${BLOODSHOT_DOCKER_IMAGE:-gem-heist-bloodshot:u24}"
HOME_DIR="${BLOODSHOT_DOCKER_HOME:-$HOME/bloodshot-docker-home}"
CACHE="${BLOOD_CACHE_DIR:-$HOME/blood-cache}"
REPOS_ROOT="$(cd "$ROOT/.." && pwd)"
PROJECT_IN_WORK="/work/$(basename "$ROOT")"
SELECTION="${1:-all}"

fail() { echo "export_blockout_glbs: $*" >&2; exit 1; }

command -v docker >/dev/null 2>&1 || fail "docker is required"
command -v jq >/dev/null 2>&1 || fail "jq is required"
mkdir -p "$HOME_DIR" "$CACHE"
chmod 700 "$CACHE" 2>/dev/null || true

"$ROOT/BloodshotFilms/tools/sync_to_bloodshot.sh" sync >/dev/null

if [[ "$SELECTION" == "all" ]]; then
  mapfile -t rows < <(jq -c '.films[] | select(.exports.glb != null)' "$MANIFEST")
else
  mapfile -t rows < <(jq -c --arg id "$SELECTION" '.films[] | select(.id == $id and .exports.glb != null)' "$MANIFEST")
fi
[[ "${#rows[@]}" -gt 0 ]] || fail "no GLB export selected"

for row in "${rows[@]}"; do
  id="$(jq -r '.id' <<<"$row")"
  frame="$(jq -r '.exports.glbFrame' <<<"$row")"
  rel="$(jq -r '.exports.glb' <<<"$row")"
  out="$ROOT/Artifacts/Cinematics/$rel"
  mkdir -p "$(dirname "$out")"
  rm -f "$out"
  (cd "$ROOT" && ./Tools/bloodshot_docker.sh build "$id" >/dev/null)
  echo "glb $id frame=f$frame -> $rel"
  reply="$(printf '%s\n%s\n' \
    "{\"op\":\"export_glb\",\"path\":\"$PROJECT_IN_WORK/Artifacts/Cinematics/$rel\",\"frame\":$frame}" \
    '{"op":"quit"}' | \
    docker run --rm -i \
      --user "$(id -u):$(id -g)" \
      -e HOME="$HOME_DIR" \
      -v "$HOME_DIR:$HOME_DIR" \
      -v "$REPOS_ROOT:/work" \
      -v "$CACHE:$CACHE" \
      -w /work/bloodshot \
      -e BLOOD_CACHE_DIR="$CACHE" \
      -e BLOODSHOT_TRACE=cpu \
      "$IMAGE" \
      "./target/$id" --view-worker 64x64 "/tmp/$id-view.bgra")"
  grep -q '"ok":true' <<<"$reply" || { echo "$reply" >&2; fail "GLB export failed for $id"; }
  [[ -s "$out" ]] || fail "GLB export did not create $out"
  [[ "$(dd if="$out" bs=4 count=1 2>/dev/null)" == "glTF" ]] || fail "$out is not a binary glTF file"
  echo "$reply" | head -1
done

echo "GLB blockout export PASS"
