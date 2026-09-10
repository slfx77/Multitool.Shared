"""Exercise consumer identity checks against disposable real Git repositories."""
from __future__ import annotations

import importlib.util
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

SPEC = importlib.util.spec_from_file_location("shared_consumer", Path(__file__).with_name("check-shared-consumer.py"))
CHECKER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CHECKER)


class SharedConsumerTests(unittest.TestCase):
    """Reject source/package identity regressions without touching application checkouts."""

    def setUp(self) -> None:
        """Create a minimal committed shared repository and a consumer with a real gitlink."""
        artifact_root = Path(__file__).resolve().parents[2] / "TestOutput/shared-consumer-tests"
        artifact_root.mkdir(parents=True, exist_ok=True)
        temporary = tempfile.TemporaryDirectory(dir=artifact_root)
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        donor = self.root / "donor"
        donor.mkdir()
        self.run_git(donor, "init", "-q")
        relative = "src/Slfx77.Multitool.Core/Slfx77.Multitool.Core.csproj"
        source = donor / relative
        source.parent.mkdir(parents=True)
        source.write_text('<Project Sdk="Microsoft.NET.Sdk" />', encoding="utf-8")
        self.run_git(donor, "add", "--", relative)
        self.run_git(donor, "-c", "user.name=Validation Fixture", "-c", "user.email=fixture@example.invalid",
                     "commit", "-qm", "Create test source")
        self.consumer = self.root / "consumer"
        self.consumer.mkdir()
        self.run_git(self.consumer, "init", "-q")
        self.run_git(self.consumer, "-c", "protocol.file.allow=always", "submodule", "add", "--quiet",
                     "--name", "Multitool.Shared", str(donor), CHECKER.SUBMODULE)
        self.run_git(self.consumer, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.url",
                     "https://github.com/slfx77/Multitool.Shared.git")
        self.project = self.consumer / "src/Example/Example.csproj"
        self.project.parent.mkdir(parents=True)
        self.reference = "../../shared/Multitool.Shared/" + relative
        self.project.write_text(f'<Project><ItemGroup><ProjectReference Include="{self.reference}" />'
                                '</ItemGroup></Project>', encoding="utf-8")
        self.lock = self.project.with_name("packages.lock.json")
        self.lock.write_text(json.dumps({"version": 1, "dependencies": {
            "net10.0": {"Slfx77.Multitool.Core": {"type": "Project"}}}}), encoding="utf-8")
        self.assets = self.project.parent / "obj/project.assets.json"
        self.assets.parent.mkdir()
        self.assets.write_text(json.dumps({"libraries": {"Slfx77.Multitool.Core/1.0.0": {
            "type": "project", "path": self.reference}}}), encoding="utf-8")

    @staticmethod
    def run_git(root: Path, *arguments: str) -> None:
        """Run an explicit fixture Git operation and retain command failures for the test runner."""
        subprocess.run(["git", "-C", str(root), *arguments], check=True,
                       stdout=subprocess.PIPE, stderr=subprocess.PIPE)

    def test_clean_source_reference_is_accepted(self) -> None:
        """A pinned clean submodule and project-only restore graph satisfy the boundary."""
        result = CHECKER.check(self.consumer, require_assets=True)
        self.assertEqual(1, len(result["projects"]))
        self.assertTrue(result["sourceClean"])

    def test_dirty_shared_source_is_rejected(self) -> None:
        """Uncommitted shared changes cannot masquerade as the pinned source revision."""
        source = self.consumer / CHECKER.SUBMODULE / "src/Slfx77.Multitool.Core/Slfx77.Multitool.Core.csproj"
        source.write_text('<Project />', encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "uncommitted"):
            CHECKER.check(self.consumer)

    def test_unexpected_commit_is_rejected(self) -> None:
        """A clean checkout still fails when a coordinated rollout requires another commit."""
        with self.assertRaisesRegex(ValueError, "gitlink commit"):
            CHECKER.check(self.consumer, expected_commit="0" * 40)

    def test_sibling_project_reference_is_rejected(self) -> None:
        """An existing sibling source file cannot substitute for the submodule dependency."""
        outside = self.root / "Slfx77.Multitool.Core.csproj"
        outside.write_text('<Project />', encoding="utf-8")
        self.project.write_text('<Project><ItemGroup><ProjectReference '
                                'Include="../../../Slfx77.Multitool.Core.csproj" /></ItemGroup></Project>',
                                encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "leaves the pinned submodule"):
            CHECKER.check(self.consumer)

    def test_package_restore_is_rejected(self) -> None:
        """Project-looking source cannot conceal a stale package-only restore graph."""
        self.assets.write_text(json.dumps({"libraries": {
            "Slfx77.Multitool.Core/1.0.0": {"type": "package"}}}), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "library is a package"):
            CHECKER.check(self.consumer, require_assets=True)

    def test_stale_package_lock_is_rejected(self) -> None:
        """Unregenerated consumer locks cannot retain the old shared package dependency."""
        self.lock.write_text(json.dumps({"version": 1, "dependencies": {"net10.0": {
            "Slfx77.Multitool.Core": {"type": "Direct", "resolved": "1.0.0"}}}}), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "package dependency remains"):
            CHECKER.check(self.consumer)


if __name__ == "__main__":
    unittest.main()
