#!/usr/bin/env bash
set -euo pipefail

GAME_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
REPOS_ROOT="$(cd "$GAME_ROOT/.." && pwd)"
BLOODSHOT_REPO="$REPOS_ROOT/bloodshot"
FILM_NAME="steal_every_gem_escalation"
SOURCE_FILE="$GAME_ROOT/BloodshotFilms/escalation/${FILM_NAME}.blood"
TARGET_DIR="$BLOODSHOT_REPO/src/examples/studies"
TARGET_FILE="$TARGET_DIR/${FILM_NAME}.blood"
IMAGE="${BLOODSHOT_DOCKER_IMAGE:-gem-heist-bloodshot:u24}"
OUT_DIR="$BLOODSHOT_REPO/target/escalation"
PINNED_V012="51d990d40acee1a1f05b49c5e3b9806cad23548a"
VALIDATED_DEV="ac83b8d8954307bd9f9a422d1a8dc7c485c01ee5"

usage() {
  cat <<'USAGE'
usage: validate_escalation.sh [verify|strip|render|qa|copy-only]

Copies the owned film source into a sibling anomalyco/bloodshot checkout as
src/examples/studies/steal_every_gem_escalation.blood, performs source invariant
checks, then runs the requested Bloodshot validation/render command in the pinned
Ubuntu 24.04 Docker image. Generated media stays in the sibling checkout's
target/ directory and is not committed to steal-every-gem.
USAGE
}

fail() {
  echo "validate_escalation: $*" >&2
  exit 1
}

need_grep() {
  local pattern="$1"
  local reason="$2"
  grep -qF "$pattern" "$SOURCE_FILE" || fail "missing invariant: $reason"
}

command="${1:-verify}"
case "$command" in
  verify|strip|render|qa|copy-only) ;;
  -h|--help|help) usage; exit 0 ;;
  *) usage >&2; exit 2 ;;
esac

[[ -f "$SOURCE_FILE" ]] || fail "film source not found: $SOURCE_FILE"
[[ -d "$BLOODSHOT_REPO" ]] || fail "sibling Bloodshot checkout not found at $BLOODSHOT_REPO; clone https://github.com/anomalyco/bloodshot beside steal-every-gem"
[[ -x "$BLOODSHOT_REPO/scripts/bloodshot" ]] || fail "Bloodshot CLI missing or not executable in $BLOODSHOT_REPO"
[[ -x "$GAME_ROOT/Tools/bloodshot_docker.sh" ]] || fail "game repo Docker wrapper missing: Tools/bloodshot_docker.sh"

actual_rev="$(git -C "$BLOODSHOT_REPO" rev-parse HEAD 2>/dev/null || true)"
case "$actual_rev" in
  "$PINNED_V012") echo "bloodshot: v0.1.2 pinned checkout ($actual_rev)" ;;
  "$VALIDATED_DEV") echo "bloodshot: validated dev checkout ($actual_rev); v0.1.2 is the production pin" ;;
  *) fail "unvalidated Bloodshot revision '$actual_rev'; use v0.1.2 ($PINNED_V012) or the explicitly validated dev revision ($VALIDATED_DEV)" ;;
esac

need_grep 'namespace bloodshot.steal_every_gem_escalation' 'stable Bloodshot namespace'
need_grep 'duration_ns: time_ms(END_MS)' 'scene uses explicit end timestamp'
need_grep 'priv const END_MS: u64 = 18000' '18-second scene duration'
need_grep '"1,000,000"' 'first chamber ledger readout'
need_grep '"10,000,000"' 'second chamber ledger readout'
need_grep '"100,000,000"' 'third chamber ledger readout'
need_grep '.with_grain_frame(sample.frame + r.seed.to_u64(), 0)' 'deterministic animated film grain'
need_grep 'bloodshot.write_wav_i16' 'procedural audio master write'
need_grep 'cuts: [' 'explicit hard-cut declarations'

if ! docker image inspect "$IMAGE" >/dev/null 2>&1; then
  fail "Docker image $IMAGE is missing; run Tools/bloodshot_docker.sh build-image first"
fi

mkdir -p "$TARGET_DIR" "$OUT_DIR"
cp "$SOURCE_FILE" "$TARGET_FILE"
cmp -s "$SOURCE_FILE" "$TARGET_FILE" || fail "copied film differs from owned source"
echo "copied: $TARGET_FILE"
echo "sha256: $(sha256sum "$SOURCE_FILE" | awk '{print $1}')"

case "$command" in
  copy-only)
    ;;
  verify)
    log="$OUT_DIR/verify.log"
    "$GAME_ROOT/Tools/bloodshot_docker.sh" verify "$FILM_NAME" 2>&1 | tee "$log"
    grep -q '^CLEAN ' "$log" || fail "Bloodshot verifier did not report CLEAN; see $log"
    ;;
  strip)
    "$GAME_ROOT/Tools/bloodshot_docker.sh" strip "$FILM_NAME" "/work/bloodshot/target/escalation/strip.png" --frames 12 --cols 3
    ;;
  render)
    "$GAME_ROOT/Tools/bloodshot_docker.sh" render "$FILM_NAME" "/work/bloodshot/target/escalation/${FILM_NAME}.mp4"
    ;;
  qa)
    mp4="$OUT_DIR/${FILM_NAME}.mp4"
    [[ -f "$mp4" ]] || fail "rendered MP4 missing: $mp4; run validate_escalation.sh render first"
    log="$OUT_DIR/qa.json"
    "$GAME_ROOT/Tools/bloodshot_docker.sh" qa --video "target/escalation/${FILM_NAME}.mp4" --check-audio --json 2>&1 | tee "$log"
    grep -q '"passed":true' "$log" || fail "Bloodshot delivery QA did not pass; see $log"
    ;;
esac
