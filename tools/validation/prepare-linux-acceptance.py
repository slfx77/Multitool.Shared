"""Archive working or committed apps and pinned shared Git source, or historical packages, for Linux validation."""
from __future__ import annotations

import argparse
import hashlib
import importlib.util
import io
import json
import stat
import subprocess
import tarfile
from datetime import datetime, timezone
from pathlib import Path, PurePosixPath

SHARED_SUBMODULE = "shared/Multitool.Shared"
SHARED_URL = "https://github.com/slfx77/Multitool.Shared.git"
EXCLUDED_ROOTS = {"sample", "corpus", "testoutput", "artifacts", ".worktrees", ".git"}
VALIDATION_HELPERS = ("bmt-published-smoke.py", "awt-archive-smoke.py", "actor-published-smoke.py",
                      "tri-published-smoke.py", "neutral-published-smoke.py", "verify-source-snapshot.py",
                      "ArchiveRevisions.targets", "verify-linux-bundle.cs", "nmt-original-records-smoke.py")
TOOLING_FILES = ("tools/workspace.py", "tools/validation/prepare-linux-acceptance.py",
                 "tools/validation/linux-acceptance.sh", "tools/validation/run-linux-acceptance.ps1",
                 *("tools/validation/" + name for name in VALIDATION_HELPERS))


def git(repository: Path, *arguments: str) -> bytes:
    """Read exact Git metadata or objects without optional index writes or network operations."""
    return subprocess.check_output(["git", "--no-optional-locks", "-C", str(repository), *arguments])


def excluded(name: str) -> bool:
    """Exclude fixture/output roots and any nested build or Git metadata directory."""
    parts = PurePosixPath(name).parts
    return not parts or parts[0].lower() in EXCLUDED_ROOTS or any(part.lower() in {"bin", "obj", ".git"} for part in parts)


def resolve_commit(repository: Path, read: str) -> str:
    """The full commit id that `read` (HEAD, or a full commit id given by --commit) names in this repository."""
    if read == "HEAD":
        return git(repository, "rev-parse", "HEAD").decode().strip()
    try:
        return git(repository, "rev-parse", "--verify", "--quiet", f"{read}^{{commit}}").decode().strip()
    except subprocess.CalledProcessError:
        raise ValueError(f"{read} is not a commit of {repository}") from None


def release_filter(repository: Path, commit: str, *, include=(), exclude=()):
    """Select the same paths as git archive, including wildcard exclusions, without reading the index."""
    if not include and not exclude:
        return None
    # Compare against Git's empty tree so unchanged files are included even for a non-root commit.
    empty_tree = hashlib.sha1(b"tree 0\0").hexdigest()
    selected = git(repository, "diff-tree", "--no-commit-id", "--no-renames", "--name-only", "-r", "-z",
                   empty_tree, commit, "--", *(include or ["."]), *(f":(exclude){path}" for path in exclude))
    return {name.decode("utf-8") for name in selected.split(b"\0") if name}.__contains__


def portable_relative(path: str) -> bool:
    """A repository-relative path with forward slashes, no drive, no parent step and no empty part."""
    parts = path.rstrip("/").split("/")
    return bool(path) and "\\" not in path and ":" not in path and not path.startswith("/") and \
        all(part not in ("", ".", "..") for part in parts)


def reject_linked_path(repository: Path, relative: str) -> None:
    """Reject every symlink or Windows reparse component before consulting submodule metadata."""
    current = repository
    for part in Path(relative).parts:
        current /= part
        status = current.lstat()
        if stat.S_ISLNK(status.st_mode) or getattr(status, "st_file_attributes", 0) & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400):
            raise ValueError(f"Linked source paths are not accepted: {current}")


def clean_commit(repository: Path) -> dict:
    """Require a complete, clean checkout and record its commit/tree without capturing ignored artifacts."""
    if Path(git(repository, "rev-parse", "--show-toplevel").decode().strip()).resolve() != repository.resolve():
        raise ValueError(f"Source is not an initialized repository: {repository}")
    commit = git(repository, "rev-parse", "HEAD").decode().strip()
    if git(repository, "status", "--porcelain=v1", "--untracked-files=all"):
        raise ValueError(f"Pinned shared source has uncommitted changes: {repository}")
    return {"commit": commit, "tree": git(repository, "rev-parse", f"{commit}^{{tree}}").decode().strip(), "sourceClean": True}


def committed_tooling(repository: Path) -> dict:
    """Admit only unchanged committed validation tools, independently of unrelated root product edits."""
    commit = git(repository, "rev-parse", "HEAD").decode().strip()
    if git(repository, "status", "--porcelain=v1", "--untracked-files=all", "--", *TOOLING_FILES):
        raise ValueError("Validation tooling has uncommitted changes.")
    files = []
    for name in TOOLING_FILES:
        reject_linked_path(repository, name)
        records = git(repository, "ls-tree", "-z", commit, "--", name).split(b"\0")
        if len(records) != 2 or not records[0]:
            raise ValueError(f"Validation tool is not one committed regular file: {name}")
        metadata, _ = records[0].split(b"\t", 1)
        mode, kind, oid = metadata.decode().split()
        if kind != "blob" or mode not in {"100644", "100755"}:
            raise ValueError(f"Validation tool is not a committed regular file: {name}")
        files.append({"path": name, "gitBlob": oid, "sha256": hashlib.sha256(git(repository, "cat-file", "blob", oid)).hexdigest()})
    return {"commit": commit, "tree": git(repository, "rev-parse", f"{commit}^{{tree}}").decode().strip(),
            "snapshotKind": "committed-validation-tools", "files": files}


def shared_submodule(repository: Path, app_commit: str | None = None) -> dict | None:
    """Validate the agreed index or committed gitlink against its clean checkout and matching metadata."""
    raw = (git(repository, "ls-tree", "-z", app_commit, "--", SHARED_SUBMODULE) if app_commit else
           git(repository, "ls-files", "--stage", "-z", "--", SHARED_SUBMODULE))
    if not raw:
        return None
    records = [entry for entry in raw.split(b"\0") if entry]
    if len(records) != 1:
        raise ValueError("The shared dependency must be exactly one unconflicted Git submodule.")
    metadata, path = records[0].split(b"\t", 1)
    if app_commit:
        mode, kind, commit = metadata.decode().split()
        valid = mode == "160000" and kind == "commit"
    else:
        mode, commit, stage = metadata.decode().split()
        valid = mode == "160000" and stage == "0"
    if not valid or path.decode() != SHARED_SUBMODULE:
        raise ValueError("The shared dependency must be one Git submodule gitlink.")
    reject_linked_path(repository, SHARED_SUBMODULE)
    module = repository / SHARED_SUBMODULE
    result = clean_commit(module)
    if result["commit"] != commit:
        raise ValueError("The shared checkout does not match its selected gitlink commit.")
    configuration = ("--blob", app_commit + ":.gitmodules") if app_commit else ("-f", ".gitmodules")
    url = git(repository, "config", *configuration, "--get", "submodule.Multitool.Shared.url").decode().strip()
    configured_path = git(repository, "config", *configuration, "--get", "submodule.Multitool.Shared.path").decode().strip()
    if url != SHARED_URL or configured_path != SHARED_SUBMODULE:
        raise ValueError("Shared submodule metadata must use the agreed portable path and repository URL.")
    return {**result, "path": SHARED_SUBMODULE, "url": url, "gitlinkCommit": commit,
            "gitlinkOrigin": "commit" if app_commit else "index",
            **({"gitlinkOwnerCommit": app_commit} if app_commit else {})}


def add_bytes(archive: tarfile.TarFile, archive_name: str, data: bytes, mode: int = 0o644) -> str:
    """Add owned file bytes with deterministic tar metadata and return their SHA-256."""
    item = tarfile.TarInfo(archive_name)
    item.size = len(data)
    item.mode = mode
    archive.addfile(item, io.BytesIO(data))
    return hashlib.sha256(data).hexdigest()


def add_committed_tree(archive: tarfile.TarFile, repository: Path, commit: str, prefix: str,
                       shared_commit: str | None = None,
                       legacy_commits: dict[str, str] | None = None, keep=None) -> tuple[list[dict], list[dict]]:
    """Archive canonical Git blobs from one pinned tree; exclude artifacts and reject unrepresented nested links.
    `keep`, when given, is the release allowlist: a valid blob it refuses is recorded as left out, never archived."""
    files, omissions = [], []
    entries = git(repository, "ls-tree", "-r", "-z", "--full-tree", commit).split(b"\0")
    command = ["git", "--no-optional-locks", "-C", str(repository), "cat-file", "--batch"]
    with subprocess.Popen(command, stdin=subprocess.PIPE, stdout=subprocess.PIPE) as reader:
        def read_exact(size: int, oid: str) -> bytes:
            """Read one binary protocol field without mistaking short pipe reads for EOF."""
            chunks, remaining = [], size
            while remaining:
                chunk = reader.stdout.read(remaining)
                if not chunk:
                    raise RuntimeError(f"Truncated Git batch object: {oid}")
                chunks.append(chunk)
                remaining -= len(chunk)
            return b"".join(chunks)

        try:
            for entry in entries:
                if not entry:
                    continue
                metadata, raw_name = entry.split(b"\t", 1)
                mode, kind, oid = metadata.decode().split()
                name = raw_name.decode("utf-8")
                if PurePosixPath(name).is_absolute() or ".." in PurePosixPath(name).parts or "\\" in name or ":" in name:
                    raise ValueError(f"Nonportable committed source path: {name}")
                is_link = mode == "160000" or kind == "commit"
                if shared_commit is not None and is_link and name != SHARED_SUBMODULE and (
                    not legacy_commits or legacy_commits.get(name) != oid or excluded(name)
                ):
                    raise ValueError(f"Pinned source contains an unsupported symlink or nested gitlink: {name}")
                if excluded(name):
                    omissions.append({"path": name, "reason": "fixture/output/build metadata exclusion"})
                    continue
                if name == SHARED_SUBMODULE and shared_commit is not None:
                    if mode != "160000" or kind != "commit" or oid != shared_commit:
                        raise ValueError("Committed application Shared gitlink does not match its validated checkout.")
                    omissions.append({"path": name, "reason": "separately captured committed shared gitlink"})
                    continue
                if is_link and legacy_commits and legacy_commits.get(name) == oid and mode == "160000" and kind == "commit":
                    omissions.append({"path": name, "reason": "separately captured committed legacy gitlink"})
                    continue
                if kind != "blob" or mode not in {"100644", "100755"}:
                    raise ValueError(f"Pinned source contains an unsupported symlink or nested gitlink: {name}")
                if keep is not None and not keep(name):
                    omissions.append({"path": name, "reason": "left out by the release allowlist"})
                    continue
                reader.stdin.write(oid.encode("ascii") + b"\n")
                reader.stdin.flush()
                header = reader.stdout.readline(256)
                fields = header[:-1].split(b" ") if header.endswith(b"\n") else []
                if len(fields) != 3 or fields[0] != oid.encode("ascii") or fields[1] != b"blob" or not fields[2].isdigit():
                    raise RuntimeError(f"Invalid Git batch object header for {oid}: {header!r}")
                data = read_exact(int(fields[2]), oid)
                if read_exact(1, oid) != b"\n":
                    raise RuntimeError(f"Invalid Git batch object terminator: {oid}")
                digest = add_bytes(archive, f"{prefix}/{name}", data, 0o755 if mode == "100755" else 0o644)
                files.append({"path": name, "sha256": digest, "gitBlob": oid, "gitMode": mode})
            reader.stdin.close()
            code = reader.wait(timeout=30)
            if code:
                raise subprocess.CalledProcessError(code, command)
        except BaseException:
            try:
                reader.stdin.close()
            except BrokenPipeError:
                pass
            if reader.poll() is None:
                reader.kill()
            reader.wait(timeout=30)
            raise
    return files, omissions


def committed_legacy_gitlinks(repository: Path, commit: str) -> list[dict]:
    """Admit declared, initialized clean legacy sources at their committed pins, without nested dependencies."""
    result = []
    for entry in git(repository, "ls-tree", "-r", "-z", "--full-tree", commit).split(b"\0"):
        if not entry:
            continue
        metadata, raw_name = entry.split(b"\t", 1)
        mode, kind, oid = metadata.decode().split()
        if mode != "160000" and kind != "commit":
            continue
        name = raw_name.decode("utf-8")
        if name == SHARED_SUBMODULE:
            continue
        refusal = f"Pinned source contains an unsupported symlink or nested gitlink: {name}"
        if mode != "160000" or kind != "commit" or excluded(name) or PurePosixPath(name).is_absolute() or (
            ".." in PurePosixPath(name).parts or "\\" in name or ":" in name
        ):
            raise ValueError(refusal)
        declarations = git(repository, "config", "--blob", commit + ":.gitmodules", "--get-regexp",
                           r"^submodule\..*\.path$").decode().splitlines()
        matches = [line.split(maxsplit=1)[0][:-5] for line in declarations
                   if len(line.split(maxsplit=1)) == 2 and line.split(maxsplit=1)[1] == name]
        if len(matches) != 1:
            raise ValueError(refusal + "; one committed .gitmodules declaration is required")
        urls = git(repository, "config", "--blob", commit + ":.gitmodules", "--get-all", matches[0] + ".url").decode().splitlines()
        if len(urls) != 1 or not urls[0].startswith(("https://", "http://", "ssh://", "git://")):
            raise ValueError(refusal + "; a portable committed repository URL is required")
        module = repository / name
        try:
            reject_linked_path(repository, name)
            revision = clean_commit(module)
        except (OSError, subprocess.CalledProcessError) as error:
            raise ValueError(refusal + "; an initialized committed checkout is required") from error
        if revision["commit"] != oid:
            raise ValueError(f"Legacy checkout does not match its committed gitlink commit: {name}")
        for child in git(module, "ls-tree", "-r", "-z", "--full-tree", oid).split(b"\0"):
            if child and (child.split(b"\t", 1)[0].split()[0] == b"160000" or
                          child.split(b"\t", 1)[0].split()[1] == b"commit"):
                raise ValueError(refusal + "; nested legacy dependencies are unsupported")
        result.append({**revision, "path": name, "url": urls[0], "gitlinkCommit": oid,
                       "gitlinkOrigin": "commit", "gitlinkOwnerCommit": commit})
    return result


def add_repository(archive: tarfile.TarFile, label: str, repository: Path, workspace, baseline: Path | None = None,
                   source_only: bool = False, committed_app: bool = False, commit: str | None = None,
                   exclude=(), include=()) -> dict:
    """Capture selected working or committed app source, or clean root Shared, with separate dependency provenance.

    A committed app may name `commit` (captured instead of HEAD; nothing is checked out) and a release allowlist: its
    own paths less `exclude`, and only the `include` paths of its pinned Shared (all of them when none is given)."""
    if committed_app and (not source_only or label == "shared"):
        raise ValueError("Committed app capture requires a source-only application selection.")
    if (commit or exclude or include) and not committed_app:
        raise ValueError("A commit or a release allowlist applies only to a committed app.")
    read = commit or "HEAD"
    head = resolve_commit(repository, read)
    if source_only and label == "shared":
        revision = clean_commit(repository)
        entries, omissions = add_committed_tree(archive, repository, revision["commit"], label)
        if clean_commit(repository) != revision:
            raise RuntimeError("Shared root changed during snapshot.")
        return {"repository": str(repository), "files": entries, "revision": revision,
                "snapshotKind": "committed-git-blobs", "excluded": omissions}
    module = shared_submodule(repository, head if committed_app else None) if label != "shared" else None
    if source_only and module is None:
        raise ValueError(f"Source-only app snapshot requires {SHARED_SUBMODULE}: {repository}")
    if committed_app:
        legacy = committed_legacy_gitlinks(repository, head)
        entries, omissions = add_committed_tree(archive, repository, head, label, module["commit"],
                                                {item["path"]: item["commit"] for item in legacy},
                                                keep=release_filter(repository, head, exclude=exclude))
        application_files = len(entries)
        files, module_omissions = add_committed_tree(archive, repository / SHARED_SUBMODULE, module["commit"],
                                                    f"{label}/{SHARED_SUBMODULE}",
                                                    keep=release_filter(repository / SHARED_SUBMODULE, module["commit"],
                                                                        include=include))
        entries.extend({**entry, "path": SHARED_SUBMODULE + "/" + entry["path"]} for entry in files)
        legacy_gitlinks = []
        for item in legacy:
            children, child_omissions = add_committed_tree(archive, repository / item["path"], item["commit"],
                                                          f"{label}/{item['path']}")
            entries.extend({**entry, "path": item["path"] + "/" + entry["path"]} for entry in children)
            legacy_gitlinks.append({**item, "snapshotKind": "committed-git-blobs", "fileCount": len(children),
                                    "excluded": child_omissions})
        try:
            if committed_legacy_gitlinks(repository, head) != legacy:
                raise RuntimeError("Committed legacy submodule changed during snapshot.")
        except (ValueError, OSError, subprocess.CalledProcessError) as error:
            raise RuntimeError("Committed legacy submodule changed during snapshot.") from error
        if resolve_commit(repository, read) != head or shared_submodule(repository, head) != module:
            raise RuntimeError("Committed application or Shared submodule changed during snapshot.")
        result = {"repository": str(repository), "files": sorted(entries, key=lambda entry: entry["path"]),
                  "baseCommit": head, "revision": {"commit": head, "tree": git(repository, "rev-parse", f"{head}^{{tree}}").decode().strip()},
                  "snapshotKind": "committed-app-and-pinned-submodule",
                  "submodules": [{**module, "snapshotKind": "committed-git-blobs", "fileCount": len(files), "excluded": module_omissions}],
                  "legacyGitlinks": legacy_gitlinks, "excluded": omissions}
        if commit:
            result["selectedCommit"] = commit
        if exclude or include:
            result["releaseAllowlist"] = {"applicationExcluded": list(exclude), "sharedIncluded": list(include),
                                          "applicationFiles": application_files,
                                          "sharedFiles": len(files)}
        return result
    catalog = set(workspace.paths(repository))
    names = set(catalog)
    if baseline is not None and baseline.is_file():
        names.update(json.loads(baseline.read_text(encoding="utf-8"))["files"])
    entries = []
    omissions = []
    legacy_gitlinks = []
    for raw in git(repository, "ls-files", "--stage", "-z").split(b"\0"):
        if not raw:
            continue
        metadata, raw_name = raw.split(b"\t", 1)
        mode, commit, stage = metadata.decode().split()
        name = raw_name.decode("utf-8")
        if mode == "160000" and name != SHARED_SUBMODULE:
            if stage != "0":
                raise ValueError(f"Conflicted legacy gitlink: {name}")
            if not any(candidate.startswith(name + "/") for candidate in names):
                raise ValueError(f"Legacy gitlink has no explicit flattened source catalog: {name}")
            legacy_gitlinks.append({"path": name, "gitlinkCommit": commit, "gitlinkOrigin": "index",
                                   "snapshotKind": "baseline-cataloged-working-files", "sourceClean": None})
    for name in sorted(names):
        if excluded(name) or (module is not None and (name == SHARED_SUBMODULE or name.startswith(SHARED_SUBMODULE + "/"))):
            omissions.append({"path": name, "reason": "fixture/output exclusion or separately captured shared gitlink"})
            continue
        if PurePosixPath(name).is_absolute() or ".." in PurePosixPath(name).parts or "\\" in name or ":" in name:
            raise ValueError(f"Nonportable application source path: {name}")
        source = repository / name
        if not source.exists() and not source.is_symlink():
            omissions.append({"path": name, "reason": "deleted working source"})
            continue
        reject_linked_path(repository, name)
        if not source.is_file():
            if any(item["path"] == name for item in legacy_gitlinks):
                omissions.append({"path": name, "reason": "legacy gitlink directory; explicit baseline children captured separately"})
                continue
            raise ValueError(f"Unrepresented application directory or gitlink: {name}")
        data = source.read_bytes()
        digest = add_bytes(archive, f"{label}/{name}", data)
        if workspace.digest(source) != digest:
            raise RuntimeError(f"Source changed during snapshot: {source}")
        entries.append({"path": name, "sha256": digest})
    modules = []
    if module is not None:
        files, module_omissions = add_committed_tree(archive, repository / SHARED_SUBMODULE, module["commit"], f"{label}/{SHARED_SUBMODULE}")
        entries.extend({**entry, "path": SHARED_SUBMODULE + "/" + entry["path"]} for entry in files)
        if shared_submodule(repository) != module:
            raise RuntimeError("Shared submodule changed during snapshot.")
        modules.append({**module, "snapshotKind": "committed-git-blobs", "fileCount": len(files), "excluded": module_omissions})
    if git(repository, "rev-parse", "HEAD").decode().strip() != head or set(workspace.paths(repository)) != catalog:
        raise RuntimeError("Application revision or file catalog changed during snapshot.")
    for entry in entries:
        if "gitBlob" not in entry and workspace.digest(repository / entry["path"]) != entry["sha256"]:
            raise RuntimeError(f"Application source changed during snapshot: {entry['path']}")
    return {"repository": str(repository), "files": sorted(entries, key=lambda entry: entry["path"]),
            "baseCommit": head, "snapshotKind": "working-app-and-pinned-submodule" if module is not None else "working-app",
            "submodules": modules,
            "legacyGitlinks": legacy_gitlinks, "excluded": omissions}


def repository_paths(root: Path, applications: list[str], overrides: list[str], consumer_only: bool = False) -> dict[str, Path]:
    """Select default or explicit candidate roots; reject ambiguous or unused overrides before writing output."""
    defaults = {"otv": root / ".worktrees/OTWINRe", "awt": root / ".worktrees/JimmyPCTool",
                "nmt": root / ".worktrees/NeversoftMultitool",
                "bmt": root / ".worktrees/Xbox360MemoryCarver", "shared": root}
    if any(application not in defaults for application in applications):
        raise ValueError("Repository selection requires known application names.")
    if consumer_only:
        if overrides:
            raise ValueError("Repository overrides cannot be used with --consumer-only.")
        return {}
    selected = {key: value for key, value in defaults.items() if key in applications}
    overridden = set()
    for declaration in overrides:
        application, separator, name = declaration.partition("=")
        if not separator or application not in selected or application in overridden:
            raise ValueError("Each repository override requires a distinct APP selected by --apps.")
        candidate = Path(name)
        if not candidate.is_absolute() or not candidate.is_dir():
            raise ValueError(f"Repository override requires an existing absolute directory: {declaration}")
        selected[application] = candidate.resolve()
        overridden.add(application)
    return selected


def main() -> None:
    """Archive one fresh validation label, preserving legacy package gates or selecting source-only dependencies explicitly."""
    parser = argparse.ArgumentParser()
    parser.add_argument("--label", default=datetime.now(timezone.utc).strftime("acceptance-%Y%m%dT%H%M%SZ"))
    parser.add_argument("--consumer-only", action="store_true")
    parser.add_argument("--consumer", choices=["standard", "neutral"], default="standard")
    parser.add_argument("--source-only", action="store_true", help="Capture clean pinned shared source; omit historical packages and package-consumer artifacts")
    parser.add_argument("--committed-app", action="append", default=[], choices=["otv", "awt", "nmt", "bmt"],
                        metavar="APP", help="Capture this selected source-only application's HEAD blobs instead of working edits; repeat per app")
    parser.add_argument("--nmt-records", action="store_true", help="Check the published Neversoft CLI on four original US PlayStation discs")
    parser.add_argument("--corpus", action="append", default=[], metavar="APP=ABSOLUTE_PATH", help="Record an explicitly selected external corpus; its bytes are never archived")
    parser.add_argument("--fixture", action="append", default=[], metavar="NAME=ABSOLUTE_FILE", help="Record an external named fixture and SHA-256; currently otv-dls supplies the MIDI gate")
    parser.add_argument("--apps", nargs="+", choices=["otv", "awt", "nmt", "bmt", "shared"], default=["otv", "awt"])
    parser.add_argument("--repository", action="append", default=[], metavar="APP=ABSOLUTE_PATH", help="Capture an explicitly selected candidate checkout instead of its default workspace")
    parser.add_argument("--commit", action="append", default=[], metavar="APP=COMMIT",
                        help="Capture this full commit id of a --committed-app instead of its HEAD; nothing is checked out")
    parser.add_argument("--app-exclude", action="append", default=[], metavar="APP=PATH",
                        help="Exclude a Git pathspec from a --committed-app (its release allowlist); repeat per path")
    parser.add_argument("--shared-include", action="append", default=[], metavar="APP=PATH",
                        help="Capture only these paths of a --committed-app's pinned Shared (its release allowlist); repeat per path")
    args = parser.parse_args()
    if not args.label.replace("-", "").replace("_", "").isalnum():
        raise ValueError("Validation label must be a single portable directory component")
    if args.source_only and args.consumer_only:
        raise ValueError("Source-only snapshots cannot select the historical package-only consumer.")
    if args.committed_app and (not args.source_only or len(set(args.committed_app)) != len(args.committed_app)
                              or not set(args.committed_app).issubset(args.apps)):
        raise ValueError("Each --committed-app requires a distinct application selected by --apps with --source-only.")
    commits, excludes, includes = {}, {}, {}
    for option, value in [("--commit", item) for item in args.commit] + [("--app-exclude", item) for item in args.app_exclude] + \
            [("--shared-include", item) for item in args.shared_include]:
        application, separator, rest = value.partition("=")
        if not separator or application not in args.committed_app:
            raise ValueError(f"{option} {value}: each names a --committed-app as APP=...")
        if option == "--commit":
            if application in commits or len(rest) != 40 or any(c not in "0123456789abcdef" for c in rest):
                raise ValueError(f"--commit {value}: one full 40-character commit id per application")
            commits[application] = rest
        elif not portable_relative(rest):
            raise ValueError(f"{option} {value}: the path must be repository-relative with forward slashes")
        else:
            (excludes if option == "--app-exclude" else includes).setdefault(application, []).append(rest.rstrip("/"))
    root = Path(__file__).resolve().parents[2]
    repositories = repository_paths(root, args.apps, args.repository, args.consumer_only)
    tooling_revision = committed_tooling(root) if args.source_only else {"baseCommit": git(root, "rev-parse", "HEAD").decode().strip()}
    spec = importlib.util.spec_from_file_location("workspace", root / "tools/workspace.py")
    workspace = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(workspace)
    output = root / "TestOutput/linux-acceptance" / args.label
    manifest = {"label": args.label, "createdUtc": datetime.now(timezone.utc).isoformat(), "sources": {}, "packages": [],
                "dependencyMode": "source-only" if args.source_only else "historical-packages", "externalCorpora": {}, "externalFixtures": {},
                "toolingRevision": tooling_revision}
    for declaration in args.corpus:
        application, separator, name = declaration.partition("=")
        if not separator or application not in {"awt", "nmt", "bmt", "otv"} or application in manifest["externalCorpora"] or not Path(name).is_absolute():
            raise ValueError("Each corpus requires a distinct known APP=ABSOLUTE_PATH.")
        if not Path(name).is_dir():
            raise ValueError(f"Explicit corpus directory is missing: {name}")
        manifest["externalCorpora"][application] = str(Path(name).resolve())
    if args.nmt_records:
        if "nmt" not in args.committed_app or "nmt" not in manifest["externalCorpora"]:
            raise ValueError("--nmt-records requires --committed-app nmt and --corpus nmt=PATH")
        manifest["nmtRecords"] = True
    for declaration in args.fixture:
        identifier, separator, name = declaration.partition("=")
        if not separator or identifier != "otv-dls" or identifier in manifest["externalFixtures"] or not Path(name).is_absolute() or not Path(name).is_file():
            raise ValueError("Each fixture requires a distinct supported NAME=ABSOLUTE_FILE (otv-dls).")
        manifest["externalFixtures"][identifier] = {"path": str(Path(name).resolve()), "sha256": workspace.digest(Path(name))}
    # An absent external input must not consume the requested label. Keep existing output protected.
    output.mkdir(parents=True, exist_ok=False)
    with tarfile.open(output / "source.tar", "w") as archive:
        for label, repository in repositories.items():
            baseline = repository.parent / f"{repository.name}.baseline.json"
            manifest["sources"][label] = add_repository(archive, label, repository, workspace,
                baseline if repository.parent == root / ".worktrees" else None, args.source_only, label in args.committed_app,
                commits.get(label), excludes.get(label, ()), includes.get(label, ()))
        for package in ([] if args.source_only else sorted((root / "TestOutput/packages").glob("*.nupkg"))):
            archive.add(package, arcname=f"packages/{package.name}", recursive=False)
            manifest["packages"].append({"path": package.name, "sha256": workspace.digest(package)})
        consumer_entries = []
        consumer_root = root / "tools/validation" / ("neutral-scene-consumer" if args.consumer == "neutral" else "package-consumer")
        for source in ([] if args.source_only else sorted(consumer_root.glob("*"))):
            if source.is_file():
                data = source.read_bytes()
                item = tarfile.TarInfo(f"consumer/{source.name}")
                item.size = len(data)
                item.mode = 0o644
                archive.addfile(item, io.BytesIO(data))
                digest = hashlib.sha256(data).hexdigest()
                if workspace.digest(source) != digest:
                    raise RuntimeError(f"Consumer source changed during snapshot: {source}")
                consumer_entries.append({"path": source.name, "sha256": digest})
        if not args.source_only:
            manifest["sources"]["consumer"] = {"repository": str(consumer_root), "files": consumer_entries}
        validation_entries = []
        for name in VALIDATION_HELPERS:
            source = root / "tools/validation" / name
            data = git(root, "show", tooling_revision["commit"] + ":tools/validation/" + name) if args.source_only else source.read_bytes()
            item = tarfile.TarInfo(f"validation/{name}")
            item.size = len(data)
            item.mode = 0o644
            archive.addfile(item, io.BytesIO(data))
            digest = hashlib.sha256(data).hexdigest()
            if not args.source_only and workspace.digest(source) != digest:
                raise RuntimeError(f"Validation helper changed during snapshot: {source}")
            validation_entries.append({"path": name, "sha256": digest})
        manifest["sources"]["validation"] = {"repository": str(root / "tools/validation"), "files": validation_entries}
    manifest["archiveSha256"] = workspace.digest(output / "source.tar")
    if args.source_only and committed_tooling(root) != tooling_revision:
        raise RuntimeError("Validation tooling changed during snapshot.")
    (output / "source-manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(json.dumps({"label": args.label, "archive": str(output / "source.tar"),
                      "sha256": manifest["archiveSha256"],
                      "sourceFiles": {key: len(value["files"]) for key, value in manifest["sources"].items()}}, indent=2))


if __name__ == "__main__":
    main()
