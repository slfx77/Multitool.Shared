"""Verify the exact upstream source closure and the explicitly declared local patch."""
from hashlib import sha256
import json
from pathlib import Path


def verify(root: Path) -> dict:
    """Reject undeclared source edits, missing inputs, and additional compiler inputs."""
    upstream = json.loads((root / "UPSTREAM.json").read_text(encoding="utf-8"))
    patch = json.loads((root / "PATCH.json").read_text(encoding="utf-8"))
    if upstream["commit"] != patch["upstreamCommit"]:
        raise ValueError("Patch and source refer to different upstream commits.")
    changes = {entry["path"]: entry for entry in patch["files"]}
    expected = {entry["path"]: entry for entry in upstream["files"]}
    if not changes.keys() <= expected.keys():
        raise ValueError("Patch contains a path outside the upstream manifest.")
    for path, source in expected.items():
        digest = source["sha256"]
        if path in changes:
            if changes[path]["upstreamSha256"] != digest:
                raise ValueError(f"Incorrect original patch identity: {path}")
            digest = changes[path]["patchedSha256"]
        if sha256((root / "upstream" / path).read_bytes()).hexdigest() != digest:
            raise ValueError(f"Source identity mismatch: {path}")
    for source in (root / "upstream").rglob("*.cs"):
        relative = source.relative_to(root / "upstream")
        if any(part in ("bin", "obj") for part in relative.parts):
            continue
        if relative.as_posix() not in expected:
            raise ValueError(f"Unexpected compiler input: {relative}")
    if sha256((root / patch["patch"]).read_bytes()).hexdigest() != patch["patchSha256"]:
        raise ValueError("Patch artifact identity mismatch.")
    return {"upstream": upstream["commit"], "files": len(expected),
            "patchedFiles": len(changes), "patch": patch["id"], "verified": True}


if __name__ == "__main__":
    print(json.dumps(verify(Path(__file__).resolve().parent)))
