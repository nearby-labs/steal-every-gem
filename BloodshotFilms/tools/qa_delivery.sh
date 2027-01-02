#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
PROJECT_IN_WORK="/work/$(basename "$ROOT")"

fail() { echo "qa_delivery: $*" >&2; exit 1; }

id="${1:-}"
MODE="${2:-master}"
[[ -n "$id" ]] || fail "usage: $0 <film-id> [master|preview]"
case "$MODE" in
  master|preview) ;;
  *) fail "usage: $0 <film-id> [master|preview]" ;;
esac
row="$(jq -c --arg id "$id" '.films[] | select(.id == $id)' "$MANIFEST")"
[[ -n "$row" ]] || fail "unknown film id: $id"

if [[ "$MODE" == "preview" ]]; then
  PREVIEW_SIZE="${BLOODSHOT_PREVIEW_SIZE:-960x540}"
  PREVIEW_SPP="${BLOODSHOT_PREVIEW_SPP:-${BLOODSHOT_SPP:-12}}"
  [[ "$PREVIEW_SIZE" =~ ^[0-9]+x[0-9]+$ ]] || fail "BLOODSHOT_PREVIEW_SIZE must be WIDTHxHEIGHT, got '$PREVIEW_SIZE'"
  [[ "$PREVIEW_SPP" =~ ^[0-9]+$ ]] || fail "BLOODSHOT_PREVIEW_SPP must be an integer, got '$PREVIEW_SPP'"
  PREVIEW_SLUG="$PREVIEW_SIZE-spp$PREVIEW_SPP"
  mp4_rel="preview/$PREVIEW_SLUG/mp4/$id.mp4"
  webm_rel="preview/$PREVIEW_SLUG/webm/$id.webm"
  expected_width="${PREVIEW_SIZE%x*}"
  expected_height="${PREVIEW_SIZE#*x}"
  qa_id="$id.preview-$PREVIEW_SLUG"
  render_hint="./BloodshotFilms/tools/render_all.sh preview $id"
  transcode_hint="./BloodshotFilms/tools/transcode_unity.sh $id preview"
else
  mp4_rel="$(jq -r '.exports.mp4' <<<"$row")"
  webm_rel="$(jq -r '.exports.webm' <<<"$row")"
  expected_width=1920
  expected_height=1080
  qa_id="$id"
  render_hint="./BloodshotFilms/tools/render_all.sh master $id"
  transcode_hint="./BloodshotFilms/tools/transcode_unity.sh $id"
fi
expected_seconds="$(jq -r '.durationSeconds' <<<"$row")"
has_audio="$(jq -r '.audio' <<<"$row")"
mp4="$ROOT/Artifacts/Cinematics/$mp4_rel"
webm="$ROOT/Artifacts/Cinematics/$webm_rel"
[[ -s "$mp4" ]] || fail "missing master $mp4; run $render_hint"
[[ -s "$webm" ]] || fail "missing Unity derivative $webm; run $transcode_hint"

probe_json="$ROOT/Artifacts/Cinematics/qa/$qa_id.ffprobe.json"
bloodshot_json="$ROOT/Artifacts/Cinematics/qa/$qa_id.bloodshot-qa.json"
mkdir -p "$(dirname "$probe_json")"

ffprobe -v error -show_entries format=duration -show_entries stream=index,codec_type,codec_name,width,height,r_frame_rate,pix_fmt,sample_rate,channels \
  -of json "$mp4" >"$probe_json.master"
ffprobe -v error -show_entries format=duration -show_entries stream=index,codec_type,codec_name,width,height,r_frame_rate,pix_fmt,sample_rate,channels \
  -of json "$webm" >"$probe_json.webm"

python3 - "$probe_json.master" "$probe_json.webm" "$expected_seconds" "$has_audio" "$expected_width" "$expected_height" <<'PY'
import json
import math
import sys

master = json.load(open(sys.argv[1]))
webm = json.load(open(sys.argv[2]))
expected = float(sys.argv[3])
has_audio = sys.argv[4] == "true"
expected_width = int(sys.argv[5])
expected_height = int(sys.argv[6])
errors = []

def stream(doc, kind):
    return next((s for s in doc["streams"] if s["codec_type"] == kind), None)

def check_video(doc, path, codec):
    v = stream(doc, "video")
    if v is None:
        errors.append(f"{path}: missing video stream")
        return
    expected_video = {
        "codec_name": codec,
        "width": expected_width,
        "height": expected_height,
        "r_frame_rate": "60/1",
        "pix_fmt": "yuv420p",
    }
    for key, want in expected_video.items():
        if v.get(key) != want:
            errors.append(f"{path}: video {key}={v.get(key)!r}, expected {want!r}")
    duration = float(doc["format"]["duration"])
    if math.fabs(duration - expected) > 0.12:
        errors.append(f"{path}: duration {duration:.3f}s outside expected {expected:.3f}s +-0.12s")
    a = stream(doc, "audio")
    if has_audio and a is None:
        errors.append(f"{path}: missing expected audio stream")
    if not has_audio and a is not None:
        errors.append(f"{path}: unexpected audio stream")
    return a

a_master = check_video(master, "master mp4", "h264")
a_webm = check_video(webm, "unity webm", "vp8")
if has_audio:
    for label, audio, codec in (("master mp4", a_master, "aac"), ("unity webm", a_webm, "vorbis")):
        if audio is None:
            continue
        if audio.get("codec_name") != codec:
            errors.append(f"{label}: audio codec {audio.get('codec_name')!r}, expected {codec!r}")
        if audio.get("sample_rate") != "48000":
            errors.append(f"{label}: sample rate {audio.get('sample_rate')!r}, expected 48000")
        if audio.get("channels") != 2:
            errors.append(f"{label}: channels {audio.get('channels')!r}, expected 2")
if errors:
    print("\n".join(errors), file=sys.stderr)
    sys.exit(1)
print("container metadata PASS")
PY

qa_args=(qa --video "$PROJECT_IN_WORK/Artifacts/Cinematics/$mp4_rel" --json)
if [[ "$has_audio" == "true" ]]; then
  qa_args+=(--check-audio)
fi
"$ROOT/Tools/bloodshot_docker.sh" "${qa_args[@]}" >"$bloodshot_json" 2>"$bloodshot_json.stderr" \
  || { cat "$bloodshot_json.stderr" >&2; fail "Bloodshot picture/audio QA failed for $id"; }
jq -e '.passed == true and (.picture.passed == true) and ((.audio.passed == true) or (.audio == null))' "$bloodshot_json" >/dev/null \
  || { cat "$bloodshot_json" >&2; fail "Bloodshot QA JSON did not report passed=true for $id"; }

echo "Delivery QA PASS $id ($MODE ${expected_width}x${expected_height})"
echo "  ffprobe: $probe_json.master / $probe_json.webm"
echo "  bloodshot: $bloodshot_json"
