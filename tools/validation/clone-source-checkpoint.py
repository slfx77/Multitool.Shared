"""Create a reviewable source checkpoint and clean recursive validation checkout."""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import subprocess
import tempfile
from pathlib import Path


def git(root: Path, *arguments: str, env: dict[str, str] | None = None, data: bytes | None = None) -> bytes:
    """Run an explicit Git operation, preserving command failures and avoiding optional index writes."""
    return subprocess.run(["git", "--no-optional-locks", "-C", str(root), *arguments],
                          input=data, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE, env=env).stdout


def digest(path: Path) -> str:
    """Hash a source or index file without loading the complete file into memory."""
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def clone_checkpoint(source: Path, destination: Path, shared_origin: Path, excluded: tuple[str, ...] = ()) -> dict:
    """Snapshot Git-cataloged source through a private index and recursively clone its exact dependency pins.

    The source HEAD and index remain unchanged. Excluded paths retain their HEAD
    version in the validation commit, and their working hashes remain in the receipt.
    The shared URL override applies only during dependency transfer; project builds
    resolve the resulting ordinary submodule checkout.
    """
    source, destination, shared_origin = source.resolve(), destination.resolve(), shared_origin.resolve()
    if destination.exists():
        raise ValueError("The validation checkout destination must not already exist.")
    if destination.is_relative_to(source):
        raise ValueError("The validation checkout must be outside its consumer source tree.")
    if any(not name or Path(name).is_absolute() or ".." in Path(name).parts for name in excluded):
        raise ValueError("Excluded paths must be repository-relative paths.")
    head = git(source, "rev-parse", "HEAD").decode().strip()
    index_path = Path(git(source, "rev-parse", "--path-format=absolute", "--git-path", "index").decode().strip())
    index_hash = digest(index_path)
    entries = git(source, "ls-files", "--stage", "-z").split(b"\0")
    links = {}
    for entry in entries:
        if not entry:
            continue
        metadata, raw_name = entry.split(b"\t", 1)
        mode, commit, stage = metadata.decode().split()
        if stage != "0":
            raise ValueError("Resolve staged merge conflicts before making a source checkpoint.")
        if mode == "160000":
            links[raw_name.decode()] = commit
    if "shared/Multitool.Shared" not in links:
        raise ValueError("The source consumer has no pinned shared submodule.")
    module = source / "shared/Multitool.Shared"
    if git(module, "rev-parse", "HEAD").decode().strip() != links["shared/Multitool.Shared"]:
        raise ValueError("The shared checkout does not match its recorded index gitlink.")
    if git(module, "status", "--porcelain", "--untracked-files=normal").strip():
        raise ValueError("The shared checkout contains uncommitted source changes.")
    names = sorted(set(raw.decode() for raw in git(source, "ls-files", "--cached", "--others", "--exclude-standard", "-z").split(b"\0") if raw))
    skipped = {}
    files = {}
    selected = []
    for name in names:
        path = source / name
        if any(name == item or name.startswith(item.rstrip("/") + "/") for item in excluded):
            skipped[name] = digest(path) if path.is_file() else None
            continue
        if name in links:
            continue
        if path.is_symlink():
            raise ValueError(f"Source links require explicit validation: {name}")
        if path.exists() and not path.is_file():
            raise ValueError(f"Unexpected catalog directory outside a gitlink: {name}")
        files[name] = digest(path) if path.is_file() else None
        selected.append(name)
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="checkpoint-index-", dir=destination.parent) as temp:
        environment = os.environ.copy()
        environment["GIT_INDEX_FILE"] = str(Path(temp) / "index")
        environment["GIT_TERMINAL_PROMPT"] = "0"
        git(source, "read-tree", head, env=environment)
        if selected:
            path_list = Path(temp) / "paths.bin"
            path_list.write_bytes(b"\0".join(name.encode() for name in selected) + b"\0")
            git(source, "add", "--all", "--pathspec-from-file=" + str(path_list), "--pathspec-file-nul", env=environment)
        for name, commit in links.items():
            git(source, "update-index", "--add", "--cacheinfo", "160000," + commit + "," + name, env=environment)
        if any((digest(source / name) if (source / name).is_file() else None) != value for name, value in files.items()):
            raise RuntimeError("Consumer source changed while creating the validation checkpoint.")
        tree = git(source, "write-tree", env=environment).decode().strip()
        commit = git(source, "commit-tree", tree, "-p", head, env=environment,
                     data=b"Capture shared foundation validation source\n").decode().strip()
    if digest(index_path) != index_hash or git(source, "rev-parse", "HEAD").decode().strip() != head:
        raise RuntimeError("Consumer HEAD or index changed during validation checkpoint creation.")
    git(destination.parent, "clone", "--quiet", "--no-checkout", "--no-local", str(source), str(destination))
    git(destination, "fetch", "--quiet", "origin", commit)
    git(destination, "checkout", "--quiet", "--detach", commit)
    git(destination, "-c", "protocol.file.allow=always", "-c",
        f"url.{shared_origin.as_posix()}.insteadOf=https://github.com/slfx77/Multitool.Shared.git",
        "submodule", "update", "--init", "--recursive")
    if git(destination, "status", "--porcelain", "--untracked-files=normal").strip():
        raise RuntimeError("The recursive validation checkout is not clean.")
    return {"source": str(source), "destination": str(destination), "parentCommit": head,
            "validationCommit": commit, "tree": tree, "gitlinks": links, "sourceIndexHash": index_hash,
            "sourceHeadAndIndexUnchanged": True, "workingFileHashes": files, "excludedWorkingFiles": skipped,
            "sharedTransferOrigin": str(shared_origin), "recursiveCheckoutClean": True,
            "note": "Local shared transfer validates the source build path; public remote availability remains a separate release prerequisite."}


def main() -> None:
    """Parse consumer paths and retain the exact recursive-checkout provenance receipt."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--destination", type=Path, required=True)
    parser.add_argument("--shared-origin", type=Path, required=True)
    parser.add_argument("--exclude", action="append", default=[])
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    receipt = clone_checkpoint(args.source, args.destination, args.shared_origin, tuple(args.exclude))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps({key: receipt[key] for key in ("destination", "validationCommit", "gitlinks", "recursiveCheckoutClean")}))


if __name__ == "__main__":
    main()
