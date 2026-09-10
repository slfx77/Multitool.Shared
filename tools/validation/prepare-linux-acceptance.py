"""Archive exact Git-cataloged app sources and packages for a fresh Linux validation run."""
from __future__ import annotations

import argparse
import hashlib
import importlib.util
import io
import json
import tarfile
from datetime import datetime, timezone
from pathlib import Path


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--label", default=datetime.now(timezone.utc).strftime("acceptance-%Y%m%dT%H%M%SZ"))
    parser.add_argument("--consumer-only", action="store_true")
    parser.add_argument("--consumer", choices=["standard", "neutral"], default="standard")
    parser.add_argument("--apps", nargs="+", choices=["otv", "awt", "nmt", "bmt", "shared"], default=["otv", "awt"])
    args = parser.parse_args()
    if not args.label.replace("-", "").replace("_", "").isalnum():
        raise ValueError("Validation label must be a single portable directory component")
    root = Path(__file__).resolve().parents[2]
    spec = importlib.util.spec_from_file_location("workspace", root / "tools/workspace.py")
    workspace = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(workspace)
    output = root / "TestOutput/linux-acceptance" / args.label
    output.mkdir(parents=True, exist_ok=False)
    manifest = {"label": args.label, "createdUtc": datetime.now(timezone.utc).isoformat(), "sources": {}, "packages": []}
    repositories = {"otv": root / ".worktrees/OTWINRe", "awt": root / ".worktrees/JimmyPCTool",
                    "nmt": root / ".worktrees/NeversoftMultitool",
                    "bmt": root / ".worktrees/Xbox360MemoryCarver", "shared": root}
    repositories = {key: value for key, value in repositories.items() if key in args.apps}
    if args.consumer_only:
        repositories = {}
    with tarfile.open(output / "source.tar", "w") as archive:
        for label, repository in repositories.items():
            entries = []
            names = set(workspace.paths(repository))
            baseline = repository.parent / f"{repository.name}.baseline.json"
            if repository.parent == root / ".worktrees" and baseline.is_file():
                # Gitlinks have no nested index in the isolated source copies.
                # Their captured source paths remain in the immutable baseline.
                names.update(json.loads(baseline.read_text(encoding="utf-8"))["files"])
            for name in sorted(names):
                if name.split("/")[0].lower() in {"sample", "corpus", "testoutput", "artifacts", ".worktrees"}:
                    continue
                source = repository / name
                if not source.is_file() or source.is_symlink():
                    continue
                data = source.read_bytes()
                item = tarfile.TarInfo(f"{label}/{name}")
                item.size = len(data)
                item.mode = 0o644
                archive.addfile(item, io.BytesIO(data))
                digest = hashlib.sha256(data).hexdigest()
                if workspace.digest(source) != digest:
                    raise RuntimeError(f"Source changed during snapshot: {source}")
                entries.append({"path": name, "sha256": digest})
            manifest["sources"][label] = {"repository": str(repository), "files": entries}
        for package in sorted((root / "TestOutput/packages").glob("*.nupkg")):
            archive.add(package, arcname=f"packages/{package.name}", recursive=False)
            manifest["packages"].append({"path": package.name, "sha256": workspace.digest(package)})
        consumer_entries = []
        consumer_root = root / "tools/validation" / ("neutral-scene-consumer" if args.consumer == "neutral" else "package-consumer")
        for source in sorted(consumer_root.glob("*")):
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
        manifest["sources"]["consumer"] = {
            "repository": str(consumer_root), "files": consumer_entries}
        validation_entries = []
        for name in ["bmt-published-smoke.py", "awt-archive-smoke.py", "actor-published-smoke.py", "tri-published-smoke.py", "neutral-published-smoke.py"]:
            source = root / "tools/validation" / name
            data = source.read_bytes()
            item = tarfile.TarInfo(f"validation/{name}")
            item.size = len(data)
            item.mode = 0o644
            archive.addfile(item, io.BytesIO(data))
            digest = hashlib.sha256(data).hexdigest()
            if workspace.digest(source) != digest:
                raise RuntimeError(f"Validation helper changed during snapshot: {source}")
            validation_entries.append({"path": name, "sha256": digest})
        manifest["sources"]["validation"] = {"repository": str(root / "tools/validation"), "files": validation_entries}
    manifest["archiveSha256"] = workspace.digest(output / "source.tar")
    (output / "source-manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(json.dumps({"label": args.label, "archive": str(output / "source.tar"),
                      "sha256": manifest["archiveSha256"],
                      "sourceFiles": {key: len(value["files"]) for key, value in manifest["sources"].items()}}, indent=2))


if __name__ == "__main__":
    main()
