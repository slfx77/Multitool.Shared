"""Inventory exact locked package metadata without inferring ownership or changing license terms."""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
from collections.abc import Iterable
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET


def catalog(root: Path) -> list[str]:
    """List tracked and nonignored files without traversing corpus or build directories."""
    raw = subprocess.check_output(["git", "--no-optional-locks", "-C", str(root), "ls-files",
                                   "--cached", "--others", "--exclude-standard", "-z"])
    return sorted({name.decode("utf-8") for name in raw.split(b"\0") if name})


def read_metadata(cache: Path, name: str, version: str) -> dict:
    """Read the restored package's license declaration and repository identity, preserving missing evidence."""
    directory = cache / name.lower() / version.lower()
    nuspec = directory / (name.lower() + ".nuspec")
    if not nuspec.is_file():
        return {"status": "metadataUnavailable"}
    payload = nuspec.read_bytes()
    document = ET.fromstring(payload)
    metadata = next((element for element in document if element.tag.rsplit("}", 1)[-1] == "metadata"), None)
    if metadata is None:
        return {"status": "invalidMetadata", "nuspecSha256": hashlib.sha256(payload).hexdigest()}
    fields = {element.tag.rsplit("}", 1)[-1]: element for element in metadata}
    license_node = fields.get("license")
    repository = fields.get("repository")
    result = {
        "status": "declared" if license_node is not None else "legacyUrlOnly" if "licenseUrl" in fields else "licenseUnavailable",
        "nuspecSha256": hashlib.sha256(payload).hexdigest(),
        "licenseType": license_node.get("type") if license_node is not None else None,
        "license": license_node.text if license_node is not None else None,
        "licenseUrl": fields["licenseUrl"].text if "licenseUrl" in fields else None,
        "copyright": fields["copyright"].text if "copyright" in fields else None,
        "repository": dict(repository.attrib) if repository is not None else None,
    }
    if result["licenseType"] == "file" and result["license"]:
        license_file = (directory / result["license"]).resolve()
        if license_file.is_relative_to(directory.resolve()) and license_file.is_file():
            result["licenseFileSha256"] = hashlib.sha256(license_file.read_bytes()).hexdigest()
        else:
            result["status"] = "licenseFileUnavailable"
    return result


def is_lockfile(path: str) -> bool:
    """Include both default and project- or framework-specific NuGet locks."""
    return re.fullmatch(r"packages(?:\.[^/]+)?\.lock\.json", path.rsplit("/", 1)[-1]) is not None


def inventory(roots: list[Path], cache: Path) -> dict:
    """Inventory checkouts for the standalone command."""
    return inventory_from_locks(((root.name, relative, (root / relative).read_bytes())
                                 for root in roots for relative in catalog(root)
                                 if is_lockfile(relative) and (root / relative).is_file()), cache)


def inventory_from_locks(inputs: Iterable[tuple[str, str, bytes]], cache: Path | None = None) -> dict:
    """Index exact lock bytes by origin. Verification can reproduce the uses without a NuGet cache."""
    packages = {}
    lockfiles = []
    for root, relative, payload in inputs:
        lockfiles.append({"root": root, "path": relative, "sha256": hashlib.sha256(payload).hexdigest()})
        lock = json.loads(payload.decode("utf-8-sig"))
        for framework, dependencies in lock.get("dependencies", {}).items():
            for name, dependency in dependencies.items():
                if dependency.get("type", "").lower() == "project":
                    continue
                version = dependency.get("resolved")
                if not version:
                    continue
                key = name.lower(), version.lower()
                if key not in packages:
                    packages[key] = {"name": name, "version": version, "uses": []}
                    if cache is not None:
                        packages[key]["metadata"] = read_metadata(cache, name, version)
                packages[key]["uses"].append({"root": root, "lockfile": relative, "framework": framework,
                                               "kind": dependency.get("type"), "contentHash": dependency.get("contentHash")})
    return {"schemaVersion": 1, "scope": "Exact restored package declarations; not a source ownership or distribution-obligation review",
            "lockfiles": lockfiles, "packages": [packages[key] for key in sorted(packages)]}


def main() -> None:
    """Write reproducible JSON plus a compact review queue for unavailable or non-expression license declarations."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", action="append", type=Path, required=True)
    parser.add_argument("--cache", type=Path, default=Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget" / "packages")))
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    result = inventory([root.resolve() for root in args.root], args.cache.resolve())
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    review = [package for package in result["packages"] if package["metadata"].get("licenseType") != "expression" or
              package["metadata"]["status"] != "declared"]
    print(json.dumps({"lockfiles": len(result["lockfiles"]), "packageVersions": len(result["packages"]),
                      "declarationsNeedingReview": len(review), "output": str(args.output)}))


if __name__ == "__main__":
    main()
