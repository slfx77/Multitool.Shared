"""Verify recursive source checkpoints preserve the caller's working repository."""
from __future__ import annotations

import importlib.util
import subprocess
import tempfile
import unittest
from pathlib import Path


SPEC = importlib.util.spec_from_file_location("source_checkpoint", Path(__file__).with_name("clone-source-checkpoint.py"))
CHECKPOINT = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CHECKPOINT)


class SourceCheckpointTests(unittest.TestCase):
    """Use real local repositories to verify exact source transfer and index isolation."""

    def setUp(self) -> None:
        """Create an app with one committed dependency, one tracked source and a release README."""
        artifacts = Path(__file__).resolve().parents[2] / "TestOutput/source-checkpoint-tests"
        artifacts.mkdir(parents=True, exist_ok=True)
        temporary = tempfile.TemporaryDirectory(dir=artifacts)
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.donor = self.root / "donor"
        self.source = self.root / "source"
        self.destination = self.root / "cloned"
        for repo in (self.donor, self.source):
            repo.mkdir()
            self.git(repo, "init", "-q")
            self.git(repo, "config", "user.name", "Validation Fixture")
            self.git(repo, "config", "user.email", "fixture@example.invalid")
        (self.donor / "shared.cs").write_text("shared implementation\n", encoding="utf-8")
        self.git(self.donor, "add", "--", "shared.cs")
        self.git(self.donor, "commit", "-qm", "Create shared fixture")
        self.shared_commit = self.git(self.donor, "rev-parse", "HEAD").strip()
        self.git(self.source, "-c", "protocol.file.allow=always", "submodule", "add", "--quiet", "--name",
                 "Multitool.Shared", str(self.donor), "shared/Multitool.Shared")
        self.git(self.source, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.url",
                 "https://github.com/slfx77/Multitool.Shared.git")
        (self.source / "app.cs").write_text("old source\n", encoding="utf-8")
        (self.source / "removed.cs").write_text("old duplicate\n", encoding="utf-8")
        (self.source / "README.md").write_text("published release\n", encoding="utf-8")
        self.git(self.source, "add", "--", ".gitmodules", "shared/Multitool.Shared", "app.cs", "removed.cs", "README.md")
        self.git(self.source, "commit", "-qm", "Create application fixture")

    @staticmethod
    def git(root: Path, *arguments: str) -> str:
        """Run a fixture Git command and retain failures instead of accepting partial repository setup."""
        return subprocess.check_output(["git", "-C", str(root), *arguments], stderr=subprocess.PIPE, text=True)

    def test_recursive_clone_contains_current_source_without_changing_head_or_index(self) -> None:
        """Modified, untracked and removed files transfer while unrelated staged work stays staged."""
        (self.source / "app.cs").write_text("current source\n", encoding="utf-8")
        (self.source / "new.cs").write_text("new implementation\n", encoding="utf-8")
        (self.source / "removed.cs").unlink()
        self.git(self.source, "add", "--", "app.cs")
        old_head = self.git(self.source, "rev-parse", "HEAD")
        old_index = (self.source / ".git/index").read_bytes()
        result = CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor)
        self.assertEqual(old_head, self.git(self.source, "rev-parse", "HEAD"))
        self.assertEqual(old_index, (self.source / ".git/index").read_bytes())
        self.assertEqual("current source\n", (self.destination / "app.cs").read_text())
        self.assertEqual("new implementation\n", (self.destination / "new.cs").read_text())
        self.assertFalse((self.destination / "removed.cs").exists())
        self.assertEqual(self.shared_commit, self.git(self.destination / "shared/Multitool.Shared", "rev-parse", "HEAD").strip())
        self.assertTrue(result["recursiveCheckoutClean"])
        self.assertEqual("", self.git(self.destination, "status", "--porcelain"))

    def test_release_readme_exclusion_preserves_working_text_and_committed_release(self) -> None:
        """A validation checkpoint never silently adopts excluded pending release documentation."""
        (self.source / "README.md").write_text("pending release wording\n", encoding="utf-8")
        result = CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, ("README.md",))
        self.assertEqual("published release\n", (self.destination / "README.md").read_text())
        self.assertEqual("pending release wording\n", (self.source / "README.md").read_text())
        self.assertIn("README.md", result["excludedWorkingFiles"])

    def test_dirty_dependency_is_rejected_before_checkpoint_creation(self) -> None:
        """A source pin cannot claim uncommitted shared implementation changes."""
        (self.source / "shared/Multitool.Shared/shared.cs").write_text("uncommitted implementation", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "uncommitted source"):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor)
        self.assertFalse(self.destination.exists())

    def test_existing_destination_is_never_overwritten(self) -> None:
        """Existing user files prevent a validation clone rather than becoming cleanup targets."""
        self.destination.mkdir()
        marker = self.destination / "keep.txt"
        marker.write_text("keep", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "must not already exist"):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor)
        self.assertEqual("keep", marker.read_text())


if __name__ == "__main__":
    unittest.main()
