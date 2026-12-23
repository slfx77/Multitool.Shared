"""Assemble and check the rehearsal's delivery folder: one folder per application (design Part 2).

  source-archive  git archive of the application commit and of each submodule at its pin (2.3); tracked files only
  relink          copy the supplied native image material set into the folder and bind it (2.5)
  assemble        texts from the commit, the Linux tar, NOTICES.md, the licence inventory, the documents and,
                  last, MANIFEST.json (2.1, 2.2, 2.4, 2.6)
  check           the checks of 2.7 on one application folder (reads only)
  check-root      the checks of 2.7 on the whole delivery folder (reads only)
  check-publish   the pass conditions of one Windows publish (1.5): executable, notices, the product version's
                  commit, verify-build-pdb.ps1
  verify-export   the Linux publish copied from the guest has the guest's hashes and the acceptance's binary
  windows-source  for an application whose Windows links build its committed source (table: windows_source):
                  the same archives as source-archive, extracted outside every repository, every file checked
                  against the git blob of its commit, and a manifest of the folder

Programs come from a publish, texts from a commit, archives from a commit: nothing is copied from a working tree.
Files are written only under the given application folder (windows-source: the given build folder, its manifest
beside it and the attempt folder); an earlier file that is replaced is first moved to <delivery>/.superseded.
Nothing is deleted, pushed or uploaded. Standard library only; git is used read-only (archive, show, ls-tree,
rev-parse). Design: docs/chain-rehearsal.md.
"""
from __future__ import annotations

import argparse
import ast
import fnmatch
import gzip
import hashlib
import importlib.util
import io
import json
import os
import re
import shutil
import stat
import struct
import subprocess
import sys
import tarfile
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
MANIFEST_NAME = "MANIFEST.json"
INVENTORY = "notices/package-license-inventory.json"
REVISION_TARGETS = "source/ArchiveRevisions.targets"
WINUI_PROPERTIES = ("WindowsAppSDKSelfContained=false", "PublishSingleFile=false")
LICENSE_SPEC = importlib.util.spec_from_file_location("dependency_licenses", HERE / "dependency-license-inventory.py")
licenses = importlib.util.module_from_spec(LICENSE_SPEC)
LICENSE_SPEC.loader.exec_module(licenses)
RUNTIME_SPEC = importlib.util.spec_from_file_location("runtime_notices", HERE / "runtime_notice_inventory.py")
runtime = importlib.util.module_from_spec(RUNTIME_SPEC)
RUNTIME_SPEC.loader.exec_module(runtime)
SHA256 = re.compile(r"[0-9a-f]{64}")
COMMIT = re.compile(r"[0-9a-f]{40}")
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)
REPARSE = 0x400
NOTICE_PART = re.compile(r"^(licen[cs]e|notice|third|copying|distribution-notice)", re.IGNORECASE)
BUILD_OUTPUTS = ("bin", "obj")
BLOB_ID = re.compile(r"[0-9a-f]{40}")
WALKED_UP = ("Directory.Build.props", "Directory.Build.targets", "Directory.Build.rsp", "Directory.Packages.props",
             "Directory.Solution.props", "Directory.Solution.targets", "global.json", "NuGet.Config", "nuget.config")


# ----------------------------------------------------------------------------------------- pure parts

def portable_name(value: str) -> str:
    """One relative path with forward slashes, no drive, no parent step and no trailing dot or space."""
    if (not value or value.startswith("/") or "\\" in value or ":" in value or any(ord(c) < 32 for c in value)
            or any(part in ("", ".", "..") or part.endswith((".", " ")) for part in value.split("/"))):
        raise ValueError(f"Not a portable relative path: {value!r}")
    return value


def build_manifest(entries: list[dict], identity: dict, commands: list[dict], links: list[dict]) -> dict:
    """Sort and validate the file list and attach what was built from what, with which commands.

    entries: {"path", "bytes", "sha256"} for every file under the application folder except the manifest.
    identity: application, version, commits {name: 40 hex}, sdk {"windows", "linux", ...}, tools.
    """
    seen = {}
    for entry in entries:
        name = portable_name(entry["path"])
        if name == MANIFEST_NAME:
            raise ValueError("The manifest does not list itself.")
        if name.casefold() in seen:
            raise ValueError(f"Two files differ only by case: {seen[name.casefold()]} and {name}")
        seen[name.casefold()] = name
        if type(entry["bytes"]) is not int or entry["bytes"] < 0 or not SHA256.fullmatch(entry["sha256"]):
            raise ValueError(f"Invalid size or SHA-256 for {name}")
    for name, commit in identity["commits"].items():
        if not COMMIT.fullmatch(commit or ""):
            raise ValueError(f"{name} is not a full commit id: {commit}")
    if not identity["sdk"].get("windows"):
        raise ValueError("The Windows SDK version is required.")
    files = sorted(({"path": e["path"], "bytes": e["bytes"], "sha256": e["sha256"]} for e in entries), key=lambda e: e["path"])
    return {"schema": 1, "application": identity["application"], "version": identity.get("version"),
            "commits": dict(sorted(identity["commits"].items())), "sdk": identity["sdk"], "tools": identity.get("tools", {}),
            "commands": commands, "links": links,
            "totals": {"files": len(files), "bytes": sum(e["bytes"] for e in files)}, "files": files}


def compare_manifest(manifest: dict, entries: list[dict]) -> dict:
    """What differs between the manifest and the folder as it is now. Empty lists mean the folder is the delivery."""
    recorded = {e["path"]: e for e in manifest["files"]}
    actual = {e["path"]: e for e in entries if e["path"] != MANIFEST_NAME}
    return {"missing": sorted(set(recorded) - set(actual)), "extra": sorted(set(actual) - set(recorded)),
            "changed": sorted(name for name in set(recorded) & set(actual)
                              if (recorded[name]["bytes"], recorded[name]["sha256"]) != (actual[name]["bytes"], actual[name]["sha256"]))}


def tar_commit_id(stream) -> str | None:
    """The commit `git archive` wrote into the tar's pax global header, read without extracting anything."""
    with tarfile.open(fileobj=stream, mode="r:*") as archive:
        archive.next()
        comment = archive.pax_headers.get("comment")
    return comment if comment and COMMIT.fullmatch(comment) else None


def tar_member_summary(stream, prefix: str, *, locks: dict[str, bytes] | None = None) -> dict:
    """Member count, bytes and names outside the expected prefix (must be none), again without extracting."""
    files = size = 0
    outside = []
    with tarfile.open(fileobj=stream, mode="r:*") as archive:
        for member in archive:
            if not (member.name + "/").startswith(prefix):
                outside.append(member.name)
            if member.isfile():
                files += 1
                size += member.size
                if locks is not None and member.name.startswith(prefix) and licenses.is_lockfile(member.name):
                    name = member.name[len(prefix):]
                    if name in locks:
                        raise ValueError(f"duplicate archive lock: {prefix}{name}")
                    locks[name] = archive.extractfile(member).read()
    return {"files": files, "bytes": size, "outside_prefix": outside}


def tar_file_entries(stream, prefix: str) -> dict[str, tuple[str, int]]:
    """{path under the prefix: (sha256, mode)} of every regular member, read without extracting to disk."""
    result = {}
    with tarfile.open(fileobj=stream, mode="r:*") as archive:
        for member in archive:
            # write_linux_tar emits exactly one regular file per guest path.
            if not member.name.startswith(prefix):
                raise ValueError(f"unexpected archive root for {member.name}")
            if not member.isfile():
                raise ValueError(f"expected a regular file for {member.name}")
            name = portable_name(member.name[len(prefix):])
            if name in result:
                raise ValueError(f"duplicate archive path {member.name}")
            digest = hashlib.sha256()
            reader = archive.extractfile(member)
            for chunk in iter(lambda: reader.read(1 << 20), b""):
                digest.update(chunk)
            result[name] = (digest.hexdigest(), member.mode & 0o7777)
    return result


def locked_versions(lock: dict) -> dict[str, set[str]]:
    """Package id (lower case) to every resolved version in a packages.lock.json, over all frameworks."""
    versions: dict[str, set[str]] = {}
    for dependencies in lock.get("dependencies", {}).values():
        for name, entry in dependencies.items():
            if entry.get("type", "").lower() != "project" and entry.get("resolved"):
                versions.setdefault(name.lower(), set()).add(entry["resolved"].lower())
    return versions


def notice_version_findings(lock: dict, notice_files: list[str], root: str = "LICENSES/nuget/") -> list[str]:
    """Compare `LICENSES/nuget/<package>/<version>/...` folders in a publish with the locked package versions."""
    versions, findings, seen = locked_versions(lock), [], set()
    for name in sorted(notice_files):
        if not name.startswith(root):
            continue
        parts = name[len(root):].split("/")
        if len(parts) < 3 or (parts[0], parts[1]) in seen:
            continue
        seen.add((parts[0], parts[1]))
        package, version = parts[0].lower(), parts[1].lower()
        if package not in versions:
            findings.append(f"{parts[0]} {parts[1]}: a notice is shipped but the package is not in the lock")
        elif version not in versions[package]:
            findings.append(f"{parts[0]}: notice is for {parts[1]}, the lock resolves {', '.join(sorted(versions[package]))}")
    return findings


def merge_locks(locks: list[dict]) -> dict:
    """One lock-shaped document holding every framework of several lock files."""
    merged: dict = {"dependencies": {}}
    for number, lock in enumerate(locks):
        for framework, dependencies in lock.get("dependencies", {}).items():
            merged["dependencies"][f"{number}:{framework}"] = dependencies
    return merged


def executable_kind(head: bytes) -> str:
    """Identify a published executable from its first bytes: pe-x64, elf-x64 or the reason it is neither."""
    if head[:4] == b"\x7fELF":
        if len(head) < 20 or head[4] != 2 or head[5] != 1:
            return "elf-other"
        return "elf-x64" if struct.unpack_from("<H", head, 18)[0] == 0x3E else "elf-other"
    if head[:2] == b"MZ" and len(head) >= 0x40:
        offset = struct.unpack_from("<I", head, 0x3C)[0]
        if len(head) >= offset + 6 and head[offset:offset + 4] == b"PE\0\0":
            return "pe-x64" if struct.unpack_from("<H", head, offset + 4)[0] == 0x8664 else "pe-other"
        return "mz-without-pe"
    return "unknown"


def version_commit(product_version: str | None) -> str | None:
    """The source commit the SDK appends to the informational version, as in `1.3.4+<40 hex>`."""
    if not product_version or "+" not in product_version:
        return None
    suffix = product_version.rsplit("+", 1)[1].strip().lower()
    return suffix if COMMIT.fullmatch(suffix) else None


def delivery_root_findings(root: str, repositories: list[str], synced: list[str] = ()) -> list[str]:
    """Reasons a folder may not hold the delivery: inside a repository, on a network path, or in a synced folder."""
    def normal(path: str) -> str:
        return path.replace("\\", "/").rstrip("/").lower() + "/"
    findings, target = [], normal(root)
    if root.startswith(("\\\\", "//")):
        findings.append("a network path is not this disk")
    if not re.match(r"^[a-z]:/", target):
        findings.append("an absolute drive path is required")
    for repository in repositories:
        if target.startswith(normal(repository)):
            findings.append(f"inside the repository {repository}")
    for folder in synced:
        if folder and target.startswith(normal(folder)):
            findings.append(f"inside the synced folder {folder}")
    return findings


def linux_tar_mode(name: str, executable_names: set[str]) -> int:
    """File mode for a member of the Linux tar: what the guest reported as executable stays executable."""
    return 0o755 if name in executable_names else 0o644


def parse_path_list(text: str) -> set[str]:
    """The guest's list of executable files: one path relative to the publish folder per line."""
    return {line.strip().removeprefix("./") for line in text.splitlines() if line.strip()}


def parse_sha256_list(text: str) -> dict[str, str]:
    """`sha256sum` output ("<hash>  <path>" or "<hash> *<path>") as {relative path: hash}."""
    result = {}
    for line in text.splitlines():
        match = re.fullmatch(r"([0-9a-f]{64}) [ *](.+)", line.strip())
        if match:
            name = portable_name(match.group(2).removeprefix("./"))
            if name in result:
                raise ValueError(f"Duplicate path in the guest's hash inventory: {name}")
            result[name] = match.group(1)
    return result


def linux_transport_paths(guest_paths, copied_paths, *, windows_transport: bool) -> dict[str, str]:
    """Map logical guest names to physical files, including unmatched files for inventory diagnostics."""
    if not windows_transport:
        return {name: name for name in copied_paths}
    # DrvFs can merge directory spellings. Fold paths only when both file inventories are unambiguous.
    guest_names = {name.casefold(): name for name in guest_paths}
    copy_names = {name.casefold(): name for name in copied_paths}
    if len(guest_names) != len(guest_paths) or len(copy_names) != len(copied_paths):
        raise ValueError("the Linux export contains file paths that differ only by case")
    return {guest_names.get(key, name): name for key, name in copy_names.items()}


def linux_archive_paths(copied: dict[str, str], guest: dict[str, str] | None, *, windows_transport: bool,
                        with_bound_notice: bool = False) -> dict[str, str]:
    if guest is None:
        return {name: name for name in copied}
    paths = linux_transport_paths(guest, copied, windows_transport=windows_transport)
    inventory = {name: copied[path] for name, path in paths.items()}
    # The native-image relink check separately verifies this notice added during delivery.
    if with_bound_notice and "IMAGE-NATIVE-SOURCE.md" not in guest:
        inventory.pop("IMAGE-NATIVE-SOURCE.md", None)
    if inventory != guest:
        raise ValueError("the Linux files differ from the guest's hash inventory")
    return paths


def read_linux_guest_hashes(folder: Path) -> dict[str, str] | None:
    path = folder.with_name(folder.name + ".sha256.txt")
    return parse_sha256_list(path.read_text(encoding="utf-8")) if path.is_file() else None


def export_findings(guest_hashes: dict[str, str], folder_hashes: dict[str, str], executables: set[str], exe: str,
                    expected_binary: str | None, *, windows_transport: bool = False) -> list[str]:
    """The copied folder holds exactly the guest's files with the guest's hashes, and the acceptance's binary."""
    findings = []
    if windows_transport:
        try:
            paths = linux_transport_paths(guest_hashes, folder_hashes, windows_transport=True)
        except ValueError as error:
            findings.append(str(error))
        else:
            folder_hashes = {name: folder_hashes[path] for name, path in paths.items()}
    findings += [f"missing from the copy: {name}" for name in sorted(guest_hashes.keys() - folder_hashes.keys())]
    findings += [f"not in the guest's list: {name}" for name in sorted(folder_hashes.keys() - guest_hashes.keys())]
    findings += [f"hash differs from the guest's: {name}" for name in sorted(guest_hashes.keys() & folder_hashes.keys())
                 if guest_hashes[name] != folder_hashes[name]]
    if exe not in executables:
        findings.append(f"the guest did not mark {exe} executable")
    if not expected_binary:
        findings.append("the acceptance summary records no binary hash")
    elif guest_hashes.get(exe) != expected_binary.lower():
        findings.append(f"{exe} is not the binary the acceptance ran ({guest_hashes.get(exe)} vs {expected_binary})")
    return findings


def assembly_from_log(text: str, name: str) -> str | None:
    """The application assembly an MSBuild log names on its `<name> -> <path>\\<name>.dll` line (the last one)."""
    pattern = re.compile(r"^\s*(?:\d+(?::\d+)?>)?\s*" + re.escape(name) + r" -> (?P<path>.+[\\/]" + re.escape(name)
                         + r"\.dll)\s*$", re.MULTILINE)
    found = pattern.findall(text.replace("\r\n", "\n"))
    return found[-1].strip() if found else None


def matches(name: str, patterns) -> bool:
    return any(fnmatch.fnmatch(name.casefold(), pattern.casefold()) for pattern in patterns)


def forbidden_findings(paths: list[str], patterns) -> list[str]:
    """Files or folders (relative paths, folders included) whose name matches a forbidden pattern."""
    return [f"must not be delivered: {path}" for path in sorted(paths) if matches(path.rsplit("/", 1)[-1], patterns)]


def is_notice(path: str) -> bool:
    return any(NOTICE_PART.match(part) or part.casefold() in ("notices", "licenses") for part in path.split("/"))


def programs(app: dict) -> list[dict]:
    """The program folders of one application: Windows GUI, Windows and Linux command line, any extra publish."""
    name, exe = app["name"], app["exe"]
    result = [{"id": "gui", "folder": f"{name}-GUI", "platform": "win-x64", "exe": f"{exe}.exe", "notices": "gui"},
              {"id": "cli", "folder": f"{name}-CLI", "platform": "win-x64", "exe": f"{exe}.exe", "notices": "every"},
              {"id": "linux", "folder": f"{name}-CLI", "platform": "linux-x64", "exe": exe, "notices": "every"}]
    result += [{"id": extra["id"], "folder": extra["name"], "platform": "win-x64", "exe": f"{extra['exe']}.exe",
                "notices": None, "project": extra["project"], "texts": extra.get("texts", [])} for extra in app.get("extra", [])]
    return result


def promised_notices(app: dict, program: dict, *, assembled: bool = True) -> list[str]:
    """The notices a program folder must hold; an extra publish gets its texts from `assemble` (BMT's workflow copies them)."""
    if program["notices"] is None:
        return list(program.get("texts", [])) if assembled else []
    promised = list(app["notices"]["every"])
    if program["notices"] == "gui":
        promised += app["notices"]["gui"]
    return promised


def missing_promised_notices(app: dict, program: dict, present: list[str] | set[str],
                             *, assembled: bool = True) -> list[str]:
    """Use Windows path comparison for Windows publishes and preserve the inventoried filenames."""
    expected = promised_notices(app, program, assembled=assembled)
    if program["platform"] == "win-x64":
        folded = {name.casefold() for name in present}
        return [name for name in expected if name.casefold() not in folded]
    return [name for name in expected if name not in present]


def shared_archive_paths(app: dict) -> list[str]:
    """The common Shared inputs and any additions selected for this rehearsal's pinned tree."""
    conditional = app.get("shared_include_if_present", {})
    return [*app.get("shared_include", []), *(conditional["paths"] if conditional.get("active") else [])]


def archive_plan(app: dict, commits: dict, tree: str) -> list[dict]:
    """The source archives of one application: all share the prefix <Name>-<commit8>/ so they unpack into one tree."""
    name, c8 = app["name"], commits["application"][:8]
    prefix = f"{name}-{c8}/"
    result = [{"tag": "application", "repository": tree, "commit": commits["application"], "prefix": prefix,
               "file": f"source/{name}-{c8}.tar.gz", "exclude": list(app.get("source_exclude", []))},
              {"tag": "shared", "repository": f"{tree}/shared/Multitool.Shared", "commit": commits["shared"],
               "prefix": f"{prefix}shared/Multitool.Shared/", "file": f"source/{name}-{c8}.shared-{commits['shared'][:8]}.tar.gz",
               "include": shared_archive_paths(app)}]
    for legacy in app.get("legacy_submodules", []):
        tag = legacy["tag"]
        result.append({"tag": tag, "repository": f"{tree}/{legacy['path']}", "commit": commits[tag],
                       "prefix": f"{prefix}{legacy['path']}/", "file": f"source/{name}-{c8}.{tag}-{commits[tag][:8]}.tar.gz"})
    return result


def archive_pathspecs(item: dict) -> list[str]:
    """The pathspec arguments after the commit: none, or the included paths (else the whole tree) less each path the
    table leaves out."""
    included, excluded = item.get("include") or [], item.get("exclude") or []
    if not included and not excluded:
        return []
    return ["--", *(included or ["."]), *(f":(exclude){path}" for path in excluded)]


def committed_list(text: str, name: str) -> list[str] | None:
    """The tuple or list of strings a Python file assigns to `name` at module level, read with ast: the file never runs."""
    for node in ast.parse(text).body:
        if isinstance(node, ast.Assign) and any(isinstance(target, ast.Name) and target.id == name for target in node.targets):
            try:
                value = ast.literal_eval(node.value)
            except ValueError:
                return None
            if isinstance(value, (tuple, list)) and all(isinstance(item, str) for item in value):
                return list(value)
            return None
    return None


def source_list_findings(app: dict, text: str) -> list[str]:
    """The table's source lists against the lists of the application's own committed source archiver."""
    lists, findings = app.get("source_lists") or {}, []
    checks = [("source_exclude", lists.get("exclude"), app.get("source_exclude", [])),
              ("shared_include", lists.get("shared_include"), app.get("shared_include", []))]
    conditional = app.get("shared_include_if_present", {})
    if conditional.get("active"):
        checks.append(("shared_include_if_present", conditional["source_list"], conditional["paths"]))
    for key, name, expected in checks:
        if not name:
            continue
        committed = committed_list(text, name)
        if committed is None:
            findings.append(f"{lists['file']} assigns no list of strings to {name}")
            continue
        table_only = sorted(set(expected) - set(committed))
        file_only = sorted(set(committed) - set(expected))
        if table_only or file_only:
            findings.append(f"{key} differs from {name} in {lists['file']}: only in the table {table_only}, "
                            f"only in the file {file_only}")
    return findings


def git_blob_id(data: bytes) -> str:
    """The id git gives these bytes as a blob (SHA-1 object format), as `git hash-object` prints it."""
    return hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest()


def windows_source_name(app: dict, head: str) -> str:
    """The build folder of an application that builds its committed archive: <key>-<first 12 digits of the commit>."""
    return f"{app['key']}-{head[:12]}"


def pathspec_selects(path: str, include=(), exclude=()) -> bool:
    """Whether the table's pathspecs of one archive select a path: under an included path (any path without one) and
    under no excluded one. A pathspec is a path or a glob, as the table writes them."""
    def under(patterns) -> bool:
        return any(path == item or path.startswith(item.rstrip("/") + "/") or fnmatch.fnmatchcase(path, item)
                   for item in patterns)
    return (not include or under(include)) and not under(exclude or ())


def archive_files(stream, item: dict, root_prefix: str) -> tuple[list[dict], list[str]]:
    """The regular files of one planned archive, read without extracting: path in the build folder, path in its own
    repository, bytes, part and commit. A member that is not a folder or a regular file, a name outside the prefix,
    a name that is not portable or one the table's pathspecs do not select is a finding."""
    rows, findings = [], []
    with tarfile.open(fileobj=stream, mode="r:*") as archive:
        for member in archive:
            if member.isdir():
                continue
            if not member.isfile():
                findings.append(f"{item['file']}: {member.name} is not a regular file")
                continue
            if not member.name.startswith(item["prefix"]) or not item["prefix"].startswith(root_prefix):
                findings.append(f"{item['file']}: {member.name} is outside {item['prefix']}")
                continue
            inner = member.name[len(item["prefix"]):]
            try:
                portable_name(inner)
            except ValueError:
                findings.append(f"{item['file']}: not a portable path: {member.name!r}")
                continue
            if not pathspec_selects(inner, item.get("include") or (), item.get("exclude") or ()):
                findings.append(f"{item['file']}: {inner} is not selected by the table's pathspecs")
                continue
            rows.append({"path": member.name[len(root_prefix):], "source_path": inner, "bytes": member.size,
                         "part": item["tag"], "commit": item["commit"]})
    return rows, findings


def windows_source_manifest(app: dict, commits: dict, root: str, plan: list[dict], rows: list[dict]) -> dict:
    """The build folder's manifest: every file with its bytes, git blob id and source commit, and the totals. It holds
    nothing that changes from one attempt to the next, so the same folder always gives the same manifest."""
    files = sorted(({"path": row["path"], "bytes": row["bytes"], "blob": row["blob"], "commit": row["commit"],
                     "part": row["part"]} for row in rows), key=lambda row: row["path"])
    parts = {}
    for row in files:
        total = parts.setdefault(row["part"], {"files": 0, "bytes": 0})
        total["files"] += 1
        total["bytes"] += row["bytes"]
    return {"schema": 1, "application": app["name"], "key": app["key"], "root": root,
            "commits": dict(sorted(commits.items())),
            "parts": [{"part": item["tag"], "commit": item["commit"], "include": list(item.get("include") or []),
                       "exclude": list(item.get("exclude") or [])} for item in plan],
            "totals": {"files": len(files), "bytes": sum(row["bytes"] for row in files), "parts": parts}, "files": files}


def required_parts(app: dict, commits: dict) -> list[str]:
    name = app["name"]
    parts = [f"{p['folder']}/{p['platform']}/{p['exe']}" for p in programs(app)]
    parts += [f"{name}-CLI/{name}-linux-x64.tar.gz", "README.md", "NOTICES.md", "source/APPLICATION-SOURCE.md",
              "relink/RELINK.md", INVENTORY, REVISION_TARGETS, *app["texts"]]
    parts += [item["file"] for item in archive_plan(app, commits, "")]
    return parts


def root_entry_findings(names: list[str], expected: list[str], superseded: str = ".superseded") -> tuple[list[str], list[str]]:
    failures = [f"missing at the delivery root: {name}" for name in expected if name not in names]
    failures += [f"not expected at the delivery root: {name}" for name in sorted(names) if name not in expected and name != superseded]
    notes = [f"{superseded}/ holds earlier attempts: remove it by hand before any handover"] if superseded in names else []
    return failures, notes


def application_source_text(app: dict, identity: dict, table: dict) -> str:
    commits, name = identity["commits"], app["name"]
    archives = archive_plan(app, commits, "")
    c8 = commits["application"][:8]
    lines = [f"# Source of {name}", "",
             "Made with `git archive` from the exact commits below (tracked files only, line endings as committed: "
             "`-c core.autocrlf=false -c core.eol=lf`). No working tree was copied.", "",
             "| Part | Commit | Archive |", "| --- | --- | --- |"]
    lines += [f"| {item['tag']} | {item['commit']} | {item['file'].split('/', 1)[1]} |" for item in archives]
    excluded = [path for item in archives for path in item.get("exclude") or []]
    if excluded:
        lines += ["", "## Left out", "",
                  "By the owner's answer of November 24, 2026 (licensing question 5), these paths of the application's "
                  "repository are not in its archive and are not offered with this delivery; the repository keeps "
                  "them, and tests that read them cannot run from the archive:", ""]
        lines += [f"- `{path}`" for path in excluded]
    included = [path for item in archives for path in item.get("include") or []]
    if included:
        lines += ["", "## Shared paths", "",
                  f"The Shared archive holds only the paths {name}'s own source archiver names as its build inputs "
                  "(the rest of Shared is not part of this application's source):", ""]
        lines += [f"- `{path}`" for path in included]
    lines += ["", "## Unpack", "", "All archives share the prefix "
              f"`{name}-{c8}/`; unpacked into one folder they give the tree a recursive checkout gives"
              + (", less the paths left out above" if excluded else "")
              + (" and with only the Shared paths above." if included else "."), "", "```",
              f"mkdir {name}-src"]
    lines += [f"tar -xzf {item['file'].split('/', 1)[1]} -C {name}-src" for item in archives]
    lines += ["```", "", "## Windows rebuild", "",
              f"Use PowerShell with .NET SDK {identity['sdk']['windows']}. Keep `ArchiveRevisions.targets` "
              "beside the archives. It assigns the original revision of each project when Git metadata is absent.",
              "", "```powershell", f"Set-Location {name}-src/{name}-{c8}",
              f"dotnet restore {app['solution']} --locked-mode --configfile NuGet.Config -p:Configuration=Release -p:AnalyzerProfile=Full"]
    if "ddxconv" in commits:
        lines.append("dotnet restore src/DDXConv/DDXConv/DDXConv.csproj --runtime win-x64 --locked-mode "
                     "--configfile NuGet.Config -p:Configuration=Release -p:AnalyzerProfile=Full")
    lines += ["$stamp = @(", '    "-p:CustomAfterMicrosoftCommonTargets=$((Resolve-Path ../../ArchiveRevisions.targets).Path)"',
              '    "-p:MultitoolArchiveRoot=$PWD"', f"    '-p:MultitoolAppRevision={commits['application']}'",
              f"    '-p:MultitoolSharedRevision={commits['shared']}'"]
    if "ddxconv" in commits:
        lines.append(f"    '-p:MultitoolDdxRevision={commits['ddxconv']}'")
    lines.append(")")
    for program in programs(app):
        if program["platform"] != "win-x64":
            continue
        cli = program["id"] == "cli"
        framework = "net10.0" if cli else app["gui_framework"]
        properties = app.get("cli_properties", []) if cli else WINUI_PROPERTIES
        args = "".join(f" -p:{prop}" for prop in [*app.get("properties", []), *properties])
        lines.append(f"dotnet publish {program.get('project', app['project'])} -c Release -f {framework} "
                     f"-r win-x64 --self-contained --no-restore -p:RestoreLockedMode=true -p:AnalyzerProfile=Full "
                     f"@stamp{args} -o out/{program['folder']}/win-x64")
    lines += ["```", "", "Keep each GUI publish directory intact. These commands include .NET and use the "
              "separately installed Windows App Runtime for WinUI.", ""]
    lines += linux_rebuild_lines(app, identity)
    return "\n".join(lines)


def linux_rebuild_lines(app: dict, identity: dict) -> list[str]:
    """Rebuild the portable CLI from the same source archives with per-project revision stamps."""
    name, project = app["name"], app["project"]
    commits = identity["commits"]
    sdk = identity["sdk"].get("linux")
    technology = f".NET SDK {sdk}" if sdk else "the SDK selected by global.json"
    lines = ["## Linux x64 CLI rebuild", "",
             f"Use Bash with {technology} on Linux x64. Unpack a fresh copy on a Linux filesystem using the commands "
             "above. Start in the source folder alongside the archives and keep `ArchiveRevisions.targets` there. "
             "Windows targeting lets NuGet restore the full locked project graph. The publish builds only the portable CLI.",
             "", "```bash", "(", "set -euo pipefail", f"cd {name}-src/{name}-{commits['application'][:8]}",
             'common=(-m:1 -nodeReuse:false -p:Configuration=Release -p:EnableWindowsTargeting=true',
             '        -p:AnalyzerProfile=Full -p:UseSharedCompilation=false -p:BuildInParallel=false)',
             f'dotnet restore {project} --locked-mode --configfile NuGet.Config "${{common[@]}}" -p:RestoreAdditionalProjectSources=',
             'publish=("-p:CustomAfterMicrosoftCommonTargets=$PWD/../../ArchiveRevisions.targets"',
             '         "-p:MultitoolArchiveRoot=$PWD"',
             f'         -p:MultitoolAppRevision={commits["application"]}',
             f'         -p:MultitoolSharedRevision={commits["shared"]}',
             '         "-p:CompilerResponseFile=$PWD/shared/Multitool.Shared/build/compiler-serial.rsp")']
    if "ddxconv" in commits:
        lines.append(f'publish+=(-p:MultitoolDdxRevision={commits["ddxconv"]} -p:BuildTestsOnly=true)')
    if app["key"] in ("bmt", "otv"):
        lines.append("publish+=(-p:PublishSingleFile=true)")
    output = f"out/{name}-CLI/linux-x64"
    lines += [f'dotnet publish {project} -f net10.0 -r linux-x64 --self-contained true --no-restore '
              f'"${{common[@]}}" "${{publish[@]}}" -o {output}', ")", "```", "",
              f"Keep the entire `{output}/` directory, including the native libraries next to `{app['exe']}`.", ""]
    return lines


def relink_text(app: dict, identity: dict, bound: bool, table: dict) -> str:
    materials = table["delivery"]["materials_folder"]
    lines = [f"# What can be rebuilt or relinked in {app['name']}", "",
             "## 1. The native image library", "",
             "Magick.NET 15.0.0 ships its native library beside each program (`Magick.Native-Q16-x64.dll` on Windows, "
             "`Magick.Native-Q16-x64.dll.so` on Linux)."]
    if bound:
        lines += [f"The material set to rebuild and relink it is in `{materials}/`; `{table['delivery']['binding_sidecar']}` "
                  "beside each program names the exact files it is bound to (native_image_delivery.py)."]
    else:
        lines += ["The material set was not supplied to this rehearsal (it is not on this disk), so no binding is present."]
    lines += ["", "## 2. LGPL code compiled into the program", ""]
    if app.get("relink_sources"):
        lines += ["Rebuild the program from `source/` (see `source/APPLICATION-SOURCE.md`) after changing these files:", ""]
        lines += [f"- `{path}`" for path in app["relink_sources"]]
    else:
        lines += ["None."]
    if app["key"] == "bmt":
        lines += ["", "## 3. The General MIDI bank", "",
                  "GeneralUser-GS ships as separate files under `GeneralUser-GS/` with its own licence; nothing to relink."]
    return "\n".join(lines) + "\n"


def readme_text(app: dict, identity: dict) -> str:
    name, exe, commits = app["name"], app["exe"], identity["commits"]
    lines = [f"# {name}", "", f"Version: {identity.get('version') or 'not set in the project'}. "
             f"Commit {commits['application']}; Shared {commits['shared']}"
             + "".join(f"; {tag} {commit}" for tag, commit in commits.items() if tag not in ("application", "shared")) + ".",
             f"Built with the .NET SDK {identity['sdk']['windows']} on Windows and {identity['sdk'].get('linux') or 'not recorded'} "
             "in the Linux guest.", "",
             "Keep each Windows program in its own folder. The GUI programs require the Windows App Runtime "
             "on the machine. These Windows publishes include .NET.", "", "| Folder | What it is |", "| --- | --- |",
             f"| `{name}-GUI/win-x64/` | Windows program with its window: run `{exe}.exe` |",
             f"| `{name}-CLI/win-x64/` | Windows command line: `{exe}.exe` |",
             f"| `{name}-CLI/linux-x64/` and `{name}-CLI/{name}-linux-x64.tar.gz` | Linux command line; unpack the tar "
             f"(`tar -xzf {name}-linux-x64.tar.gz`) to keep the executable bit, then run `./{name}-linux-x64/{exe}` |"]
    lines += [f"| `{extra['name']}/win-x64/` | {extra['name']} (Windows) |" for extra in app.get("extra", [])]
    lines += ["| `source/` | The source archives and `APPLICATION-SOURCE.md` (how to unpack and rebuild) |",
              "| `NOTICES.md`, `notices/` | Every notice file in the programs, and the package licence inventory |",
              "| `relink/RELINK.md` | What can be rebuilt or relinked, from which files |",
              "| `MANIFEST.json` | File sizes, SHA-256 hashes and recorded build commands |", ""]
    return "\n".join(lines)


def notices_text(app: dict, listing: dict[str, list[tuple[str, int, str]]], findings: list[str],
                 notes: list[str], report: dict) -> str:
    """List the delivered notices and distinguish source lock coverage from runtime contents."""
    lines = [f"# Notices of {app['name']}", "",
             "Each program carries its own notices. The tables below identify the files included with each program.", "",
             f"See [included runtime packs]({runtime.INDEX}) for each program's runtime versions and exact package "
             "texts, including runtime dependencies that are absent from source lockfiles.", "",
             "## Source dependencies", "",
             f"The [package inventory]({INVENTORY}) covers {len(report['packages'])} package versions across "
             f"{len(report['lockfiles'])} archived lockfiles. This includes development and test dependencies. "
             "A lockfile entry alone does not establish that a package ships in the program.", ""]
    pending = [p for p in report["packages"] if p["metadata"]["status"] != "declared"]
    if pending:
        lines += ["### Declarations to review", "", "| Package | Evidence | Lockfiles |", "| --- | --- | --- |"]
        labels = {"legacyUrlOnly": "Licence URL only", "metadataUnavailable": "Package metadata unavailable",
                  "invalidMetadata": "Invalid package metadata", "licenseUnavailable": "No licence declaration",
                  "licenseFileUnavailable": "Referenced licence file unavailable"}
        for package in pending:
            paths = sorted({f"`{use['root']}/{use['lockfile']}`" for use in package["uses"]})
            status = package["metadata"]["status"]
            lines.append(f"| {package['name']} {package['version']} | {labels.get(status, status)} | {', '.join(paths)} |")
        lines.append("")
    for folder, files in listing.items():
        lines += [f"## {folder}", "", "| File | Bytes | SHA-256 |", "| --- | ---: | --- |"]
        lines += [f"| {path} | {size:,} | {digest[:16]} |" for path, size, digest in files] or ["| (none) | | |"]
        lines.append("")
    lines += ["## Findings", ""] + ([f"- {item}" for item in findings] or ["- none"])
    lines += ["", "## Notes (recorded, not failures)", ""] + ([f"- {item}" for item in notes] or ["- none"]) + [""]
    return "\n".join(lines)


def archive_locks(root: Path, plan: list[dict], failures: list[str]) -> list[tuple[str, str, bytes]]:
    """Validate source archives and read their exact lockfiles, including filtered Shared and legacy inputs."""
    inputs = []
    for item in plan:
        path = root / item["file"]
        if not path.is_file():
            failures.append(f"missing source archive: {item['file']}")
            continue
        with path.open("rb") as stream:
            commit = tar_commit_id(stream)
        if commit != item["commit"]:
            failures.append(f"{item['file']} holds commit {commit}, not {item['commit']}")
        locks = {}
        with path.open("rb") as stream:
            summary = tar_member_summary(stream, item["prefix"], locks=locks)
        if summary["outside_prefix"]:
            failures.append(f"{item['file']}: {len(summary['outside_prefix'])} members outside {item['prefix']}")
        inputs.extend((item["tag"], name, locks[name]) for name in sorted(locks))
    return inputs


def inventory_findings(path: Path, inputs: list[tuple[str, str, bytes]]) -> list[str]:
    """Reproduce the coverage of the package report without relying on the packager's NuGet cache."""
    expected = licenses.inventory_from_locks(inputs)
    actual = json.loads(path.read_bytes())
    if not isinstance(actual, dict) or actual.get("lockfiles") != expected["lockfiles"]:
        return ["package inventory lock paths or hashes differ from the source archives"]
    packages = actual.get("packages")
    if not isinstance(packages, list) or not all(isinstance(p, dict) and isinstance(p.get("metadata"), dict)
                                                and p["metadata"].get("status") for p in packages):
        return ["package inventory has missing metadata records"]
    if [{k: v for k, v in p.items() if k != "metadata"} for p in packages] != expected["packages"]:
        return ["package inventory identities or uses differ from the source archives"]
    return []


def check_application(root: Path, app: dict, table: dict, identity: dict, *, locks: dict | None = None,
                      binding_check=None) -> dict:
    """The checks of 2.7 on one application folder. Reads files only; `binding_check` runs the binding tool's check."""
    failures, notes = [], []
    entries, folders, links = walk(root)
    by_path = {entry["path"]: entry for entry in entries}
    manifest_path = root / MANIFEST_NAME
    manifest = json.loads(manifest_path.read_text(encoding="utf-8")) if manifest_path.is_file() else None
    if manifest is None:
        failures.append("MANIFEST.json is missing")
    else:
        difference = compare_manifest(manifest, entries)
        failures += [f"{kind} since the manifest: {path}" for kind in ("missing", "extra", "changed") for path in difference[kind]]
        if manifest.get("commits") != dict(sorted(identity["commits"].items())):
            failures.append(f"the manifest's commits {manifest.get('commits')} are not the ones the links ran on")
    for part in required_parts(app, identity["commits"]):
        if part not in by_path:
            failures.append(f"required part missing: {part}")
        elif by_path[part]["bytes"] == 0:
            failures.append(f"required part empty: {part}")
    name, exe = app["name"], app["exe"]
    linux_prefix = f"{name}-CLI/linux-x64/"
    linux_copy = {path[len(linux_prefix):]: entry["sha256"] for path, entry in by_path.items()
                  if path.startswith(linux_prefix)}
    linux_hashes = linux_copy
    try:
        guest_hashes = read_linux_guest_hashes(root / linux_prefix)
        if guest_hashes is not None:
            paths = linux_archive_paths(linux_copy, guest_hashes, windows_transport=os.name == "nt",
                                        with_bound_notice=True)
            linux_hashes = {name: linux_copy[path] for name, path in paths.items()}
    except ValueError as error:
        failures.append(f"{linux_prefix}: {error}")
    for program in programs(app):
        path = f"{program['folder']}/{program['platform']}/{program['exe']}"
        if path in by_path:
            with (root / path).open("rb") as stream:
                kind = executable_kind(stream.read(4096))
            wanted = "elf-x64" if program["platform"] == "linux-x64" else "pe-x64"
            if kind != wanted:
                failures.append(f"{path} is {kind}, not {wanted}")
        prefix = f"{program['folder']}/{program['platform']}/"
        present = set(linux_hashes) if prefix == linux_prefix else {path[len(prefix):] for path in by_path if path.startswith(prefix)}
        failures += [f"{prefix}{name}: a promised notice is missing"
                     for name in missing_promised_notices(app, program, present)]
        if locks is not None and program.get("notices"):
            notes += [f"{prefix}: {item}" for item in notice_version_findings(locks, sorted(present))]
    try:
        inputs = archive_locks(root, archive_plan(app, identity["commits"], ""), failures)
        if INVENTORY in by_path:
            failures += inventory_findings(root / INVENTORY, inputs)
    except (ValueError, tarfile.TarError, OSError) as error:
        failures.append(f"source archive inventory: {error}")
    tar_path = f"{name}-CLI/{name}-linux-x64.tar.gz"
    if tar_path in by_path:
        try:
            with (root / tar_path).open("rb") as stream:
                members = tar_file_entries(stream, f"{name}-linux-x64/")
        except (OSError, EOFError, ValueError, tarfile.TarError) as error:
            failures.append(f"{tar_path}: {error}")
        else:
            if {path: value[0] for path, value in members.items()} != linux_hashes:
                failures.append(f"{tar_path} does not hold exactly the files of {linux_prefix} with their hashes")
            if members.get(exe, ("", 0))[1] != 0o755:
                failures.append(f"{tar_path}: {exe} does not have mode 755")
            mode_list = root / f"{name}-CLI/linux-x64.executables.txt"
            if mode_list.is_file():
                executables = parse_path_list(mode_list.read_text(encoding="utf-8"))
                if (executables - members.keys()
                        or any(mode != linux_tar_mode(path, executables) for path, (_, mode) in members.items())):
                    failures.append(f"{tar_path} does not preserve the guest's executable modes")
    everywhere = table["delivery"]["forbidden_everywhere"]
    failures += forbidden_findings([*folders, *by_path], [*everywhere, *app.get("forbidden", [])])
    failures += [f"a link or reparse point: {path}" for path in links]
    inventory = root / table["delivery"]["materials_folder"] / "inventory-provenance.json"
    if inventory.is_file():
        if binding_check is None:
            failures.append("the binding was not checked")
        else:
            ok, message = binding_check(root)
            if not ok:
                failures.append(f"native_image_delivery.py check: {message}")
    else:
        notes.append("relink materials absent: the native image library is not bound in this folder")
    return {"failures": failures, "notes": notes, "files": len(entries), "bytes": sum(e["bytes"] for e in entries)}


# ------------------------------------------------------------------------------------- file system

def file_sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def is_link(path: Path) -> bool:
    info = path.lstat()
    return stat.S_ISLNK(info.st_mode) or bool(getattr(info, "st_file_attributes", 0) & REPARSE)


def walk(root: Path, *, skip: tuple[str, ...] = ()) -> tuple[list[dict], list[str], list[str]]:
    """Every regular file (path, bytes, sha256), every folder and every link under root; links are not followed."""
    entries, folders, links = [], [], []
    for current, names, files in os.walk(root):
        current_path = Path(current)
        kept = []
        for name in sorted(names):
            path = current_path / name
            relative = path.relative_to(root).as_posix()
            if relative in skip:
                continue
            if is_link(path):
                links.append(relative)
                continue
            folders.append(relative)
            kept.append(name)
        names[:] = kept
        for name in sorted(files):
            path = current_path / name
            relative = path.relative_to(root).as_posix()
            if is_link(path):
                links.append(relative)
                continue
            entries.append({"path": relative, "bytes": path.stat().st_size, "sha256": file_sha256(path)})
    return entries, folders, links


def file_blob_id(path: Path) -> str:
    """git_blob_id of a file's bytes, read in pieces."""
    path = Path(path)
    digest = hashlib.sha1(b"blob %d\0" % path.stat().st_size)
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def files_under(root: Path) -> list[tuple[str, bool]]:
    """(relative path, is a link) of every file under root, without hashing; a linked folder is listed, not entered."""
    result = []
    for current, names, files in os.walk(root):
        base = Path(current)
        kept = []
        for name in sorted(names):
            if is_link(base / name):
                result.append(((base / name).relative_to(root).as_posix(), True))
            else:
                kept.append(name)
        names[:] = kept
        result += [((base / name).relative_to(root).as_posix(), is_link(base / name)) for name in sorted(files)]
    return result


def walked_up_findings(folder: Path, checkout: Path) -> list[str]:
    """Files MSBuild, the SDK or NuGet look for in the folders above a build, in the folders above the build folder
    that are not also above the producing checkout (a build of the checkout already sees the shared ones)."""
    above = {str(path).casefold() for path in Path(checkout).resolve().parents}
    findings = []
    for parent in Path(folder).resolve().parents:
        if str(parent).casefold() in above:
            break
        findings += [f"{parent / name} would be read by the build" for name in WALKED_UP if (parent / name).exists()]
    return findings


def is_build_output(relative: str) -> bool:
    """A file the build writes: anything in a bin or obj folder."""
    return any(part.casefold() in BUILD_OUTPUTS for part in relative.split("/")[:-1])


def verify_build_tree(root: Path, rows: list[dict], blobs: dict[str, dict[str, tuple[str, str]]]) -> list[str]:
    """Every row's file is in the folder and is, byte for byte, the blob its commit records for its path; every other
    file lies in a bin or obj folder (what the build writes there). `blobs` is {part: {path: (mode, blob id)}} from
    git ls-tree of each part's commit. Each row gets its blob id."""
    findings, listed = [], {row["path"].casefold() for row in rows}
    for row in rows:
        recorded = blobs.get(row["part"], {}).get(row["source_path"])
        if recorded is None or not BLOB_ID.fullmatch(recorded[1]):
            findings.append(f"not a file of {row['part']} at {row['commit'][:12]}: {row['source_path']}")
            continue
        row["blob"] = recorded[1]
        path = root.joinpath(*row["path"].split("/"))
        if not path.is_file() or is_link(path):
            findings.append(f"missing: {row['path']}")
        elif path.stat().st_size != row["bytes"] or file_blob_id(path) != recorded[1]:
            findings.append(f"not the git blob {recorded[1]}: {row['path']}")
    for relative, linked in files_under(root):
        if linked:
            findings.append(f"a link or reparse point: {relative}")
        elif relative.casefold() not in listed and not is_build_output(relative):
            findings.append(f"not from the archives: {relative}")
    return findings


def extract_files(stream, item: dict, root_prefix: str, root: Path) -> int:
    """Write the regular files of one archive under root. A file is created, never replaced; call only after
    archive_files found nothing to refuse."""
    count = 0
    with tarfile.open(fileobj=stream, mode="r:*") as archive:
        for member in archive:
            if not member.isfile() or not member.name.startswith(item["prefix"]):
                continue
            relative = portable_name(member.name[len(root_prefix):])
            path = root.joinpath(*relative.split("/"))
            path.parent.mkdir(parents=True, exist_ok=True)
            reader = archive.extractfile(member)
            with path.open("xb") as out:
                shutil.copyfileobj(reader, out, 1 << 20)
            count += 1
    return count


def move_aside(target: Path, delivery_root: Path, tag: str) -> Path | None:
    """Move an earlier output into <delivery>/.superseded with the same relative path; never delete, never replace."""
    target, delivery_root = Path(target), Path(delivery_root)
    if not target.exists() or (target.is_dir() and not any(target.iterdir())):
        return None
    relative = target.relative_to(delivery_root)
    aside = delivery_root / ".superseded" / relative.parent / f"{relative.name}-before-{tag}"
    if aside.exists():
        raise SystemExit(f"Refusing to replace an earlier superseded entry: {aside}")
    aside.parent.mkdir(parents=True, exist_ok=True)
    os.replace(target, aside)
    return aside


def place_bytes(path: Path, data: bytes, delivery_root: Path, tag: str) -> str:
    """Write one generated file; an existing different one is moved aside first, an identical one is kept."""
    if path.is_file() and path.read_bytes() == data:
        return "unchanged"
    moved = move_aside(path, delivery_root, tag) if path.exists() else None
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("xb") as stream:
        stream.write(data)
    return "replaced" if moved else "written"


def write_linux_tar(folder: Path, executables: set[str], out: Path, prefix: str, mtime: int, *,
                    guest_hashes: dict[str, str] | None = None, windows_transport: bool = False,
                    with_bound_notice: bool = False) -> dict:
    """Pack the Linux publish with the guest's modes (755 for its executables, 644 for the rest); same bytes every time."""
    entries, _, links = walk(folder)
    if links:
        raise ValueError(f"links in the Linux publish: {links}")
    by_path = {entry["path"]: entry for entry in entries}
    names = linux_archive_paths({path: entry["sha256"] for path, entry in by_path.items()}, guest_hashes,
                                windows_transport=windows_transport, with_bound_notice=with_bound_notice)
    if guest_hashes is not None and executables - names.keys():
        raise ValueError("the Linux executable list names files absent from the guest's hash inventory")
    with out.open("xb") as raw:
        with gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=0) as packed:
            with tarfile.open(fileobj=packed, mode="w", format=tarfile.PAX_FORMAT) as archive:
                for name, path in sorted(names.items()):
                    item = tarfile.TarInfo(prefix + name)
                    entry = by_path[path]
                    item.size, item.mtime = entry["bytes"], mtime
                    item.mode = linux_tar_mode(name, executables)
                    item.uid = item.gid = 0
                    item.uname = item.gname = ""
                    with (folder / path).open("rb") as stream:
                        archive.addfile(item, stream)
    return {"files": len(entries), "executables": sorted(executables & names.keys())}


def synced_folders() -> list[str]:
    """Folders a sync client copies off the machine, as the environment names them."""
    return sorted({value for name, value in os.environ.items()
                   if name.upper() in ("ONEDRIVE", "ONEDRIVECONSUMER", "ONEDRIVECOMMERCIAL") and value})


def disk_findings(root: str) -> list[str]:
    """The two reads of the disk (2.8): a fixed local drive, and no link, checkout or package cache on the way."""
    findings, path = [], Path(root)
    if os.name == "nt" and re.match(r"^[A-Za-z]:", root):
        import ctypes
        kind = ctypes.windll.kernel32.GetDriveTypeW(f"{root[0]}:\\")
        if kind != 3:
            findings.append(f"drive {root[0]}: is not a fixed local disk (type {kind})")
    for current in (path, *path.parents):
        if current.name.casefold() == ".nuget":
            findings.append(f"under a .nuget folder: {current}")
        if current.exists():
            if is_link(current) and current != Path(current.anchor):
                findings.append(f"reached through a link or reparse point: {current}")
            if (current / ".git").exists():
                findings.append(f"under a folder with a .git: {current}")
    return findings


def product_version(path: Path) -> str | None:
    """The ProductVersion string of a Windows file's version resource (version.dll); None if there is none."""
    if os.name != "nt":
        return None
    import ctypes
    from ctypes import wintypes
    version = ctypes.WinDLL("version")
    version.GetFileVersionInfoSizeW.argtypes = [wintypes.LPCWSTR, ctypes.POINTER(wintypes.DWORD)]
    version.GetFileVersionInfoSizeW.restype = wintypes.DWORD
    version.GetFileVersionInfoW.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, ctypes.c_void_p]
    version.GetFileVersionInfoW.restype = wintypes.BOOL
    version.VerQueryValueW.argtypes = [ctypes.c_void_p, wintypes.LPCWSTR, ctypes.POINTER(ctypes.c_void_p),
                                       ctypes.POINTER(wintypes.UINT)]
    version.VerQueryValueW.restype = wintypes.BOOL
    size = version.GetFileVersionInfoSizeW(str(path), None)
    if not size:
        return None
    buffer = ctypes.create_string_buffer(size)
    if not version.GetFileVersionInfoW(str(path), 0, size, buffer):
        return None
    pointer, length = ctypes.c_void_p(), wintypes.UINT()
    translations = [(0x0409, 0x04B0), (0x0000, 0x04B0)]
    if version.VerQueryValueW(buffer, "\\VarFileInfo\\Translation", ctypes.byref(pointer), ctypes.byref(length)) and length.value >= 4:
        raw = ctypes.string_at(pointer.value, length.value)
        translations = [struct.unpack_from("<HH", raw, index) for index in range(0, length.value - 3, 4)] + translations
    for language, codepage in translations:
        key = f"\\StringFileInfo\\{language:04x}{codepage:04x}\\ProductVersion"
        if version.VerQueryValueW(buffer, key, ctypes.byref(pointer), ctypes.byref(length)) and length.value:
            return ctypes.wstring_at(pointer.value, length.value).rstrip("\0")
    return None


# -------------------------------------------------------------------------------------- run context

def read_json(path: Path, default=None):
    path = Path(path)
    return json.loads(path.read_text(encoding="utf-8-sig")) if path.is_file() else default


def write_evidence(path: str | None, value: dict) -> None:
    if path:
        target = Path(path)
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8", newline="\n")


def app_entry(table: dict, key: str) -> dict:
    for app in table["apps"]:
        if app["key"] == key:
            return app
    raise SystemExit(f"Unknown application key: {key}")


def run_data(run_root: str) -> tuple[dict, dict, dict]:
    run = Path(run_root)
    return read_json(run / "context.json", {}), read_json(run / "state.json", {"records": {}}), read_json(run / "observations.json", {})


def identity_of(app: dict, context: dict, observations: dict) -> dict:
    tree = observations["trees"][app["key"]]
    commits = {"application": tree["head"], "shared": tree.get("gitlink")}
    tags = {item["path"]: item["tag"] for item in app.get("legacy_submodules", [])}
    for item in tree.get("legacy", []):
        commits[tags.get(item["path"], item["path"])] = item["gitlink"]
    root = context.get("dotnet_root", "")
    return {"application": app["name"], "version": app.get("version"), "commits": commits,
            "sdk": {"windows": context.get("sdk_version"), "linux": observations.get("guest", {}).get("sdk", {}).get(app["key"]),
                    "root": root, "environment": f"DOTNET_ROOT={root}; DOTNET_MULTILEVEL_LOOKUP=0; {root} first on PATH "
                                                  "(process scope only)"},
            "tools": {**observations.get("tools", {}), "rehearsal": context.get("run_id")}}


def git_bytes(repository: str, *arguments: str, timeout: int = 600) -> bytes:
    return subprocess.run(["git", "--no-optional-locks", "-C", repository, *arguments], check=True, capture_output=True,
                          timeout=timeout, creationflags=NO_WINDOW).stdout


def built_commit(tree: str, app: dict, context: dict) -> tuple[str, str]:
    """(what is read, the commit it names now): the run's --revision of this application, else HEAD."""
    revision = context.get("revisions", {}).get(app["key"])
    if revision:
        return f"--revision {revision}", git_bytes(tree, "rev-parse", "--verify", f"{revision}^{{commit}}").decode().strip()
    return "HEAD", git_bytes(tree, "rev-parse", "HEAD").decode().strip()


def tree_blobs(repository: str, commit: str) -> dict[str, tuple[str, str]]:
    """{path: (mode, blob id)} of every file of one commit (git ls-tree; a submodule's gitlink is not a file)."""
    result = {}
    for record in git_bytes(repository, "ls-tree", "-r", "-z", "--full-tree", commit).split(b"\0"):
        if not record:
            continue
        meta, name = record.split(b"\t", 1)
        mode, kind, oid = meta.decode("ascii").split()
        if kind == "blob":
            result[name.decode("utf-8")] = (mode, oid)
    return result


def archive_command(item: dict) -> list[str]:
    """The git archive of one planned archive, up to its output: tracked files only, line endings as committed."""
    return ["git", "--no-optional-locks", "-C", item["repository"], "-c", "core.autocrlf=false", "-c", "core.eol=lf",
            "archive", "--format=tar.gz", f"--prefix={item['prefix']}"]


def write_archive(item: dict, out: Path) -> tuple[dict, list[str]]:
    """Write one planned archive, then read it back: the commit in its header, its members under the prefix, and the
    same bytes from a second git archive. Used by source-archive and windows-source alike."""
    base = archive_command(item)
    subprocess.run([*base, "-o", str(out), item["commit"], *archive_pathspecs(item)], check=True, timeout=1800,
                   creationflags=NO_WINDOW)
    with out.open("rb") as stream:
        commit = tar_commit_id(stream)
    with out.open("rb") as stream:
        summary = tar_member_summary(stream, item["prefix"])
    digest = hashlib.sha256()
    again = subprocess.Popen([*base, item["commit"], *archive_pathspecs(item)], stdout=subprocess.PIPE,
                             creationflags=NO_WINDOW)
    for chunk in iter(lambda: again.stdout.read(1 << 20), b""):
        digest.update(chunk)
    failures = []
    if again.wait(timeout=1800) != 0:
        failures.append(f"{item['file']}: the second git archive failed")
    sha = file_sha256(out)
    row = {**item, "bytes": out.stat().st_size, "sha256": sha, "commit_read": commit, **summary,
           "same_bytes_twice": digest.hexdigest() == sha}
    if commit != item["commit"]:
        failures.append(f"{item['file']}: the archive holds commit {commit}, not {item['commit']}")
    if summary["outside_prefix"]:
        failures.append(f"{item['file']}: {len(summary['outside_prefix'])} members outside {item['prefix']}")
    if not row["same_bytes_twice"]:
        failures.append(f"{item['file']}: a second git archive of the same commit gave other bytes")
    return row, failures


def source_list_check(app: dict, tree: str, head: str) -> tuple[list[str], list[str]]:
    """(failures, notes): the table's source lists against the application's committed archiver at head."""
    failures, notes = [], []
    lists = app.get("source_lists")
    if lists:
        listed = subprocess.run(["git", "--no-optional-locks", "-C", tree, "show", f"{head}:{lists['file']}"],
                                capture_output=True, timeout=600, creationflags=NO_WINDOW)
        if listed.returncode == 0:
            failures += source_list_findings(app, listed.stdout.decode("utf-8"))
        else:
            notes.append(f"{lists['file']} is not in {app['folder']} at {head[:8]}: the table's source lists ran unchecked")
    return failures, notes


def committed_locks(tree: str, commit: str, project: str) -> dict:
    folder = project.rsplit("/", 1)[0]
    names = [name for name in git_bytes(tree, "ls-tree", "-r", "--name-only", commit, "--", folder).decode("utf-8").splitlines()
             if re.fullmatch(r"packages(\.[^/]+)?\.lock\.json", name.rsplit("/", 1)[-1]) and name.count("/") == folder.count("/") + 1]
    return merge_locks([json.loads(git_bytes(tree, "show", f"{commit}:{name}").decode("utf-8-sig")) for name in names])


def binding_check_command(root: Path) -> tuple[bool, str]:
    result = subprocess.run([sys.executable, "-I", "-B", str(HERE / "native_image_delivery.py"), "check", "--root", str(root)],
                            capture_output=True, text=True, timeout=600, creationflags=NO_WINDOW)
    return result.returncode == 0, (result.stdout + result.stderr).strip()


def link_commands(app: dict, state: dict) -> tuple[list[dict], list[dict]]:
    """The commands of this application's links as they ran: the runner's printed dotnet line, or the spec's argv."""
    commands, links = [], []
    for link_id, record in state.get("records", {}).items():
        if link_id.split(".", 1)[0] != app["key"]:
            continue
        links.append({"id": link_id, "status": record.get("status"), "attempt": record.get("attempt"),
                      "finished": record.get("ended")})
        if record.get("status") != "pass":
            continue
        if record.get("dotnet"):
            commands += [{"link": link_id, "dotnet": line} for line in record["dotnet"]]
            continue
        spec = read_json(Path(record.get("attempt_dir", "")) / "spec.json") if record.get("attempt_dir") else None
        for command in (spec or {}).get("commands", []):
            commands.append({"link": link_id, "command": command["argv"]})
    return commands, sorted(links, key=lambda item: item["id"])


# ------------------------------------------------------------------------------------------ commands

def command_source_archive(arguments) -> int:
    table = json.loads(Path(arguments.table).read_text(encoding="utf-8"))
    app = app_entry(table, arguments.app)
    context, _, observations = run_data(arguments.run_root)
    identity = identity_of(app, context, observations)
    root, delivery = Path(arguments.root), Path(context["delivery_root"])
    tree = f"{arguments.workspace}/{app['folder']}"
    read, head = built_commit(tree, app, context)
    if head != identity["commits"]["application"]:
        print(f"SOURCE: {app['folder']} {read} moved to {head} since the run started at {identity['commits']['application']}",
              file=sys.stderr)
        return 1
    results = []
    failures, notes = source_list_check(app, tree, head)
    if failures:
        write_evidence(arguments.evidence, {"archives": [], "failures": failures, "notes": notes})
        for failure in failures:
            print(f"SOURCE: {failure}", file=sys.stderr)
        return 1
    for item in archive_plan(app, identity["commits"], tree):
        out = root / item["file"]
        out.parent.mkdir(parents=True, exist_ok=True)
        move_aside(out, delivery, arguments.tag)
        row, item_failures = write_archive(item, out)
        results.append(row)
        failures += item_failures
        print(f"SOURCE: {item['file']}: {row['files']:,} files, {row['bytes']:,} bytes, commit {row['commit_read']}")
    write_evidence(arguments.evidence, {"archives": results, "failures": failures, "notes": notes})
    for note in notes:
        print(f"SOURCE: note: {note}")
    for failure in failures:
        print(f"SOURCE: {failure}", file=sys.stderr)
    return 1 if failures else 0


def write_if_different(path: Path, data: bytes) -> str:
    """Replace a derived file whole (a temporary file, then a rename) unless it already holds these bytes."""
    if path.is_file() and path.read_bytes() == data:
        return "unchanged"
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + ".partial")
    with temporary.open("wb") as stream:
        stream.write(data)
    os.replace(temporary, path)
    return "written"


def finish_windows_source(arguments, evidence: dict, failures: list[str], notes: list[str]) -> int:
    write_evidence(arguments.evidence, {**evidence, "failures": failures, "notes": notes})
    for note in notes:
        print(f"WINDOWS SOURCE: note: {note}")
    for failure in failures:
        print(f"WINDOWS SOURCE: {failure}", file=sys.stderr)
    return 1 if failures else 0


def command_windows_source(arguments) -> int:
    """The build folder of an application whose Windows links build its committed source (table: windows_source).

    The archives are source-archive's own (archive_plan, write_archive): the application commit less the table's
    left-out paths, and Shared S with only the application's included paths. They are written into the attempt folder
    and extracted into an absent or empty build folder; a folder already there is only checked. Every file must then
    be the git blob its commit records for its path, and anything else in the folder must be a build output (bin or
    obj). The manifest is written into the attempt folder and beside the build folder, where the later links read it.
    """
    table = json.loads(Path(arguments.table).read_text(encoding="utf-8"))
    app = app_entry(table, arguments.app)
    context, _, observations = run_data(arguments.run_root)
    identity = identity_of(app, context, observations)
    commits = identity["commits"]
    tree = f"{arguments.workspace}/{app['folder']}"
    root, stable, attempt = Path(arguments.root), Path(arguments.manifest), Path(arguments.attempt)
    evidence = {"root": arguments.root, "manifest": arguments.manifest, "commits": commits, "archives": [], "action": None}
    failures, notes = [], []
    if app.get("windows_source") != "archive":
        failures.append(f"{app['key']}: the table does not build its Windows links from the committed archive")
    read, head = built_commit(tree, app, context)
    if head != commits["application"]:
        failures.append(f"{app['folder']} {read} moved to {head} since the run started at {commits['application']}")
    if commits.get("shared") != context.get("shared_commit"):
        failures.append(f"the committed Shared gitlink is {commits.get('shared')}, not S {context.get('shared_commit')}")
    if root.name != windows_source_name(app, commits["application"]):
        failures.append(f"the build folder must be named {windows_source_name(app, commits['application'])}: {root}")
    repositories = [f"{arguments.workspace}/Multitool.Shared", *(f"{arguments.workspace}/{item['folder']}" for item in table["apps"])]
    failures += [f"location: {item}" for item in delivery_root_findings(arguments.root.replace("\\", "/"), repositories,
                                                                        synced_folders()) + disk_findings(arguments.root)
                 + walked_up_findings(root, Path(tree))]
    if not failures:
        failures, notes = source_list_check(app, tree, head)
    if failures:
        return finish_windows_source(arguments, evidence, failures, notes)
    plan = archive_plan(app, commits, tree)
    root_prefix = plan[0]["prefix"]
    folder = attempt / "archives"
    folder.mkdir(parents=True, exist_ok=True)
    rows = []
    for item in plan:
        out = folder / item["file"].split("/", 1)[1]
        row, item_failures = write_archive(item, out)
        failures += item_failures
        evidence["archives"].append({**{name: row[name] for name in ("tag", "file", "commit", "commit_read", "prefix", "bytes",
                                                                    "sha256", "files", "same_bytes_twice")}, "written": out.as_posix()})
        with out.open("rb") as stream:
            files, findings = archive_files(stream, item, root_prefix)
        rows += files
        failures += findings
        print(f"WINDOWS SOURCE: {out.name}: {row['files']:,} files, {row['bytes']:,} bytes, commit {row['commit_read']}, "
              f"sha256 {row['sha256']}")
    seen = set()
    for row in rows:
        if row["path"].casefold() in seen:
            failures.append(f"two files of the archives differ only by case or repeat: {row['path']}")
        seen.add(row["path"].casefold())
    if failures:
        return finish_windows_source(arguments, evidence, failures, notes)
    blobs = {item["tag"]: tree_blobs(item["repository"], item["commit"]) for item in plan}
    if root.exists() and not root.is_dir():
        return finish_windows_source(arguments, evidence, [f"the build folder is not a folder: {root}"], notes)
    if not root.exists() or not any(root.iterdir()):
        root.mkdir(parents=True, exist_ok=True)
        for item in plan:
            with (folder / item["file"].split("/", 1)[1]).open("rb") as stream:
                extract_files(stream, item, root_prefix, root)
        evidence["action"] = "extracted into an empty folder"
    else:
        evidence["action"] = "the folder was already there: checked, nothing written into it"
    findings = verify_build_tree(root, rows, blobs)
    # The preflight reads the SDK each tree selects with `dotnet --version` in the checkout: that stands for the build
    # folder only if both selectors match. Git may give the checkout CRLF while the archive retains the LF blob.
    selector = next((row for row in rows if row["path"] == "global.json" and row.get("blob")), None)
    checkout_selector = Path(tree) / "global.json"
    if selector is None:
        findings.append("the archive holds no global.json at its root: nothing pins the SDK of the build folder")
    elif not checkout_selector.is_file() or (
        file_blob_id(checkout_selector) != selector["blob"]
        and git_blob_id(checkout_selector.read_bytes().replace(b"\r\n", b"\n")) != selector["blob"]
    ):
        findings.append("global.json of the checkout is not the committed one: the preflight's SDK check does not stand "
                        "for the build folder")
    if findings:
        if evidence["action"].startswith("the folder"):
            findings.append(f"{root} is not empty and does not match the archives: it is left as it is (nothing here "
                            "deletes; remove it by hand for a new extraction)")
        return finish_windows_source(arguments, evidence, findings, notes)
    manifest = windows_source_manifest(app, commits, arguments.root.replace("\\", "/"), plan, rows)
    data = (json.dumps(manifest, indent=2) + "\n").encode("utf-8")
    (attempt / "source-manifest.json").write_bytes(data)
    evidence["manifest_beside"] = write_if_different(stable, data)
    evidence["totals"] = manifest["totals"]
    parts = ", ".join(f"{name} {total['files']:,}" for name, total in manifest["totals"]["parts"].items())
    print(f"WINDOWS SOURCE: {root.name}: {manifest['totals']['files']:,} files ({parts}), {manifest['totals']['bytes']:,} bytes; "
          f"each is the git blob of its commit; {evidence['action']}")
    return finish_windows_source(arguments, evidence, failures, notes)


def command_relink(arguments) -> int:
    table = json.loads(Path(arguments.table).read_text(encoding="utf-8"))
    app = app_entry(table, arguments.app)
    context, _, observations = run_data(arguments.run_root)
    identity = identity_of(app, context, observations)
    root, delivery = Path(arguments.root), Path(context["delivery_root"])
    materials = Path(arguments.materials)
    supplied = materials / "inventory-provenance.json"
    if not supplied.is_file() or file_sha256(supplied) != arguments.inventory_sha256:
        print(f"RELINK: {supplied} is missing or does not have the trusted SHA-256", file=sys.stderr)
        return 1
    target = root / table["delivery"]["materials_folder"]
    move_aside(target, delivery, arguments.tag)
    shutil.copytree(materials, target)  # a copy: the supplied set is never moved or changed
    if file_sha256(target / "inventory-provenance.json") != arguments.inventory_sha256:
        print("RELINK: the copied inventory differs from the supplied one", file=sys.stderr)
        return 1
    checkpoint = (f"{identity['version']}+" if identity.get("version") else "") + identity["commits"]["application"][:8]
    applications = []
    for program in programs(app):
        native = table["delivery"]["native"][program["platform"]]
        folder = f"{program['folder']}/{program['platform']}"
        if (root / folder / native).is_file():
            applications += ["--application", program["folder"], program["platform"], checkpoint,
                             f"{folder}/{program['exe']}", f"{folder}/{native}"]
    if not applications:
        print("RELINK: no program folder holds the stock native library", file=sys.stderr)
        return 1
    tool = str(HERE / "native_image_delivery.py")
    bind = subprocess.run([sys.executable, "-I", "-B", tool, "bind", "--root", str(root), "--inventory-sha256",
                           arguments.inventory_sha256, *applications], capture_output=True, text=True, timeout=600,
                          creationflags=NO_WINDOW)
    print(bind.stdout.strip(), bind.stderr.strip(), sep="\n")
    ok, message = binding_check_command(root) if bind.returncode == 0 else (False, "bind failed")
    write_evidence(arguments.evidence, {"bind_exit": bind.returncode, "check": message, "applications": applications})
    return 0 if ok else 1


def command_assemble(arguments) -> int:
    table = json.loads(Path(arguments.table).read_text(encoding="utf-8"))
    app = app_entry(table, arguments.app)
    context, state, observations = run_data(arguments.run_root)
    identity = identity_of(app, context, observations)
    root, delivery, tag = Path(arguments.root), Path(context["delivery_root"]), arguments.tag
    tree = f"{arguments.workspace}/{app['folder']}"
    head = identity["commits"]["application"]
    done = {REVISION_TARGETS: place_bytes(root / REVISION_TARGETS,
                                           (HERE / "ArchiveRevisions.targets").read_bytes(), delivery, tag)}
    for text in app["texts"]:
        done[text] = place_bytes(root / text, git_bytes(tree, "show", f"{head}:{text}"), delivery, tag)
    for program in programs(app):
        for text in program.get("texts", []):
            path = root / program["folder"] / program["platform"] / text
            if not path.exists():
                done[f"{program['folder']}/{program['platform']}/{text}"] = place_bytes(
                    path, git_bytes(tree, "show", f"{head}:{text}"), delivery, tag)
    name = app["name"]
    linux = root / f"{name}-CLI" / "linux-x64"
    guest_hashes = read_linux_guest_hashes(linux)
    executables = parse_path_list((root / f"{name}-CLI" / "linux-x64.executables.txt").read_text(encoding="utf-8"))
    tar_path = root / f"{name}-CLI" / f"{name}-linux-x64.tar.gz"
    move_aside(tar_path, delivery, tag)
    commit_time = int(git_bytes(tree, "show", "-s", "--format=%ct", head).decode().strip())
    done["linux tar"] = write_linux_tar(linux, executables, tar_path, f"{name}-linux-x64/", commit_time,
                                       guest_hashes=guest_hashes, windows_transport=os.name == "nt",
                                       with_bound_notice=True)
    listing, findings, notes = {}, [], []
    inputs = archive_locks(root, archive_plan(app, identity["commits"], ""), findings)
    if findings:
        for finding in findings:
            print(f"ASSEMBLE: {finding}", file=sys.stderr)
        return 1
    cache = Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget" / "packages"))
    for relative, payload in runtime.materials(root, programs(app), cache).items():
        done[relative] = place_bytes(root / relative, payload, delivery, tag)
    report = licenses.inventory_from_locks(inputs, cache)
    inventory = root / INVENTORY
    move_aside(inventory, delivery, tag)
    inventory.parent.mkdir(parents=True, exist_ok=True)
    inventory.write_bytes((json.dumps(report, indent=2) + "\n").encode("utf-8"))
    everywhere = [*table["delivery"]["forbidden_everywhere"], *app.get("forbidden", [])]
    for program in programs(app):
        folder = root / program["folder"] / program["platform"]
        entries, folders, _ = walk(folder)
        entries_by_path = {entry["path"]: entry for entry in entries}
        names = (linux_transport_paths(guest_hashes, entries_by_path, windows_transport=os.name == "nt")
                 if folder == linux and guest_hashes is not None else {path: path for path in entries_by_path})
        listing[f"{program['folder']}/{program['platform']}"] = [
            (path, entries_by_path[physical]["bytes"], entries_by_path[physical]["sha256"])
            for path, physical in sorted(names.items()) if is_notice(path)]
        findings += [f"{program['folder']}/{program['platform']}/{item}: a promised notice is missing"
                     for item in missing_promised_notices(app, program, names)]
        findings += [f"{program['folder']}/{program['platform']}: {item}" for item in forbidden_findings([*folders, *names], everywhere)]
        if program.get("notices"):
            locks = committed_locks(tree, head, program.get("project", app["project"]))
            notes += [f"{program['folder']}/{program['platform']}: {item}" for item in notice_version_findings(locks, names)]
    bound = (root / table["delivery"]["materials_folder"] / "inventory-provenance.json").is_file()
    documents = {"NOTICES.md": notices_text(app, listing, findings, notes, report), "README.md": readme_text(app, identity),
                 "source/APPLICATION-SOURCE.md": application_source_text(app, identity, table),
                 "relink/RELINK.md": relink_text(app, identity, bound, table)}
    for relative, text in documents.items():
        done[relative] = place_bytes(root / relative, text.encode("utf-8"), delivery, tag)
    manifest_path = root / MANIFEST_NAME
    move_aside(manifest_path, delivery, tag)
    entries, _, links = walk(root)
    if links:
        print(f"ASSEMBLE: links or reparse points in the folder: {links}", file=sys.stderr)
        return 1
    commands, link_rows = link_commands(app, state)
    manifest = build_manifest(entries, identity, commands, link_rows)
    with manifest_path.open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(json.dumps(manifest, indent=2) + "\n")
    write_evidence(arguments.evidence, {"written": done, "findings": findings, "notes": notes, "totals": manifest["totals"]})
    print(f"ASSEMBLE: {manifest['totals']['files']:,} files, {manifest['totals']['bytes']:,} bytes; "
          f"{len(findings)} findings, {len(notes)} notes (NOTICES.md)")
    for finding in findings:
        print(f"ASSEMBLE: {finding}", file=sys.stderr)
    return 1 if findings else 0


def command_check(arguments) -> int:
    table = json.loads(Path(arguments.table).read_text(encoding="utf-8"))
    app = app_entry(table, arguments.app)
    context, _, observations = run_data(arguments.run_root)
    identity = identity_of(app, context, observations)
    tree = f"{arguments.workspace}/{app['folder']}"
    try:
        locks = committed_locks(tree, identity["commits"]["application"], app["project"])
    except (OSError, subprocess.SubprocessError, ValueError):
        locks = None
    result = check_application(Path(arguments.root), app, table, identity, locks=locks, binding_check=binding_check_command)
    if not result["failures"]:
        result["failures"].extend(runtime.findings(Path(arguments.root), programs(app)))
    write_evidence(arguments.evidence, result)
    for item in result["failures"]:
        print(f"CHECK: {item}", file=sys.stderr)
    for item in result["notes"]:
        print(f"CHECK NOTE: {item}")
    print(f"CHECK: {app['name']}: {result['files']:,} files, {result['bytes']:,} bytes; "
          + ("pass" if not result["failures"] else f"{len(result['failures'])} failure(s)"))
    return 1 if result["failures"] else 0


def check_root(root: Path, table: dict, repositories: list[str], *, disk: bool = True) -> dict:
    """The whole delivery folder: the expected entries only (.superseded reported), manifests, location, no links."""
    names = sorted(os.listdir(root)) if root.is_dir() else []
    failures, notes = root_entry_findings(names, table["delivery"]["root_entries"], table["delivery"]["superseded"])
    for app in table["apps"]:
        if app["name"] in names and not (root / app["name"] / MANIFEST_NAME).is_file():
            failures.append(f"{app['name']}: no MANIFEST.json")
    failures += [f"location: {item}" for item in delivery_root_findings(str(root).replace("\\", "/"), repositories, synced_folders())]
    if disk:
        failures += [f"location: {item}" for item in disk_findings(str(root))]
    entries, _, links = walk(root, skip=(table["delivery"]["superseded"],))
    failures += [f"a link or reparse point: {path}" for path in links]
    return {"failures": failures, "notes": notes, "files": len(entries), "bytes": sum(e["bytes"] for e in entries)}


def command_check_root(arguments) -> int:
    table = json.loads(Path(arguments.table).read_text(encoding="utf-8"))
    repositories = [f"{arguments.workspace}/Multitool.Shared", *(f"{arguments.workspace}/{app['folder']}" for app in table["apps"])]
    result = check_root(Path(arguments.root), table, repositories)
    write_evidence(arguments.evidence, result)
    for item in result["failures"]:
        print(f"CHECK: {item}", file=sys.stderr)
    for item in result["notes"]:
        print(f"CHECK NOTE: {item}")
    print(f"CHECK: delivery folder {result['files']:,} files, {result['bytes'] / 2 ** 30:.2f} GiB; "
          + ("pass" if not result["failures"] else f"{len(result['failures'])} failure(s)"))
    return 1 if result["failures"] else 0


def shared_module_versions(build: Path, publish: Path, expected: str) -> tuple[dict, list[str]]:
    """Check the referenced assemblies before bundling, plus any shipped as loose files."""
    failures, versions = [], {}
    for stage, folder in (("build", build), ("publish", publish)):
        files = sorted(folder.glob("Slfx77.Multitool.*.dll"))
        versions[stage] = {}
        for dll in files:
            if dll.is_symlink() or not dll.is_file():
                failures.append(f"invalid Shared assembly path: {dll}")
                continue
            version = product_version(dll)
            versions[stage][dll.name] = version
            if version_commit(version) != expected:
                failures.append(f"{stage} {dll.name} names {version!r}, expected Shared +{expected}")
    if "Slfx77.Multitool.Core.dll" not in versions["build"]:
        failures.append("missing Shared Core DLL beside the built application")
    return versions, failures


def shader_pack_findings(app: dict, program: str, build: Path, publish: Path) -> tuple[dict, list[str]]:
    """Compare shader sidecars to the same invocation's build, including its source fingerprint."""
    def packs(folder):
        return {p.name: p for p in folder.iterdir() if p.suffix.lower() in (".dxbcpack", ".shaderpack")}

    source, output = packs(build), packs(publish)
    expected = set(app.get("windows_shader_packs", {}).get(program, []))
    failures, hashes = [], {}
    for name in sorted(expected | source.keys() | output.keys()):
        if name not in source or name not in output:
            missing = [kind for kind, files in (("build", source), ("publish", output)) if name not in files]
            failures.append(f"{name}: missing from {' and '.join(missing)}")
            continue
        if any(is_link(p) or not p.is_file() for p in (source[name], output[name])):
            failures.append(f"{name}: expected regular shader pack files")
            continue
        with output[name].open("rb") as stream:
            header = stream.read(12)
        wanted = b"BMTDXBC1\x01\0\0\0" if name.lower().endswith(".dxbcpack") else b"MTSHPACK\x02\0\0\0"
        if header != wanted or output[name].stat().st_size <= len(header):
            failures.append(f"{name}: unrecognized or empty shader pack")
        hashes[name] = file_sha256(output[name])
        if hashes[name] != file_sha256(source[name]):
            failures.append(f"{name}: published bytes differ from the pack beside the built assembly")
    return hashes, failures


WEBVIEW_FILES = (
    "runtimes/win-x64/native/WebView2Loader.dll",
    "runtimes/win-x64/native_uap/Microsoft.Web.WebView2.Core.dll",
    "lib_manual/net8.0-windows10.0.17763.0/Microsoft.Web.WebView2.Core.Projection.dll",
    "LICENSE.txt", "NOTICE.txt",
)


def check_webview_package(project: Path, exe: Path, cache: Path, ready_to_run: Path | None = None) -> dict:
    """Match the WinUI payload against the SDK archive identified by its project lock."""
    lock = json.loads(project.with_name("packages.lock.json").read_bytes())
    package = "Microsoft.Web.WebView2"
    locked = {(item["resolved"], item["contentHash"])
              for target, entries in lock["dependencies"].items() if target.endswith("/win-x64")
              for name, item in entries.items() if name.lower() == package.lower()}
    if len(locked) != 1:
        raise ValueError(f"{project.name} needs one locked win-x64 WebView2 SDK")
    version, expected = locked.pop()
    if not re.fullmatch(r"\d+(?:\.\d+){3}", version):
        raise ValueError(f"unexpected WebView2 SDK version {version}")
    deps = json.loads(exe.with_suffix(".deps.json").read_bytes())
    target = deps["runtimeTarget"]["name"]
    key = f"{package}/{version}"
    active = [n for n in deps["targets"][target] if n.partition("/")[0].lower() == package.lower()]
    if (not target.endswith("/win-x64") or active != [key]
            or deps["libraries"][key].get("sha512") != "sha512-" + expected):
        raise ValueError(f"{exe.name} dependency manifest differs from locked {key}")
    folder = cache / package.lower() / version
    # The lock records the NuGet content hash, distinct from the archive's .sha512 sidecar.
    if json.loads((folder / ".nupkg.metadata").read_bytes())["contentHash"] != expected:
        raise ValueError(f"NuGet metadata differs from the lock for {key}")
    hashes = {}
    with runtime.checked_package(cache, package, version) as (sdk, _):
        for member in WEBVIEW_FILES:
            name = Path(member).name
            text = name.endswith(".txt")
            relative = f"LICENSES/nuget/{package.lower()}/{version}/{name}" if text else name
            payload = (exe.parent / relative).read_bytes()
            original = sdk.read(member)
            # Git and Windows publish checkouts may use different text line endings.
            if text:
                original = original.replace(b"\r\n", b"\n")
                payload = payload.replace(b"\r\n", b"\n")
            if ready_to_run is not None and name == "Microsoft.Web.WebView2.Core.Projection.dll":
                # The managed projection is precompiled for Bethesda's main program.
                configuration = ready_to_run.relative_to(project.parent / "bin")
                if (ready_to_run / name).read_bytes() != original:
                    raise ValueError(f"ReadyToRun input differs from {key}/{member}")
                original = (project.parent / "obj" / configuration / "R2R" / name).read_bytes()
                if payload != original:
                    raise ValueError(f"{relative} differs from ReadyToRun output")
            elif original != payload:
                raise ValueError(f"{relative} differs from {key}/{member}")
            if not text:
                hashes[name] = hashlib.sha256(payload).hexdigest()
    return {"version": version, "dll_sha256": hashes, "notices": ["LICENSE.txt", "NOTICE.txt"],
            "ready_to_run": ready_to_run is not None}


def command_check_publish(arguments) -> int:
    table = json.loads(Path(arguments.table).read_text(encoding="utf-8"))
    app = app_entry(table, arguments.app)
    program = next(item for item in programs(app) if item["id"] == arguments.program)
    folder, failures, evidence = Path(arguments.folder), [], {}
    exe = folder / program["exe"]
    if not exe.is_file() or exe.stat().st_size == 0:
        failures.append(f"{exe} is missing or empty")
    else:
        with exe.open("rb") as stream:
            evidence["kind"] = executable_kind(stream.read(4096))
        if evidence["kind"] != "pe-x64":
            failures.append(f"{exe.name} is {evidence['kind']}, not pe-x64")
    entries, folders, links = walk(folder)
    names = [entry["path"] for entry in entries]
    evidence.update({"files": len(entries), "bytes": sum(e["bytes"] for e in entries)})
    failures += [f"a promised notice is missing: {item}"
                 for item in missing_promised_notices(app, program, names, assembled=False)]
    failures += forbidden_findings([*folders, *names], [*table["delivery"]["forbidden_everywhere"], *app.get("forbidden", [])])
    failures += [f"a link or reparse point: {path}" for path in links]
    log = Path(arguments.log)
    assembly = assembly_from_log(log.read_bytes().decode("utf-8-sig", errors="replace"), program["exe"].removesuffix(".exe")) \
        if log.is_file() else None
    evidence["assembly"] = assembly
    if not assembly or not Path(assembly).is_file():
        failures.append(f"the build log names no existing {program['exe'].removesuffix('.exe')}.dll")
    else:
        if program["id"] != "cli":
            project = Path(arguments.source_root) / program.get("project", app["project"])
            cache = Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget" / "packages"))
            compiled = program["id"] in app.get("webview_ready_to_run", [])
            try:
                evidence["webview2"] = check_webview_package(
                    project, exe, cache, Path(assembly).parent if compiled else None)
            except (KeyError, ValueError, OSError, zipfile.BadZipFile) as error:
                failures.append(f"WebView2 SDK check failed: {error}")
        version = product_version(Path(assembly))
        evidence["product_version"] = version
        if version_commit(version) != arguments.commit:
            failures.append(f"the product version {version!r} does not end with +{arguments.commit}")
        evidence["shared_versions"], findings = shared_module_versions(
            Path(assembly).parent, folder, arguments.shared_commit)
        failures.extend(findings)
        evidence["shader_packs"], findings = shader_pack_findings(
            app, program["id"], Path(assembly).parent, folder)
        failures.extend(findings)
        pdb_out = Path(arguments.evidence).with_name("pdb-check.json") if arguments.evidence else None
        pdb = subprocess.run([arguments.pwsh, "-NoProfile", "-NonInteractive", "-File", f"{arguments.tools}/verify-build-pdb.ps1",
                              "-AssemblyPath", assembly, "-SourceRoot", arguments.source_root,
                              *(["-OutputPath", str(pdb_out)] if pdb_out else [])],
                             capture_output=True, text=True, timeout=900, creationflags=NO_WINDOW)
        evidence["pdb_check"] = {"exit": pdb.returncode, "output": (pdb.stdout + pdb.stderr).strip()[-4000:]}
        if pdb.returncode != 0:
            failures.append(f"verify-build-pdb.ps1 failed with exit {pdb.returncode}")
    exe_sha = file_sha256(exe) if exe.is_file() else None
    evidence.update({"exe_sha256": exe_sha, "failures": failures})
    write_evidence(arguments.evidence, evidence)
    for failure in failures:
        print(f"PUBLISH: {failure}", file=sys.stderr)
    print(f"PUBLISH: {app['name']} {program['id']}: {evidence['files']:,} files, {evidence['bytes']:,} bytes, "
          f"{program['exe']} {exe_sha}; " + ("pass" if not failures else f"{len(failures)} failure(s)"))
    return 1 if failures else 0


def command_verify_export(arguments) -> int:
    folder = Path(arguments.folder)
    guest = parse_sha256_list(Path(arguments.folder + ".sha256.txt").read_text(encoding="utf-8"))
    executables = parse_path_list(Path(arguments.folder + ".executables.txt").read_text(encoding="utf-8"))
    entries, _, links = walk(folder)
    summary = read_json(Path(arguments.summary), {})
    findings = export_findings(guest, {entry["path"]: entry["sha256"] for entry in entries}, executables, arguments.exe,
                               summary.get(arguments.key), windows_transport=os.name == "nt")
    findings += [f"a link or reparse point: {path}" for path in links]
    for finding in findings:
        print(f"EXPORT: {finding}", file=sys.stderr)
    print(f"EXPORT: {len(entries):,} files; " + ("the guest's files and the acceptance's binary" if not findings else
                                                 f"{len(findings)} finding(s)"))
    return 1 if findings else 0


def make_tar(members: list[tuple[str, bytes]], commit: str | None = None, modes: dict | None = None) -> bytes:
    """Test helper: an in-memory pax tar, with the header `git archive` writes when given a commit."""
    buffer = io.BytesIO()
    headers = {"comment": commit} if commit else {}
    with tarfile.open(fileobj=buffer, mode="w", format=tarfile.PAX_FORMAT, pax_headers=headers) as archive:
        for name, data in members:
            item = tarfile.TarInfo(name)
            item.size = len(data)
            item.mode = (modes or {}).get(name, 0o644)
            archive.addfile(item, io.BytesIO(data))
    return buffer.getvalue()


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    commands = parser.add_subparsers(dest="command", required=True)

    def app_command(name, function, *, tag=True, extra=()):
        sub = commands.add_parser(name)
        for option in ("--table", "--app", "--workspace", "--root", "--run-root"):
            sub.add_argument(option, required=True)
        if tag:
            sub.add_argument("--tag", required=True)
        sub.add_argument("--evidence")
        for option in extra:
            sub.add_argument(option, required=True)
        sub.set_defaults(function=function)
    app_command("source-archive", command_source_archive)
    app_command("relink", command_relink, extra=("--materials", "--inventory-sha256"))
    app_command("assemble", command_assemble)
    app_command("check", command_check, tag=False)
    app_command("windows-source", command_windows_source, tag=False, extra=("--manifest", "--attempt"))
    sub = commands.add_parser("check-root")
    for option in ("--table", "--workspace", "--root", "--run-root"):
        sub.add_argument(option, required=True)
    sub.add_argument("--evidence")
    sub.set_defaults(function=command_check_root)
    sub = commands.add_parser("check-publish")
    for option in ("--table", "--app", "--program", "--folder", "--log", "--source-root", "--commit", "--shared-commit", "--pwsh", "--tools"):
        sub.add_argument(option, required=True)
    sub.add_argument("--evidence")
    sub.set_defaults(function=command_check_publish)
    sub = commands.add_parser("verify-export")
    for option in ("--folder", "--summary", "--key", "--exe"):
        sub.add_argument(option, required=True)
    sub.set_defaults(function=command_verify_export)
    arguments = parser.parse_args(argv)
    return arguments.function(arguments)


if __name__ == "__main__":
    sys.exit(main())
