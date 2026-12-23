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
        build = donor / "build"
        build.mkdir()
        (build / "Multitool.Dependencies.props").write_text(
            '<Project><ItemGroup><PackageVersion Include="Example.Runtime" Version="[1.2.3]" />'
            '</ItemGroup></Project>', encoding="utf-8")
        (build / "Multitool.Analyzers.Versions.props").write_text(
            '<Project><ItemGroup><PackageVersion Include="Example.Analyzer" Version="4.0.0" />'
            '</ItemGroup></Project>', encoding="utf-8")
        self.run_git(donor, "add", "--", relative, "build")
        self.run_git(donor, "-c", "user.name=Validation Fixture", "-c", "user.email=fixture@example.invalid",
                     "commit", "-qm", "Create test source")
        self.consumer = self.root / "consumer"
        self.consumer.mkdir()
        self.run_git(self.consumer, "init", "-q")
        self.run_git(self.consumer, "-c", "protocol.file.allow=always", "submodule", "add", "--quiet",
                     "--name", "Multitool.Shared", str(donor), CHECKER.SUBMODULE)
        self.run_git(self.consumer, "config", "-f", ".gitmodules", "submodule.Multitool.Shared.url",
                     "https://github.com/slfx77/Multitool.Shared.git")
        self.catalog = self.consumer / "Directory.Packages.props"
        self.catalog.write_text(
            f'<Project><Import Project="{CHECKER.SUBMODULE}/build/Multitool.Dependencies.props"/>'
            f'<Import Project="{CHECKER.SUBMODULE}/build/Multitool.Analyzers.Versions.props"/></Project>',
            encoding="utf-8")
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

    def test_common_package_needs_both_catalogs(self) -> None:
        self.catalog.write_text("<Project/>", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "must import"):
            CHECKER.check(self.consumer)

    def test_app_cannot_redeclare_even_the_same_package_version(self) -> None:
        self.catalog.write_text(self.catalog.read_text().replace(
            "</Project>", '<ItemGroup><PackageVersion Update="example.runtime" Version="1.2.3"/>'
            '</ItemGroup></Project>'), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "Application pins.*Directory.Packages.props"):
            CHECKER.check(self.consumer)

    def test_inline_overrides_and_imported_overrides_are_rejected(self) -> None:
        for declaration in ('<PackageReference Include="Example.Runtime" Version="1.2.3"/>',
                            '<PackageReference Update="Example.Analyzer"><VersionOverride>4.0.0'
                            '</VersionOverride></PackageReference>'):
            with self.subTest(declaration=declaration):
                self.project.with_suffix(".targets").write_text(
                    f"<Project><ItemGroup>{declaration}</ItemGroup></Project>", encoding="utf-8")
                with self.assertRaisesRegex(ValueError, "Application pins.*Example.targets"):
                    CHECKER.check(self.consumer)

    def test_common_transitive_package_must_match_in_every_target(self) -> None:
        targets = {"net10.0": {"Example.Runtime": {"type": "Transitive", "resolved": "1.2.3"},
                               "Other": {"type": "Direct", "resolved": "3.4.5"},
                               "Example.Analyzer": {"type": "Project"}}}
        self.lock.write_text(json.dumps({"dependencies": targets}), encoding="utf-8")
        self.assertEqual("1.2.3", CHECKER.check(self.consumer)["commonPackageVersions"]["example.runtime"])
        targets["net10.0/win-x64"] = {"example.runtime": {"type": "Transitive", "resolved": "1.0.0"}}
        self.lock.write_text(json.dumps({"dependencies": targets}), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "drift.*win-x64.*expected 1.2.3"):
            CHECKER.check(self.consumer)

    def test_framework_specific_lock_is_checked(self) -> None:
        self.lock.with_name("packages.net10.0.lock.json").write_text(json.dumps({"dependencies": {
            "net10.0": {"Example.Runtime": {"type": "Direct", "resolved": "1.1.0"}}}}), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "drift.*packages.net10.0.lock"):
            CHECKER.check(self.consumer)

    def test_archived_restore_must_use_its_own_projects_and_packages(self) -> None:
        archive = self.root / "extracted"
        with self.assertRaisesRegex(ValueError, "Restored graph is missing"):
            CHECKER.check(self.consumer, restore_root=archive)
        restored = archive / self.assets.relative_to(self.consumer)
        restored.parent.mkdir(parents=True)
        restored.write_bytes(self.assets.read_bytes())
        with self.assertRaisesRegex(ValueError, "outside the submodule"):
            CHECKER.check(self.consumer, restore_root=archive)
        dependency = (restored.parent.parent / self.reference).resolve()
        dependency.parent.mkdir(parents=True)
        dependency.write_text("<Project/>", encoding="utf-8")
        CHECKER.check(self.consumer, restore_root=archive)
        graph = json.loads(restored.read_bytes())
        graph["libraries"]["Example.Runtime/1.1.0"] = {"type": "package"}
        restored.write_text(json.dumps(graph), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "Shared package drift"):
            CHECKER.check(self.consumer, restore_root=archive)

    def test_stale_restored_version_is_rejected_even_with_clean_lock(self) -> None:
        graph = json.loads(self.assets.read_bytes())
        graph["libraries"]["Example.Analyzer/3.0.0"] = {"type": "package"}
        self.assets.write_text(json.dumps(graph), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "drift.*project.assets.json.*expected 4.0.0"):
            CHECKER.check(self.consumer, require_assets=True)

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
