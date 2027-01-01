#!/usr/bin/env bash
set -euo pipefail

UNITY_VERSION="7000.0.0b2"
CHANGESET="60b2a45256de"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
INSTALL_ROOT="${UNITY_INSTALL_ROOT:-$HOME/unity7000}"
EDITOR_DIR="$INSTALL_ROOT/editor"
BASE_URL="https://download.unity3d.com/download_unity/$CHANGESET"

mkdir -p "$INSTALL_ROOT"

if [[ ! -x "$EDITOR_DIR/Unity" ]]; then
  echo "Downloading Unity $UNITY_VERSION editor..."
  curl -fL --retry 3 -o "$INSTALL_ROOT/Unity-$UNITY_VERSION.tar.xz" \
    "$BASE_URL/LinuxEditorInstaller/Unity-$UNITY_VERSION.tar.xz"
  mkdir -p "$EDITOR_DIR"
  tar -xJf "$INSTALL_ROOT/Unity-$UNITY_VERSION.tar.xz" -C "$EDITOR_DIR" --strip-components=1
fi

if [[ ! -d "$EDITOR_DIR/Data/PlaybackEngines/LinuxStandaloneSupport" ]]; then
  echo "Downloading Unity Linux IL2CPP build support..."
  curl -fL --retry 3 -o "$INSTALL_ROOT/UnitySetup-Linux-IL2CPP-Support-for-Editor-$UNITY_VERSION.tar.xz" \
    "$BASE_URL/LinuxEditorTargetInstaller/UnitySetup-Linux-IL2CPP-Support-for-Editor-$UNITY_VERSION.tar.xz"
  mkdir -p "$INSTALL_ROOT/linux-support"
  tar -xJf "$INSTALL_ROOT/UnitySetup-Linux-IL2CPP-Support-for-Editor-$UNITY_VERSION.tar.xz" -C "$INSTALL_ROOT/linux-support"
  cp -a "$INSTALL_ROOT/linux-support/Editor/." "$EDITOR_DIR/"
fi

echo "Unity $UNITY_VERSION installed at $EDITOR_DIR"
echo "Note: the editor still requires a valid Unity license/sign-in before batchmode compilation or playmode validation."
