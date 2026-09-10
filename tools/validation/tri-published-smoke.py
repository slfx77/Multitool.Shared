"""Exercise an explicit published/built TRI CLI with authored synthetic fixtures.

Usage: python tools/validation/tri-published-smoke.py --binary <app-or-dll> --output <artifact-parent>
Each run owns a fresh artifact directory. No game fixtures, source build or
GUI input automation is used. Bare `tri` routing is intentionally tested.
"""

import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import struct
import subprocess
import tempfile


def rich_fixture(indexed: bool = True, uvs: bool = True, wide: bool = True) -> tuple[bytes, dict]:
    """Write independently specified triangles, quad, labels, UVs and both morph families."""
    flags = (1 if uvs else 0) | (2 if wide else 0)
    data = bytearray(b"FRTRI003" + struct.pack("<10i", 4, 2, 1, 1, 1, 5 if indexed and uvs else 0, flags, 1, 2, 2))
    data.extend(bytes([0xA5]) + bytes(15))
    vertices = (0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 4, 0, 0, 1, 1, 5)
    data.extend(struct.pack("<18f", *vertices))
    offsets = {"triangles": len(data)}
    data.extend(struct.pack("<10i", 0, 1, 2, 0, 2, 3, 0, 1, 2, 3))
    data.extend(struct.pack("<ii", 0, 2) + b"v\xe9")
    data.extend(struct.pack("<ifffi", -7, 0.2, 0.3, 0.5, 1))
    data.extend("名".encode("utf-16le") if wide else b"\xe9")
    if uvs:
        coordinates = (0, 0, 1, 0, 1, 1, 0, 1, 0.5, 0.5) if indexed else (0, 0, 1, 0, 1, 1, 0, 1)
        data.extend(struct.pack("<" + "f" * len(coordinates), *coordinates))
        if indexed:
            offsets["uvIndices"] = len(data)
            data.extend(struct.pack("<10i", 0, 1, 4, 0, 4, 3, 0, 1, 2, 3))
    data.extend(struct.pack("<i", 3))
    offsets["morphLabel"] = len(data)
    data.extend(b"Ee\0")
    offsets["scale"] = len(data)
    data.extend(struct.pack("<f12h", 0.5, 2, 0, 0, 0, -4, 0, 0, 0, 6, -8, 0, 0))
    data.extend(struct.pack("<i", 6) + b"Blink\0")
    offsets["statCount"] = len(data)
    data.extend(struct.pack("<ii", 1, 1))
    data.extend(struct.pack("<i", 5) + b"Look\0" + struct.pack("<ii", 1, 2))
    return bytes(data), offsets


def changed_word(data: bytes, offset: int, value: int) -> bytes:
    """Mutate one explicit little-endian signed word in an otherwise valid fixture."""
    result = bytearray(data)
    struct.pack_into("<i", result, offset, value)
    return bytes(result)


def fixtures() -> list[tuple[str, bytes, str]]:
    """Create success cases and malformed controls that discriminate section-shape mistakes."""
    minimal = b"FRTRI003" + struct.pack("<10i", 1, 0, 0, 0, 0, 0, 0, 0, 0, 0) + bytes(16) + struct.pack("<fff", 0, 2.5, -3)
    rich, offsets = rich_fixture()
    nonfinite = bytearray(rich)
    struct.pack_into("<f", nonfinite, offsets["scale"], float("nan"))
    missing_nul = bytearray(rich)
    missing_nul[offsets["morphLabel"] + 2] = ord("x")
    unused_target = rich[:offsets["triangles"]] + bytes(12) + rich[offsets["triangles"]:]
    unused_target = changed_word(unused_target, 44, 3)
    return [
        ("minimum", minimal, "minimum"),
        ("both-families-indexed-uv-quad-wide-label", rich, "indexed"),
        ("per-vertex-uv-narrow-label", rich_fixture(False, True, False)[0], "per-vertex"),
        ("absent-uv", rich_fixture(False, False)[0], "absent"),
        ("short-header", b"FRTRI003", "failure"),
        ("truncated-tail", rich[:-1], "failure"),
        ("trailing-byte", rich + b"?", "failure"),
        ("unknown-revision", b"FRTRI999" + rich[8:], "failure"),
        ("unknown-flags", changed_word(rich, 32, 4), "failure"),
        ("negative-count", changed_word(rich, 8, -1), "failure"),
        ("oversized-domain", changed_word(rich, 8, 2**31 - 1), "failure"),
        ("invalid-facet", changed_word(rich, offsets["triangles"], 4), "failure"),
        ("invalid-uv-index", changed_word(rich, offsets["uvIndices"], 5), "failure"),
        ("non-finite-scale", bytes(nonfinite), "failure"),
        ("missing-morph-nul", bytes(missing_nul), "failure"),
        ("excess-statistical-count", changed_word(rich, offsets["statCount"], 3), "failure"),
        ("unused-statistical-target", unused_target, "failure"),
    ]


def validate(document: dict, data: bytes, profile: str) -> None:
    """Assert independent representation values, including distinctions between both source morph families."""
    assert document["format"] == "FRTRI003"
    assert document["sha256"].lower() == hashlib.sha256(data).hexdigest()
    assert document["encodedBytes"] == len(data)
    header = document["header"]
    if profile == "minimum":
        assert header["vertices"] == 1 and header["statisticalVertices"] == 0
        assert document["verticesXYZ"] == [0, 2.5, -3]
        assert document["differentialMorphs"] == [] and document["statisticalMorphs"] == []
        return
    assert (header["vertices"], header["triangles"], header["quads"], header["statisticalVertices"]) == (4, 2, 1, 2)
    assert (header["vertexLabels"], header["surfaceLabels"], header["differentialMorphs"], header["statisticalMorphs"]) == (1, 1, 1, 2)
    assert header["extensionFlags"] == {"indexed": 3, "per-vertex": 1, "absent": 2}[profile]
    assert header["textureCoordinates"] == (5 if profile == "indexed" else 0)
    assert base64.b64decode(header["reservedBytes"]) == bytes([0xA5]) + bytes(15)
    assert document["triangleIndices"] == [0, 1, 2, 0, 2, 3]
    assert document["quadIndices"] == [0, 1, 2, 3]
    assert document["statisticalTargetsXYZ"] == [4, 0, 0, 1, 1, 5]
    delta = document["differentialMorphs"][0]
    assert delta["name"] == "Ee" and delta["scale"] == 0.5
    assert base64.b64decode(delta["labelBytes"]) == b"Ee\0"
    assert delta["packedDeltasXYZ"] == [2, 0, 0, 0, -4, 0, 0, 0, 6, -8, 0, 0]
    targets = document["statisticalMorphs"]
    assert [(m["name"], m["firstTargetVertex"], m["vertexIndices"]) for m in targets] == [("Blink", 4, [1]), ("Look", 5, [2])]
    assert document["vertexLabels"][0]["name"] == "vé"
    surface = document["surfaceLabels"][0]
    assert surface["sourceInteger"] == -7
    assert surface["name"] == ("é" if profile == "per-vertex" else "名")
    assert surface["labelCodeUnitWidth"] == (1 if profile == "per-vertex" else 2)
    if profile == "indexed":
        assert len(document["textureCoordinatesUV"]) == 10
        assert document["triangleTextureIndices"] == [0, 1, 4, 0, 4, 3]
        assert document["quadTextureIndices"] == [0, 1, 2, 3]
    else:
        assert len(document["textureCoordinatesUV"]) == (8 if profile == "per-vertex" else 0)
        assert document["triangleTextureIndices"] == [] and document["quadTextureIndices"] == []


def file_hash(path: Path) -> str:
    """Hash the actual executable or managed payload with bounded streaming memory."""
    digest = hashlib.sha256()
    with path.open("rb") as source:
        while block := source.read(65536):
            digest.update(block)
    return digest.hexdigest()


def main() -> int:
    """Run actual hidden child processes, preserve evidence and return nonzero for any failed acceptance assertion."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--binary", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--timeout-seconds", type=float, default=60)
    parser.add_argument("--no-gui", action="store_true", help="Explicitly select CLI routing from a Windows GUI bundle")
    args = parser.parse_args()
    binary = args.binary.resolve(strict=True)
    if not binary.is_file() or args.timeout_seconds <= 0:
        parser.error("select an existing binary and a positive timeout")
    args.output.mkdir(parents=True, exist_ok=True)
    run_directory = Path(tempfile.mkdtemp(prefix="tri-smoke-", dir=args.output.resolve()))
    command = ["dotnet", str(binary)] if binary.suffix.lower() == ".dll" else [str(binary)]
    if args.no_gui:
        command.append("--no-gui")
    hashes = {str(binary): file_hash(binary)}
    managed = binary.with_suffix(".dll")
    if managed.is_file():
        hashes[str(managed)] = file_hash(managed)
    rows = []
    for name, data, profile in fixtures():
        source = run_directory / (name + ".tri")
        source.write_bytes(data)
        row = {"case": name, "inputSha256": hashlib.sha256(data).hexdigest(), "inputBytes": len(data), "passed": False}
        try:
            result = subprocess.run(command + ["tri", "inspect", str(source), "--data"], capture_output=True,
                                    timeout=args.timeout_seconds, creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
            (run_directory / (name + ".stdout.txt")).write_bytes(result.stdout)
            (run_directory / (name + ".stderr.txt")).write_bytes(result.stderr)
            row.update(exitCode=result.returncode, stdoutBytes=len(result.stdout), stderrBytes=len(result.stderr),
                       stdoutSha256=hashlib.sha256(result.stdout).hexdigest())
            if profile == "failure":
                diagnostic = result.stderr.decode("utf-8", errors="replace")
                assert result.returncode != 0 and result.stdout == b""
                assert "TRI inspection failed:" in diagnostic and "Unhandled" not in diagnostic
                row["diagnostic"] = diagnostic.strip()
            else:
                assert result.returncode == 0, result.stderr.decode("utf-8", errors="replace")
                validate(json.loads(result.stdout), data, profile)
            row["passed"] = True
        except (OSError, subprocess.TimeoutExpired, AssertionError, ValueError, KeyError, IndexError) as error:
            row["error"] = f"{type(error).__name__}: {error}"
        rows.append(row)
    failed = sum(not row["passed"] for row in rows)
    report = {"binaryHashes": hashes, "commandPrefix": command, "cases": rows,
              "passed": len(rows) - failed, "failed": failed}
    report_path = run_directory / "report.json"
    report_path.write_text(json.dumps(report, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(json.dumps({"report": str(report_path), "passed": report["passed"], "failed": failed}))
    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())
