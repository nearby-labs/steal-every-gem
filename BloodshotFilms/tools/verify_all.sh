#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
OUT="$ROOT/Artifacts/Cinematics/verify"
mkdir -p "$OUT"

"$ROOT/BloodshotFilms/tools/sync_to_bloodshot.sh" sync >/dev/null

mapfile -t films < <(jq -r '.films[].id' "$MANIFEST")
status=0
for id in "${films[@]}"; do
  json="$OUT/$id.verify.json"
  echo "verify $id"
  if ! (cd "$ROOT" && ./Tools/bloodshot_docker.sh verify "$id" --json) >"$json" 2>"$json.stderr"; then
    echo "  FAILED: verifier command exited nonzero; see $json.stderr" >&2
    status=1
    continue
  fi
  if ! jq -e '.clean == true' "$json" >/dev/null 2>&1; then
    echo "  FAILED: verifier did not report clean=true" >&2
    cat "$json" >&2
    status=1
    continue
  fi
  warnings="$(jq '.warnings | length' "$json")"
  if [[ "$warnings" != "0" ]]; then
    echo "  FAILED: verifier reported $warnings warning(s)" >&2
    jq '.warnings' "$json" >&2
    status=1
    continue
  fi
  frames="$(jq -r '.frames' "$json")"
  audio="$(jq -r 'if .audio_qa == null then "silent" elif .audio_qa.passed then "audio-pass" else "audio-fail" end' "$json")"
  if [[ "$audio" == "audio-fail" ]]; then
    echo "  FAILED: audio QA failed" >&2
    status=1
    continue
  fi
  echo "  CLEAN frames=$frames $audio"
done

exit "$status"
