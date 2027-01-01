#!/usr/bin/env python3
"""Standard-library tests for qa_check.py."""

from __future__ import annotations

import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path


MODULE_PATH = Path(__file__).with_name("qa_check.py")
SPEC = importlib.util.spec_from_file_location("qa_check", MODULE_PATH)
qa_check = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
sys.modules[SPEC.name] = qa_check
SPEC.loader.exec_module(qa_check)


class QaCheckTests(unittest.TestCase):
    def test_owned_path_matching_includes_exact_and_children(self) -> None:
        owned = ("Assets/Scripts/Runtime/Testing/SpikeQA", "Tools/qa")
        self.assertTrue(qa_check.is_under_owned_path("Assets/Scripts/Runtime/Testing/SpikeQA", owned))
        self.assertTrue(qa_check.is_under_owned_path("Assets/Scripts/Runtime/Testing/SpikeQA/Foo.cs", owned))
        self.assertTrue(qa_check.is_under_owned_path("Assets/Scripts/Runtime/Testing/SpikeQA.meta", owned))
        self.assertTrue(qa_check.is_under_owned_path("Tools/qa/qa_check.py", owned))
        self.assertFalse(qa_check.is_under_owned_path("Assets/Scripts/Runtime/Testing/Other/Foo.cs", owned))
        self.assertFalse(qa_check.is_under_owned_path("Packages/manifest.json", owned))

    def test_meta_scan_detects_missing_pair_and_duplicate_guid(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            assets = root / "Assets" / "Lane"
            assets.mkdir(parents=True)
            (assets / "A.cs").write_text("class A {}\n", encoding="utf-8")
            (assets / "A.cs.meta").write_text(
                "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nMonoImporter:\n",
                encoding="utf-8",
            )
            (assets / "B.cs").write_text("class B {}\n", encoding="utf-8")
            (assets / "B.cs.meta").write_text(
                "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nMonoImporter:\n",
                encoding="utf-8",
            )
            (assets / "C.cs").write_text("class C {}\n", encoding="utf-8")

            context = qa_check.QaContext(root, "origin/main", ("Assets/Lane",), None, ())
            errors, _warnings = qa_check.scan_meta_files(context)
            joined = "\n".join(errors)
            self.assertIn("duplicate GUID", joined)
            self.assertIn("missing .meta", joined)

    def test_meta_scan_accepts_unique_paired_assets(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            assets = root / "Assets" / "Lane"
            assets.mkdir(parents=True)
            (root / "Assets" / "Lane.meta").write_text(
                "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\nfolderAsset: yes\n",
                encoding="utf-8",
            )
            (assets / "A.cs").write_text("class A {}\n", encoding="utf-8")
            (assets / "A.cs.meta").write_text(
                "fileFormatVersion: 2\nguid: 22222222222222222222222222222222\nMonoImporter:\n",
                encoding="utf-8",
            )
            (assets / "Folder").mkdir()
            (assets / "Folder.meta").write_text(
                "fileFormatVersion: 2\nguid: 33333333333333333333333333333333\nfolderAsset: yes\n",
                encoding="utf-8",
            )

            context = qa_check.QaContext(root, "origin/main", ("Assets/Lane",), None, ())
            errors, warnings = qa_check.scan_meta_files(context)
            self.assertEqual([], errors)
            self.assertEqual([], warnings)

    def test_asmdef_json_validation(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "Good.asmdef").write_text(json.dumps({"name": "Good"}), encoding="utf-8")
            (root / "Bad.asmdef").write_text("{not json", encoding="utf-8")
            context = qa_check.QaContext(root, "origin/main", (), None, ())
            result = qa_check.check_asmdefs(context)
            self.assertEqual("FAIL", result.status)
            self.assertTrue(any("Bad.asmdef" in detail for detail in result.details))

    def test_text_hygiene_detects_trailing_whitespace(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            lane = root / "Tools" / "qa"
            lane.mkdir(parents=True)
            (lane / "bad.py").write_text("print('x') \n", encoding="utf-8")
            context = qa_check.QaContext(root, "origin/main", ("Tools/qa",), None, ())
            result = qa_check.check_text_hygiene(context)
            self.assertEqual("FAIL", result.status)
            self.assertTrue(any("trailing whitespace" in detail for detail in result.details))

    def test_changed_paths_preserves_first_modified_path(self) -> None:
        import subprocess

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            subprocess.run(["git", "init"], cwd=root, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            subprocess.run(["git", "config", "user.email", "qa@example.test"], cwd=root, check=True)
            subprocess.run(["git", "config", "user.name", "QA"], cwd=root, check=True)
            owned = root / "Assets" / "Lane"
            owned.mkdir(parents=True)
            target = owned / "A.cs"
            target.write_text("class A {}\n", encoding="utf-8")
            subprocess.run(["git", "add", "."], cwd=root, check=True)
            subprocess.run(["git", "commit", "-m", "initial"], cwd=root, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            target.write_text("class A { int x; }\n", encoding="utf-8")

            context = qa_check.QaContext(root, "origin/main", ("Assets/Lane",), None, ())
            paths, _error = qa_check.changed_paths(context)
            self.assertIsNotNone(paths)
            self.assertIn("Assets/Lane/A.cs", paths)

    def test_changed_paths_preserves_rename_source_and_destination(self) -> None:
        import subprocess

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            subprocess.run(["git", "init"], cwd=root, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            subprocess.run(["git", "config", "user.email", "qa@example.test"], cwd=root, check=True)
            subprocess.run(["git", "config", "user.name", "QA"], cwd=root, check=True)
            owned = root / "Assets" / "Lane"
            owned.mkdir(parents=True)
            source = owned / "Old.cs"
            source.write_text("class Old {}\n", encoding="utf-8")
            subprocess.run(["git", "add", "."], cwd=root, check=True)
            subprocess.run(["git", "commit", "-m", "initial"], cwd=root, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            subprocess.run(["git", "mv", "Assets/Lane/Old.cs", "Assets/Lane/New.cs"], cwd=root, check=True)

            context = qa_check.QaContext(root, "origin/main", ("Assets/Lane",), None, ())
            paths, _error = qa_check.changed_paths(context)
            self.assertIsNotNone(paths)
            self.assertIn("Assets/Lane/Old.cs", paths)
            self.assertIn("Assets/Lane/New.cs", paths)
            self.assertNotIn("sets/Lane/Old.cs", paths)

    def test_checklist_mentions_unity_and_simulation_gates(self) -> None:
        import contextlib
        import io

        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            qa_check.print_checklist()
        text = output.getvalue()
        self.assertIn("Tools/unity_batch.sh editmode", text)
        self.assertIn("Fast-forward replay", text)
        self.assertIn("Corrupted save envelopes", text)


if __name__ == "__main__":
    unittest.main()
