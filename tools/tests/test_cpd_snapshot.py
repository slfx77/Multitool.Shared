"""Exercise duplicate-check input copying without Java, PMD, or a repository build."""
from __future__ import annotations

import importlib.util
from pathlib import Path
import tempfile
import unittest
from unittest import mock


SPEC = importlib.util.spec_from_file_location(
    "cpd_under_test", Path(__file__).resolve().parents[1] / "quality" / "cpd.py")
if SPEC is None or SPEC.loader is None:
    raise ImportError("The CPD helper is unavailable.")
cpd = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(cpd)


class CpdSnapshotTests(unittest.TestCase):
    """Retain exact copied bytes and membership without authored-source hashes."""

    def test_copies_current_source_without_hashing_and_retains_filters(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory) / "input"
            root.mkdir()
            names = ("src/Owned.cs", "tests/OwnedTests.cs", "notes.md", "obj/Generated.cs", "vendor/Import.cs")
            for name in names:
                path = root / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(b"current source\r\n")
            output = Path(directory) / "snapshot"
            catalog = "\0".join((*names, names[0])) + "\0"
            with mock.patch.object(cpd.subprocess, "check_output", return_value=catalog.encode()), \
                    mock.patch.object(cpd.hashlib, "sha256", side_effect=AssertionError("authored source hash")):
                rows = cpd.snapshot([root], output)
            self.assertEqual(["src/Owned.cs", "tests/OwnedTests.cs"], [row["path"] for row in rows])
            for row in rows:
                self.assertEqual({"root", "path", "bytes"}, set(row))
                copied = output / "0-input" / row["path"]
                self.assertEqual(b"current source\r\n", copied.read_bytes())
                self.assertEqual(copied.stat().st_size, row["bytes"])

    def test_new_snapshot_accepts_an_implementation_edit_and_new_membership(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory) / "input"
            root.mkdir()
            source = root / "Owned.cs"
            source.write_text("old implementation", encoding="utf-8")
            with mock.patch.object(cpd.subprocess, "check_output", return_value=b"Owned.cs\0"):
                cpd.snapshot([root], Path(directory) / "before")
            source.write_text("new implementation", encoding="utf-8")
            (root / "Added.cs").write_text("new member", encoding="utf-8")
            with mock.patch.object(cpd.subprocess, "check_output", return_value=b"Owned.cs\0Added.cs\0"):
                rows = cpd.snapshot([root], Path(directory) / "after")
            self.assertEqual(["Added.cs", "Owned.cs"], [row["path"] for row in rows])
            self.assertEqual("new implementation",
                             (Path(directory) / "after/0-input/Owned.cs").read_text(encoding="utf-8"))

    def test_change_during_copy_is_still_rejected(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory) / "input"
            root.mkdir()
            (root / "Owned.cs").write_bytes(b"before")
            with mock.patch.object(cpd.subprocess, "check_output", return_value=b"Owned.cs\0"), \
                    mock.patch.object(Path, "read_bytes", side_effect=[b"before", b"after"]), \
                    self.assertRaisesRegex(RuntimeError, "Source changed while snapshotting"):
                cpd.snapshot([root], Path(directory) / "snapshot")


if __name__ == "__main__":
    unittest.main()
