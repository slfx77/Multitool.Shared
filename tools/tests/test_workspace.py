"""Exercise preservation of uncommitted files during incremental integration."""

import contextlib
import importlib.util
import io
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("workspace", Path(__file__).parents[1] / "workspace.py")
workspace = importlib.util.module_from_spec(spec)
spec.loader.exec_module(workspace)


class IntegrationTests(unittest.TestCase):
    """Verify integration changes only expected files and preserves earlier contents."""

    def setUp(self):
        """Create a baseline with an uncommitted source file in an isolated workspace."""
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.source, self.target = self.root / "source", self.root / "target"
        self.source.mkdir()
        self.target.mkdir()
        for directory in (self.source, self.target):
            (directory / "current.cs").write_text("unfinished user work", encoding="utf-8")
        self.manifest = self.root / "target.baseline.json"
        self.manifest.write_text(json.dumps({"source": str(self.source), "target": str(self.target),
            "files": {"current.cs": workspace.digest(self.source / "current.cs")}}), encoding="utf-8")
        self.catalog = patch.object(workspace, "paths", return_value=["current.cs", "new.cs"])
        self.catalog.start()

    def tearDown(self):
        """Release mocks and remove the temporary test workspace."""
        self.catalog.stop()
        self.temporary.cleanup()

    def integrate(self, apply=True, exclude=()):
        """Capture the public integration report for assertions."""
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            workspace.integrate(self.manifest, apply, exclude)
        return json.loads(output.getvalue())

    def test_preview_does_not_modify_source(self):
        """A preview reports proposed edits without modifying source or integration state."""
        (self.target / "current.cs").write_text("implemented", encoding="utf-8")
        result = self.integrate(False)
        self.assertEqual(1, len(result["changes"]))
        self.assertEqual("unfinished user work", (self.source / "current.cs").read_text(encoding="utf-8"))
        self.assertFalse(self.manifest.with_suffix(".integration.json").exists())

    def test_excluded_increment_stays_pending_and_can_be_integrated_later(self):
        """Explicit exclusions leave unaccepted new work outside both original files and applied-state hashes."""
        (self.target / "current.cs").write_text("accepted", encoding="utf-8")
        (self.target / "new.cs").write_text("pending", encoding="utf-8")
        result = self.integrate(exclude=("new.cs",))
        self.assertEqual(["new.cs"], result["excluded"])
        self.assertFalse((self.source / "new.cs").exists())
        self.assertEqual("accepted", (self.source / "current.cs").read_text(encoding="utf-8"))
        state = json.loads(self.manifest.with_suffix(".integration.json").read_text())
        self.assertNotIn("new.cs", state["files"])
        later = self.integrate()
        self.assertEqual(["new.cs"], [entry["path"] for entry in later["changes"]])
        self.assertEqual("pending", (self.source / "new.cs").read_text(encoding="utf-8"))

    def test_directory_exclusion_respects_component_boundaries(self):
        """Excluding a directory cannot suppress a similarly prefixed sibling file."""
        (self.target / "new.cs").write_text("accepted", encoding="utf-8")
        result = self.integrate(exclude=("new",))
        self.assertEqual([], result["excluded"])
        self.assertEqual("accepted", (self.source / "new.cs").read_text(encoding="utf-8"))

    def test_rooted_or_escaping_exclusions_are_rejected_before_mutation(self):
        """A mistyped exclusion cannot silently hide the whole implementation checkout."""
        for name in ("", "/", "C:/work", "../work", "work/../next", "work//next"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                self.integrate(exclude=(name,))
        self.assertFalse(self.manifest.with_suffix(".integration.json").exists())

    def test_integration_preserves_original_contents_and_is_idempotent(self):
        """Successful integration backs up uncommitted contents and subsequent runs do nothing."""
        (self.target / "current.cs").write_text("implemented", encoding="utf-8")
        result = self.integrate()
        self.assertEqual("unfinished user work", (Path(result["backup"]) / "current.cs").read_text(encoding="utf-8"))
        self.assertEqual("implemented", (self.source / "current.cs").read_text(encoding="utf-8"))
        self.assertEqual([], self.integrate()["changes"])

    def test_later_increment_uses_last_integrated_hash(self):
        """An additional verified increment can replace the previous increment without changing baseline."""
        baseline = self.manifest.read_bytes()
        (self.target / "current.cs").write_text("first", encoding="utf-8")
        self.integrate()
        (self.target / "current.cs").write_text("second", encoding="utf-8")
        result = self.integrate()
        self.assertEqual("first", (Path(result["backup"]) / "current.cs").read_text(encoding="utf-8"))
        self.assertEqual(baseline, self.manifest.read_bytes())

    def test_conflict_prevents_all_mutations(self):
        """A concurrent edit blocks the batch before even unrelated new files are applied."""
        (self.target / "current.cs").write_text("implemented", encoding="utf-8")
        (self.target / "new.cs").write_text("new implementation", encoding="utf-8")
        (self.source / "current.cs").write_text("concurrent edit", encoding="utf-8")
        with self.assertRaisesRegex(RuntimeError, "Concurrent source change"):
            self.integrate()
        self.assertFalse((self.source / "new.cs").exists())
        self.assertEqual("concurrent edit", (self.source / "current.cs").read_text(encoding="utf-8"))

    def test_deletion_is_backed_up(self):
        """A removed source remains recoverable even when it was never committed."""
        (self.target / "current.cs").unlink()
        result = self.integrate()
        self.assertFalse((self.source / "current.cs").exists())
        self.assertEqual("unfinished user work", (Path(result["backup"]) / "current.cs").read_text(encoding="utf-8"))

    def test_later_increment_can_restore_baseline_or_remove_added_file(self):
        """Reverting an earlier implementation is still a change relative to the applied state."""
        (self.target / "current.cs").write_text("first", encoding="utf-8")
        (self.target / "new.cs").write_text("new", encoding="utf-8")
        self.integrate()
        (self.target / "current.cs").write_text("unfinished user work", encoding="utf-8")
        (self.target / "new.cs").unlink()
        self.integrate()
        self.assertEqual("unfinished user work", (self.source / "current.cs").read_text(encoding="utf-8"))
        self.assertFalse((self.source / "new.cs").exists())


if __name__ == "__main__":
    unittest.main()
