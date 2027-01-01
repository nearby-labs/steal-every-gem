#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
UNITY_EDITOR="${UNITY_EDITOR:-/home/ubuntu/unity7000/editor}"
MONO="$UNITY_EDITOR/Data/MonoBleedingEdge/bin/mono"
CSC="$UNITY_EDITOR/Data/MonoBleedingEdge/lib/mono/msbuild/Current/bin/Roslyn/csc.exe"
OUT="$ROOT/Artifacts/CinematicTests"
mkdir -p "$OUT"

fail() { echo "test_csharp: $*" >&2; exit 1; }
[[ -x "$MONO" ]] || fail "Unity Mono runtime not found at $MONO"
[[ -f "$CSC" ]] || fail "Unity Roslyn compiler not found at $CSC"

pure_sources=(
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicTypes.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicPlaybackService.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicMediaCatalog.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicLetterbox.cs"
  "$ROOT/BloodshotFilms/tools/csharp_harness/CinematicHarness.cs"
)

echo "compile pure cinematic harness"
"$MONO" "$CSC" -nologo -langversion:latest -target:exe \
  -out:"$OUT/CinematicHarness.exe" "${pure_sources[@]}" >"$OUT/pure.compile.log" 2>&1 || {
    cat "$OUT/pure.compile.log" >&2
    fail "pure harness compile failed"
  }

echo "run pure cinematic harness"
"$MONO" "$OUT/CinematicHarness.exe" | tee "$OUT/pure.test.log"

REF_DIR="$(find "$UNITY_EDITOR/Data/DotNetSdk/packs/Microsoft.NETCore.App.Ref" -mindepth 2 -type d -path '*/ref/net*' 2>/dev/null | sort -V | tail -1)"
[[ -n "$REF_DIR" ]] || fail "Unity DotNetSdk reference pack not found"

response="$OUT/unity-compile.rsp"
{
  echo "-nologo"
  echo "-langversion:latest"
  echo "-nostdlib"
  echo "-target:library"
  echo "-out:$OUT/CinematicUnityCompile.dll"
  find "$REF_DIR" -maxdepth 1 -name '*.dll' -print | sort | while IFS= read -r dll; do
    echo "-reference:$dll"
  done
  find "$UNITY_EDITOR/Data/Managed/UnityEngine" -maxdepth 1 -name 'UnityEngine*.dll' -print | sort | while IFS= read -r dll; do
    echo "-reference:$dll"
  done
  echo "-reference:$UNITY_EDITOR/Data/Managed/UnityEngine/UnityEditor.CoreModule.dll"
  echo "-reference:$UNITY_EDITOR/Data/Resources/PackageManager/BuiltInPackages/com.unity.ext.nunit/net472/unity-custom/nunit.framework.dll"
  find "$ROOT/Assets/Scripts/Runtime" -name '*.cs' -print | sort
  echo "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicTypes.cs"
  echo "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicPlaybackService.cs"
  echo "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicMediaCatalog.cs"
  echo "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicLetterbox.cs"
  echo "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicPlaybackController.cs"
  echo "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicBootstrapModule.cs"
  echo "$ROOT/BloodshotFilms/UnityIntegration/Editor/CinematicMediaValidation.cs"
  echo "$ROOT/BloodshotFilms/UnityIntegration/Tests/Editor/CinematicPlaybackServiceTests.cs"
} >"$response"

echo "compile runtime/controller/module/editor/tests against Unity assemblies"
"$MONO" "$CSC" @"$response" >"$OUT/unity.compile.log" 2>&1 || {
  cat "$OUT/unity.compile.log" >&2
  fail "Unity-facing compile failed"
}

if grep -E 'warning CS' "$OUT/unity.compile.log" >/dev/null; then
  cat "$OUT/unity.compile.log" >&2
  fail "Unity-facing compile produced warnings"
fi

echo "CSharp validation PASS harness=29 unity_compile=ok"
