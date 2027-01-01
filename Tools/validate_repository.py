#!/usr/bin/env python3
"""Repository hygiene checks that can run without a Unity license."""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets"
GUID_RE = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.MULTILINE)
IGNORED_PARTS = {".git", "Library", "Logs", "Temp", "obj", "Builds", "UserSettings"}
MAX_FILE_BYTES = 20 * 1024 * 1024


def is_ignored(path: Path) -> bool:
    return any(part in IGNORED_PARTS for part in path.parts)


def visible_asset_paths() -> list[Path]:
    if not ASSETS.exists():
        return []
    result: list[Path] = []
    for path in sorted(ASSETS.rglob("*")):
        if is_ignored(path):
            continue
        if any(part.startswith(".") for part in path.relative_to(ASSETS).parts):
            continue
        result.append(path)
    return result


def main() -> int:
    errors: list[str] = []
    warnings: list[str] = []

    paths = visible_asset_paths()
    guid_owner: dict[str, Path] = {}

    for path in paths:
        if path.suffix == ".meta" or path.name.endswith(".gen.csproj") or path.name.endswith(".gen.props"):
            continue
        meta = path.with_name(path.name + ".meta")
        if not meta.exists():
            errors.append(f"missing Unity meta file: {meta.relative_to(ROOT)}")

    for path in paths:
        if path.suffix != ".meta":
            continue
        target = path.with_name(path.name[:-5])
        if not target.exists():
            errors.append(f"orphan Unity meta file: {path.relative_to(ROOT)}")
        try:
            text = path.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            errors.append(f"meta file is not UTF-8 text: {path.relative_to(ROOT)}")
            continue
        match = GUID_RE.search(text)
        if not match:
            errors.append(f"meta file has no 32-hex GUID: {path.relative_to(ROOT)}")
            continue
        guid = match.group(1)
        previous = guid_owner.get(guid)
        if previous is not None:
            errors.append(
                f"duplicate Unity GUID {guid}: {previous.relative_to(ROOT)} and {path.relative_to(ROOT)}"
            )
        else:
            guid_owner[guid] = path

    for asmdef in sorted(ASSETS.rglob("*.asmdef")):
        try:
            data = json.loads(asmdef.read_text(encoding="utf-8"))
        except Exception as exc:  # noqa: BLE001 - exact exception is not important in CI output
            errors.append(f"invalid asmdef JSON {asmdef.relative_to(ROOT)}: {exc}")
            continue
        if not isinstance(data.get("name"), str) or not data["name"]:
            errors.append(f"asmdef missing nonempty name: {asmdef.relative_to(ROOT)}")
        references = data.get("references", [])
        if not isinstance(references, list):
            errors.append(f"asmdef references must be a list: {asmdef.relative_to(ROOT)}")

    for path in sorted(ROOT.rglob("*")):
        if is_ignored(path) or not path.is_file():
            continue
        if path.stat().st_size > MAX_FILE_BYTES:
            errors.append(
                f"file exceeds {MAX_FILE_BYTES // (1024 * 1024)} MiB repository budget: "
                f"{path.relative_to(ROOT)} ({path.stat().st_size} bytes)"
            )

    forbidden_names = ("ss01.jpg", "steam_gameplay_trailer.mp4", "clip1.mp4", "clip2.mp4", "clip3.mp4", "clip4.mp4")
    for path in sorted(ROOT.rglob("*")):
        if is_ignored(path) or not path.is_file():
            continue
        if path.name in forbidden_names:
            errors.append(f"reference evidence file must not be committed: {path.relative_to(ROOT)}")

    manifest = ROOT / "Packages" / "manifest.json"
    if manifest.exists():
        try:
            manifest_data = json.loads(manifest.read_text(encoding="utf-8"))
            dependencies = manifest_data.get("dependencies", {})
            if "com.unity.render-pipelines.universal" not in dependencies:
                warnings.append("manifest does not directly depend on URP")
        except Exception as exc:  # noqa: BLE001
            errors.append(f"invalid Packages/manifest.json: {exc}")
    else:
        errors.append("missing Packages/manifest.json")

    for message in warnings:
        print(f"warning: {message}")
    if errors:
        for message in errors:
            print(f"error: {message}")
        print(f"repository validation failed: {len(errors)} error(s), {len(warnings)} warning(s)")
        return 1
    print(f"repository validation passed: {len(paths)} asset paths, {len(guid_owner)} Unity GUIDs")
    return 0


if __name__ == "__main__":
    sys.exit(main())
