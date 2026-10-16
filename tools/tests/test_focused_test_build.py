"""Synthetic contracts for the focused-test-build planner.

No filesystem fixture, SDK evaluation or compiler is used by these cases.
Renderer checks concern emitted structure only; they do not qualify MSBuild
evaluation, target ordering, compiler inputs, output isolation or test execution.
Execution status belongs to the source-hashed result receipt. Importing the stable
planner below occurs only when this test file is run.
"""
from __future__ import annotations

import importlib.util
import ntpath
from pathlib import Path
import sys
import unittest
import xml.etree.ElementTree as ET


_SPEC = importlib.util.spec_from_file_location(
    "focused_test_build_under_test",
    Path(__file__).resolve().parents[1] / "scripts" / "focused_test_build.py",
)
if _SPEC is None or _SPEC.loader is None:
    raise ImportError("The stable focused-test-build planner is unavailable.")
focused_compile = importlib.util.module_from_spec(_SPEC)
sys.modules[_SPEC.name] = focused_compile
_SPEC.loader.exec_module(focused_compile)


SELECTED = "Core/SampleTests.cs"
SELECTED_CLASS = "Tests.Sample"
GLOBAL_USINGS = "global using Xunit;\n"
TEST_PATHS = (
    "[assembly: AssemblyFixture(typeof(TestPaths))]\n"
    "namespace Example.Helpers; public class TestPaths {}\n"
)
SELECTED_BODY = """namespace Tests;
public sealed class Sample
{
    [Fact]
    public void Selected() { /* selected-body-marker */ }
}
"""
UNRELATED_BODY = """namespace Tests;
public sealed class Unrelated
{
    [Fact]
    public void NeverSelected() { throw new Exception("unrelated-body-marker"); }
}
"""


def inventory() -> dict[str, str]:
    """All source bodies and paths in this inventory are synthetic."""
    return {
        "GlobalUsings.cs": GLOBAL_USINGS,
        "Helpers/TestPaths.cs": TEST_PATHS,
        SELECTED: SELECTED_BODY,
        "Core/UnrelatedTests.cs": UNRELATED_BODY,
    }


def synthetic_plan() -> dict:
    """Seven original items: one selected test, two globals and four linked items."""
    root = "C:/synthetic/NeversoftMultitool"
    test_root = root + "/tests/NeversoftMultitool.Tests"
    return {
        "root": root,
        "project": "tests/NeversoftMultitool.Tests/NeversoftMultitool.Tests.csproj",
        "workspace": root + "/TestOutput/focused-test-compilation",
        "initialAbsoluteSources": [
            test_root + "/Core/SampleTests.cs",
            test_root + "/GlobalUsings.cs",
            test_root + "/Helpers/TestPaths.cs",
            root + "/tools/common/CorpusBuildAliases.cs",
            root + "/src/NeversoftMultitool/App/Tabs/MeshExportWorkflow.cs",
            root + "/src/NeversoftMultitool/App/Tabs/ArchiveExtractionProgress.cs",
            root + "/src/NeversoftMultitool/App/Tabs/Models/ExtractionStatus.cs",
        ],
        "xunitSupportSources": [
            "C:/synthetic/packages/xunit.v3.core.mtp-v2/4.0.0/_content/DefaultRunnerReporters.cs",
            "C:/synthetic/packages/xunit.v3.core.mtp-v2/4.0.0/_content/DefaultResultWriters.cs",
        ],
        "allowedPackageAnalyzerPaths": [],
        "classes": [SELECTED_CLASS],
        "assemblyName": "NeversoftMultitool.Tests",
        "configuration": "Release",
        "analyzerProfile": "Full",
        "framework": "net10.0",
    }


def windows_path(value: str) -> str:
    """Normalize Windows spelling without consulting or resolving a filesystem."""
    return ntpath.normcase(ntpath.normpath(value))


GENERATED_SOURCE_PROPERTIES = (
    "GeneratedAssemblyInfoFile",
    "GeneratedGlobalUsingsFile",
    "TargetFrameworkMonikerAssemblyAttributesPath",
    "_XunitEntryPointPath",
    "_SelfRegisteredExtensionsSourcePath",
)


def canonical_required_paths(plan: dict) -> dict[str, str]:
    """Independent agreed path contract, using only synthetic string operations."""
    root = ntpath.normpath(plan["root"])
    workspace = ntpath.normpath(plan["workspace"])
    output = ntpath.join(workspace, "bin", "Release", "net10.0")
    intermediate = ntpath.join(workspace, "obj", "Release", "net10.0")
    original_obj = ntpath.join(root, "tests", "NeversoftMultitool.Tests", "obj")
    return {
        "OutputPath": output,
        "OutDir": output,
        "TargetDir": output,
        "IntermediateOutputPath": intermediate,
        "MSBuildProjectExtensionsPath": original_obj,
        "TargetPath": ntpath.join(output, "NeversoftMultitool.Tests.dll"),
        "DocumentationFile": ntpath.join(intermediate, "NeversoftMultitool.Tests.xml"),
        "ProjectAssetsFile": ntpath.join(original_obj, "project.assets.json"),
        "ProjectAssetsCacheFile": ntpath.join(intermediate, "NeversoftMultitool.Tests.assets.cache"),
        "GeneratedAssemblyInfoFile": ntpath.join(intermediate, "NeversoftMultitool.Tests.AssemblyInfo.cs"),
        "GeneratedGlobalUsingsFile": ntpath.join(intermediate, "NeversoftMultitool.Tests.GlobalUsings.g.cs"),
        "TargetFrameworkMonikerAssemblyAttributesPath": ntpath.join(
            intermediate, ".NETCoreApp,Version=v10.0.AssemblyAttributes.cs"
        ),
        "_XunitEntryPointPath": ntpath.join(intermediate, "XunitAutoGeneratedEntryPoint.cs"),
        "_SelfRegisteredExtensionsSourcePath": ntpath.join(intermediate, "SelfRegisteredExtensions.cs"),
    }


def effective_fixture(plan: dict) -> dict[str, str]:
    """Permit extra derived keys while supplying required values independently."""
    actual = dict(focused_compile.expected_effective_paths(plan))
    actual.update(canonical_required_paths(plan))
    return actual


def required_core_inventory(plan: dict) -> list[str]:
    paths = canonical_required_paths(plan)
    return (
        list(plan["initialAbsoluteSources"])
        + list(plan["xunitSupportSources"])
        + [paths[property_name] for property_name in GENERATED_SOURCE_PROPERTIES]
    )


class QualifiedProfileTests(unittest.TestCase):
    """Keep profile admission explicit while exercising compiler guards separately."""

    def test_existing_script_profile_requires_no_helpers(self) -> None:
        focused_compile.validate_profile([focused_compile.PROFILE_SOURCE], [focused_compile.PROFILE_CLASS], [])
        with self.assertRaises(ValueError):
            focused_compile.validate_profile([focused_compile.PROFILE_SOURCE], [focused_compile.PROFILE_CLASS], ["Core/Extra.cs"])

    def test_mobile_profile_accepts_only_its_explicit_helpers_in_any_order(self) -> None:
        focused_compile.validate_profile([focused_compile.MOBILE_PROFILE_SOURCE],
                                        [focused_compile.MOBILE_PROFILE_CLASS],
                                        list(reversed(focused_compile.MOBILE_PROFILE_HELPERS)))

    def test_mobile_profile_rejects_each_missing_helper(self) -> None:
        for missing in focused_compile.MOBILE_PROFILE_HELPERS:
            with self.subTest(missing=missing), self.assertRaises(ValueError):
                focused_compile.validate_profile([focused_compile.MOBILE_PROFILE_SOURCE],
                                                [focused_compile.MOBILE_PROFILE_CLASS],
                                                [p for p in focused_compile.MOBILE_PROFILE_HELPERS if p != missing])

    def test_mobile_profile_rejects_extra_helpers(self) -> None:
        with self.assertRaises(ValueError):
            focused_compile.validate_profile([focused_compile.MOBILE_PROFILE_SOURCE],
                                            [focused_compile.MOBILE_PROFILE_CLASS],
                                            list(focused_compile.MOBILE_PROFILE_HELPERS) + ["Core/Extra.cs"])

    def test_pak_deflate_profile_accepts_only_its_ordered_test_pairs(self) -> None:
        focused_compile.validate_profile(list(focused_compile.PAK_DEFLATE_PROFILE_SOURCES),
                                        list(focused_compile.PAK_DEFLATE_PROFILE_CLASSES),
                                        list(reversed(focused_compile.PAK_DEFLATE_PROFILE_HELPERS)))

    def test_pak_deflate_profile_rejects_missing_extra_and_duplicate_helpers(self) -> None:
        required = list(focused_compile.PAK_DEFLATE_PROFILE_HELPERS)
        invalid = ([p for p in required if p != omitted] for omitted in required)
        for helpers in [*invalid, required + ["Core/Extra.cs"], required + [required[0]]]:
            with self.subTest(helpers=helpers), self.assertRaises(ValueError):
                focused_compile.validate_profile(list(focused_compile.PAK_DEFLATE_PROFILE_SOURCES),
                                                list(focused_compile.PAK_DEFLATE_PROFILE_CLASSES), helpers)

    def test_pak_deflate_profile_rejects_partial_reordered_and_crossed_pairs(self) -> None:
        sources = list(focused_compile.PAK_DEFLATE_PROFILE_SOURCES)
        classes = list(focused_compile.PAK_DEFLATE_PROFILE_CLASSES)
        helpers = list(focused_compile.PAK_DEFLATE_PROFILE_HELPERS)
        invalid = ((sources[:-1], classes[:-1]),
                   (list(reversed(sources)), list(reversed(classes))),
                   (sources, list(reversed(classes))),
                   (sources + [focused_compile.PROFILE_SOURCE], classes + [focused_compile.PROFILE_CLASS]))
        for selected, names in invalid:
            with self.subTest(sources=selected, classes=names), self.assertRaises(ValueError):
                focused_compile.validate_profile(selected, names, helpers)

    def test_physical_pak_profile_accepts_only_its_ordered_test_pairs(self) -> None:
        """Keep the six inspected test pairs fixed while allowing helper order to vary."""
        focused_compile.validate_profile(list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_SOURCES),
                                        list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_CLASSES),
                                        list(reversed(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_HELPERS)))

    def test_physical_pak_profile_rejects_missing_extra_and_duplicate_helpers(self) -> None:
        """Reject helper omissions, additions and duplicates before project evaluation."""
        required = list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_HELPERS)
        invalid = ([p for p in required if p != omitted] for omitted in required)
        for helpers in [*invalid, required + ["Core/Extra.cs"], required + [required[0]]]:
            with self.subTest(helpers=helpers), self.assertRaises(ValueError):
                focused_compile.validate_profile(list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_SOURCES),
                                                list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_CLASSES), helpers)

    def test_physical_pak_profile_rejects_partial_reordered_and_crossed_pairs(self) -> None:
        """Reject each omitted test pair and unreviewed reordering or class pairing."""
        sources = list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_SOURCES)
        classes = list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_CLASSES)
        helpers = list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_HELPERS)
        invalid = [(sources[:index] + sources[index + 1:], classes[:index] + classes[index + 1:])
                   for index in range(len(sources))]
        invalid.extend(((list(reversed(sources)), list(reversed(classes))),
                        (sources, list(reversed(classes))),
                        (sources + [focused_compile.PROFILE_SOURCE], classes + [focused_compile.PROFILE_CLASS])))
        for selected, names in invalid:
            with self.subTest(sources=selected, classes=names), self.assertRaises(ValueError):
                focused_compile.validate_profile(selected, names, helpers)

    def test_adx_profile_accepts_only_its_ordered_pairs_and_complete_helpers(self) -> None:
        """Keep the ADX cohort explicit without inferring a source dependency closure."""
        focused_compile.validate_profile(list(focused_compile.ADX_PROFILE_SOURCES),
                                        list(focused_compile.ADX_PROFILE_CLASSES),
                                        list(reversed(focused_compile.ADX_PROFILE_HELPERS)))

    def test_adx_profile_rejects_missing_extra_duplicate_and_crossed_members(self) -> None:
        """Reject partial cohorts and helper substitutions before any build can start."""
        sources = list(focused_compile.ADX_PROFILE_SOURCES)
        classes = list(focused_compile.ADX_PROFILE_CLASSES)
        helpers = list(focused_compile.ADX_PROFILE_HELPERS)
        invalid_pairs = [(sources[:index] + sources[index + 1:], classes[:index] + classes[index + 1:])
                         for index in range(len(sources))]
        invalid_pairs.extend(((list(reversed(sources)), list(reversed(classes))),
                              (sources, list(reversed(classes)))))
        for selected, names in invalid_pairs:
            with self.subTest(sources=selected, classes=names), self.assertRaises(ValueError):
                focused_compile.validate_profile(selected, names, helpers)
        invalid_helpers = [helpers[:index] + helpers[index + 1:] for index in range(len(helpers))]
        invalid_helpers.extend((helpers + ["Core/Extra.cs"], helpers + [helpers[0]],
                                [*helpers[:-1], focused_compile.MOBILE_PROFILE_HELPERS[0]]))
        for selected_helpers in invalid_helpers:
            with self.subTest(helpers=selected_helpers), self.assertRaises(ValueError):
                focused_compile.validate_profile(sources, classes, selected_helpers)

    def test_mobile_profile_rejects_duplicate_helpers_before_membership(self) -> None:
        helpers = list(focused_compile.MOBILE_PROFILE_HELPERS)
        with self.assertRaises(ValueError):
            focused_compile.validate_profile([focused_compile.MOBILE_PROFILE_SOURCE],
                                            [focused_compile.MOBILE_PROFILE_CLASS], helpers + [helpers[0]])

    def test_each_profile_retains_its_exact_case_minimum_and_initial_count(self) -> None:
        profiles = (([focused_compile.PROFILE_SOURCE], [], 15, 7),
                    ([focused_compile.MOBILE_PROFILE_SOURCE], list(focused_compile.MOBILE_PROFILE_HELPERS), 25, 10),
                    (list(focused_compile.PAK_DEFLATE_PROFILE_SOURCES),
                     list(focused_compile.PAK_DEFLATE_PROFILE_HELPERS), 21, 12),
                    (list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_SOURCES),
                     list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_HELPERS), 46, 18),
                    (list(focused_compile.ADX_PROFILE_SOURCES),
                     list(focused_compile.ADX_PROFILE_HELPERS), 63, 13))
        for sources, helpers, cases, initial_count in profiles:
            with self.subTest(sources=sources):
                self.assertEqual(cases, focused_compile.PROFILE_EXPECTED_CASES[tuple(sources)])
                focused_compile.validate_initial_profile_count(sources, helpers, initial_count)
                for changed_count in (initial_count - 1, initial_count + 1):
                    with self.subTest(count=changed_count), self.assertRaises(ValueError):
                        focused_compile.validate_initial_profile_count(sources, helpers, changed_count)

    def test_pak_deflate_explicit_membership_retains_only_selected_and_fixed_support(self) -> None:
        bodies = inventory()
        sources = list(focused_compile.PAK_DEFLATE_PROFILE_SOURCES)
        classes = list(focused_compile.PAK_DEFLATE_PROFILE_CLASSES)
        helpers = list(focused_compile.PAK_DEFLATE_PROFILE_HELPERS)
        for relative, name in zip(sources, classes):
            namespace, _, short_name = name.rpartition(".")
            bodies[relative] = f"namespace {namespace}; class {short_name} {{ [Fact] void Selected() {{}} }}"
        for relative in helpers:
            bodies[relative] = f"namespace Synthetic.Support; class {Path(relative).stem} {{}}"
        result = focused_compile.validate_membership(bodies, sources, classes, helpers)
        self.assertEqual(sources, result["testSources"])
        self.assertEqual(classes, result["classes"])
        self.assertEqual(sorted(helpers + ["GlobalUsings.cs", "Helpers/TestPaths.cs"]), result["supportSources"])
        self.assertEqual(8, len(result["initialSources"]))
        self.assertNotIn(SELECTED, result["initialSources"])
        self.assertNotIn("Core/UnrelatedTests.cs", result["initialSources"])
        focused_compile.validate_initial_profile_count(sources, helpers, len(result["initialSources"]) + 4)

    def test_physical_pak_explicit_membership_retains_only_selected_and_fixed_support(self) -> None:
        """Retain the six selected sources, six helpers and known global support only."""
        bodies = inventory()
        sources = list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_SOURCES)
        classes = list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_CLASSES)
        helpers = list(focused_compile.PHYSICAL_PAK_DEFLATE_PROFILE_HELPERS)
        for relative, name in zip(sources, classes):
            namespace, _, short_name = name.rpartition(".")
            bodies[relative] = f"namespace {namespace}; class {short_name} {{ [Fact] void Selected() {{}} }}"
        for relative in helpers:
            bodies[relative] = f"namespace Synthetic.Support; class {Path(relative).stem} {{}}"
        result = focused_compile.validate_membership(bodies, sources, classes, helpers)
        self.assertEqual(sources, result["testSources"])
        self.assertEqual(classes, result["classes"])
        self.assertEqual(sorted(helpers + ["GlobalUsings.cs", "Helpers/TestPaths.cs"]), result["supportSources"])
        self.assertEqual(14, len(result["initialSources"]))
        self.assertNotIn(SELECTED, result["initialSources"])
        self.assertNotIn("Core/UnrelatedTests.cs", result["initialSources"])
        focused_compile.validate_initial_profile_count(sources, helpers, len(result["initialSources"]) + 4)

    def test_unreviewed_or_crossed_class_source_pairs_are_rejected(self) -> None:
        for source, class_name in ((focused_compile.PROFILE_SOURCE, focused_compile.MOBILE_PROFILE_CLASS),
                                   (focused_compile.MOBILE_PROFILE_SOURCE, focused_compile.PROFILE_CLASS),
                                   (SELECTED, SELECTED_CLASS)):
            with self.subTest(source=source, class_name=class_name), self.assertRaises(ValueError):
                focused_compile.validate_profile([source], [class_name], [])


class ExactMembershipTests(unittest.TestCase):
    def test_selected_source_retains_globals_without_unrelated_bodies(self) -> None:
        result = focused_compile.validate_membership(inventory(), [SELECTED], [SELECTED_CLASS], [])
        self.assertEqual([SELECTED], result["testSources"])
        self.assertEqual([SELECTED_CLASS], result["classes"])
        self.assertEqual(["GlobalUsings.cs", "Helpers/TestPaths.cs"], result["supportSources"])
        self.assertEqual(
            sorted([SELECTED, "GlobalUsings.cs", "Helpers/TestPaths.cs"]), result["initialSources"]
        )
        self.assertNotIn("Core/UnrelatedTests.cs", result["initialSources"])
        self.assertEqual("focused", result["scope"])
        self.assertIs(False, result["fullSuite"])

    def test_explicit_helper_retains_no_neighbor_tests(self) -> None:
        bodies = inventory()
        bodies["Helpers/Numbers.cs"] = "namespace Example.Helpers; class Numbers {}"
        result = focused_compile.validate_membership(
            bodies, [SELECTED], [SELECTED_CLASS], ["Helpers/Numbers.cs"]
        )
        self.assertIn("Helpers/Numbers.cs", result["supportSources"])
        self.assertNotIn("Core/UnrelatedTests.cs", result["initialSources"])

    def test_paths_reject_globs_expressions_and_escapes(self) -> None:
        self.assertEqual(SELECTED, focused_compile.exact_relative(SELECTED))
        for value in (
            "Core/Sam*pleTests.cs", "Core/SampleTests?.cs", "../SampleTests.cs",
            "/SampleTests.cs", "C:/SampleTests.cs", "Core\\SampleTests.cs",
            "./SampleTests.cs", "Core//SampleTests.cs", "Core/../SampleTests.cs",
            "Core/SampleTests.cs;Other.cs", "$(Source).cs", "%(Identity).cs",
            "Core/SampleTests.cs\n", "Core/SampleTests.txt", "",
        ):
            with self.subTest(value=value), self.assertRaises(ValueError):
                focused_compile.exact_relative(value)

    def test_class_globs_filters_expressions_and_wrong_classes_are_rejected(self) -> None:
        for name in (
            "Tests.Sam*ple", "Tests.*", "*Sample", "Tests.Sample|Tests.Other",
            "Tests.Sample & Tests.Other", "$(ClassName)", "Tests.Sample.Selected",
            "Tests.Sample::Selected", "Sample", "Other.Sample", "Tests.Different",
        ):
            with self.subTest(name=name), self.assertRaises(ValueError):
                focused_compile.validate_membership(inventory(), [SELECTED], [name], [])

    def test_missing_source_is_rejected(self) -> None:
        with self.assertRaises(ValueError):
            focused_compile.validate_membership(
                inventory(), ["Core/MissingTests.cs"], [SELECTED_CLASS], []
            )

    def test_ambiguous_pairing_and_duplicate_membership_are_rejected(self) -> None:
        for sources, classes, helpers in (
            ([], [], []), ([SELECTED], [], []),
            ([SELECTED, SELECTED], [SELECTED_CLASS, SELECTED_CLASS], []),
            ([SELECTED], [SELECTED_CLASS], [SELECTED]),
        ):
            with self.subTest(request=(sources, classes, helpers)), self.assertRaises(ValueError):
                focused_compile.validate_membership(inventory(), sources, classes, helpers)

    def test_partial_generator_theory_and_collection_dependencies_fail_closed(self) -> None:
        replacements = {
            "partial": ("class Sample", "partial class Sample"),
            "generator": ("[Fact]", '[GeneratedRegex("x")]\n    [Fact]'),
            "member data": ("[Fact]", "[Theory]\n    [MemberData(nameof(OtherCases))]"),
            "class data": ("[Fact]", "[Theory]\n    [ClassData(typeof(OtherCases))]"),
            "collection": (
                "public sealed class", '[Collection("External collection")]\npublic sealed class'
            ),
        }
        for dependency, (old, new) in replacements.items():
            bodies = inventory()
            bodies[SELECTED] = SELECTED_BODY.replace(old, new)
            with self.subTest(dependency=dependency), self.assertRaises(ValueError):
                focused_compile.validate_membership(bodies, [SELECTED], [SELECTED_CLASS], [])

    def test_unselected_module_initializer_is_rejected(self) -> None:
        bodies = inventory()
        bodies["Bootstrap.cs"] = (
            "namespace Tests; static class Bootstrap { "
            "[ModuleInitializer] internal static void Initialize() {} }"
        )
        with self.assertRaises(ValueError):
            focused_compile.validate_membership(bodies, [SELECTED], [SELECTED_CLASS], [])

    def test_custom_assembly_global_is_rejected_even_in_existing_fixture(self) -> None:
        for path in ("AssemblyPolicy.cs", "Helpers/TestPaths.cs"):
            bodies = inventory()
            bodies[path] = bodies.get(path, "") + '\n[assembly: CustomTestPolicy("changed")]\n'
            with self.subTest(path=path), self.assertRaises(ValueError):
                focused_compile.validate_membership(bodies, [SELECTED], [SELECTED_CLASS], [])

    def test_required_assembly_fixture_cannot_be_omitted(self) -> None:
        bodies = inventory()
        del bodies["Helpers/TestPaths.cs"]
        with self.assertRaises(ValueError):
            focused_compile.validate_membership(bodies, [SELECTED], [SELECTED_CLASS], [])

    def test_helper_cannot_hide_test_bodies(self) -> None:
        for marker in ("Fact", "Theory", "CorpusFact", "CorpusTheory"):
            bodies = inventory()
            bodies["Helpers/HiddenTests.cs"] = (
                "namespace Tests; class Hidden { [" + marker + "] public void HiddenCase() {} }"
            )
            with self.subTest(marker=marker), self.assertRaises(ValueError):
                focused_compile.validate_membership(
                    bodies, [SELECTED], [SELECTED_CLASS], ["Helpers/HiddenTests.cs"]
                )


class EffectivePathContractTests(unittest.TestCase):
    def setUp(self) -> None:
        self.plan = synthetic_plan()
        self.actual = effective_fixture(self.plan)

    def test_expected_layout_matches_independent_canonical_contract(self) -> None:
        actual = focused_compile.expected_effective_paths(self.plan)
        for property_name, expected in canonical_required_paths(self.plan).items():
            with self.subTest(property_name=property_name):
                self.assertIn(property_name, actual)
                self.assertTrue(ntpath.isabs(actual[property_name]))
                self.assertEqual(windows_path(expected), windows_path(actual[property_name]))

    def test_canonical_effective_layout_is_accepted(self) -> None:
        self.assertIsNone(focused_compile.validate_effective_paths(self.plan, self.actual))

    def test_outdir_cannot_return_to_the_ordinary_full_test_output(self) -> None:
        self.actual["OutDir"] = (
            self.plan["root"] + "/tests/NeversoftMultitool.Tests/bin/Release/net10.0"
        )
        with self.assertRaises(ValueError):
            focused_compile.validate_effective_paths(self.plan, self.actual)

    def test_empty_or_redirected_assembly_info_path_is_rejected(self) -> None:
        for replacement in (
            "",
            self.plan["root"] + "/tests/NeversoftMultitool.Tests/obj/Release/net10.0/NeversoftMultitool.Tests.AssemblyInfo.cs",
            "D:/outside/NeversoftMultitool.Tests.AssemblyInfo.cs",
        ):
            actual = dict(self.actual)
            actual["GeneratedAssemblyInfoFile"] = replacement
            with self.subTest(replacement=replacement), self.assertRaises(ValueError):
                focused_compile.validate_effective_paths(self.plan, actual)

    def test_missing_outdir_is_rejected(self) -> None:
        del self.actual["OutDir"]
        with self.assertRaises(ValueError):
            focused_compile.validate_effective_paths(self.plan, self.actual)

    def test_each_required_generated_property_must_be_present_and_nonempty(self) -> None:
        for property_name in GENERATED_SOURCE_PROPERTIES:
            for omitted in (False, True):
                actual = dict(self.actual)
                if omitted:
                    del actual[property_name]
                else:
                    actual[property_name] = ""
                with self.subTest(property_name=property_name, omitted=omitted), self.assertRaises(ValueError):
                    focused_compile.validate_effective_paths(self.plan, actual)


class CompileInventoryContractTests(unittest.TestCase):
    def setUp(self) -> None:
        self.plan = synthetic_plan()
        self.initial = list(self.plan["initialAbsoluteSources"])
        self.effective = effective_fixture(self.plan)
        self.core = required_core_inventory(self.plan)

    def test_fixture_has_seven_initial_and_fourteen_required_core_items(self) -> None:
        self.assertEqual(7, len(self.initial))
        self.assertEqual(14, len(self.core))
        self.assertEqual(14, len({windows_path(path) for path in self.core}))

    def test_exact_initial_membership_is_accepted(self) -> None:
        self.assertIsNone(focused_compile.validate_initial_compile(self.plan, self.initial))

    def test_missing_selected_initial_file_is_rejected_without_extras(self) -> None:
        actual = self.initial[1:]
        self.assertEqual(6, len(actual))
        self.assertNotIn(self.initial[0], actual)
        with self.assertRaises(ValueError):
            focused_compile.validate_initial_compile(self.plan, actual)

    def test_initial_extras_remain_rejected(self) -> None:
        actual = self.initial + [
            self.plan["root"] + "/tests/NeversoftMultitool.Tests/Core/UnrelatedTests.cs"
        ]
        with self.assertRaises(ValueError):
            focused_compile.validate_initial_compile(self.plan, actual)

    def test_all_required_core_items_and_valid_paths_are_accepted(self) -> None:
        self.assertIsNone(
            focused_compile.validate_core_compile(self.plan, self.core, self.effective)
        )

    def test_each_missing_core_item_is_rejected_without_extras(self) -> None:
        # Includes the selected test, globals, links, package support, and all
        # five generated sources. Absence must fail even if nothing extra exists.
        for missing in self.core:
            actual = [path for path in self.core if windows_path(path) != windows_path(missing)]
            self.assertEqual(13, len(actual))
            with self.subTest(missing=missing), self.assertRaises(ValueError):
                focused_compile.validate_core_compile(self.plan, actual, self.effective)

    def test_core_extras_remain_rejected(self) -> None:
        actual = self.core + [self.plan["workspace"] + "/obj/Release/net10.0/Unexpected.g.cs"]
        with self.assertRaises(ValueError):
            focused_compile.validate_core_compile(self.plan, actual, self.effective)

    def test_empty_generated_property_fails_even_with_complete_core_inventory(self) -> None:
        for property_name in GENERATED_SOURCE_PROPERTIES:
            effective = dict(self.effective)
            effective[property_name] = ""
            with self.subTest(property_name=property_name), self.assertRaises(ValueError):
                focused_compile.validate_core_compile(self.plan, self.core, effective)

    def test_matching_item_and_property_redirection_cannot_bypass_isolation(self) -> None:
        original = self.effective["GeneratedAssemblyInfoFile"]
        redirected = (
            self.plan["root"] + "/tests/NeversoftMultitool.Tests/obj/Release/net10.0/NeversoftMultitool.Tests.AssemblyInfo.cs"
        )
        effective = dict(self.effective)
        effective["GeneratedAssemblyInfoFile"] = redirected
        actual = [redirected if windows_path(path) == windows_path(original) else path for path in self.core]
        self.assertEqual(14, len(actual))
        with self.assertRaises(ValueError):
            focused_compile.validate_core_compile(self.plan, actual, effective)

    def test_core_also_rejects_outdir_in_ordinary_full_output(self) -> None:
        effective = dict(self.effective)
        effective["OutDir"] = self.plan["root"] + "/tests/NeversoftMultitool.Tests/bin/Release/net10.0"
        with self.assertRaises(ValueError):
            focused_compile.validate_core_compile(self.plan, self.core, effective)


class RendererStructureTests(unittest.TestCase):
    """Secondary serialization checks only; not MSBuild or compiler evidence."""

    def setUp(self) -> None:
        self.plan = synthetic_plan()
        self.text = focused_compile.render_import(self.plan)
        self.document = ET.fromstring(self.text)

    def test_early_and_core_guards_name_both_missing_and_extra_inventories(self) -> None:
        early_name = "_MultitoolValidateFocusedEvaluationV2"
        core_name = "_MultitoolValidateFocusedCompileV2"
        self.assertIn(early_name, self.document.attrib.get("InitialTargets", "").split(";"))
        early = self.document.find("Target[@Name='" + early_name + "']")
        core = self.document.find("Target[@Name='" + core_name + "']")
        self.assertIsNotNone(early)
        self.assertIsNotNone(core)
        self.assertFalse(early.attrib.get("DependsOnTargets", ""))
        self.assertIn("CoreCompile", core.attrib.get("BeforeTargets", "").split(";"))
        for guard, phase in ((early, "Initial"), (core, "Core")):
            conditions = " ".join(error.attrib.get("Condition", "") for error in guard.findall("Error"))
            self.assertIn("@(_FocusedMissing" + phase + "V2)", conditions)
            self.assertIn("@(_FocusedUnexpected" + phase + "V2)", conditions)
            self.assertIn("$(OutDir)", conditions)

    def test_output_properties_are_direct_evaluation_time_children(self) -> None:
        groups = self.document.findall("PropertyGroup")
        output_groups = [group for group in groups if group.find("OutputPath") is not None]
        self.assertEqual(1, len(output_groups))
        group = output_groups[0]
        condition = group.attrib.get("Condition", "")
        self.assertIn("$(MultitoolFocusedCompile)", condition)
        self.assertIn("$(MSBuildProjectFullPath)", condition)
        self.assertIn(self.plan["project"], condition.replace("\\", "/"))
        self.assertEqual(
            windows_path(self.plan["workspace"] + "/bin/Release"),
            windows_path(group.findtext("OutputPath", "")),
        )
        self.assertEqual(
            windows_path(self.plan["workspace"] + "/obj/Release"),
            windows_path(group.findtext("IntermediateOutputPath", "")),
        )
        self.assertEqual([], self.document.findall("Target/PropertyGroup/OutputPath"))

    def test_actual_assembly_and_original_asset_locations_are_not_overridden(self) -> None:
        for property_name in (
            "AssemblyName", "RootNamespace", "BaseIntermediateOutputPath",
            "MSBuildProjectExtensionsPath", "ProjectAssetsFile",
        ):
            self.assertEqual([], self.document.findall(".//" + property_name), property_name)

    def test_import_reuses_original_compile_items_and_contains_no_source_copy_tasks(self) -> None:
        groups = self.document.findall("ItemGroup")
        membership_groups = [
            group for group in groups
            if group.find("_FocusedChosenCompile") is not None
        ]
        self.assertEqual(1, len(membership_groups))
        group = membership_groups[0]
        chosen = group.findall("_FocusedChosenCompile")
        self.assertEqual(
            [
                "@(Compile->WithMetadataValue('FullPath', '" + source + "'))"
                for source in self.plan["initialAbsoluteSources"]
            ],
            [item.attrib.get("Include") for item in chosen],
        )
        for item in chosen:
            self.assertNotIn("Condition", item.attrib)
        self.assertIsNotNone(group.find("Compile[@Remove='@(Compile)']"))
        restored = group.find("Compile[@Include='@(_FocusedChosenCompile)']")
        self.assertIsNotNone(restored)
        self.assertNotIn("Condition", restored.attrib)
        for forbidden in ("selected-body-marker", "unrelated-body-marker", "namespace Tests;", "UnrelatedTests.cs"):
            self.assertNotIn(forbidden, self.text)
        for task_name in ("Copy", "WriteLinesToFile", "Csc", "Exec"):
            self.assertEqual([], self.document.findall(".//" + task_name), task_name)

    def test_exact_generated_support_is_named_without_obj_globs(self) -> None:
        for property_name in GENERATED_SOURCE_PROPERTIES:
            self.assertIn("$(" + property_name + ")", self.text)
        for source in self.plan["xunitSupportSources"]:
            self.assertIn(source, self.text)
        self.assertNotIn("$(TestingPlatformGeneratedSelfRegisteredExtensionsFile)", self.text)
        self.assertNotIn("**", self.text)


if __name__ == "__main__":
    unittest.main()
