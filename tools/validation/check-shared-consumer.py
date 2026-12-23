"""Verify a consumer's pinned shared source and resolved project dependencies."""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path

SUBMODULE = "shared/Multitool.Shared"
SHARED_PREFIX = "slfx77.multitool."


def git(root: Path, *arguments: str) -> str:
    """Read Git metadata without optional index writes; reject command failures."""
    return subprocess.check_output(
        ["git", "--no-optional-locks", "-C", str(root), *arguments], text=True
    ).strip()


def shared_versions(root: Path) -> dict[str, str]:
    """Read the common runtime, build, test and analyzer versions from this checkout's gitlink."""
    catalog = ET.parse(root / "Directory.Packages.props")
    imports = {node.get("Project", "").replace("\\", "/") for node in catalog.iter("Import")}
    versions = {}
    for name in ("Multitool.Dependencies.props", "Multitool.Analyzers.Versions.props"):
        path = f"{SUBMODULE}/build/{name}"
        if path not in imports:
            raise ValueError(f"Directory.Packages.props must import {path}")
        for node in ET.parse(root / path).iter("PackageVersion"):
            package = node.attrib["Include"].lower()
            version = node.attrib["Version"]
            # Win2D uses NuGet's exact [version] notation. Ranges need a separate policy.
            if version.startswith("[") and version.endswith("]"):
                version = version[1:-1]
            if not version or any(c in version for c in ",*[]()$") or package in versions:
                raise ValueError(f"Expected one fixed Shared version for {package}: {version}")
            versions[package] = version
    return versions


def check_declarations(name: str, document: ET.ElementTree, versions: dict[str, str]) -> None:
    """Reject consumer pins even when they currently agree with the Shared version."""
    for item in document.iter():
        kind = item.tag.rsplit("}", 1)[-1].lower()
        if kind not in {"packagereference", "packageversion", "globalpackagereference"}:
            continue
        metadata = {key.lower(): value for key, value in item.attrib.items()}
        metadata.update({child.tag.rsplit("}", 1)[-1].lower(): child.text for child in item})
        if kind != "packageversion" and "version" not in metadata and "versionoverride" not in metadata:
            continue
        for package in (metadata.get("include") or metadata.get("update") or "").split(";"):
            if package.strip().lower() in versions:
                raise ValueError(f"Application pins a Shared package in {name}: {package}")


def check_version(versions: dict[str, str], package: str, resolved: str | None, location: str) -> None:
    """Check transitive packages as well as direct dependencies across all restored targets."""
    expected = versions.get(package.lower())
    if expected is not None and (resolved or "").lower() != expected.lower():
        raise ValueError(f"Shared package drift in {location}: {package} resolves to {resolved}, expected {expected}")


def check(root: Path, require_assets: bool = False, expected_commit: str | None = None,
          restore_root: Path | None = None) -> dict:
    """Validate gitlink identity, source references and available restored graphs."""
    root = root.resolve()
    module = root / SUBMODULE
    restored = (restore_root or root).resolve()
    index = git(root, "ls-files", "--stage", "--", SUBMODULE).split()
    if len(index) != 4 or index[0] != "160000" or index[2] != "0":
        raise ValueError("The shared dependency must be one staged Git submodule gitlink.")
    head = git(module, "rev-parse", "HEAD")
    if head != index[1] or (expected_commit is not None and head != expected_commit):
        raise ValueError("The shared checkout does not match the required gitlink commit.")
    if git(module, "status", "--porcelain", "--untracked-files=normal"):
        raise ValueError("The shared submodule has uncommitted source changes.")
    url = git(root, "config", "-f", ".gitmodules", "--get", "submodule.Multitool.Shared.url")
    if url != "https://github.com/slfx77/Multitool.Shared.git":
        raise ValueError("The tracked shared URL must use its portable repository identity.")
    path = git(root, "config", "-f", ".gitmodules", "--get", "submodule.Multitool.Shared.path")
    if path != SUBMODULE:
        raise ValueError("The shared submodule path is not the agreed consumer location.")

    versions = shared_versions(root)
    raw_names = subprocess.check_output([
        "git", "--no-optional-locks", "-C", str(root), "ls-files",
        "--cached", "--others", "--exclude-standard", "-z"
    ])
    projects = []
    locks = {}
    for name in sorted(set(value.decode("utf-8") for value in raw_names.split(b"\0") if value)):
        source = root / name
        is_build_file = source.suffix.lower() in {".props", ".targets", ".csproj"}
        if not is_build_file and name.split("/")[0].lower() not in {"src", "tests", "tools"}:
            continue
        if not source.is_file() or source.is_symlink():
            continue
        if re.fullmatch(r"packages(?:\.[^/]+)?\.lock\.json", source.name):
            document = json.loads(source.read_text(encoding="utf-8-sig"))
            for target, dependencies in document.get("dependencies", {}).items():
                for package, value in dependencies.items():
                    if value.get("type") == "Project":
                        continue
                    check_version(versions, package, value.get("resolved"), f"{name}/{target}")
                    if package.lower().startswith(SHARED_PREFIX):
                        raise ValueError(f"Shared package dependency remains in {name}: {target}/{package}")
            locks[name] = hashlib.sha256(source.read_bytes()).hexdigest()
        if not is_build_file:
            continue
        document = ET.parse(source)
        check_declarations(name, document, versions)
        if source.suffix.lower() != ".csproj":
            continue
        references = []
        for element in document.iter():
            kind = element.tag.rsplit("}", 1)[-1]
            include = element.get("Include", "")
            if kind == "PackageReference" and include.lower().startswith(SHARED_PREFIX):
                raise ValueError(f"Shared package reference remains in {name}: {include}")
            if kind != "ProjectReference" or "slfx77.multitool." not in include.lower():
                continue
            destination = (source.parent / include.replace("\\", "/")).resolve()
            if not destination.is_relative_to(module.resolve()) or not destination.is_file():
                raise ValueError(f"Shared source reference leaves the pinned submodule: {name}: {include}")
            references.append(destination.relative_to(root).as_posix())
        if not references:
            continue
        assets_path = (restored / name).parent / "obj/project.assets.json"
        if (require_assets or restore_root is not None) and not assets_path.is_file():
            raise ValueError(f"Restored graph is missing for {name}")
        resolved = []
        if assets_path.is_file():
            assets = json.loads(assets_path.read_text(encoding="utf-8-sig"))
            for key, library in assets["libraries"].items():
                if library["type"] == "package":
                    package, _, version = key.partition("/")
                    check_version(versions, package, version, f"{name}/project.assets.json")
                if not key.lower().startswith(SHARED_PREFIX):
                    continue
                if library["type"] != "project":
                    raise ValueError(f"Restored shared library is a package: {name}: {key}")
                dependency = ((restored / name).parent / library["path"]).resolve()
                if not dependency.is_relative_to((restored / SUBMODULE).resolve()) or not dependency.is_file():
                    raise ValueError(f"Restored shared project is outside the submodule: {name}: {key}")
                resolved.append(key)
            if not resolved:
                raise ValueError(f"Restored graph has no shared source projects: {name}")
        projects.append({"path": name, "references": references, "resolvedSharedProjects": resolved})
    if not projects or not locks:
        raise ValueError("The consumer must contain shared project references and committed dependency lock candidates.")
    return {"root": str(root), "restoreRoot": str(restored), "submodule": SUBMODULE, "commit": head, "url": url,
            "commonPackageVersions": versions,
            "sourceClean": True, "projects": projects, "lockHashes": locks,
            "note": "This verifies local source/restore identity; it does not establish remote publication or GUI parity."}


def main() -> None:
    """Run the consumer check and optionally retain its JSON receipt as an artifact."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--expected-commit")
    parser.add_argument("--require-assets", action="store_true")
    parser.add_argument("--restore-root", type=Path, help="Check restored graphs in the extracted build tree.")
    parser.add_argument("--out", type=Path)
    arguments = parser.parse_args()
    result = check(arguments.root, arguments.require_assets, arguments.expected_commit, arguments.restore_root)
    text = json.dumps(result, indent=2) + "\n"
    if arguments.out:
        arguments.out.parent.mkdir(parents=True, exist_ok=True)
        arguments.out.write_text(text, encoding="utf-8")
    print(text, end="")


if __name__ == "__main__":
    main()
