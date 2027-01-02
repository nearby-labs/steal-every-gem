#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
ARTIFACT_ROOT="${BLOODSHOT_ARTIFACT_ROOT:-$ROOT/Artifacts/Cinematics}"

fail() { echo "assemble_trailer: $*" >&2; exit 1; }
command -v ffmpeg >/dev/null 2>&1 || fail "ffmpeg is required on the host"
command -v ffprobe >/dev/null 2>&1 || fail "ffprobe is required on the host"
command -v jq >/dev/null 2>&1 || fail "jq is required"

trailer="$(jq -c '.trailer' "$MANIFEST")"
[[ "$trailer" != "null" ]] || fail "manifest has no trailer assembly"
output_rel="$(jq -r '.output' <<<"$trailer")"
width="$(jq -r '.width' <<<"$trailer")"
height="$(jq -r '.height' <<<"$trailer")"
fps="$(jq -r '.fps' <<<"$trailer")"
sample_rate="$(jq -r '.audioSampleRate' <<<"$trailer")"
out="$ARTIFACT_ROOT/$output_rel"
mkdir -p "$(dirname "$out")"

mapfile -t segments < <(jq -c '.trailer.segments[]' "$MANIFEST")
[[ "${#segments[@]}" -gt 0 ]] || fail "trailer has no segments"

inputs=()
filter=""
concat_inputs=""
index=0
missing=0
for segment in "${segments[@]}"; do
  film="$(jq -r '.film' <<<"$segment")"
  start="$(jq -r '.sourceInSeconds' <<<"$segment")"
  end="$(jq -r '.sourceOutSeconds' <<<"$segment")"
  film_row="$(jq -c --arg film "$film" '.films[] | select(.id == $film)' "$MANIFEST")"
  [[ -n "$film_row" ]] || fail "trailer segment references unknown film $film"
  mp4_rel="$(jq -r '.exports.mp4' <<<"$film_row")"
  src="$ARTIFACT_ROOT/$mp4_rel"
  if [[ ! -s "$src" ]]; then
    echo "missing master for trailer segment $film: $src" >&2
    missing=1
    continue
  fi

  inputs+=(-i "$src")
  filter+="[${index}:v]trim=start=${start}:end=${end},setpts=PTS-STARTPTS,fps=${fps},scale=${width}:${height},setsar=1[v${index}];"
  if [[ "$(jq -r '.audio' <<<"$film_row")" == "true" ]]; then
    filter+="[${index}:a]atrim=start=${start}:end=${end},asetpts=PTS-STARTPTS,aresample=${sample_rate}[a${index}];"
  else
    duration="$(awk -v s="$start" -v e="$end" 'BEGIN { printf "%.6f", e - s }')"
    filter+="anullsrc=channel_layout=stereo:sample_rate=${sample_rate},atrim=duration=${duration},asetpts=PTS-STARTPTS[a${index}];"
  fi
  concat_inputs+="[v${index}][a${index}]"
  index=$((index + 1))
done
[[ "$missing" -eq 0 ]] || fail "one or more master renders are missing"
[[ "$index" -eq "${#segments[@]}" ]] || fail "segment/input indexing mismatch"

filter+="${concat_inputs}concat=n=${index}:v=1:a=1[vout][aout]"

echo "trailer -> $out (${index} segments)"
ffmpeg -y -v error -xerror -nostdin \
  "${inputs[@]}" \
  -filter_complex "$filter" \
  -map '[vout]' -map '[aout]' \
  -c:v libx264 -crf 17 -preset medium -pix_fmt yuv420p \
  -c:a aac -b:a 192k -ar "$sample_rate" -ac 2 \
  -movflags +faststart \
  "$out"

ffprobe -v error -show_entries format=duration -show_entries stream=index,codec_type,codec_name,width,height,r_frame_rate,pix_fmt,sample_rate,channels \
  -of json "$out" >"$out.ffprobe.json"

python3 - "$out.ffprobe.json" "$width" "$height" "$fps" "$sample_rate" <<'PY'
import json
import sys

doc = json.load(open(sys.argv[1]))
width = int(sys.argv[2])
height = int(sys.argv[3])
fps = sys.argv[4]
sample_rate = sys.argv[5]
video = next((s for s in doc["streams"] if s["codec_type"] == "video"), None)
audio = next((s for s in doc["streams"] if s["codec_type"] == "audio"), None)
errors = []
if video is None:
    errors.append("missing trailer video stream")
else:
    if video.get("codec_name") != "h264":
        errors.append(f"video codec {video.get('codec_name')!r}, expected h264")
    if video.get("width") != width or video.get("height") != height:
        errors.append(f"video dimensions {video.get('width')}x{video.get('height')}, expected {width}x{height}")
    if video.get("r_frame_rate") != f"{fps}/1":
        errors.append(f"video rate {video.get('r_frame_rate')!r}, expected {fps}/1")
if audio is None:
    errors.append("missing trailer audio stream")
else:
    if audio.get("codec_name") != "aac":
        errors.append(f"audio codec {audio.get('codec_name')!r}, expected aac")
    if audio.get("sample_rate") != sample_rate:
        errors.append(f"sample rate {audio.get('sample_rate')!r}, expected {sample_rate}")
    if audio.get("channels") != 2:
        errors.append(f"channels {audio.get('channels')!r}, expected 2")
if errors:
    print("\n".join(errors), file=sys.stderr)
    sys.exit(1)
PY

echo "Trailer assembly PASS"
echo "  probe: $out.ffprobe.json"
