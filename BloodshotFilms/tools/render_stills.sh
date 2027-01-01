#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
IMAGE="${BLOODSHOT_DOCKER_IMAGE:-gem-heist-bloodshot:u24}"
HOME_DIR="${BLOODSHOT_DOCKER_HOME:-$HOME/bloodshot-docker-home}"
CACHE="${BLOOD_CACHE_DIR:-$HOME/blood-cache}"
REPOS_ROOT="$(cd "$ROOT/.." && pwd)"
PROJECT_IN_WORK="/work/$(basename "$ROOT")"
SIZE="${BLOODSHOT_STILL_SIZE:-layout}"
SPP="${BLOODSHOT_STILL_SPP:-1}"
SELECTION="${1:-all}"

fail() { echo "render_stills: $*" >&2; exit 1; }

command -v docker >/dev/null 2>&1 || fail "docker is required"
command -v jq >/dev/null 2>&1 || fail "jq is required"
mkdir -p "$HOME_DIR" "$CACHE"
chmod 700 "$CACHE" 2>/dev/null || true

"$ROOT/BloodshotFilms/tools/sync_to_bloodshot.sh" sync >/dev/null

if [[ "$SELECTION" == "all" ]]; then
  mapfile -t films < <(jq -r '.films[].id' "$MANIFEST")
else
  films=("$SELECTION")
fi

for id in "${films[@]}"; do
  jq -e --arg id "$id" '.films[] | select(.id == $id)' "$MANIFEST" >/dev/null || fail "unknown film id: $id"
  frames="$(jq -r --arg id "$id" '.films[] | select(.id == $id) | .approvalFrames | map("f" + tostring) | join(",")' "$MANIFEST")"
  out_rel="$(jq -r --arg id "$id" '.films[] | select(.id == $id) | .exports.stills' "$MANIFEST")"
  out="$ROOT/Artifacts/Cinematics/$out_rel"
  mkdir -p "$out"
  if [[ "$SIZE" == "layout" ]]; then
    layout_args=(--layout-size)
    size_label="layout"
  else
    layout_args=(--size "$SIZE" --scale 1)
    size_label="$SIZE"
  fi
  echo "stills $id frames=$frames size=$size_label spp=$SPP"
  (cd "$ROOT" && ./Tools/bloodshot_docker.sh build "$id" >/dev/null)
  docker run --rm \
    --user "$(id -u):$(id -g)" \
    -e HOME="$HOME_DIR" \
    -v "$HOME_DIR:$HOME_DIR" \
    -v "$REPOS_ROOT:/work" \
    -v "$CACHE:$CACHE" \
    -w /work/bloodshot \
    -e BLOOD_CACHE_DIR="$CACHE" \
    -e BLOODSHOT_TRACE=cpu \
    -e BLOODSHOT_SPP="$SPP" \
    "$IMAGE" \
    "./target/$id" "${layout_args[@]}" --stills "$PROJECT_IN_WORK/Artifacts/Cinematics/$out_rel" --at "$frames" --json \
    >"$out/render-receipt.json"
  echo "  wrote $out"
done
