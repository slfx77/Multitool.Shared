"""Exercise focused plans with tiny source/config fixtures; no SDK or build runs."""
from __future__ import annotations

import copy
from contextlib import redirect_stdout
import importlib.util
import io
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest import mock


_SPEC = importlib.util.spec_from_file_location(
    "focused_plan_inputs_under_test",
    Path(__file__).resolve().parents[1] / "scripts" / "focused_test_build.py")
if _SPEC is None or _SPEC.loader is None:
    raise ImportError("The focused-test-build planner is unavailable.")
planner = importlib.util.module_from_spec(_SPEC)
sys.modules[_SPEC.name] = planner
_SPEC.loader.exec_module(planner)


class FocusedPlanInputTests(unittest.TestCase):
    """Keep body edits independent of configuration and compiler membership."""

    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory(prefix="focused-plan-inputs-")
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name).resolve()
        self.packages = self.root / "packages"
        self.sdk = self.root / "sdk"
        patch = mock.patch.object(planner, "SDK_ROOT", self.sdk)
        patch.start()
        self.addCleanup(patch.stop)
        self.selected = self.root / planner.TEST_DIRECTORY / planner.PROFILE_SOURCE
        namespace, _, name = planner.PROFILE_CLASS.rpartition(".")
        self.write(self.selected, f"namespace {namespace}; class {name} {{ [Fact] void Case() {{ }} }}")
        self.write(self.root / planner.TEST_DIRECTORY / "GlobalUsings.cs", "global using Xunit;")
        self.write(self.root / planner.TEST_DIRECTORY / planner.GLOBAL_FIXTURE,
                   "[assembly: AssemblyFixture(typeof(TestPaths))]\nnamespace Tests; class TestPaths {}")
        includes = []
        for index in range(4):
            self.write(self.root / f"src/Linked{index}.cs", f"namespace Product; class Linked{index} {{}}")
            includes.append(f'<Compile Include="../../src/Linked{index}.cs" />')
        self.write(self.root / planner.PROJECT,
                   '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework>'
                   '<OutputType>Exe</OutputType><IsTestProject>true</IsTestProject>'
                   '<UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>'
                   '<TestingPlatformDotnetTestSupport>true</TestingPlatformDotnetTestSupport>'
                   '</PropertyGroup><ItemGroup>' + ''.join(includes) + '</ItemGroup></Project>')
        for relative in (
            "Directory.Build.props", "Directory.Packages.props",
            "shared/Multitool.Shared/build/Multitool.Analyzers.props",
            "shared/Multitool.Shared/build/Multitool.Analyzers.Versions.props",
            "shared/Multitool.Shared/build/Multitool.Dependencies.props",
            "shared/Multitool.Shared/tools/scripts/Multitool.Build.psm1",
            planner.TEST_DIRECTORY + "/packages.lock.json",
            planner.TEST_DIRECTORY + "/obj/NeversoftMultitool.Tests.csproj.nuget.g.props",
            planner.TEST_DIRECTORY + "/obj/NeversoftMultitool.Tests.csproj.nuget.g.targets",
        ):
            self.write(self.root / relative, "fixture")
        for relative in (
            "xunit.v3.core.mtp-v2/4.0.0/_content/DefaultRunnerReporters.cs",
            "xunit.v3.core.mtp-v2/4.0.0/_content/DefaultResultWriters.cs",
            "xunit.v3.core.mtp-v2/4.0.0/buildTransitive/xunit.v3.core.mtp-v2.props",
            "xunit.v3.core.mtp-v2/4.0.0/buildTransitive/xunit.v3.core.mtp-v2.targets",
            "microsoft.testing.platform.msbuild/2.3.3/buildMultiTargeting/Microsoft.Testing.Platform.MSBuild.targets",
        ):
            self.write(self.packages / relative, "fixture")
        for relative in (
            "Sdks/Microsoft.NET.Sdk/Sdk/Sdk.targets",
            "Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.DefaultOutputPaths.targets",
            "Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.Sdk.BeforeCommon.targets",
            "Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.GenerateAssemblyInfo.targets",
            "Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.GenerateGlobalUsings.targets",
            "Microsoft.Common.CurrentVersion.targets",
        ):
            self.write(self.sdk / relative, "fixture")
        self.write(self.root / planner.TEST_DIRECTORY / "obj/project.assets.json", json.dumps({
            "libraries": {name: {} for name in ("xunit.v3.core.mtp-v2/4.0.0",
                "microsoft.testing.platform/2.3.3", "microsoft.testing.platform.msbuild/2.3.3")},
            "packageFolders": {str(self.packages): {}}}))

    @staticmethod
    def write(path: Path, content: str) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding="utf-8")

    def plan(self) -> dict:
        return planner.prepare_plan(self.root, [planner.PROFILE_SOURCE], [planner.PROFILE_CLASS], [])

    def verify(self, previous: dict) -> None:
        planner.verify_plan(previous, self.plan(), planner.render_import(previous))

    def test_authored_bodies_are_not_hashed_and_edits_reuse_plan(self) -> None:
        original_sha = planner.sha
        hashed = []
        def record(path: Path) -> str:
            hashed.append(str(path.resolve()))
            return original_sha(path)
        with mock.patch.object(planner, "sha", side_effect=record):
            previous = self.plan()
            self.write(self.selected, self.selected.read_text().replace(
                "void Case() { }", "void Case() { var changed = 1; }"))
            for path in previous["initialAbsoluteSources"]:
                with Path(path).open("a", encoding="utf-8") as stream:
                    stream.write("\n// Ordinary implementation edit.\n")
            self.verify(previous)
        self.assertTrue(set(previous["initialAbsoluteSources"]).isdisjoint(hashed))
        self.assertTrue(set(previous["xunitSupportSources"]).issubset(hashed))

    def test_legacy_authored_hashes_are_ignored_without_rewriting_plan(self) -> None:
        previous = self.plan()
        previous["inputSha256"].update({path: "old-body-hash" for path in previous["initialAbsoluteSources"]})
        retained = copy.deepcopy(previous)
        evidence = self.root / "plan"
        self.write(evidence / "focused-plan.json", json.dumps(previous))
        self.write(evidence / "focused-import.targets", planner.render_import(previous))
        self.write(self.selected, self.selected.read_text() + "\n// changed after old plan")
        with mock.patch.object(planner, "EVIDENCE", evidence), \
                mock.patch.object(sys, "argv", ["focused_test_build.py", "verify"]), redirect_stdout(io.StringIO()):
            planner.main()
        self.assertEqual(json.dumps(retained), (evidence / "focused-plan.json").read_text())
        self.assertEqual(planner.render_import(retained), (evidence / "focused-import.targets").read_text())
        self.assertEqual(retained, previous)

    def test_coordinator_body_is_not_hashed_and_edits_reuse_plan(self) -> None:
        coordinator = self.root / planner.COORDINATOR
        original_sha = planner.sha
        with mock.patch.object(planner, "sha", wraps=original_sha) as digest:
            previous = self.plan()
            self.write(coordinator, "changed coordinator implementation")
            self.verify(previous)
        self.assertNotIn(str(coordinator.resolve()), previous["inputSha256"])
        self.assertNotIn(coordinator, [call.args[0] for call in digest.call_args_list])

    def test_legacy_coordinator_hash_is_ignored_without_rewriting_plan(self) -> None:
        previous = self.plan()
        coordinator = self.root / planner.COORDINATOR
        previous["inputSha256"][str(coordinator.resolve())] = "old-coordinator-hash"
        retained = copy.deepcopy(previous)
        self.write(coordinator, "changed coordinator implementation")
        self.verify(previous)
        self.assertEqual(retained, previous)

    def test_missing_or_directory_coordinator_is_rejected_for_old_and_new_plans(self) -> None:
        previous = self.plan()
        coordinator = self.root / planner.COORDINATOR
        coordinator.unlink()
        for legacy in (False, True):
            plan = copy.deepcopy(previous)
            if legacy:
                plan["inputSha256"][str(coordinator.resolve())] = "old-coordinator-hash"
            for directory in (False, True):
                with self.subTest(legacy=legacy, directory=directory):
                    if directory:
                        coordinator.mkdir()
                    try:
                        with self.assertRaisesRegex(ValueError, "build coordinator is unavailable"):
                            self.verify(plan)
                    finally:
                        if directory:
                            coordinator.rmdir()

    def test_legacy_coordinator_exemption_rejects_other_paths(self) -> None:
        current = self.plan()
        for path in (self.root / "other-checkout" / planner.COORDINATOR,
                     self.root / "tools/scripts/Multitool.Build.psm1"):
            previous = copy.deepcopy(current)
            previous["inputSha256"][str(path.resolve())] = "unknown-coordinator-hash"
            with self.subTest(path=path), self.assertRaisesRegex(
                    ValueError, "membership/project/assets/import changed"):
                planner.verify_plan(previous, current, planner.render_import(current))

    def test_every_retained_input_change_still_rejects_plan(self) -> None:
        previous = self.plan()
        for name in previous["inputSha256"]:
            path = Path(name)
            original = path.read_bytes()
            with self.subTest(path=name):
                try:
                    path.write_bytes(original + b"\n ")
                    with self.assertRaisesRegex(ValueError, "membership/project/assets/import changed"):
                        self.verify(previous)
                finally:
                    path.write_bytes(original)

    def test_removed_selected_member_is_rejected_even_for_legacy_plan(self) -> None:
        previous = self.plan()
        previous["inputSha256"].update({str(self.selected): "old-body-hash"})
        self.selected.unlink()
        with self.assertRaisesRegex(ValueError, "not an existing default test-project item"):
            self.verify(previous)

    def test_source_semantics_are_still_validated(self) -> None:
        previous = self.plan()
        self.write(self.selected, self.selected.read_text().replace("[Fact]", ""))
        with self.assertRaisesRegex(ValueError, "no supported explicit test marker"):
            self.verify(previous)

    def test_legacy_exemption_cannot_hide_changed_membership(self) -> None:
        current = self.plan()
        previous = copy.deepcopy(current)
        previous["initialAbsoluteSources"][0] = str(self.root / "src/Former.cs")
        previous["inputSha256"][previous["initialAbsoluteSources"][0]] = "old-body-hash"
        with self.assertRaisesRegex(ValueError, "membership/project/assets/import changed"):
            planner.verify_plan(previous, current, planner.render_import(current))

    def test_missing_config_hash_unknown_hash_and_changed_import_are_rejected(self) -> None:
        current = self.plan()
        for kind in ("missing", "extra", "import"):
            previous = copy.deepcopy(current)
            compiler_import = planner.render_import(current)
            if kind == "missing":
                previous["inputSha256"].pop(next(iter(previous["inputSha256"])))
            elif kind == "extra":
                previous["inputSha256"][str(self.root / "foreign.cs")] = "unknown"
            else:
                compiler_import += "<!-- changed -->"
            with self.subTest(kind=kind), self.assertRaises(ValueError):
                planner.verify_plan(previous, current, compiler_import)


if __name__ == "__main__":
    unittest.main()
