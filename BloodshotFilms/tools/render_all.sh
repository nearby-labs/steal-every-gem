#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
PROJECT_IN_WORK="/work/$(basename "$ROOT")"
MODE="${1:-master}"
SELECTION="${2:-all}"

fail() { echo "render_all: $*" >&2; exit 1; }
case "$MODE" in
  master|previs|preview) ;;
  *) fail "usage: $0 [master|previs|preview] [all|<film-id>]" ;;
esac

if [[ "$MODE" == "preview" ]]; then
  PREVIEW_SIZE="${BLOODSHOT_PREVIEW_SIZE:-960x540}"
  PREVIEW_SPP="${BLOODSHOT_PREVIEW_SPP:-${BLOODSHOT_SPP:-12}}"
  [[ "$PREVIEW_SIZE" =~ ^[0-9]+x[0-9]+$ ]] || fail "BLOODSHOT_PREVIEW_SIZE must be WIDTHxHEIGHT, got '$PREVIEW_SIZE'"
  [[ "$PREVIEW_SPP" =~ ^[0-9]+$ ]] || fail "BLOODSHOT_PREVIEW_SPP must be an integer, got '$PREVIEW_SPP'"
  PREVIEW_SLUG="$PREVIEW_SIZE-spp$PREVIEW_SPP"
  export BLOODSHOT_SPP="$PREVIEW_SPP"
fi

"$ROOT/BloodshotFilms/tools/sync_to_bloodshot.sh" sync >/dev/null
if [[ "$SELECTION" == "all" ]]; then
  mapfile -t films < <(jq -r '.films[].id' "$MANIFEST")
else
  films=("$SELECTION")
fi

for id in "${films[@]}"; do
  jq -e --arg id "$id" '.films[] | select(.id == $id)' "$MANIFEST" >/dev/null || fail "unknown film id: $id"
  if [[ "$MODE" == "master" ]]; then
    rel="$(jq -r --arg id "$id" '.films[] | select(.id == $id) | .exports.mp4' "$MANIFEST")"
    out="$ROOT/Artifacts/Cinematics/$rel"
    preset=(--preset master --resume)
  elif [[ "$MODE" == "preview" ]]; then
    out="$ROOT/Artifacts/Cinematics/preview/$PREVIEW_SLUG/mp4/$id.mp4"
    preset=(--preset master --size "$PREVIEW_SIZE" --scale 1 --resume)
  else
    out="$ROOT/Artifacts/Cinematics/previs/$id-previs.mp4"
    preset=(--previs)
  fi
  mkdir -p "$(dirname "$out")"
  container_out="$PROJECT_IN_WORK/Artifacts/Cinematics/${out#"$ROOT/Artifacts/Cinematics/"}"
  echo "render $id -> $out ($MODE)"
  (cd "$ROOT" && ./Tools/bloodshot_docker.sh render "$id" "$container_out" "${preset[@]}") \
    >"$out.render.log" 2>&1 || { cat "$out.render.log" >&2; fail "render failed for $id"; }
  [[ -s "$out" ]] || fail "render did not create $out"
  echo "  receipt/log: $out.render.log"
done
