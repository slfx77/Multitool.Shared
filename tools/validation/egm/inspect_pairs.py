"""Create an independent private manifest for explicit little-endian TRI/EGM pairs.

Original implementation from public FaceGen format facts. No game data or
vendor/engine implementation is included. Matching counts and basis identity
do not establish NPC coefficient provenance or renderer/audio parity.
"""

import argparse
import hashlib
import json
import math
from pathlib import Path
import struct


def is_link(path: Path) -> bool:
    """Exclude symlinks and Windows junction/reparse entries on Python 3.10 and newer."""
    return path.is_symlink() or bool(getattr(path.lstat(), "st_file_attributes", 0) & 0x400)


def read_bounded(path: Path) -> bytes:
    """Read at most the configured encoded limit plus one sentinel byte."""
    with path.open("rb") as source:
        data = source.read(16 * 1024 * 1024 + 1)
    if len(data) > 16 * 1024 * 1024:
        raise ValueError("encoded input exceeds 16 MiB")
    return data


def inspect(tri: Path, egm: Path) -> dict:
    """Check exact EGM framing and every mode while recording the paired TRI domain and source hashes."""
    tri_data, egm_data = read_bounded(tri), read_bounded(egm)
    if len(tri_data) < 64 or tri_data[:8] != b"FRTRI003":
        raise ValueError("TRI header is invalid")
    if len(egm_data) < 64 or egm_data[:8] != b"FREGM002":
        raise ValueError("EGM header is invalid")
    tri_v = struct.unpack_from("<I", tri_data, 8)[0]
    tri_k = struct.unpack_from("<I", tri_data, 44)[0]
    vertices, symmetric, asymmetric, basis = struct.unpack_from("<4I", egm_data, 8)
    if not 1 <= vertices <= 500_000 or symmetric > 200 or asymmetric > 200:
        raise ValueError("EGM counts exceed the bounded profile")
    if vertices != tri_v + tri_k:
        raise ValueError("EGM domain is not the exact TRI V+K size")
    if len(egm_data) != 64 + (symmetric + asymmetric) * (4 + vertices * 6):
        raise ValueError("EGM length differs from its complete mode layout")
    offset, modes = 64, []
    for family, count in (("symmetric", symmetric), ("asymmetric", asymmetric)):
        for index in range(count):
            scale = struct.unpack_from("<f", egm_data, offset)[0]
            offset += 4
            packed = egm_data[offset:offset + vertices * 6]
            offset += vertices * 6
            values = list(struct.iter_unpack("<hhh", packed))
            if not math.isfinite(scale) or any(abs(value * scale) > 3.4028234663852886e38 for xyz in values for value in xyz):
                raise ValueError("non-finite EGM scale or displacement")
            modes.append({"family": family, "index": index, "scale": scale,
                          "packedSha256": hashlib.sha256(packed).hexdigest(),
                          "nonzeroVertices": sum(any(xyz) for xyz in values),
                          "nonzeroSuffixVertices": sum(any(xyz) for xyz in values[tri_v:])})
    return {"tri": tri.name, "egm": egm.name, "triSha256": hashlib.sha256(tri_data).hexdigest(),
            "egmSha256": hashlib.sha256(egm_data).hexdigest(), "triV": tri_v, "triK": tri_k,
            "egmVertices": vertices, "symmetric": symmetric, "asymmetric": asymmetric, "basis": basis,
            "encodedBytes": len(egm_data), "reservedHex": egm_data[24:64].hex(), "modes": modes}


def main() -> int:
    """Inspect only immediate ordinary TRI/EGM pairs in an explicit directory and fail on every missing or rejected pair."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--directory", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if not args.directory.is_dir() or is_link(args.directory):
        parser.error("select an ordinary explicit directory")
    directory = args.directory.resolve(strict=True)
    files = sorted(path for path in directory.iterdir() if path.suffix.lower() == ".tri" and path.is_file() and not is_link(path))
    if not files:
        parser.error("the explicit directory has no ordinary TRI files")
    accepted, failures = [], []
    inputs = set(files) | {path.with_suffix(".egm") for path in files}
    if args.output.resolve() in inputs:
        parser.error("output must not replace a source fixture")
    for tri in files:
        egm = tri.with_suffix(".egm")
        try:
            if not egm.is_file() or is_link(egm):
                raise ValueError("ordinary matching .egm fixture is absent")
            accepted.append(inspect(tri, egm))
        except (OSError, ValueError, struct.error) as error:
            failures.append({"tri": tri.name, "error": str(error)})
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps({"directory": str(directory), "accepted": accepted, "failures": failures}, indent=2) + "\n", encoding="utf-8")
    print(f"Inspected {len(files)} pairs; accepted {len(accepted)}; rejected {len(failures)}")
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
