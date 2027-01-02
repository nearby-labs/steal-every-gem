#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
IMAGE="${BLOODSHOT_DOCKER_IMAGE:-gem-heist-bloodshot:u24}"
HOME_DIR="${BLOODSHOT_DOCKER_HOME:-$HOME/bloodshot-docker-home}"
CACHE="${BLOOD_CACHE_DIR:-$HOME/blood-cache}"
REPOS_ROOT="$(cd "$ROOT/.." && pwd)"
PROJECT_IN_WORK="/work/$(basename "$ROOT")"
SELECTION="${1:-zero_count_title}"

fail() { echo "export_keyart: $*" >&2; exit 1; }

command -v docker >/dev/null 2>&1 || fail "docker is required"
command -v jq >/dev/null 2>&1 || fail "jq is required"
mkdir -p "$HOME_DIR" "$CACHE"
chmod 700 "$CACHE" 2>/dev/null || true

row="$(jq -c --arg id "$SELECTION" '.films[] | select(.id == $id and .exports.keyArtPng != null)' "$MANIFEST")"
[[ -n "$row" ]] || fail "no key-art export for $SELECTION"
id="$(jq -r '.id' <<<"$row")"
frame="$(jq -r '.exports.keyArtFrame' <<<"$row")"
rel="$(jq -r '.exports.keyArtPng' <<<"$row")"
out="$ROOT/Artifacts/Cinematics/$rel"
mkdir -p "$(dirname "$out")"

"$ROOT/BloodshotFilms/tools/sync_to_bloodshot.sh" sync >/dev/null
(cd "$ROOT" && ./Tools/bloodshot_docker.sh build "$id" >/dev/null)

echo "key art $id frame=f$frame -> $rel"
docker run --rm \
  --user "$(id -u):$(id -g)" \
  -e HOME="$HOME_DIR" \
  -v "$HOME_DIR:$HOME_DIR" \
  -v "$REPOS_ROOT:/work" \
  -v "$CACHE:$CACHE" \
  -w /work/bloodshot \
  -e BLOOD_CACHE_DIR="$CACHE" \
  -e BLOODSHOT_TRACE=cpu \
  "$IMAGE" \
  "./target/$id" --layout-size --still "$PROJECT_IN_WORK/Artifacts/Cinematics/$rel" --at "f$frame" --transparent --json \
  >"$out.receipt.json"

[[ -s "$out" ]] || fail "key art render did not create $out"
echo "Key art export PASS"
