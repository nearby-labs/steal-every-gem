#!/usr/bin/env python3
"""Local QA checklist and lightweight repository validation for the SpikeQA lane.

The script deliberately uses only the Python standard library so it can run before Unity,
package managers, or IDE integrations are available.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass, field
from pathlib import Path
from typing import Iterable, List, Optional, Sequence, Tuple

DEFAULT_OWNED_PATHS = (
    "Assets/Scripts/Runtime/Testing/SpikeQA",
    "Assets/Tests/EditMode/SpikeQA",
    "Assets/Tests/PlayMode/SpikeQA",
    "Tools/qa",
)

TEXT_EXTENSIONS = {
    ".asmdef",
    ".asset",
    ".cs",
    ".inputactions",
    ".json",
    ".md",
    ".meta",
    ".py",
    ".sh",
    ".txt",
    ".unity",
    ".xml",
    ".yaml",
    ".yml",
}

CONFLICT_MARKER_PATTERN = re.compile(r"^(<{7}|={7}|>{7})(?:\s|$)")
GUID_PATTERN = re.compile(rb"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)


@dataclass
class CheckResult:
    status: str
    check_id: str
    message: str
    details: List[str] = field(default_factory=list)

    def as_dict(self) -> dict:
        return {
            "status": self.status,
            "id": self.check_id,
            "message": self.message,
            "details": self.details,
        }


@dataclass
class QaContext:
    repo_root: Path
    base: str
    owned_paths: Tuple[str, ...]
    expected_branch: Optional[str]
    unity_modes: Tuple[str, ...]


def run_git(repo_root: Path, arguments: Sequence[str]) -> Tuple[int, str, str]:
    process = subprocess.run(
        ["git", *arguments],
        cwd=str(repo_root),
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
        check=False,
    )
    return process.returncode, process.stdout, process.stderr.strip()


def normalize_repo_path(path: str) -> str:
    return path.replace(os.sep, "/").strip().strip("/")


def is_under_owned_path(path: str, owned_paths: Iterable[str]) -> bool:
    normalized = normalize_repo_path(path)
    for owned in owned_paths:
        owned_normalized = normalize_repo_path(owned)
        if (
            normalized == owned_normalized
            or normalized == owned_normalized + ".meta"
            or normalized.startswith(owned_normalized + "/")
        ):
            return True
    return False


def read_bytes_if_text(path: Path) -> Optional[bytes]:
    if path.suffix.lower() not in TEXT_EXTENSIONS and path.name not in {"ProjectVersion.txt"}:
        return None
    try:
        return path.read_bytes()
    except OSError:
        return None


def check_project_version(context: QaContext) -> CheckResult:
    path = context.repo_root / "ProjectSettings" / "ProjectVersion.txt"
    if not path.exists():
        return CheckResult("FAIL", "project-version", "ProjectSettings/ProjectVersion.txt is missing")

    text = path.read_text(encoding="utf-8", errors="replace")
    if "m_EditorVersion: 7000." not in text:
        return CheckResult("FAIL", "project-version", "Project does not target Unity 7000.x", [text.strip()])
    return CheckResult("PASS", "project-version", "Project targets Unity 7000.x")


def check_required_docs(context: QaContext) -> CheckResult:
    required = [
        "docs/ARCHITECTURE.md",
        "docs/REFERENCE_AUDIT.md",
        "docs/TARGET_MECHANICS_MATRIX.md",
        "docs/DEVELOPMENT_LOG.md",
    ]
    missing = [name for name in required if not (context.repo_root / name).is_file()]
    if missing:
        return CheckResult("FAIL", "required-docs", "Required architecture/reference docs are missing", missing)
    return CheckResult("PASS", "required-docs", "Required architecture/reference docs are present")


def check_asmdefs(context: QaContext) -> CheckResult:
    errors: List[str] = []
    asmdefs = sorted(context.repo_root.rglob("*.asmdef"))
    for asmdef in asmdefs:
        try:
            json.loads(asmdef.read_text(encoding="utf-8"))
        except (OSError, UnicodeDecodeError, json.JSONDecodeError) as exc:
            errors.append(f"{asmdef.relative_to(context.repo_root)}: {exc}")
    if errors:
        return CheckResult("FAIL", "asmdef-json", "One or more assembly definitions are invalid JSON", errors)
    return CheckResult("PASS", "asmdef-json", f"Parsed {len(asmdefs)} assembly definitions")


def scan_meta_files(context: QaContext) -> Tuple[List[str], List[str]]:
    errors: List[str] = []
    warnings: List[str] = []
    assets_root = context.repo_root / "Assets"
    if not assets_root.exists():
        return ["Assets directory is missing"], warnings

    guids = {}
    for meta in sorted(assets_root.rglob("*.meta")):
        relative_meta = meta.relative_to(context.repo_root).as_posix()
        try:
            data = meta.read_bytes()
        except OSError as exc:
            errors.append(f"{relative_meta}: unable to read: {exc}")
            continue

        match = GUID_PATTERN.search(data)
        if not match:
            errors.append(f"{relative_meta}: missing lowercase 32-hex GUID")
        else:
            guid = match.group(1).decode("ascii")
            if guid in guids:
                errors.append(f"{relative_meta}: duplicate GUID also used by {guids[guid]}")
            else:
                guids[guid] = relative_meta

        asset_path = meta.with_suffix("")
        if not asset_path.exists():
            # The initial parallel-lane skeleton intentionally contains folder .meta files whose
            # directories are created by other agents. They are noisy but harmless to Unity import,
            # so treat them as warnings rather than blocking every spike branch.
            warnings.append(f"{relative_meta}: has no corresponding asset path")

    for asset in sorted(assets_root.rglob("*")):
        if asset.name.endswith(".meta"):
            continue
        if any(part in {"Library", "Temp", "Obj", "Logs", "UserSettings"} for part in asset.parts):
            continue
        meta_path = asset.with_name(asset.name + ".meta")
        if not meta_path.exists():
            errors.append(f"{asset.relative_to(context.repo_root).as_posix()}: missing .meta file")

    return errors, warnings


def check_meta_integrity(context: QaContext) -> CheckResult:
    errors, warnings = scan_meta_files(context)
    if errors:
        return CheckResult("FAIL", "meta-integrity", "Unity .meta integrity problems were found", errors)
    if warnings:
        return CheckResult("WARN", "meta-integrity", "Unity .meta warnings were found", warnings)
    return CheckResult("PASS", "meta-integrity", "Unity .meta files are paired and GUIDs are unique")


def changed_paths(context: QaContext) -> Tuple[Optional[List[str]], str]:
    paths = set()
    errors: List[str] = []

    committed_diff_found = False
    for revision_range in (f"{context.base}...HEAD", f"{context.base}..HEAD"):
        code, stdout, stderr = run_git(context.repo_root, ["diff", "--name-only", revision_range])
        if code == 0:
            paths.update(normalize_repo_path(line) for line in stdout.splitlines() if line.strip())
            committed_diff_found = True
            break
    if not committed_diff_found:
        errors.append(stderr or f"Unable to diff against {context.base}")

    for arguments in (("diff", "--name-only", "HEAD"), ("diff", "--cached", "--name-only")):
        code, stdout, stderr = run_git(context.repo_root, list(arguments))
        if code == 0:
            paths.update(normalize_repo_path(line) for line in stdout.splitlines() if line.strip())
        else:
            errors.append(stderr)

    code, stdout, stderr = run_git(
        context.repo_root,
        ["status", "--porcelain=v1", "-z", "--untracked-files=all"],
    )
    if code == 0:
        entries = [entry for entry in stdout.split("\0") if entry]
        index = 0
        while index < len(entries):
            entry = entries[index]
            if len(entry) < 4:
                index += 1
                continue

            paths.add(normalize_repo_path(entry[3:]))
            index += 1
            if entry[0] in {"R", "C"} or entry[1] in {"R", "C"}:
                # In porcelain -z output, rename/copy source paths are separate NUL fields after the destination.
                if index < len(entries):
                    paths.add(normalize_repo_path(entries[index]))
                    index += 1
    else:
        errors.append(stderr)

    return sorted(paths), "; ".join(error for error in errors if error)


def check_ownership(context: QaContext) -> CheckResult:
    paths, error = changed_paths(context)
    if paths is None:
        return CheckResult("WARN", "ownership", "Could not evaluate ownership diff", [error])

    outside = [path for path in paths if not is_under_owned_path(path, context.owned_paths)]
    if outside:
        return CheckResult("FAIL", "ownership", "Changed files outside owned lane paths", outside)
    return CheckResult("PASS", "ownership", f"All {len(paths)} changed files are inside owned lane paths")


def check_shared_meta_unmodified(context: QaContext) -> CheckResult:
    paths, error = changed_paths(context)
    if paths is None:
        return CheckResult("WARN", "shared-meta-unmodified", "Could not evaluate shared .meta diff", [error])

    shared_meta_changes = [
        path for path in paths
        if path.endswith(".meta") and not is_under_owned_path(path, context.owned_paths)
    ]
    if shared_meta_changes:
        return CheckResult("FAIL", "shared-meta-unmodified", "Shared .meta files were modified", shared_meta_changes)
    return CheckResult("PASS", "shared-meta-unmodified", "No shared .meta files were modified")


def iter_owned_files(context: QaContext) -> Iterable[Path]:
    seen = set()
    for owned in context.owned_paths:
        root = context.repo_root / owned
        if not root.exists():
            continue
        if root.is_file():
            candidates = [root]
        else:
            candidates = sorted(path for path in root.rglob("*") if path.is_file())
        for candidate in candidates:
            if candidate not in seen:
                seen.add(candidate)
                yield candidate


def check_text_hygiene(context: QaContext) -> CheckResult:
    errors: List[str] = []
    for path in iter_owned_files(context):
        data = read_bytes_if_text(path)
        if data is None:
            continue
        relative = path.relative_to(context.repo_root).as_posix()
        if b"\x00" in data:
            continue
        try:
            text = data.decode("utf-8")
        except UnicodeDecodeError:
            errors.append(f"{relative}: is not valid UTF-8")
            continue
        for line_number, line in enumerate(text.splitlines(), start=1):
            if CONFLICT_MARKER_PATTERN.match(line):
                errors.append(f"{relative}:{line_number}: contains conflict marker")
                break
            if path.suffix.lower() != ".meta" and (line.endswith(" ") or line.endswith("\t")):
                errors.append(f"{relative}:{line_number}: trailing whitespace")
                break
    if errors:
        return CheckResult("FAIL", "text-hygiene", "Owned text files have hygiene problems", errors)
    return CheckResult("PASS", "text-hygiene", "Owned text files have no conflict markers or trailing whitespace")


def check_branch(context: QaContext) -> CheckResult:
    if not context.expected_branch:
        return CheckResult("INFO", "branch", "No expected branch was supplied")
    code, stdout, stderr = run_git(context.repo_root, ["branch", "--show-current"])
    if code != 0:
        return CheckResult("WARN", "branch", "Could not determine current branch", [stderr])
    branch = stdout.strip()
    if branch != context.expected_branch:
        return CheckResult("FAIL", "branch", f"Expected branch {context.expected_branch}, found {branch or '(detached)'}")
    return CheckResult("PASS", "branch", f"Current branch is {context.expected_branch}")


def check_lane_files(context: QaContext) -> CheckResult:
    missing = [path for path in context.owned_paths if not (context.repo_root / path).exists()]
    if missing:
        return CheckResult("FAIL", "lane-files", "Owned lane paths are missing", missing)
    return CheckResult("PASS", "lane-files", "Owned lane paths exist")


def check_working_tree(context: QaContext) -> CheckResult:
    code, stdout, stderr = run_git(context.repo_root, ["status", "--short"])
    if code != 0:
        return CheckResult("WARN", "working-tree", "Could not inspect working tree", [stderr])
    if stdout:
        lines = stdout.splitlines()
        return CheckResult("INFO", "working-tree", f"{len(lines)} uncommitted path(s) present", lines[:20])
    return CheckResult("PASS", "working-tree", "Working tree is clean")


def check_unity(context: QaContext) -> List[CheckResult]:
    if not context.unity_modes:
        return [CheckResult("INFO", "unity-not-run", "Unity batch validation was not requested; use --unity compile/editmode/playmode/all")]

    results: List[CheckResult] = []
    script = context.repo_root / "Tools" / "unity_batch.sh"
    if not script.exists():
        return [CheckResult("FAIL", "unity-script", "Tools/unity_batch.sh is missing")]

    modes: List[str] = []
    for mode in context.unity_modes:
        if mode == "all":
            modes.extend(["compile", "editmode", "playmode"])
        else:
            modes.append(mode)

    for mode in dict.fromkeys(modes):
        process = subprocess.run(
            ["bash", str(script), mode],
            cwd=str(context.repo_root),
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            check=False,
        )
        detail = (process.stdout + "\n" + process.stderr).strip().splitlines()[-20:]
        if process.returncode == 0:
            results.append(CheckResult("PASS", f"unity-{mode}", f"Unity {mode} validation succeeded", detail))
        else:
            results.append(CheckResult("FAIL", f"unity-{mode}", f"Unity {mode} validation failed with exit {process.returncode}", detail))
    return results


def run_checks(context: QaContext) -> List[CheckResult]:
    results = [
        check_branch(context),
        check_project_version(context),
        check_required_docs(context),
        check_asmdefs(context),
        check_meta_integrity(context),
        check_lane_files(context),
        check_ownership(context),
        check_shared_meta_unmodified(context),
        check_text_hygiene(context),
        check_working_tree(context),
    ]
    results.extend(check_unity(context))
    return results


def print_text_report(results: Sequence[CheckResult]) -> None:
    for result in results:
        print(f"{result.status:<4} {result.check_id}: {result.message}")
        for detail in result.details:
            print(f"     - {detail}")
    counts = {status: sum(1 for result in results if result.status == status) for status in ("PASS", "WARN", "FAIL", "INFO")}
    print(
        "QA RESULT: {verdict} ({passes} pass, {warnings} warn, {failures} fail, {info} info)".format(
            verdict="FAIL" if counts["FAIL"] else "PASS",
            passes=counts["PASS"],
            warnings=counts["WARN"],
            failures=counts["FAIL"],
            info=counts["INFO"],
        )
    )


def print_machine_report(results: Sequence[CheckResult]) -> None:
    payload = {
        "failed": any(result.status == "FAIL" for result in results),
        "results": [result.as_dict() for result in results],
    }
    print(json.dumps(payload, indent=2, sort_keys=True))


def print_checklist() -> None:
    print(
        """SpikeQA local checklist

Repository hygiene
[ ] Branch matches the assigned spike lane.
[ ] Diff touches only owned lane paths.
[ ] No shared .meta, manifest, bootstrap, scene, or project-setting files changed.
[ ] New Unity assets have unique deterministic .meta GUIDs.
[ ] No conflict markers, trailing whitespace, copied reference assets, or placeholder-only code.

Executable validation
[ ] python3 -m unittest discover -s Tools/qa -v
[ ] Tools/qa/qa_check.py check --expected-branch spike/qa-harness
[ ] Tools/unity_batch.sh compile
[ ] Tools/unity_batch.sh editmode
[ ] Tools/unity_batch.sh playmode

Simulation QA gates
[ ] Fast-forward replay produces identical checkpoint/final hashes.
[ ] Balance validator reports no target-mechanics violations.
[ ] Progression invariant validator remains clean across collect/fence/purchase scenarios.
[ ] Bot input recording round-trips byte-for-byte and drives deterministic playback.
[ ] Corrupted save envelopes fail checksum/schema validation.
[ ] Benchmark JSON/CSV reports are produced and budget failures are explicit.
""".rstrip()
    )


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="Run local SpikeQA repository checks.")
    parser.add_argument("command", nargs="?", choices=("check", "checklist"), default="check")
    parser.add_argument("--repo-root", default=None, help="Repository root; defaults to the checkout containing this script.")
    parser.add_argument("--base", default="origin/main", help="Base ref used for ownership diff checks.")
    parser.add_argument("--expected-branch", default=None, help="Require an exact git branch name.")
    parser.add_argument(
        "--owned-path",
        action="append",
        default=None,
        help="Owned lane path. Repeat for multiple paths. Defaults to the SpikeQA lane.",
    )
    parser.add_argument("--json", action="store_true", help="Emit machine-readable JSON.")
    parser.add_argument(
        "--unity",
        action="append",
        choices=("compile", "editmode", "playmode", "all"),
        default=[],
        help="Run Unity batch validation mode(s). Repeat or use all.",
    )
    return parser


def main(argv: Optional[Sequence[str]] = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)

    if args.command == "checklist":
        print_checklist()
        return 0

    if args.repo_root:
        repo_root = Path(args.repo_root).resolve()
    else:
        repo_root = Path(__file__).resolve().parents[2]

    context = QaContext(
        repo_root=repo_root,
        base=args.base,
        owned_paths=tuple(args.owned_path or DEFAULT_OWNED_PATHS),
        expected_branch=args.expected_branch,
        unity_modes=tuple(args.unity),
    )
    results = run_checks(context)
    if args.json:
        print_machine_report(results)
    else:
        print_text_report(results)
    return 1 if any(result.status == "FAIL" for result in results) else 0


if __name__ == "__main__":
    sys.exit(main())
