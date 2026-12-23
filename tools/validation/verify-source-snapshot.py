"""Verify an extracted source-only acceptance archive and its resolved dependency boundaries."""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from pathlib import Path, PurePosixPath

SUBMODULE = "shared/Multitool.Shared"
URL = "https://github.com/slfx77/Multitool.Shared.git"
PUBLIC_SOURCE = "https://api.nuget.org/v3/index.json"
APPLICATIONS = {"awt", "bmt", "nmt", "otv"}
PREFIX = "slfx77.multitool."
WIN2D_VERSION = "1.4.0-multitool.source.x64.20261024.2"
WIN2D_PACKAGE = "Microsoft.Graphics.Win2D." + WIN2D_VERSION + ".nupkg"
WIN2D_SHA256 = "141dadd080ab8f31eb9b27ee65e42531bc2ed3626209e047132644c797842f70"
WIN2D_CONTENT_HASH = "Gh86RJXCiMDp+1K5ChcPXE9TJfW97viL/dnondwWBm3m2g8HWN/Pjr7fwJJo9zQld52CGB1O3U3p2pIJd8bN2g=="
WIN2D_FEED = "third_party/Win2D/packages"


def relative_name(value: str) -> str:
    """Require a portable archive-relative file name before filesystem access."""
    if not value or PurePosixPath(value).is_absolute() or "\\" in value or ":" in value or any(
        part in {"", ".", ".."} for part in value.split("/")
    ) or any(ord(character) < 32 for character in value):
        raise ValueError(f"Invalid snapshot-relative path: {value!r}")
    return value


def file_hash(path: Path) -> str:
    """Hash a source or external fixture in bounded streaming memory."""
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def linux_path(value: str) -> Path:
    """Translate an explicit drive-qualified Windows path for WSL, or retain an absolute POSIX path."""
    if re.match(r"^[A-Za-z]:[/\\]", value):
        return Path("/mnt") / value[0].lower() / value[3:].replace("\\", "/")
    result = Path(value)
    if not result.is_absolute():
        raise ValueError(f"An external input must be absolute: {value}")
    return result


def external_path(manifest: dict, name: str, fixture: bool = False) -> Path:
    """Resolve only explicitly recorded external input and verify a named fixture's bytes."""
    if fixture:
        item = manifest.get("externalFixtures", {}).get(name)
        if item is None:
            raise ValueError(f"Missing explicit fixture: --fixture {name}=ABSOLUTE_FILE")
        result = linux_path(item["path"])
        if not result.is_file() or file_hash(result) != item["sha256"]:
            raise ValueError(f"External fixture is missing or changed: {name}")
    else:
        value = manifest.get("externalCorpora", {}).get(name)
        if value is None:
            raise ValueError(f"Missing explicit corpus: --corpus {name}=ABSOLUTE_PATH")
        result = linux_path(value)
        if not result.is_dir():
            raise ValueError(f"External corpus is missing: {name}")
    return result


def validate_config(path: Path, expected_sources: dict, expected_mappings: dict, require_source_clear: bool = True) -> None:
    """Check exact mappings; the generated explicit restore config must additionally clear inherited sources."""
    if not path.is_file():
        raise ValueError(f"Missing captured package source mapping: {path}")
    config = ET.parse(path).getroot()
    sources, mappings = config.find("packageSources"), config.find("packageSourceMapping")
    actual_sources = {} if sources is None else {item.get("key"): item.get("value") for item in sources.findall("add")}
    actual_mappings = {} if mappings is None else {item.get("key"): [pattern.get("pattern") for pattern in item.findall("package")] for item in mappings.findall("packageSource")}
    if (sources is None or (require_source_clear and sources.find("clear") is None)
            or mappings is None or mappings.find("clear") is None
            or len(sources.findall("add")) != len(expected_sources)
            or len(mappings.findall("packageSource")) != len(expected_mappings)
            or actual_sources != expected_sources or actual_mappings != expected_mappings
            or config.find("disabledPackageSources") is not None):
        raise ValueError(f"Invalid exact-ID package source mapping: {path}")


def local_sources(root: Path, sources: dict) -> dict[str, str]:
    """Allow only the approved committed Win2D payload, with exact-ID mappings in its captured configs."""
    feeds = {}
    for label, source in sources.items():
        if label not in APPLICATIONS | {"shared"}:
            continue
        prefix = SUBMODULE + "/" if label in APPLICATIONS else ""
        captured = {entry["path"]: entry for entry in source["files"]}
        feed = prefix + WIN2D_FEED
        package = feed + "/" + WIN2D_PACKAGE
        configs = [(prefix + "NuGet.Config", WIN2D_FEED)]
        if prefix:
            configs.append(("NuGet.Config", SUBMODULE + "/" + WIN2D_FEED))
        requested = package in captured or any(name.startswith(feed + "/") for name in captured)
        for name, _ in configs:
            if name in captured and "multitool-win2d" in (root / label / name).read_text(encoding="utf-8-sig"):
                requested = True
        if not requested:
            continue
        entry = captured.get(package, {})
        if not entry.get("gitBlob") or entry.get("sha256") != WIN2D_SHA256 or not (root / label / package).is_file() or file_hash(root / label / package) != WIN2D_SHA256:
            raise ValueError(f"Approved committed Win2D package is missing or changed: {label}/{package}")
        if any(name.startswith(feed + "/") and name.lower().endswith(".nupkg") and name != package for name in captured):
            raise ValueError(f"Unexpected local package in captured Win2D feed: {label}")
        for name, expected_path in configs:
            if name not in captured:
                raise ValueError(f"Missing captured Win2D source mapping: {label}/{name}")
            validate_config(root / label / name,
                            {"multitool-win2d": expected_path, "nuget.org": PUBLIC_SOURCE},
                            {"multitool-win2d": ["Microsoft.Graphics.Win2D"], "nuget.org": ["*"]},
                            require_source_clear=label == "shared" or name != "NuGet.Config")
        feeds["win2d-" + label] = str((root / label / feed).resolve())
    return feeds


def inspect_sources(root: Path, label: str, source: dict) -> dict:
    """Hash exact captured bytes and check static project/lock references within one source boundary."""
    directory = root / relative_name(label)
    captured = {relative_name(entry["path"]): entry for entry in source["files"]}
    if len(captured) != len(source["files"]):
        raise ValueError(f"Duplicate captured source paths: {label}")
    projects, locks, historical = [], {}, []
    for name, entry in captured.items():
        path = directory / name
        if not path.resolve().is_relative_to(directory.resolve()) or path.is_symlink() or not path.is_file():
            raise ValueError(f"Source file leaves its captured boundary or is missing: {label}/{name}")
        if file_hash(path) != entry["sha256"]:
            raise ValueError(f"Captured source bytes changed: {label}/{name}")
        local_name = name.removeprefix(SUBMODULE + "/")
        if local_name.startswith(("tools/validation/package-consumer/", "tools/validation/neutral-scene-consumer/")):
            historical.append(name)
            continue
        if path.name == "packages.lock.json":
            document = json.loads(path.read_text(encoding="utf-8-sig"))
            for target, dependencies in document.get("dependencies", {}).items():
                for package, data in dependencies.items():
                    if package.lower().startswith(PREFIX) and data.get("type") != "Project":
                        raise ValueError(f"Shared package remains in lock: {label}/{name}: {target}/{package}")
            locks[name] = entry["sha256"]
        if path.suffix not in {".csproj", ".props", ".targets"}:
            continue
        for element in ET.parse(path).getroot().iter():
            kind, include = element.tag.rsplit("}", 1)[-1], element.get("Include", "")
            if kind in {"PackageReference", "PackageVersion"} and include.lower().startswith(PREFIX):
                raise ValueError(f"Shared package declaration remains: {label}/{name}: {include}")
            if kind != "ProjectReference" or not include:
                continue
            if "$" in include or "*" in include or ";" in include:
                raise ValueError(f"Project reference needs an explicit auditable path: {label}/{name}: {include}")
            destination = (path.parent / include.replace("\\", "/")).resolve()
            boundary = directory.resolve()
            if label in APPLICATIONS and PREFIX in include.lower():
                boundary = (directory / SUBMODULE).resolve()
            if not destination.is_relative_to(boundary) or not destination.is_file():
                raise ValueError(f"Project reference leaves captured source: {label}/{name}: {include}")
            if destination.relative_to(directory.resolve()).as_posix() not in captured:
                raise ValueError(f"Project reference was not captured: {label}/{name}: {include}")
            projects.append({"from": name, "to": destination.relative_to(directory.resolve()).as_posix()})
    return {"files": len(captured), "projectReferences": projects, "lockHashes": locks,
            "historicalPackageConsumerSourceOnly": historical}


def inspect_assets(root: Path, project_name: str, sources: dict) -> dict:
    """Validate one restored graph uses captured projects and only public/approved committed package sources."""
    project_name = relative_name(project_name)
    label, separator, relative = project_name.partition("/")
    if not separator or label not in sources or relative not in {entry["path"] for entry in sources[label]["files"]}:
        raise ValueError(f"Restored project is not captured: {project_name}")
    project = root / project_name
    assets_path = project.parent / "obj/project.assets.json"
    if not assets_path.is_file():
        raise ValueError(f"Restored graph is missing: {project_name}")
    assets = json.loads(assets_path.read_text(encoding="utf-8-sig"))
    feed_sources = assets.get("project", {}).get("restore", {}).get("sources", {})
    feeds = local_sources(root, sources)
    validate_config(root / "NuGet.Config", {**feeds, "nuget": PUBLIC_SOURCE},
                    {**{key: ["Microsoft.Graphics.Win2D"] for key in feeds}, "nuget": ["*"]})
    if set(feed_sources) != {PUBLIC_SOURCE, *feeds.values()}:
        raise ValueError(f"Restored graph uses unexpected package sources: {project_name}: {list(feed_sources)}")
    shared, all_projects = [], []
    directory = (root / label).resolve()
    captured = {entry["path"] for entry in sources[label]["files"]}
    for key, value in assets.get("libraries", {}).items():
        if key.lower().startswith("microsoft.graphics.win2d/") and feeds and (
            key != "Microsoft.Graphics.Win2D/" + WIN2D_VERSION or value.get("type") != "package" or value.get("sha512") != WIN2D_CONTENT_HASH
        ):
            raise ValueError(f"Restored Win2D package identity changed: {project_name}: {key}")
        if key.lower().startswith("microsoft.graphics.win2d/") and not feeds and "multitool.source" in key:
            raise ValueError(f"Restored Win2D source package has no captured approved feed: {project_name}")
        is_shared = key.lower().startswith(PREFIX)
        if is_shared and value.get("type") != "project":
            raise ValueError(f"Restored shared dependency is not source: {project_name}: {key}")
        if value.get("type") != "project":
            continue
        destination = (project.parent / value["path"].replace("\\", "/")).resolve()
        boundary = (directory / SUBMODULE).resolve() if is_shared and label in APPLICATIONS else directory
        if not destination.is_relative_to(boundary) or not destination.is_file():
            raise ValueError(f"Restored project leaves captured source: {project_name}: {key}")
        if destination.relative_to(directory).as_posix() not in captured:
            raise ValueError(f"Restored project was not captured: {project_name}: {key}")
        all_projects.append(key)
        if is_shared:
            shared.append(key)
    if not shared:
        raise ValueError(f"Restored graph contains no shared source dependency: {project_name}")
    return {"project": project_name, "assetsSha256": file_hash(assets_path),
            "sharedProjects": shared, "allProjects": all_projects, "packageSources": list(feed_sources)}


def archive_properties(root: Path, label: str, source: dict) -> list[str]:
    """Give an archived application build the revision of each repository without stamping working edits."""
    if label not in APPLICATIONS:
        raise ValueError(f"Unknown application: {label}")
    if source.get("snapshotKind") != "committed-app-and-pinned-submodule":
        return []
    app = source["revision"]["commit"]
    if (not re.fullmatch(r"[0-9a-f]{40}|[0-9a-f]{64}", app)
            or source["baseCommit"] != app or source.get("selectedCommit", app) != app):
        raise ValueError(f"Invalid application revision: {label}")

    def pinned(link: dict, path: str) -> str:
        commit = link["commit"]
        if (link["path"] != path or not link["sourceClean"] or link["gitlinkCommit"] != commit
                or link.get("gitlinkOwnerCommit") != app
                or not re.fullmatch(r"[0-9a-f]{40}|[0-9a-f]{64}", commit)):
            raise ValueError(f"Invalid archived gitlink: {label}/{path}")
        return commit

    shared, = source["submodules"]
    root = root.resolve()
    properties = [f"-p:CustomAfterMicrosoftCommonTargets={root / 'validation/ArchiveRevisions.targets'}",
                  f"-p:MultitoolArchiveRoot={root / label}", f"-p:MultitoolAppRevision={app}",
                  f"-p:MultitoolSharedRevision={pinned(shared, SUBMODULE)}"]
    ddx = [link for link in source.get("legacyGitlinks", []) if link["path"] == "src/DDXConv"]
    if ddx or any(entry["path"].startswith("src/DDXConv/") for entry in source["files"]):
        link, = ddx
        properties.append(f"-p:MultitoolDdxRevision={pinned(link, 'src/DDXConv')}")
    return properties


def verify(root: Path, required_projects: tuple[str, ...] = ()) -> dict:
    """Verify provenance, unchanged captured inputs and optional actual restored project graphs."""
    root = root.resolve()
    manifest = json.loads((root / "source-manifest.json").read_text(encoding="utf-8-sig"))
    if manifest.get("dependencyMode") != "source-only" or manifest.get("packages") or "consumer" in manifest["sources"]:
        raise ValueError("Expected a source-only archive without historical package artifacts.")
    receipts = {}
    for label, source in manifest["sources"].items():
        if label in APPLICATIONS:
            modules = source.get("submodules", [])
            if len(modules) != 1:
                raise ValueError(f"Exactly one pinned shared submodule is required: {label}")
            module = modules[0]
            if module.get("path") != SUBMODULE or module.get("url") != URL or not module.get("sourceClean") or (
                module.get("commit") != module.get("gitlinkCommit") or not re.fullmatch(r"[0-9a-f]{40}|[0-9a-f]{64}", module.get("commit", ""))
            ):
                raise ValueError(f"Invalid pinned shared provenance: {label}")
        elif label == "shared":
            revision = source.get("revision", {})
            if not revision.get("sourceClean") or not re.fullmatch(r"[0-9a-f]{40}|[0-9a-f]{64}", revision.get("commit", "")):
                raise ValueError("Root shared source must name a clean committed revision.")
        receipts[label] = inspect_sources(root, label, source)
    feeds = local_sources(root, manifest["sources"])
    return {"dependencyMode": "source-only", "label": manifest["label"], "sources": receipts, "localPackageSources": feeds,
            "restoredGraphs": [inspect_assets(root, name, manifest["sources"]) for name in required_projects]}


def prepare(root: Path) -> dict:
    """Install exact public/approved-package mappings and explicit corpus links after verifying captured source."""
    receipt = verify(root)
    manifest = json.loads((root / "source-manifest.json").read_text(encoding="utf-8-sig"))
    for label in manifest.get("externalCorpora", {}):
        if label not in APPLICATIONS or label not in manifest["sources"]:
            raise ValueError(f"Corpus has no captured application: {label}")
        destination = root / label / "Sample"
        if destination.exists() or destination.is_symlink():
            raise ValueError(f"Corpus link destination already exists: {destination}")
        destination.symlink_to(external_path(manifest, label), target_is_directory=True)
    for name in manifest.get("externalFixtures", {}):
        external_path(manifest, name, fixture=True)
    config = ET.Element("configuration")
    package_sources, mappings = ET.SubElement(config, "packageSources"), ET.SubElement(config, "packageSourceMapping")
    ET.SubElement(package_sources, "clear")
    ET.SubElement(mappings, "clear")
    for key, value in receipt["localPackageSources"].items():
        ET.SubElement(package_sources, "add", key=key, value=value)
        ET.SubElement(ET.SubElement(mappings, "packageSource", key=key), "package", pattern="Microsoft.Graphics.Win2D")
    ET.SubElement(package_sources, "add", key="nuget", value=PUBLIC_SOURCE)
    ET.SubElement(ET.SubElement(mappings, "packageSource", key="nuget"), "package", pattern="*")
    ET.indent(config)
    ET.ElementTree(config).write(root / "NuGet.Config", encoding="utf-8", xml_declaration=True)
    receipt["externalCorpora"] = manifest.get("externalCorpora", {})
    receipt["externalFixtures"] = manifest.get("externalFixtures", {})
    return receipt


def main() -> None:
    """Run verification, prepare explicit inputs, or resolve a named external input for a shell phase."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--project", action="append", default=[])
    parser.add_argument("--prepare", action="store_true")
    parser.add_argument("--external")
    parser.add_argument("--archive-properties", choices=sorted(APPLICATIONS))
    parser.add_argument("--fixture", action="store_true")
    arguments = parser.parse_args()
    if arguments.archive_properties:
        manifest = json.loads((arguments.root / "source-manifest.json").read_text(encoding="utf-8-sig"))
        label = arguments.archive_properties
        for prop in archive_properties(arguments.root, label, manifest["sources"][label]):
            print(prop)
    elif arguments.external:
        manifest = json.loads((arguments.root / "source-manifest.json").read_text(encoding="utf-8-sig"))
        print(external_path(manifest, arguments.external, arguments.fixture))
    else:
        result = prepare(arguments.root) if arguments.prepare else verify(arguments.root, tuple(arguments.project))
        print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
