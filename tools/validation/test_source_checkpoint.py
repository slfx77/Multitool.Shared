"""Verify recursive source checkpoints preserve the caller's working repository."""
from __future__ import annotations

import importlib.util
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch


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

    def advance_shared(self) -> str:
        """Advance the clean dependency checkout while leaving the consumer's indexed pin unchanged."""
        (self.donor / "shared.cs").write_text("new shared implementation\n", encoding="utf-8")
        self.git(self.donor, "add", "--", "shared.cs")
        self.git(self.donor, "commit", "-qm", "Advance shared fixture")
        commit = self.git(self.donor, "rev-parse", "HEAD").strip()
        module = self.source / "shared/Multitool.Shared"
        self.git(module, "fetch", "--quiet", "origin")
        self.git(module, "checkout", "--quiet", "--detach", commit)
        return commit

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

    def test_default_rejects_dependency_advance_without_changing_index(self) -> None:
        """An unrequested worktree pin advance cannot enter the otherwise strict checkpoint path."""
        self.advance_shared()
        original_index = (self.source / ".git/index").read_bytes()
        with self.assertRaisesRegex(ValueError, "recorded index gitlink"):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor)
        self.assertEqual(original_index, (self.source / ".git/index").read_bytes())
        self.assertFalse(self.destination.exists())

    def test_explicit_advance_and_durable_ref_preserve_original_source_index(self) -> None:
        """Only the private gitlink advances, and the exact validated commit receives the named ref."""
        advanced = self.advance_shared()
        (self.source / "app.cs").write_text("staged source\n", encoding="utf-8")
        self.git(self.source, "add", "--", "app.cs")
        (self.source / "app.cs").write_text("working source\n", encoding="utf-8")
        (self.source / "README.md").write_text("pending release\n", encoding="utf-8")
        old_head = self.git(self.source, "rev-parse", "HEAD")
        old_index = (self.source / ".git/index").read_bytes()
        ref = "refs/validation/foundation"
        result = CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, ("README.md",),
                                             shared_commit=advanced, checkpoint_ref=ref)
        self.assertEqual(old_head, self.git(self.source, "rev-parse", "HEAD"))
        self.assertEqual(old_index, (self.source / ".git/index").read_bytes())
        self.assertEqual(self.shared_commit, result["originalIndexedGitlinks"]["shared/Multitool.Shared"])
        self.assertEqual(advanced, result["validationGitlinks"]["shared/Multitool.Shared"])
        self.assertEqual(result["validationGitlinks"], result["gitlinks"])
        self.assertEqual(advanced, self.git(self.destination / "shared/Multitool.Shared", "rev-parse", "HEAD").strip())
        self.assertEqual("working source\n", (self.destination / "app.cs").read_text())
        self.assertEqual("published release\n", (self.destination / "README.md").read_text())
        self.assertEqual("pending release\n", (self.source / "README.md").read_text())
        self.assertEqual(ref, result["checkpointRef"])
        self.assertEqual(result["validationCommit"], self.git(self.source, "rev-parse", ref).strip())

    def test_explicit_pin_can_introduce_previously_unindexed_shared_checkout(self) -> None:
        """Initial adoption needs working metadata but never stages a gitlink in the original index."""
        self.git(self.source, "rm", "--cached", "--", "shared/Multitool.Shared")
        self.git(self.source, "config", "-f", ".gitmodules", "--remove-section", "submodule.Multitool.Shared")
        self.git(self.source, "add", "--", ".gitmodules")
        self.git(self.source, "commit", "-qm", "Remove committed shared registration")
        self.git(self.source, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.path", "shared/Multitool.Shared")
        self.git(self.source, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.url",
                 "https://github.com/slfx77/Multitool.Shared.git")
        old_head = self.git(self.source, "rev-parse", "HEAD")
        old_index = (self.source / ".git/index").read_bytes()
        with self.assertRaisesRegex(ValueError, "no pinned shared"):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor)
        result = CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor,
                                             shared_commit=self.shared_commit)
        self.assertEqual({}, result["originalIndexedGitlinks"])
        self.assertEqual(self.shared_commit, result["validationGitlinks"]["shared/Multitool.Shared"])
        self.assertEqual(old_head, self.git(self.source, "rev-parse", "HEAD"))
        self.assertEqual(old_index, (self.source / ".git/index").read_bytes())
        self.assertEqual(self.shared_commit, self.git(self.destination / "shared/Multitool.Shared", "rev-parse", "HEAD").strip())

    def test_override_rejects_abbreviated_symbolic_or_non_commit_identity(self) -> None:
        """The override cannot silently resolve an abbreviated ID, branch name or annotated tag."""
        self.git(self.donor, "tag", "-am", "Fixture tag", "fixture-tag")
        self.git(self.source / "shared/Multitool.Shared", "fetch", "--quiet", "--tags", "origin")
        tag = self.git(self.donor, "rev-parse", "fixture-tag").strip()
        for value in (self.shared_commit[:12], "HEAD", tag):
            with self.subTest(value=value), self.assertRaisesRegex(ValueError, "full canonical commit"):
                CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, shared_commit=value)
        self.assertFalse(self.destination.exists())

    def test_override_requires_the_exact_checked_out_dependency(self) -> None:
        """A valid available commit still fails when a different dependency revision is checked out."""
        self.advance_shared()
        with self.assertRaisesRegex(ValueError, "does not match"):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, shared_commit=self.shared_commit)
        self.assertFalse(self.destination.exists())

    def test_override_requires_commit_available_from_transfer_origin(self) -> None:
        """A commit made only inside the submodule is not falsely accepted as transferable from the donor."""
        module = self.source / "shared/Multitool.Shared"
        self.git(module, "config", "user.name", "Validation Fixture")
        self.git(module, "config", "user.email", "fixture@example.invalid")
        (module / "shared.cs").write_text("local-only change\n", encoding="utf-8")
        self.git(module, "add", "--", "shared.cs")
        self.git(module, "commit", "-qm", "Create unavailable donor commit")
        commit = self.git(module, "rev-parse", "HEAD").strip()
        with self.assertRaisesRegex(ValueError, "unavailable"):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, shared_commit=commit)
        self.assertFalse(self.destination.exists())

    def test_explicit_override_still_rejects_dirty_dependency(self) -> None:
        """An explicit pin does not make uncommitted dependency bytes part of that immutable commit."""
        (self.source / "shared/Multitool.Shared/shared.cs").write_text("dirty source\n", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "uncommitted source"):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, shared_commit=self.shared_commit)

    def test_override_requires_matching_working_gitmodules_path_and_url(self) -> None:
        """Wrong path registration, URL or duplicate path registration fails before cloning."""
        key = "submodule.Multitool.Shared."
        mutations = ((key + "path", "another/path"),
                     (key + "url", "https://example.invalid/wrong.git"),
                     ("submodule.duplicate.path", "shared/Multitool.Shared"))
        for name, value in mutations:
            with self.subTest(name=name):
                self.git(self.source, "checkout", "--", ".gitmodules")
                self.git(self.source, "config", "-f", ".gitmodules", name, value)
                with self.assertRaisesRegex(ValueError, "working .gitmodules"):
                    CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, shared_commit=self.shared_commit)
        self.assertFalse(self.destination.exists())

    def test_checkpoint_ref_must_be_new_and_in_validation_namespace(self) -> None:
        """Existing or unrelated refs cannot be overwritten by validation checkpoint creation."""
        ref = "refs/validation/existing"
        self.git(self.source, "update-ref", ref, "HEAD")
        before = self.git(self.source, "rev-parse", ref)
        for name, message in ((ref, "already exists"), ("refs/heads/new", "refs/validation/"),
                              ("refs/validation/bad..name", "valid full Git ref")):
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, message):
                CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, checkpoint_ref=name)
        self.assertEqual(before, self.git(self.source, "rev-parse", ref))
        self.assertFalse(self.destination.exists())

    def test_clone_failure_does_not_publish_checkpoint_ref(self) -> None:
        """A failed transfer leaves HEAD, index and source refs unchanged without destructive clone cleanup."""
        ref = "refs/validation/failed"
        original = CHECKPOINT.git
        old_head = self.git(self.source, "rev-parse", "HEAD")
        old_index = (self.source / ".git/index").read_bytes()
        old_refs = self.git(self.source, "for-each-ref")

        def fail_clone(root: Path, *arguments: str, **kwargs) -> bytes:
            """Fail precisely the clone operation after the isolated commit has been prepared."""
            if arguments[0] == "clone":
                raise subprocess.CalledProcessError(1, ["git", "clone"])
            return original(root, *arguments, **kwargs)

        with patch.object(CHECKPOINT, "git", fail_clone), self.assertRaises(subprocess.CalledProcessError):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, checkpoint_ref=ref)
        self.assertEqual(old_head, self.git(self.source, "rev-parse", "HEAD"))
        self.assertEqual(old_index, (self.source / ".git/index").read_bytes())
        self.assertEqual(old_refs, self.git(self.source, "for-each-ref"))

    def test_source_change_during_clone_prevents_durable_ref(self) -> None:
        """Late consumer edits cannot receive a receipt claiming the original captured source is still current."""
        original = CHECKPOINT.git
        old_refs = self.git(self.source, "for-each-ref")

        def change_source(root: Path, *arguments: str, **kwargs) -> bytes:
            """Change an authored source only after the validation checkout has been checked out."""
            result = original(root, *arguments, **kwargs)
            if root == self.destination and arguments[0] == "checkout":
                (self.source / "app.cs").write_text("concurrent edit\n", encoding="utf-8")
            return result

        with patch.object(CHECKPOINT, "git", change_source), self.assertRaisesRegex(RuntimeError, "Consumer source changed"):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, checkpoint_ref="refs/validation/late")
        self.assertEqual(old_refs, self.git(self.source, "for-each-ref"))

    def test_reference_created_during_clone_is_never_overwritten(self) -> None:
        """The final create-only update rejects a concurrent claim on the requested ref name."""
        original = CHECKPOINT.git
        ref = "refs/validation/raced"
        old_head = self.git(self.source, "rev-parse", "HEAD").strip()

        def claim_reference(root: Path, *arguments: str, **kwargs) -> bytes:
            """Claim the name immediately before the tool's atomic create-only reference update."""
            if root == self.source and arguments[0] == "update-ref":
                original(root, "update-ref", ref, old_head)
            return original(root, *arguments, **kwargs)

        with patch.object(CHECKPOINT, "git", claim_reference), self.assertRaises(subprocess.CalledProcessError):
            CHECKPOINT.clone_checkpoint(self.source, self.destination, self.donor, checkpoint_ref=ref)
        self.assertEqual(old_head, self.git(self.source, "rev-parse", ref).strip())


if __name__ == "__main__":
    unittest.main()
