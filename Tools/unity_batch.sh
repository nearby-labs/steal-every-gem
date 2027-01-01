#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNITY="${UNITY_EDITOR:-$HOME/unity7000/editor/Unity}"
MODE="${1:-compile}"
LOG_DIR="$ROOT/Logs/unity"
mkdir -p "$LOG_DIR"

case "$MODE" in
  compile)
    "$UNITY" -batchmode -nographics -projectPath "$ROOT" -quit \
      -logFile "$LOG_DIR/compile.log"
    ;;
  editmode)
    "$UNITY" -batchmode -nographics -projectPath "$ROOT" -runTests -testPlatform EditMode \
      -testResults "$LOG_DIR/editmode-results.xml" -quit \
      -logFile "$LOG_DIR/editmode.log"
    ;;
  playmode)
    "$UNITY" -batchmode -projectPath "$ROOT" -runTests -testPlatform PlayMode \
      -testResults "$LOG_DIR/playmode-results.xml" -quit \
      -logFile "$LOG_DIR/playmode.log"
    ;;
  build-linux)
    "$UNITY" -batchmode -nographics -projectPath "$ROOT" \
      -executeMethod StealEveryGem.EditorTools.ProjectBuilder.BuildLinuxDevelopment \
      -quit -logFile "$LOG_DIR/build-linux.log"
    ;;
  *)
    echo "usage: $0 [compile|editmode|playmode|build-linux]" >&2
    exit 2
    ;;
esac
