#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
IMAGE="${BLOODSHOT_DOCKER_IMAGE:-gem-heist-bloodshot:u24}"
HOME_DIR="${BLOODSHOT_DOCKER_HOME:-$HOME/bloodshot-docker-home}"
CACHE="${BLOOD_CACHE_DIR:-$HOME/blood-cache}"
REPOS_ROOT="$(cd "$ROOT/.." && pwd)"
PROJECT_IN_WORK="/work/$(basename "$ROOT")"
FRAMES="${BLOODSHOT_DETERMINISM_FRAMES:-8}"
SIZE="${BLOODSHOT_DETERMINISM_SIZE:-layout}"

fail() { echo "check_frame_determinism: $*" >&2; exit 1; }

id="${1:-}"
[[ -n "$id" ]] || fail "usage: $0 <film-id>"
jq -e --arg id "$id" '.films[] | select(.id == $id)' "$MANIFEST" >/dev/null || fail "unknown film id: $id"
[[ "$FRAMES" =~ ^[0-9]+$ ]] && [[ "$FRAMES" -ge 2 ]] || fail "BLOODSHOT_DETERMINISM_FRAMES must be an integer >= 2"

"$ROOT/BloodshotFilms/tools/sync_to_bloodshot.sh" sync >/dev/null
(cd "$ROOT" && ./Tools/bloodshot_docker.sh build "$id" >/dev/null)

out="$ROOT/Artifacts/Cinematics/determinism/$id"
mkdir -p "$out" "$HOME_DIR" "$CACHE"
chmod 700 "$CACHE" 2>/dev/null || true

for pass in 1 2; do
  log="$out/pass$pass.log"
  mp4="$PROJECT_IN_WORK/Artifacts/Cinematics/determinism/$id/pass$pass.mp4"
  if [[ "$SIZE" == "layout" ]]; then
    layout_args=(--layout-size)
    size_label="layout"
  else
    layout_args=(--size "$SIZE" --scale 1)
    size_label="$SIZE"
  fi
  echo "determinism $id pass$pass frames=f0..f$((FRAMES - 1)) size=$size_label"
  docker run --rm \
    --user "$(id -u):$(id -g)" \
    -e HOME="$HOME_DIR" \
    -v "$HOME_DIR:$HOME_DIR" \
    -v "$REPOS_ROOT:/work" \
    -v "$CACHE:$CACHE" \
    -w /work/bloodshot \
    -e BLOOD_CACHE_DIR="$CACHE" \
    -e BLOODSHOT_TRACE=cpu \
    -e BLOODSHOT_SPP="${BLOODSHOT_DETERMINISM_SPP:-1}" \
    "$IMAGE" \
    "./target/$id" -o "$mp4" --from f0 --to "f$FRAMES" --frame-hashes "${layout_args[@]}" --no-audio \
    >"$log" 2>&1 || { cat "$log" >&2; fail "render pass $pass failed"; }
  grep '^frame-sha256 ' "$log" | awk '{print $2}' >"$out/pass$pass.hashes" || true
  count="$(wc -l <"$out/pass$pass.hashes" | tr -d ' ')"
  [[ "$count" == "$FRAMES" ]] || { cat "$log" >&2; fail "pass $pass produced $count frame hashes, expected $FRAMES"; }
done

if cmp -s "$out/pass1.hashes" "$out/pass2.hashes"; then
  echo "PASS $id: $FRAMES raw BGRA frame hashes match exactly in repeated same-container renders"
  echo "receipt: $out"
else
  echo "FAIL $id: raw frame hashes differ" >&2
  diff -u "$out/pass1.hashes" "$out/pass2.hashes" >&2 || true
  exit 1
fi
