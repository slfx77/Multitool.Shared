"""Independent byte-level manifest for the observed little-endian FNV TRI subset.

Authored from the vendor's public layout facts and private corpus observations.
No vendor or engine implementation is included. Vertex/surface labels are
explicitly outside this corpus probe; the C# reader tests those synthetically.
"""

import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import struct


def inspect(path: Path) -> dict:
    """Walk original byte sections and collect independent scale/nonzero/target counts."""
    with path.open("rb") as source:
        data = source.read(16 * 1024 * 1024 + 1)
    if len(data) > 16 * 1024 * 1024:
        raise ValueError("encoded size limit")
    if data[:8] != b"FRTRI003" or len(data) < 64:
        raise ValueError("bad signature or short header")
    v, t, q, lv, ls, x, ext, md, ms, k = struct.unpack_from("<10i", data, 8)
    if v < 1 or min(t, q, lv, ls, x, md, ms, k) < 0 or ext & ~3:
        raise ValueError("invalid header")
    if v + k > 500_000 or md + ms > 4096:
        raise ValueError("domain count limit")
    if lv or ls:
        raise ValueError("labelled vertices/surfaces are outside this observed corpus profile")
    offset = 64

    def take(size: int) -> bytes:
        """Consume a bounded byte range using Python's unbounded integer arithmetic."""
        nonlocal offset
        if size < 0 or size > len(data) - offset:
            raise ValueError(f"truncated section at {offset}")
        block = data[offset:offset + size]
        offset += size
        return block

    def number() -> int:
        """Read a nonnegative signed little-endian count."""
        value = struct.unpack("<i", take(4))[0]
        if value < 0:
            raise ValueError("negative count")
        return value

    def label() -> str:
        """Read the exact byte label using a lossless Latin-1 display convention."""
        size = number()
        if size > 4096:
            raise ValueError("label size limit")
        raw = take(size)
        if not raw or raw[-1] != 0 or b"\0" in raw[:-1]:
            raise ValueError("invalid morph label")
        return raw[:-1].decode("latin-1")

    coordinates = struct.iter_unpack("<f", take((v + k) * 12))
    if not all(math.isfinite(value[0]) for value in coordinates):
        raise ValueError("non-finite coordinate")
    indices = struct.iter_unpack("<i", take(t * 12 + q * 16))
    if any(not 0 <= value[0] < v for value in indices):
        raise ValueError("invalid facet index")
    if ext & 1:
        coordinates = struct.iter_unpack("<f", take((x or v) * 8))
        if not all(math.isfinite(value[0]) for value in coordinates):
            raise ValueError("non-finite UV")
        if x:
            indices = struct.iter_unpack("<i", take(t * 12 + q * 16))
            if any(not 0 <= value[0] < x for value in indices):
                raise ValueError("invalid UV index")
    differences = []
    for _ in range(md):
        name = label()
        scale = struct.unpack("<f", take(4))[0]
        if not math.isfinite(scale):
            raise ValueError("non-finite scale")
        deltas = list(struct.iter_unpack("<hhh", take(v * 6)))
        if any(abs(component * scale) > 3.4028234663852886e38 for xyz in deltas for component in xyz):
            raise ValueError("scaled differential overflow")
        differences.append({"name": name, "scale": scale,
                            "nonzeroVertices": sum(any(xyz) for xyz in deltas)})
    statistical = []
    target_count = 0
    for _ in range(ms):
        name = label()
        count = number()
        if count > k - target_count:
            raise ValueError("statistical target count exceeds K")
        indices = [value[0] for value in struct.iter_unpack("<i", take(count * 4))]
        if any(not 0 <= value < v for value in indices):
            raise ValueError("invalid statistical index")
        statistical.append({"name": name, "vertices": count, "firstTargetVertex": v + target_count})
        target_count += count
    if target_count != k or offset != len(data):
        raise ValueError("statistical target sum or final file length mismatch")
    return {"file": str(path), "sha256": hashlib.sha256(data).hexdigest(), "bytes": len(data),
            "vertices": v, "triangles": t, "statisticalVertices": k,
            "differential": differences, "statistical": statistical}


def is_link(path: Path) -> bool:
    """Exclude symbolic links and Windows junctions from explicit corpus traversal."""
    # Python 3.10 has no Path.is_junction; Windows exposes the reparse flag via lstat.
    return path.is_symlink() or bool(getattr(path.lstat(), "st_file_attributes", 0) & 0x400)


def main() -> int:
    """Inspect only explicit directories and report every rejection with a failing exit status."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--directory", type=Path, action="append", required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    files = set()
    for selected in args.directory:
        if is_link(selected) or not selected.is_dir():
            parser.error(f"select an ordinary explicit directory: {selected}")
        for parent, directories, names in os.walk(selected.resolve(strict=True), followlinks=False):
            directories[:] = [name for name in directories if not is_link(Path(parent) / name)]
            for name in names:
                path = Path(parent) / name
                if path.suffix.lower() == ".tri" and not is_link(path):
                    files.add(path)
    if not files:
        parser.error("selected directories contain no TRI files")
    if args.output.resolve() in files:
        parser.error("output must not replace an input asset")
    accepted, failures = [], []
    for path in sorted(files):
        try:
            accepted.append(inspect(path))
        except (OSError, ValueError, struct.error) as error:
            failures.append({"file": str(path), "error": str(error)})
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps({"accepted": accepted, "failures": failures}, indent=2) + "\n", encoding="utf-8")
    print(f"Inspected {len(files)} files; accepted {len(accepted)}; rejected {len(failures)}")
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
