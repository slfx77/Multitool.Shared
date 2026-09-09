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
    parser.add_argument("--apps", nargs="+", choices=["otv", "awt", "nmt", "shared"], default=["otv", "awt"])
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
                    "nmt": root / ".worktrees/NeversoftMultitool", "shared": root}
    repositories = {key: value for key, value in repositories.items() if key in args.apps}
    if args.consumer_only:
        repositories = {}
    with tarfile.open(output / "source.tar", "w") as archive:
        for label, repository in repositories.items():
            entries = []
            for name in workspace.paths(repository):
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
        for source in sorted((root / "tools/validation/package-consumer").glob("*")):
            if source.is_file():
                archive.add(source, arcname=f"consumer/{source.name}", recursive=False)
    manifest["archiveSha256"] = workspace.digest(output / "source.tar")
    (output / "source-manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(json.dumps({"label": args.label, "archive": str(output / "source.tar"),
                      "sha256": manifest["archiveSha256"],
                      "sourceFiles": {key: len(value["files"]) for key, value in manifest["sources"].items()}}, indent=2))


if __name__ == "__main__":
    main()
