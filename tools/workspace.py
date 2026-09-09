"""Preserve working source in isolated checkouts and integrate only reviewed changes."""

from __future__ import annotations

import argparse
import hashlib
import json
import shutil
import subprocess
import uuid
from pathlib import Path


def git(root: Path, *args: str) -> bytes:
    """Run Git without optional index writes and return its output."""
    return subprocess.check_output(["git", "--no-optional-locks", "-C", str(root), *args])


def digest(path: Path) -> str | None:
    """Return the file's SHA-256, or None when it does not exist."""
    if not path.is_file():
        return None
    with path.open("rb") as source:
        return hashlib.file_digest(source, "sha256").hexdigest()


def paths(root: Path) -> list[str]:
    """List tracked and nonignored untracked paths, excluding submodule directories."""
    raw = git(root, "ls-files", "--cached", "--others", "--exclude-standard", "-z")
    return sorted(set(p.decode("utf-8") for p in raw.split(b"\0") if p))


def snapshot(source: Path, target: Path) -> None:
    """Copy current source, including unfinished edits, without touching its index."""
    source, target = source.resolve(), target.resolve()
    if target.exists():
        raise ValueError(f"Snapshot destination already exists: {target}")
    target.parent.mkdir(parents=True, exist_ok=True)
    recovered = False
    try:
        head = git(source, "rev-parse", "HEAD").decode().strip()
        git(source, "worktree", "add", "--detach", "--no-checkout", str(target), head)
        git(target, "read-tree", head)
        catalog_root = source
    except subprocess.CalledProcessError:
        if target.exists():
            raise
        # Reconstruct metadata only in the copy. Original objects are read through
        # an alternate; original refs, index, and working files are never modified.
        metadata = source / ".git"
        if not all((metadata / name).exists() for name in ("HEAD", "index", "objects", "packed-refs")):
            raise ValueError(f"No recoverable Git metadata in {source}") from None
        target.mkdir()
        git(target, "init")
        for name in ("HEAD", "index", "packed-refs"):
            shutil.copy2(metadata / name, target / ".git" / name)
        alternate = target / ".git" / "objects" / "info" / "alternates"
        alternate.write_text((metadata / "objects").as_posix() + "\n", encoding="utf-8", newline="\n")
        head = git(target, "rev-parse", "HEAD").decode().strip()
        git(target, "cat-file", "-e", f"{head}^{{commit}}")
        catalog_root = target
        recovered = True
    names = paths(catalog_root)
    if recovered:
        # Read untracked files using the recovered metadata with the original
        # worktree, so ignore rules still come from the original source tree.
        raw = subprocess.check_output(["git", "--no-optional-locks", f"--git-dir={target / '.git'}",
                                       f"--work-tree={source}", "ls-files", "--others", "--exclude-standard", "-z"])
        names = sorted(set(names) | {p.decode("utf-8") for p in raw.split(b"\0") if p})
    entries: dict[str, str | None] = {}
    for name in names:
        original = source / name
        destination = target / name
        if original.is_dir():
            # A gitlink is a separate ownership boundary; preserve its current
            # source without changing that repository or initializing a remote.
            if (original / ".git").exists():
                for child in paths(original):
                    child_source = original / child
                    if child_source.is_file():
                        child_target = destination / child
                        child_target.parent.mkdir(parents=True, exist_ok=True)
                        shutil.copy2(child_source, child_target)
                        entries[f"{name}/{child}"] = digest(child_target)
            continue
        entries[name] = digest(original)
        if original.is_file():
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(original, destination)
            if digest(destination) != entries[name] or digest(original) != entries[name]:
                raise RuntimeError(f"Source changed during snapshot: {original}")
    manifest = {"source": str(source), "target": str(target), "head": head,
                "recoveredMetadata": recovered, "files": entries}
    (target.parent / f"{target.name}.baseline.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(json.dumps({"target": str(target), "files": len(entries), "head": head,
                      "recoveredMetadata": recovered}), flush=True)


def integrate(manifest_path: Path, apply: bool, exclude: tuple[str, ...] = ()) -> None:
    """Copy verified changes with baseline checks, retaining explicitly excluded work for a later increment."""
    prefixes = [name.replace("\\", "/").rstrip("/") for name in exclude]
    if any(not name or name.startswith("/") or ":" in name or
           any(part in ("", ".", "..") for part in name.split("/")) for name in prefixes):
        raise ValueError("Integration exclusions must be nonempty repository-relative file or directory paths.")
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    source, target = Path(manifest["source"]), Path(manifest["target"])
    baseline = manifest["files"]
    state_path = manifest_path.with_suffix(".integration.json")
    manifest_hash = digest(manifest_path)
    state = json.loads(state_path.read_text(encoding="utf-8")) if state_path.exists() else {
        "manifestHash": manifest_hash, "files": {}}
    if state.get("manifestHash") != manifest_hash:
        raise RuntimeError("The immutable baseline manifest changed after integration.")
    candidates = sorted(set(baseline) | set(state["files"]) | set(paths(target)))
    changes = []
    excluded = []
    already_applied = {}
    for name in candidates:
        if any(name == prefix or name.startswith(prefix + "/") for prefix in prefixes):
            excluded.append(name)
            continue
        if (target / name).is_dir():
            continue
        before, after = baseline.get(name), digest(target / name)
        expected = state["files"].get(name, before)
        if expected == after:
            continue
        current = digest(source / name)
        if current not in (expected, after):
            raise RuntimeError(f"Concurrent source change requires review: {source / name}")
        if current != after:
            changes.append({"path": name, "before": current, "after": after})
        else:
            already_applied[name] = after
    backup = None
    if apply:
        # Preserve every overwritten working file before applying any changes. Git
        # history alone cannot recover uncommitted source from the captured baseline.
        backup = manifest_path.parent / ".integration-backups" / target.name / uuid.uuid4().hex
        for change in changes:
            original = source / change["path"]
            if digest(original) != change["before"]:
                raise RuntimeError(f"Source changed during integration preparation: {original}")
            if original.is_file():
                saved = backup / change["path"]
                saved.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(original, saved)
        for change in changes:
            name = change["path"]
            destination = source / name
            if digest(destination) != change["before"]:
                raise RuntimeError(f"Source changed during integration: {destination}")
            if digest(target / name) != change["after"]:
                raise RuntimeError(f"Implementation changed during integration: {target / name}")
            if change["after"] is None:
                if destination.is_file():
                    destination.unlink()
            else:
                destination.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(target / name, destination)
            state["files"][name] = change["after"]
            state_path.write_text(json.dumps(state, indent=2), encoding="utf-8")
        if changes:
            backup.mkdir(parents=True, exist_ok=True)
            (backup / "changes.json").write_text(json.dumps(changes, indent=2), encoding="utf-8")
        if already_applied:
            state["files"].update(already_applied)
            state_path.write_text(json.dumps(state, indent=2), encoding="utf-8")
    print(json.dumps({"applied": apply, "backup": str(backup) if backup and changes else None,
                      "changes": changes, "excluded": excluded}, indent=2), flush=True)


def main() -> None:
    """Dispatch snapshot creation or conflict-checked integration."""
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    capture = commands.add_parser("snapshot")
    capture.add_argument("source", type=Path)
    capture.add_argument("target", type=Path)
    merge = commands.add_parser("integrate")
    merge.add_argument("manifest", type=Path)
    merge.add_argument("--apply", action="store_true")
    merge.add_argument("--exclude", action="append", default=[],
                       help="Defer this repository-relative file or directory; repeat for independent pending increments")
    args = parser.parse_args()
    if args.command == "snapshot":
        snapshot(args.source, args.target)
    else:
        integrate(args.manifest, args.apply, tuple(args.exclude))


if __name__ == "__main__":
    main()
