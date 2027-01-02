#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
UNITY_EDITOR="${UNITY_EDITOR:-/home/ubuntu/unity7000/editor}"
MONO="$UNITY_EDITOR/Data/MonoBleedingEdge/bin/mono"
CSC="$UNITY_EDITOR/Data/MonoBleedingEdge/lib/mono/msbuild/Current/bin/Roslyn/csc.exe"
DOTNET="$UNITY_EDITOR/Data/DotNetSdk/dotnet"
OUT="$ROOT/Artifacts/CinematicTests"
mkdir -p "$OUT"

fail() { echo "test_csharp: $*" >&2; exit 1; }
[[ -x "$MONO" ]] || fail "Unity Mono runtime not found at $MONO"
[[ -f "$CSC" ]] || fail "Unity Roslyn compiler not found at $CSC"
[[ -x "$DOTNET" ]] || fail "Unity bundled dotnet host not found at $DOTNET"
DOTNET_CSC="$(find "$UNITY_EDITOR/Data/DotNetSdk/sdk" -type f -path '*/Roslyn/bincore/csc.dll' 2>/dev/null | sort -V | tail -1)"
[[ -n "$DOTNET_CSC" ]] || fail "Unity bundled dotnet Roslyn compiler not found"

pure_sources=(
  "$ROOT/Assets/Scripts/Runtime/Core/Services/IServiceRegistry.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Services/ServiceExceptions.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Services/ServiceLifecycle.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Services/ServiceRegistry.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Bootstrap/IGameBootstrapModule.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Bootstrap/GameRuntimeContext.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Events/IEventBus.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Events/EventSubscription.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Events/EventBus.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Time/IGameClock.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Time/GameTick.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Time/GameClockState.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Time/DeterministicGameClock.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Random/IRandomSource.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Random/RandomSourceState.cs"
  "$ROOT/Assets/Scripts/Runtime/Core/Random/XorShift64Random.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicTypes.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicPlaybackService.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicMediaCatalog.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicLetterbox.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicCueAdapter.cs"
  "$ROOT/BloodshotFilms/UnityIntegration/Runtime/CinematicBootstrapModule.cs"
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
UGUI_ROOT="$UNITY_EDITOR/Data/Resources/PackageManager/BuiltInPackages/com.unity.ugui/Runtime"
[[ -d "$UGUI_ROOT" ]] || fail "Unity uGUI source package not found at $UGUI_ROOT"

write_base_response() {
  local response="$1"
  local output="$2"
  {
    echo "-nologo"
    echo "-langversion:latest"
    echo "-nostdlib"
    echo "-nowarn:8632"
    echo "-target:library"
    echo "-out:$output"
    find "$REF_DIR" -maxdepth 1 -name '*.dll' -print | sort | while IFS= read -r dll; do
      echo "-reference:$dll"
    done
    find "$UNITY_EDITOR/Data/Managed/UnityEngine" -maxdepth 1 -name 'UnityEngine*.dll' -print | sort | while IFS= read -r dll; do
      echo "-reference:$dll"
    done
    echo "-reference:$UNITY_EDITOR/Data/Managed/UnityEngine/Unity.Scripting.dll"
  } >"$response"
}

run_dotnet_compile() {
  local response="$1"
  local log="$2"
  local label="$3"
  "$DOTNET" "$DOTNET_CSC" @"$response" >"$log" 2>&1 || {
    cat "$log" >&2
    fail "$label compile failed"
  }
  if grep -E 'warning CS' "$log" >/dev/null; then
    cat "$log" >&2
    fail "$label compile produced warnings"
  fi
}

echo "compile exact Unity uGUI runtime sources needed by the cinematic package"
write_base_response "$OUT/ugui-bridge.rsp" "$OUT/Unity.InternalAPIEngineBridge.004.dll"
find "$UGUI_ROOT/InternalBridge" -type f -name '*.cs' -print | sort >>"$OUT/ugui-bridge.rsp"
run_dotnet_compile "$OUT/ugui-bridge.rsp" "$OUT/ugui-bridge.compile.log" "uGUI internal bridge"

write_base_response "$OUT/ugui.rsp" "$OUT/UnityEngine.UI.dll"
echo "-reference:$OUT/Unity.InternalAPIEngineBridge.004.dll" >>"$OUT/ugui.rsp"
find "$UGUI_ROOT/UGUI" -type f -name '*.cs' -print | sort >>"$OUT/ugui.rsp"
run_dotnet_compile "$OUT/ugui.rsp" "$OUT/ugui.compile.log" "uGUI runtime"

response="$OUT/unity-compile.rsp"
write_base_response "$response" "$OUT/CinematicUnityCompile.dll"
{
  echo "-reference:$UNITY_EDITOR/Data/Managed/UnityEngine/UnityEditor.CoreModule.dll"
  echo "-reference:$UNITY_EDITOR/Data/Resources/PackageManager/BuiltInPackages/com.unity.ext.nunit/net472/unity-custom/nunit.framework.dll"
  echo "-reference:$OUT/Unity.InternalAPIEngineBridge.004.dll"
  echo "-reference:$OUT/UnityEngine.UI.dll"
  find "$ROOT/Assets/Scripts/Runtime/Core" "$ROOT/Assets/Scripts/Runtime/Data" -type f -name '*.cs' -print | sort
  find "$ROOT/BloodshotFilms/UnityIntegration/Runtime" -maxdepth 1 -type f -name '*.cs' -print | sort
  echo "$ROOT/BloodshotFilms/UnityIntegration/Editor/CinematicMediaValidation.cs"
  echo "$ROOT/BloodshotFilms/UnityIntegration/Tests/Editor/CinematicPlaybackServiceTests.cs"
} >>"$response"

echo "compile cinematic package, bootstrap dependency closure, editor validation, and tests against Unity assemblies"
run_dotnet_compile "$response" "$OUT/unity.compile.log" "Unity-facing cinematic"

echo "CSharp validation PASS pure_harness=pass ugui_compile=ok unity_compile=ok"
