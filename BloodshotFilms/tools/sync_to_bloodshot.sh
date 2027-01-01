#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
BLOODSHOT_ROOT="${BLOODSHOT_ROOT:-$ROOT/../bloodshot}"
MANIFEST="$ROOT/BloodshotFilms/manifests/cinematic-manifest.json"
TARGET_DIR="$BLOODSHOT_ROOT/src/examples/flagship"
MODE="${1:-sync}"

fail() { echo "sync_to_bloodshot: $*" >&2; exit 1; }

[[ -f "$MANIFEST" ]] || fail "missing manifest: $MANIFEST"
[[ -d "$TARGET_DIR" ]] || fail "missing Bloodshot examples directory: $TARGET_DIR"
command -v jq >/dev/null 2>&1 || fail "jq is required"

mapfile -t films < <(jq -r '.films[].id' "$MANIFEST")
[[ ${#films[@]} -gt 0 ]] || fail "manifest contains no films"

status=0
for id in "${films[@]}"; do
  src="$ROOT/BloodshotFilms/films/$id.blood"
  dst="$TARGET_DIR/$id.blood"
  [[ -f "$src" ]] || fail "missing canonical film source: $src"
  if ! grep -q "^namespace bloodshot.$id\$" "$src"; then
    echo "sync_to_bloodshot: $src does not declare namespace bloodshot.$id" >&2
    status=1
    continue
  fi
  case "$MODE" in
    sync)
      cp "$src" "$dst"
      echo "synced $id -> $dst"
      ;;
    check)
      if [[ ! -f "$dst" ]]; then
        echo "out-of-sync $id: missing generated copy" >&2
        status=1
      elif ! cmp -s "$src" "$dst"; then
        echo "out-of-sync $id: generated copy differs" >&2
        status=1
      else
        echo "in-sync $id"
      fi
      ;;
    *)
      fail "usage: $0 [sync|check]"
      ;;
  esac
done

exit "$status"
