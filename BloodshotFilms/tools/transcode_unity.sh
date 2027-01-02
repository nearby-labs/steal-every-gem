#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
SELECTION="${1:-all}"
MODE="${2:-master}"

fail() { echo "transcode_unity: $*" >&2; exit 1; }
case "$MODE" in
  master|preview) ;;
  *) fail "usage: $0 [all|<film-id>] [master|preview]" ;;
esac

if [[ "$MODE" == "preview" ]]; then
  PREVIEW_SIZE="${BLOODSHOT_PREVIEW_SIZE:-960x540}"
  PREVIEW_SPP="${BLOODSHOT_PREVIEW_SPP:-${BLOODSHOT_SPP:-12}}"
  [[ "$PREVIEW_SIZE" =~ ^[0-9]+x[0-9]+$ ]] || fail "BLOODSHOT_PREVIEW_SIZE must be WIDTHxHEIGHT, got '$PREVIEW_SIZE'"
  [[ "$PREVIEW_SPP" =~ ^[0-9]+$ ]] || fail "BLOODSHOT_PREVIEW_SPP must be an integer, got '$PREVIEW_SPP'"
  PREVIEW_SLUG="$PREVIEW_SIZE-spp$PREVIEW_SPP"
fi
command -v ffmpeg >/dev/null 2>&1 || fail "ffmpeg is required on the host for VP8/Vorbis derivatives"
command -v ffprobe >/dev/null 2>&1 || fail "ffprobe is required on the host"

if [[ "$SELECTION" == "all" ]]; then
  mapfile -t films < <(jq -r '.films[].id' "$MANIFEST")
else
  films=("$SELECTION")
fi

status=0
for id in "${films[@]}"; do
  jq -e --arg id "$id" '.films[] | select(.id == $id)' "$MANIFEST" >/dev/null || fail "unknown film id: $id"
  if [[ "$MODE" == "preview" ]]; then
    src="$ROOT/Artifacts/Cinematics/preview/$PREVIEW_SLUG/mp4/$id.mp4"
    dst="$ROOT/Artifacts/Cinematics/preview/$PREVIEW_SLUG/webm/$id.webm"
  else
    mp4_rel="$(jq -r --arg id "$id" '.films[] | select(.id == $id) | .exports.mp4' "$MANIFEST")"
    webm_rel="$(jq -r --arg id "$id" '.films[] | select(.id == $id) | .exports.webm' "$MANIFEST")"
    src="$ROOT/Artifacts/Cinematics/$mp4_rel"
    dst="$ROOT/Artifacts/Cinematics/$webm_rel"
  fi
  if [[ ! -f "$src" ]]; then
    echo "missing master for $id: $src" >&2
    status=1
    continue
  fi
  mkdir -p "$(dirname "$dst")"
  echo "webm $id -> $dst"
  ffmpeg -y -v error -xerror -nostdin -bitexact \
    -i "$src" \
    -map 0:v:0 -c:v libvpx -crf 8 -b:v 0 -pix_fmt yuv420p \
    -map 0:a:0? -c:a libvorbis -q:a 5 -ar 48000 \
    -bitexact "$dst"
  ffprobe -v error -show_entries stream=index,codec_type,codec_name,width,height,r_frame_rate,sample_rate,channels \
    -of json "$dst" >"$dst.ffprobe.json"
  codec="$(jq -r '.streams[] | select(.codec_type == "video") | .codec_name' "$dst.ffprobe.json" | head -1)"
  [[ "$codec" == "vp8" ]] || { echo "unexpected video codec $codec for $dst" >&2; status=1; }
done

exit "$status"
