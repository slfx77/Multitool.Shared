"""Independently inspect explicit private FO3/FNV LIP folders; never modifies assets.

Python 3.10+. Example from the shared workspace:
  python tools/validation/lip/inspect_corpus.py \
    --root . --directory TestOutput/lip-research/fnv \
    --output TestOutput/lip-research/fnv-independent.json

The JSON manifest feeds the opt-in LipCorpusTests differential check. No default
corpus location, game files, external dependencies or downloaded code is used.
"""

import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import struct


def inspect(path: Path, root: Path) -> dict:
    """Read one bounded file and report decoded shape and independent sample statistics."""
    if path.stat().st_size > 5 * 1024 * 1024:
        raise ValueError("encoded size limit")
    data = path.read_bytes()
    revision, declared, flags = struct.unpack_from("<III", data)
    if (revision, flags) != (1, 1):
        raise ValueError(f"unsupported revision/flags {revision}/{flags}")
    if not 24 <= declared <= 64 * 1024 * 1024 + 16:
        raise ValueError("declared size limit")
    expected = declared - 16
    expanded = bytearray()
    position = 12
    while position < len(data):
        marker = data.find(b"\0", position)
        if marker == -1:
            marker = len(data)
        if len(expanded) + marker - position > expected:
            raise ValueError("excess literal bytes")
        expanded.extend(data[position:marker])
        if marker == len(data):
            break
        count = struct.unpack_from("<H", data, marker + 1)[0]
        if count == 0 or len(expanded) + count > expected:
            raise ValueError("invalid zero-run length")
        expanded.extend(bytes(count))
        position = marker + 3
    frames, start = struct.unpack_from("<Ii", expanded)
    if len(expanded) != expected or len(expanded) != 8 + frames * 132:
        raise ValueError("decoded size or row shape mismatch")
    values = [item[0] for item in struct.iter_unpack("<f", expanded[8:])]
    if not all(map(math.isfinite, values)):
        raise ValueError("non-finite sample")
    return {"path": path.relative_to(root).as_posix(), "sha256": hashlib.sha256(data).hexdigest(),
            "header": [revision, declared, flags], "expanded": len(expanded),
            "n": frames, "start": start, "width": 33, "finite": True,
            "min": min(values, default=0), "max": max(values, default=0)}


def is_link(path: Path) -> bool:
    """Exclude symlinks and Windows junctions while retaining explicit ordinary input roots."""
    return path.is_symlink() or getattr(path, "is_junction", lambda: False)()


def main() -> int:
    """Inspect only user-selected directories, write a deterministic manifest, and fail on any rejected input."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--directory", type=Path, action="append", required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    root = args.root.resolve(strict=True)
    files = set()
    for selected in args.directory:
        if is_link(selected):
            parser.error(f"linked directory is not a corpus root: {selected}")
        directory = selected.resolve(strict=True)
        if not directory.is_relative_to(root):
            parser.error(f"directory must belong to --root: {directory}")
        for parent, folders, names in os.walk(directory, followlinks=False):
            folders[:] = [name for name in folders if not is_link(Path(parent) / name)]
            for name in names:
                path = Path(parent) / name
                if path.suffix.lower() == ".lip" and not is_link(path):
                    files.add(path)
    if not files:
        parser.error("explicit directories contain no LIP files")
    if args.output.resolve() in files:
        parser.error("output must not replace an input asset")
    rows = []
    failures = 0
    for path in sorted(files):
        try:
            rows.append(inspect(path, root))
        except (OSError, ValueError, struct.error) as exception:
            failures += 1
            rows.append({"path": path.relative_to(root).as_posix(), "error": str(exception)})
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(rows, indent=2) + "\n", encoding="utf-8")
    print(f"Inspected {len(rows)} files; rejected {failures}; manifest {args.output}")
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
