"""Plan the qualified focused NMT test build without invoking the SDK or tests.

Only initial Compile membership changes. The actual project, locked assets,
references, assembly identity and late SDK/xUnit/MTP sources remain authoritative.
No dependency-completeness or full-suite claim is made by a successful plan.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import ntpath
from pathlib import Path, PurePosixPath
import re
import sys
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
SHARED_ROOT = HERE.parents[1]
EVIDENCE = SHARED_ROOT / "TestOutput/focused-test-build"
DEFAULT_ROOT = SHARED_ROOT.parent / "NeversoftMultitool"
PROJECT = "tests/NeversoftMultitool.Tests/NeversoftMultitool.Tests.csproj"
TEST_DIRECTORY = "tests/NeversoftMultitool.Tests"
ASSEMBLY = "NeversoftMultitool.Tests"
WORKSPACE = "TestOutput/focused-test-compilation"
COORDINATOR = "shared/Multitool.Shared/tools/scripts/Multitool.Build.psm1"
SDK_ROOT = Path("C:/Program Files/dotnet/sdk/10.0.401")
PROFILE_SOURCE = "Core/Formats/Script/ScriptDocumentAdapterTests.cs"
PROFILE_CLASS = "NeversoftMultitool.Tests.Core.Formats.Script.ScriptDocumentAdapterTests"
MOBILE_PROFILE_SOURCE = "Core/Formats/ArchiveFs/NestedMobileCapturedInputTests.cs"
MOBILE_PROFILE_CLASS = "NeversoftMultitool.Tests.Core.Formats.ArchiveFs.NestedMobileCapturedInputTests"
MOBILE_PROFILE_HELPERS = (
    "Core/Formats/ArchiveFs/NestedMobileCapturedInputFixture.cs",
    "Core/Formats/ArchiveFs/NestedMobileParentFileSystem.cs",
    "Core/Formats/ArchiveFs/NestedPkrCapturedInputStream.cs",
)
PAK_DEFLATE_PROFILE_SOURCES = (
    "Core/Formats/ArchiveFs/NestedPakDeflateCaptureTests.cs",
    "Core/Formats/ArchiveFs/PakDeflateSnapshotTests.cs",
    "Core/Formats/ArchiveFs/NestedPakWrappedCoordinateTests.cs",
)
PAK_DEFLATE_PROFILE_CLASSES = (
    "NeversoftMultitool.Tests.Core.Formats.ArchiveFs.NestedPakDeflateCaptureTests",
    "NeversoftMultitool.Tests.Core.Formats.ArchiveFs.PakDeflateSnapshotTests",
    "NeversoftMultitool.Tests.Core.Formats.ArchiveFs.NestedPakWrappedCoordinateTests",
)
PAK_DEFLATE_PROFILE_HELPERS = (
    "Core/Formats/Archives/PakRetainedArchiveFixture.cs",
    "Core/Formats/ArchiveFs/NestedMobileParentFileSystem.cs",
    "Core/Formats/ArchiveFs/NestedPkrCapturedInputStream.cs",
)
PHYSICAL_PAK_DEFLATE_PROFILE_SOURCES = (
    "Core/Formats/Archives/PakSnapshotPreparationTests.cs",
    "Core/Formats/ArchiveFs/PhysicalPakDeflateSnapshotTests.cs",
    "Core/Formats/ArchiveFs/PakWrappedCapturedSourceTests.cs",
    *PAK_DEFLATE_PROFILE_SOURCES,
)
PHYSICAL_PAK_DEFLATE_PROFILE_CLASSES = (
    "NeversoftMultitool.Tests.Core.Formats.Archives.PakSnapshotPreparationTests",
    "NeversoftMultitool.Tests.Core.Formats.ArchiveFs.PhysicalPakDeflateSnapshotTests",
    "NeversoftMultitool.Tests.Core.Formats.ArchiveFs.PakWrappedCapturedSourceTests",
    *PAK_DEFLATE_PROFILE_CLASSES,
)
PHYSICAL_PAK_DEFLATE_PROFILE_HELPERS = (
    *PAK_DEFLATE_PROFILE_HELPERS,
    "Core/Formats/Archives/SingleInputArchiveReadProbe.cs",
    "Core/Formats/Archives/RetainedZipRetirementStream.cs",
    "Core/Formats/Audio/AudioConversionTestDirectory.cs",
)
ADX_PROFILE_SOURCES = (
    "Core/Formats/Audio/AdxDecoderTests.cs",
    "Core/Formats/Audio/AdxSourceConversionTests.cs",
    "Core/Formats/Audio/AdxSourceProbeTests.cs",
)
ADX_PROFILE_CLASSES = (
    "NeversoftMultitool.Tests.Core.Formats.Audio.AdxDecoderTests",
    "NeversoftMultitool.Tests.Core.Formats.Audio.AdxSourceConversionTests",
    "NeversoftMultitool.Tests.Core.Formats.Audio.AdxSourceProbeTests",
)
ADX_PROFILE_HELPERS = (
    "Core/Formats/Audio/AudioConversionTestDirectory.cs",
    "Core/Formats/Audio/AudioRetirementTestStream.cs",
    "Core/Formats/Audio/BinkProbeTestStream.cs",
    "Core/Formats/Audio/WavePassThroughTestSource.cs",
)
PROFILE_EXPECTED_CASES = {
    (PROFILE_SOURCE,): 15,
    (MOBILE_PROFILE_SOURCE,): 25,
    PAK_DEFLATE_PROFILE_SOURCES: 21,
    PHYSICAL_PAK_DEFLATE_PROFILE_SOURCES: 46,
    ADX_PROFILE_SOURCES: 63,
}
EARLY_TARGET = "_MultitoolValidateFocusedEvaluationV2"
CORE_TARGET = "_MultitoolValidateFocusedCompileV2"
DIRECTORY_PROPERTIES = frozenset(("OutputPath", "OutDir", "IntermediateOutputPath", "TargetDir", "MSBuildProjectExtensionsPath"))
OPTIONAL_PATH_PROPERTIES = frozenset(("TargetRefPath", "PdbFile", "CompilerGeneratedFilesOutputPath", "_XunitEntryPointCachePath", "_GenerateSelfRegisteredExtensionsInputsCachFilePath"))
GENERATED_SOURCE_PROPERTIES = ("GeneratedAssemblyInfoFile", "GeneratedGlobalUsingsFile", "TargetFrameworkMonikerAssemblyAttributesPath", "_XunitEntryPointPath", "_SelfRegisteredExtensionsSourcePath")
SUPPORTED_ANALYZER_PACKAGES = {"xunit.analyzers/2.0.0", "sonaranalyzer.csharp/10.35.0.4138", "roslynator.analyzers/5.0.0"}
GLOBAL_FIXTURE = "Helpers/TestPaths.cs"
SUPPORTED_FIXTURE = re.compile(r"\[assembly\s*:\s*AssemblyFixture\s*\(\s*typeof\s*\(\s*TestPaths\s*\)\s*\)\s*\]")
UNSUPPORTED = re.compile(r"\bpartial\s+(?:class|struct|record|interface|void)|\b(?:GeneratedRegex|JsonSerializable|JsonSourceGenerationOptions|LibraryImport|JSImport|JSExport|LoggerMessage|ModuleInitializer)\b|\[\s*(?:Collection|CollectionDefinition|MemberData|ClassData|TestFramework)\b")
CLASS_NAME = re.compile(r"[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)+\Z")


def exact_relative(value: str) -> str:
    """Reject globs, MSBuild expressions, escapes and ambiguous source membership."""
    if not value or any(c in value for c in "*?;$%:'\"\r\n") or "\\" in value:
        raise ValueError("Use an exact forward-slash relative C# source path.")
    path = PurePosixPath(value)
    if path.is_absolute() or ".." in path.parts or path.suffix != ".cs" or str(path) != value:
        raise ValueError("Source membership must be a normalized relative .cs path.")
    return value


def validate_membership(inventory: dict[str, str], sources: list[str], classes: list[str], helpers: list[str]) -> dict:
    """Validate explicit source/class pairs and reject unsupported global dependencies.

    Global imports and the existing TestPaths assembly fixture are retained.
    Extra test support must be explicitly supplied; missing symbols remain a
    compiler error. This function does not infer a semantic dependency closure.
    """
    if not sources or len(sources) != len(classes) or len(set(sources)) != len(sources):
        raise ValueError("Supply unique exact source/class pairs.")
    if len(set(classes)) != len(classes) or any(not CLASS_NAME.fullmatch(c) for c in classes):
        raise ValueError("Only unique exact fully qualified class names are supported; filters/globs are rejected.")
    requested = [exact_relative(p) for p in sources + helpers]
    if len(set(requested)) != len(requested):
        raise ValueError("A source cannot be repeated or supplied as both tests and helper.")
    for relative in requested:
        if relative not in inventory:
            raise ValueError(f"Source is not an existing default test-project item: {relative}")
        if UNSUPPORTED.search(inventory[relative]):
            raise ValueError(f"Unsupported partial, generator, collection or external theory dependency: {relative}")
    for relative in helpers:
        if re.search(r"\[\s*(?:Fact|Theory|CorpusFact|CorpusTheory)\b", inventory[relative]):
            raise ValueError(f"A helper contains test bodies; select it explicitly as a test source: {relative}")
    support = set(helpers)
    for relative, body in inventory.items():
        if "ModuleInitializer" in body or re.search(r"\[\s*module\s*:", body):
            raise ValueError(f"Unsupported module-wide initialization: {relative}")
        if re.search(r"\bglobal\s+using\b", body):
            if relative != "GlobalUsings.cs":
                raise ValueError(f"Unqualified global compiler support: {relative}")
            support.add(relative)
        elif not re.search(r"\bnamespace\s+[A-Za-z_]", body):
            raise ValueError(f"Top-level or non-namespaced test support needs qualification: {relative}")
        if re.search(r"\[\s*assembly\s*:", body):
            if relative != GLOBAL_FIXTURE or len(SUPPORTED_FIXTURE.findall(body)) != 1:
                raise ValueError(f"Unsupported assembly-wide test dependency: {relative}")
            remainder = SUPPORTED_FIXTURE.sub("", body)
            if re.search(r"\[\s*assembly\s*:", remainder):
                raise ValueError(f"Additional assembly attribute is unsupported: {relative}")
            support.add(relative)
    if GLOBAL_FIXTURE not in support:
        raise ValueError("The existing TestPaths assembly fixture must remain present.")
    for relative in support:
        if UNSUPPORTED.search(inventory[relative]):
            raise ValueError(f"Unsupported generator/global support dependency: {relative}")
    for relative, name in zip(sources, classes):
        body = inventory[relative]
        namespace, _, short_name = name.rpartition(".")
        if not re.search(r"\bnamespace\s+" + re.escape(namespace) + r"\s*[;{]", body):
            raise ValueError(f"Requested class namespace is absent: {name}")
        if not re.search(r"\bclass\s+" + re.escape(short_name) + r"\b", body):
            raise ValueError(f"Requested class is absent: {name}")
        if not re.search(r"\[\s*(?:Fact|Theory|CorpusFact|CorpusTheory)\b", body):
            raise ValueError(f"Selected source contains no supported explicit test marker: {relative}")
    return {"testSources": sources, "classes": classes, "supportSources": sorted(support - set(sources)),
            "initialSources": sorted(set(sources) | support), "scope": "focused", "fullSuite": False}


def sha(path: Path) -> str:
    """Bind build configuration and external compiler support, not authored C# bodies."""
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def expected_effective_paths(plan: dict) -> dict[str, str]:
    """The fixed profile's SDK10.0.401 paths, not caller-overridable guard properties.

    This small contract drives the emitted pre-write Error tasks and the pure
    observation validator. Restore inputs remain at their original locations.
    """
    project_directory = ntpath.dirname(ntpath.join(plan["root"], plan["project"]))
    restored = ntpath.join(project_directory, "obj")
    binary = ntpath.join(plan["workspace"], "bin", "Release", "net10.0")
    intermediate = ntpath.join(plan["workspace"], "obj", "Release", "net10.0")
    result = {"OutputPath": binary, "OutDir": binary, "TargetDir": binary,
              "IntermediateOutputPath": intermediate, "MSBuildProjectExtensionsPath": restored,
              "ProjectAssetsFile": ntpath.join(restored, "project.assets.json"),
              "TargetPath": ntpath.join(binary, ASSEMBLY + ".dll"),
              "ProjectDepsFilePath": ntpath.join(binary, ASSEMBLY + ".deps.json"),
              "ProjectRuntimeConfigFilePath": ntpath.join(binary, ASSEMBLY + ".runtimeconfig.json"),
              "_TestingPlatformConfigurationFile": ntpath.join(binary, ASSEMBLY + ".testconfig.json"),
              "DocumentationFile": ntpath.join(intermediate, ASSEMBLY + ".xml"),
              "ProjectAssetsCacheFile": ntpath.join(intermediate, ASSEMBLY + ".assets.cache"),
              "GeneratedAssemblyInfoFile": ntpath.join(intermediate, ASSEMBLY + ".AssemblyInfo.cs"),
              "GeneratedGlobalUsingsFile": ntpath.join(intermediate, ASSEMBLY + ".GlobalUsings.g.cs"),
              "TargetFrameworkMonikerAssemblyAttributesPath": ntpath.join(intermediate, ".NETCoreApp,Version=v10.0.AssemblyAttributes.cs"),
              "_XunitEntryPointPath": ntpath.join(intermediate, "XunitAutoGeneratedEntryPoint.cs"),
              "_SelfRegisteredExtensionsSourcePath": ntpath.join(intermediate, "SelfRegisteredExtensions.cs"),
              "_GenerateRuntimeConfigurationPropertyInputsCache": ntpath.join(intermediate, ASSEMBLY + ".genruntimeconfig.cache"),
              "_GeneratePublishDependencyFilePropertyInputsCache": ntpath.join(intermediate, ASSEMBLY + ".genpublishdeps.cache"),
              "_GenerateSingleFileBundlePropertyInputsCache": ntpath.join(intermediate, ASSEMBLY + ".genbundle.cache"),
              "TargetRefPath": ntpath.join(intermediate, "ref", ASSEMBLY + ".dll"),
              "PdbFile": ntpath.join(intermediate, ASSEMBLY + ".pdb"),
              "CompilerGeneratedFilesOutputPath": ntpath.join(intermediate, "generated"),
              "_XunitEntryPointCachePath": ntpath.join(intermediate, ASSEMBLY + ".xUnit.v3.EntryPoint.cache"),
              "_GenerateSelfRegisteredExtensionsInputsCachFilePath": ntpath.join(intermediate, ASSEMBLY + ".genautoregisteredextensionsinputcache.cache")}
    return {key: ntpath.normpath(value) for key, value in result.items()}


def _normalized_observed_path(plan: dict, value: str) -> str:
    """Normalize an observed Windows path without resolving or touching the filesystem."""
    if not isinstance(value, str) or not value.strip() or any(token in value for token in ("$", "%", ";", "\r", "\n")):
        raise ValueError("An effective path is empty or unresolved.")
    base = ntpath.dirname(ntpath.join(plan["root"], plan["project"]))
    return ntpath.normcase(ntpath.normpath(ntpath.join(base, value)))


def validate_effective_paths(plan: dict, actual: dict[str, str]) -> None:
    """Reject observed OutDir/global output escapes and changed restore-input paths."""
    for name, expected in expected_effective_paths(plan).items():
        value = actual.get(name, "")
        if not value and name in OPTIONAL_PATH_PROPERTIES:
            continue
        try:
            matches = _normalized_observed_path(plan, value) == _normalized_observed_path(plan, expected)
        except ValueError as error:
            raise ValueError(f"Effective path is empty/unresolved: {name}") from error
        if not matches:
            raise ValueError(f"Effective path escaped its fixed focused/original location: {name}")


def validate_initial_compile(plan: dict, actual: list[str]) -> None:
    """Require every planned initial item; reject missing items even with no extras."""
    expected = {_normalized_observed_path(plan, value) for value in plan["initialAbsoluteSources"]}
    observed = {_normalized_observed_path(plan, value) for value in actual}
    missing, extra = expected - observed, observed - expected
    if missing or extra:
        raise ValueError(f"Initial compiler membership differs; missing={sorted(missing)}, extra={sorted(extra)}")


def validate_core_compile(plan: dict, actual: list[str], effective: dict[str, str]) -> None:
    """Require every initial and SDK/xUnit/MTP support source at the Csc boundary."""
    validate_effective_paths(plan, effective)
    generated = [effective.get(name, "") for name in GENERATED_SOURCE_PROPERTIES]
    required = plan["initialAbsoluteSources"] + plan["xunitSupportSources"] + generated
    expected = {_normalized_observed_path(plan, value) for value in required}
    observed = {_normalized_observed_path(plan, value) for value in actual}
    if expected != observed:
        raise ValueError(f"Core compiler membership differs; missing={sorted(expected-observed)}, extra={sorted(observed-expected)}")


def validate_profile(sources: list[str], classes: list[str], helpers: list[str]) -> None:
    """Admit only the five inspected profiles and their explicit helper sets.

    Membership validation still rejects duplicate helpers and unsupported source
    shapes. A supported profile is not a successful compilation or test result.
    """
    script = sources == [PROFILE_SOURCE] and classes == [PROFILE_CLASS] and not helpers
    mobile = (sources == [MOBILE_PROFILE_SOURCE] and classes == [MOBILE_PROFILE_CLASS]
              and len(helpers) == len(MOBILE_PROFILE_HELPERS)
              and set(helpers) == set(MOBILE_PROFILE_HELPERS))
    pak_deflate = (sources == list(PAK_DEFLATE_PROFILE_SOURCES) and classes == list(PAK_DEFLATE_PROFILE_CLASSES)
                   and len(helpers) == len(PAK_DEFLATE_PROFILE_HELPERS)
                   and set(helpers) == set(PAK_DEFLATE_PROFILE_HELPERS))
    physical_pak_deflate = (sources == list(PHYSICAL_PAK_DEFLATE_PROFILE_SOURCES)
                            and classes == list(PHYSICAL_PAK_DEFLATE_PROFILE_CLASSES)
                            and len(helpers) == len(PHYSICAL_PAK_DEFLATE_PROFILE_HELPERS)
                            and set(helpers) == set(PHYSICAL_PAK_DEFLATE_PROFILE_HELPERS))
    adx = (sources == list(ADX_PROFILE_SOURCES) and classes == list(ADX_PROFILE_CLASSES)
           and len(helpers) == len(ADX_PROFILE_HELPERS)
           and set(helpers) == set(ADX_PROFILE_HELPERS))
    if not (script or mobile or pak_deflate or physical_pak_deflate or adx):
        raise ValueError("Use an inspected script, nested-mobile, nested PAK-Deflate, physical PAK-Deflate or ADX profile with its exact sources, classes and helpers.")


def validate_initial_profile_count(sources: list[str], helpers: list[str], actual_count: int) -> None:
    """Require selected tests, explicit helpers, two retained globals and four linked sources.

    These fixed support counts describe the inspected NMT project. They do not
    infer dependencies or authorize additional source/class combinations.
    """
    expected = 6 + len(sources) + len(helpers)
    if actual_count != expected:
        raise ValueError(f"The inspected initial compiler profile requires exactly {expected} files.")


def prepare_plan(root: Path, sources: list[str], classes: list[str], helpers: list[str]) -> dict:
    """Read the real fixed NMT project and its existing Full assets without SDK evaluation."""
    root = root.resolve()
    validate_profile(sources, classes, helpers)
    if not (root / COORDINATOR).is_file():
        raise ValueError("The application's own-pinned build coordinator is unavailable.")
    project_path = root / PROJECT
    project = ET.fromstring(project_path.read_bytes())
    if project.attrib.get("Sdk") != "Microsoft.NET.Sdk":
        raise ValueError("Only the current SDK-style NMT C# test project is supported.")
    if project.findall("Import") or project.findall("Target") or project.findall(".//Analyzer") or project.findall(".//AdditionalFiles"):
        raise ValueError("Custom project imports/targets/analyzers/generator inputs require separate qualification.")
    properties = {element.tag: element.text for group in project.findall("PropertyGroup") for element in group}
    if properties.get("TargetFramework") != "net10.0" or properties.get("OutputType") != "Exe":
        raise ValueError("Unsupported project framework/output semantics.")
    if any(properties.get(name) != "true" for name in ("IsTestProject", "UseMicrosoftTestingPlatformRunner", "TestingPlatformDotnetTestSupport")):
        raise ValueError("The current xUnit/MTP project semantics must be preserved.")
    if any(group.attrib.get("Condition") and group.findall("Compile") for group in project.findall("ItemGroup")):
        raise ValueError("Conditional explicit compiler membership needs separate qualification.")
    directory = root / TEST_DIRECTORY
    inventory = {p.relative_to(directory).as_posix(): p.read_text(encoding="utf-8-sig")
                 for p in directory.rglob("*.cs") if not {"obj", "bin", "TestOutput"}.intersection(p.relative_to(directory).parts)}
    membership = validate_membership(inventory, sources, classes, helpers)
    linked = []
    for element in project.findall(".//Compile"):
        include = element.attrib.get("Include", "")
        if not include or element.attrib.get("Condition") or any(c in include for c in "*$%;"):
            raise ValueError("Conditional, generated or modified explicit Compile items are unsupported.")
        path = (directory / include.replace("\\", "/")).resolve()
        if not path.is_relative_to(root) or not path.is_file():
            raise ValueError("An explicit linked source is unavailable or outside the checkout.")
        linked.append(path.relative_to(root).as_posix())
    assets_path = directory / "obj/project.assets.json"
    assets = json.loads(assets_path.read_text(encoding="utf-8-sig"))
    identities = {identity.lower() for identity in assets.get("libraries", {})}
    if not {"xunit.v3.core.mtp-v2/4.0.0", "microsoft.testing.platform/2.3.3", "microsoft.testing.platform.msbuild/2.3.3"} <= identities:
        raise ValueError("Only the inspected current xUnit 4.0.0 / MTP 2.3.3 support is qualified for this draft.")
    for identity, library in assets.get("libraries", {}).items():
        analyzer_files = [p for p in library.get("files", []) if p.startswith("analyzers/") and p.endswith(".dll")]
        if analyzer_files and identity.lower() not in SUPPORTED_ANALYZER_PACKAGES:
            raise ValueError(f"Unqualified source-generator/analyzer package: {identity}")
    packages = assets.get("packageFolders", {})
    if len(packages) != 1:
        raise ValueError("This draft supports the current single local NuGet cache only.")
    package_root = Path(next(iter(packages)))
    analyzer_paths = [str((package_root / library["path"] / p).resolve())
                      for library in assets.get("libraries", {}).values()
                      for p in library.get("files", []) if p.startswith("analyzers/") and p.endswith(".dll")]
    xunit = package_root / "xunit.v3.core.mtp-v2/4.0.0"
    reporters = [xunit / "_content/DefaultRunnerReporters.cs", xunit / "_content/DefaultResultWriters.cs"]
    known_imports = [xunit / "buildTransitive/xunit.v3.core.mtp-v2.props", xunit / "buildTransitive/xunit.v3.core.mtp-v2.targets",
                     package_root / "microsoft.testing.platform.msbuild/2.3.3/buildMultiTargeting/Microsoft.Testing.Platform.MSBuild.targets",
                     SDK_ROOT / "Sdks/Microsoft.NET.Sdk/Sdk/Sdk.targets",
                     SDK_ROOT / "Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.DefaultOutputPaths.targets",
                     SDK_ROOT / "Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.Sdk.BeforeCommon.targets",
                     SDK_ROOT / "Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.GenerateAssemblyInfo.targets",
                     SDK_ROOT / "Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.GenerateGlobalUsings.targets",
                     SDK_ROOT / "Microsoft.Common.CurrentVersion.targets"]
    for path in reporters + known_imports:
        if not path.is_file():
            raise ValueError("The inspected xUnit 4.0.0 generated support is unavailable.")
    originals = [root / PROJECT, directory / "packages.lock.json", assets_path,
                 root / "Directory.Build.props", root / "Directory.Packages.props",
                 root / "shared/Multitool.Shared/build/Multitool.Analyzers.props",
                 root / "shared/Multitool.Shared/build/Multitool.Analyzers.Versions.props",
                 root / "shared/Multitool.Shared/build/Multitool.Dependencies.props",
                 directory / "obj/NeversoftMultitool.Tests.csproj.nuget.g.props",
                 directory / "obj/NeversoftMultitool.Tests.csproj.nuget.g.targets"]
    for path in originals:
        if path.suffix in (".props", ".targets") and "BeforeMicrosoftNETSdkTargets" in path.read_text(encoding="utf-8-sig"):
            raise ValueError("An existing early SDK hook must not be overwritten by the focused candidate.")
    initial = [root / TEST_DIRECTORY / p for p in membership["initialSources"]] + [root / p for p in linked]
    validate_initial_profile_count(sources, helpers, len(initial))
    return {"schemaVersion": 2, **membership, "root": str(root), "project": PROJECT,
            "assemblyName": ASSEMBLY, "configuration": "Release", "analyzerProfile": "Full",
            "framework": "net10.0", "linkedSources": linked, "workspace": str(root / WORKSPACE),
            "initialAbsoluteSources": [str(p.resolve()) for p in initial],
            "xunitSupportSources": [str(p.resolve()) for p in reporters],
            "allowedPackageAnalyzerPaths": analyzer_paths,
            "inputSha256": {str(p.resolve()): sha(p) for p in originals + known_imports + reporters},
            "defaultTestSourceCount": len(inventory), "selectedInitialSourceCount": len(initial),
            "expectedCases": PROFILE_EXPECTED_CASES[tuple(sources)], "sdkVersion": "10.0.401",
            "dependencyCompleteness": "explicit source list only; compiler must reject unresolved references",
            "status": "source-only-uncompiled-unaccepted"}


def _add_path_errors(target: ET.Element, plan: dict) -> None:
    """Use built-in Error tasks only; no generator, Exec, MakeDir or write dependency."""
    for name, expected in expected_effective_paths(plan).items():
        if name not in OPTIONAL_PATH_PROPERTIES:
            ET.SubElement(target, "Error", Condition=f"'$({name})' == ''", Text=f"Focused V2 required effective path is empty: {name}.")
        normalize = "NormalizeDirectory" if name in DIRECTORY_PROPERTIES else "NormalizePath"
        expected_value = expected + "\\" if name in DIRECTORY_PROPERTIES else expected
        normalized = f"$([MSBuild]::{normalize}('$(MSBuildProjectDirectory)', '$({name})'))"
        # Normalize in a property value, where nested function quotes are valid,
        # then compare the resulting plain path in the Error condition.
        normalized_name = "_FocusedEffective" + name + "V4"
        normalized_group = ET.SubElement(target, "PropertyGroup")
        ET.SubElement(normalized_group, normalized_name).text = normalized
        condition = f"'$({normalized_name})' != '{expected_value}'"
        if name in OPTIONAL_PATH_PROPERTIES:
            condition = f"'$({name})' != '' and " + condition
        ET.SubElement(target, "Error", Condition=condition, Text=f"Focused V2 effective path rejected: {name}; normal full outputs and original restore inputs must not move.")


def _add_membership_errors(target: ET.Element, required: list[str], phase: str) -> None:
    """Compare path-like item sets in both directions, including missing planned items."""
    required_name = "_FocusedRequired" + phase + "V2"
    missing_name = "_FocusedMissing" + phase + "V2"
    extra_name = "_FocusedUnexpected" + phase + "V2"
    group = ET.SubElement(target, "ItemGroup")
    for path in required:
        ET.SubElement(group, required_name, Include=path)
    ET.SubElement(group, missing_name, Include="@(" + required_name + ")")
    ET.SubElement(group, missing_name, Remove="@(Compile)", MatchOnMetadata="FullPath", MatchOnMetadataOptions="PathLike")
    ET.SubElement(group, extra_name, Include="@(Compile)")
    ET.SubElement(group, extra_name, Remove="@(" + required_name + ")", MatchOnMetadata="FullPath", MatchOnMetadataOptions="PathLike")
    ET.SubElement(target, "Error", Condition="'@(" + missing_name + ")' != ''", Text=f"Focused V2 {phase} compiler membership is missing planned source(s): @({missing_name}).")
    ET.SubElement(target, "Error", Condition="'@(" + extra_name + ")' != ''", Text=f"Focused V2 {phase} compiler membership has unqualified extra source(s): @({extra_name}).")
    ET.SubElement(target, "Error", Condition="!Exists('%(" + required_name + ".FullPath)')", Text=f"Focused V2 {phase} required source is absent on disk: %({required_name}.FullPath).")


def render_import(plan: dict) -> str:
    """Emit pre-write evaluation and pre-Csc membership guards for only this fixed profile."""
    project = ET.Element("Project", InitialTargets=EARLY_TARGET)
    project.append(ET.Comment(" <summary>V2 focused output and source membership guards.</summary> <remarks>The InitialTargets guard runs after final evaluation without generation/write dependencies. Command-line globals retain their values and fail closed if they escape the exact focused paths. CoreCompile additionally requires all SDK/xUnit/MTP support sources. No full-suite qualification.</remarks> "))
    enabled = "'$(MultitoolFocusedCompile)' == 'true' and '$(MSBuildProjectFullPath)' == '" + str(Path(plan["root"]) / plan["project"]) + "'"
    props = ET.SubElement(project, "PropertyGroup", Condition=enabled)
    for name, value in {"OutputPath": plan["workspace"] + "/bin/Release/",
                        "IntermediateOutputPath": plan["workspace"] + "/obj/Release/",
                        "MultitoolFocusedTestScope": "focused"}.items():
        ET.SubElement(props, name).text = value
    # Do not overwrite an inherited nonempty OutDir: validate its actual final
    # value before any build target can write to it. Globals remain immutable.
    ET.SubElement(props, "OutDir", Condition="'$(OutDir)' == ''").text = expected_effective_paths(plan)["OutDir"] + "\\"
    items = ET.SubElement(project, "ItemGroup", Condition=enabled)
    for path in plan["initialAbsoluteSources"]:
        ET.SubElement(items, "_FocusedChosenCompile", Include="@(Compile->WithMetadataValue('FullPath', '" + path + "'))")
    ET.SubElement(items, "Compile", Remove="@(Compile)")
    ET.SubElement(items, "Compile", Include="@(_FocusedChosenCompile)")
    for key, value in {"Multitool.TestCompilation": "focused", "Multitool.FocusedClasses": ",".join(plan["classes"])}.items():
        attribute = ET.SubElement(items, "AssemblyAttribute", Include="System.Reflection.AssemblyMetadataAttribute")
        ET.SubElement(attribute, "_Parameter1").text = key
        ET.SubElement(attribute, "_Parameter2").text = value
    early = ET.SubElement(project, "Target", Name=EARLY_TARGET, Condition=enabled)
    ET.SubElement(early, "Error", Condition="'$(NETCoreSdkVersion)' != '10.0.401'", Text="Focused V2 supports only the inspected installed SDK 10.0.401.")
    ET.SubElement(early, "Error", Condition="'$(AssemblyName)' != 'NeversoftMultitool.Tests' or '$(Configuration)' != 'Release' or '$(AnalyzerProfile)' != 'Full' or '$(TargetFramework)' != 'net10.0' or '$(BuildProjectReferences)' != 'false'",
                  Text="Focused candidate requires the actual test assembly, Release/Full/net10.0 and prebuilt normal references.")
    ET.SubElement(early, "Error", Condition="'$(GenerateAssemblyInfo)' != 'true' or '$(GenerateTargetFrameworkAttribute)' != 'true' or '$(ImplicitUsings)' != 'enable' or '$(UseMicrosoftTestingPlatformRunner)' != 'true' or '$(GenerateSelfRegisteredExtensions)' != 'true' or '$(GenerateTestingPlatformEntryPoint)' != 'false' or '$(XunitAutoGeneratedEntryPoint)' == 'false'",
                  Text="SDK assembly metadata and the inspected xUnit/MTP generated-support behavior must remain enabled and unchanged.")
    ET.SubElement(early, "Error", Condition="'$(XunitRegisterBuiltInRunnerReporters)' == 'false' or '$(XunitRegisterBuiltInResultWriters)' == 'false'",
                  Text="Required xUnit reporter/writer support cannot be disabled: XunitRegisterBuiltInRunnerReporters / XunitRegisterBuiltInResultWriters.")
    _add_path_errors(early, plan)
    _add_membership_errors(early, plan["initialAbsoluteSources"], "Initial")
    guard = ET.SubElement(project, "Target", Name=CORE_TARGET, BeforeTargets="CoreCompile", Condition=enabled,
                          DependsOnTargets="GenerateGlobalUsings;GenerateAssemblyInfo;GenerateTargetFrameworkMonikerAttribute;_XunitAttachSourceFiles;_IncludeGenerateAutoRegisteredExtensionsIntoCompilation")
    _add_path_errors(guard, plan)
    required_core = plan["initialAbsoluteSources"] + plan["xunitSupportSources"] + ["$(" + name + ")" for name in GENERATED_SOURCE_PROPERTIES]
    _add_membership_errors(guard, required_core, "Core")
    group = ET.SubElement(guard, "ItemGroup")
    # Known SDK analyzer/generator identities remain enabled; the selected source
    # validator rejects generator-dependent declarations. Unknown package or late
    # injected generator identities require separate qualification.
    sdk_analyzers = ("Microsoft.CodeAnalysis.CSharp.NetAnalyzers", "Microsoft.CodeAnalysis.NetAnalyzers",
                     "Microsoft.CodeAnalysis.CodeStyle", "Microsoft.CodeAnalysis.CodeStyle.Fixes",
                     "Microsoft.CodeAnalysis.CSharp.CodeStyle", "Microsoft.CodeAnalysis.CSharp.CodeStyle.Fixes",
                     "System.Text.Json.SourceGeneration", "System.Text.RegularExpressions.Generator",
                     "Microsoft.Interop.ComInterfaceGenerator", "Microsoft.Interop.JavaScript.JSImportGenerator",
                     "Microsoft.Interop.LibraryImportGenerator", "Microsoft.Interop.SourceGeneration")
    allowed_analyzers = ["'%(Analyzer.FullPath)' == '" + p + "'" for p in plan.get("allowedPackageAnalyzerPaths", [])]
    allowed_analyzers += ["('%(Analyzer.Filename)' == '" + name + "' and $([System.String]::Copy('%(Analyzer.FullPath)').StartsWith('$(NetCoreRoot)')))" for name in sdk_analyzers]
    analyzer_condition = "!(" + " or ".join(allowed_analyzers) + ")"
    ET.SubElement(group, "_FocusedUnexpectedAnalyzer", Include="@(Analyzer)", Condition=analyzer_condition)
    ET.SubElement(guard, "Error", Condition="'@(_FocusedUnexpectedAnalyzer)' != ''", Text="Unqualified analyzer/source-generator identity: @(_FocusedUnexpectedAnalyzer). Focused compilation is unsupported for this configuration.")
    ET.SubElement(guard, "Message", Importance="High", Text="FOCUSED TEST COMPILATION ONLY. Classes: " + ", ".join(plan["classes"]) + ". This binary cannot qualify the full suite.")
    ET.indent(project, space="  ")
    return ET.tostring(project, encoding="unicode") + "\n"


def verify_plan(previous: dict, current: dict, compiler_import: str) -> None:
    """Accept implementation edits, including plans made before authored hashes were removed.

    Only the freshly validated initial compiler paths and the known own-pinned
    coordinator lose their legacy body hashes; coordinator presence is required.
    Membership and all other configuration/package inputs still compare exactly;
    no persisted plan is rewritten by verification.
    """
    authored = set(current["initialAbsoluteSources"])
    authored.add(str((Path(current["root"]) / COORDINATOR).resolve()))
    comparable = {**previous, "inputSha256": {
        path: digest for path, digest in previous["inputSha256"].items() if path not in authored}}
    if current != comparable or compiler_import != render_import(current):
        raise ValueError("Focused membership/project/assets/import changed; prepare a fresh reviewed plan.")


def main() -> None:
    """Prepare or verify a fixed small source plan; no build/test execution is implemented here."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("prepare", "verify"))
    parser.add_argument("--root", type=Path, default=DEFAULT_ROOT)
    parser.add_argument("--source", action="append", default=[])
    parser.add_argument("--class-name", action="append", default=[])
    parser.add_argument("--helper", action="append", default=[])
    args = parser.parse_args()
    plan_path = EVIDENCE / "focused-plan.json"
    import_path = EVIDENCE / "focused-import.targets"
    if args.mode == "verify":
        previous = json.loads(plan_path.read_text(encoding="utf-8"))
        plan = prepare_plan(Path(previous["root"]), previous["testSources"], previous["classes"],
                            [p for p in previous["supportSources"] if p not in ("GlobalUsings.cs", GLOBAL_FIXTURE)])
        verify_plan(previous, plan, import_path.read_text(encoding="utf-8"))
        print("Explicit focused membership and original project/assets match; no compiler or tests ran.")
    else:
        if (args.root / WORKSPACE).exists():
            raise ValueError("Clean the single disposable focused workspace before changing its membership.")
        plan = prepare_plan(args.root, args.source, args.class_name, args.helper)
        EVIDENCE.mkdir(parents=True, exist_ok=True)
        plan_path.write_text(json.dumps(plan, indent=2) + "\n", encoding="utf-8")
        import_path.write_text(render_import(plan), encoding="utf-8")
        print(json.dumps({k: plan[k] for k in ("scope", "fullSuite", "defaultTestSourceCount", "selectedInitialSourceCount", "classes")}, indent=2))


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError) as error:
        print(f"Focused candidate rejected: {error}", file=sys.stderr)
        raise SystemExit(1)
