#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
IMAGE="${BLOODSHOT_DOCKER_IMAGE:-gem-heist-bloodshot:u24}"
REPOS_ROOT="$(cd "$ROOT/.." && pwd)"
CACHE="${BLOOD_CACHE_HOST_DIR:-$HOME/blood-cache}"
mkdir -p "$CACHE"
chmod 700 "$CACHE"

if [[ "${1:-}" == "build-image" ]]; then
  docker build -f "$ROOT/Tools/Dockerfile.bloodshot" -t "$IMAGE" "$ROOT/Tools"
  exit 0
fi

if [[ $# -eq 0 ]]; then
  echo "usage: $0 build-image | <bloodshot command args...>" >&2
  echo "example: $0 verify copper_relay" >&2
  exit 2
fi

HOME_DIR="${BLOODSHOT_DOCKER_HOME:-$HOME/bloodshot-docker-home}"
mkdir -p "$HOME_DIR"

gpu_args=()
if [[ "${BLOODSHOT_DOCKER_GPU:-0}" == "1" ]]; then
  gpu_args+=(--gpus all -e NVIDIA_VISIBLE_DEVICES=all -e NVIDIA_DRIVER_CAPABILITIES=compute,utility,graphics,video)
fi

trace_env_args=()
for var in BLOODSHOT_TRACE BLOODSHOT_SPP BLOODSHOT_BOUNCES BLOODSHOT_ADAPTIVE_ERROR; do
  if [[ -v $var ]]; then
    trace_env_args+=(-e "$var=${!var}")
  fi
done

docker run --rm \
  "${gpu_args[@]}" \
  "${trace_env_args[@]}" \
  --user "$(id -u):$(id -g)" \
  -e HOME="$HOME_DIR" \
  -v "$HOME_DIR:$HOME_DIR" \
  -v "$REPOS_ROOT:/work" \
  -v "$CACHE:$CACHE" \
  -w /work/bloodshot \
  -e BLOOD_CACHE_DIR="$CACHE" \
  "$IMAGE" bash -lc './scripts/bloodshot "$@"' _ "$@"
