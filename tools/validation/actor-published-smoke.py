"""Check seeded inventory through an actual Bethesda executable using synthetic plugin bytes."""
from __future__ import annotations

import argparse
import hashlib
import json
import struct
import subprocess
from pathlib import Path


def subrecord(tag: str, payload: bytes) -> bytes:
    """Encode a bounded little-endian subrecord with its six-byte header."""
    return tag.encode("ascii") + struct.pack("<H", len(payload)) + payload


def record(tag: str, form_id: int, *fields: bytes) -> bytes:
    """Encode a Fallout record with its 24-byte header and exact payload size."""
    payload = b"".join(fields)
    return struct.pack("<4sIIIIHH", tag.encode("ascii"), len(payload), 0, form_id, 0, 15, 0) + payload


def create_fixture() -> bytes:
    """Build actors with repeated choices, chance-none, unresolved branches and distinct level tiers."""
    records = []
    for actor_id, list_id, count in [(1, 100, 6), (2, 101, 1), (3, 102, 1), (4, 103, 1)]:
        records.append(record("NPC_", actor_id,
                              subrecord("EDID", f"Actor{actor_id}\0".encode("ascii")),
                              subrecord("CNTO", struct.pack("<Ii", list_id, count))))
    for form_id, chance, flags, entries in [
        (100, 0, 3, [(1, 201, 1), (1, 202, 1), (1, 203, 1)]),
        (101, 100, 0, [(1, 201, 1)]),
        (102, 0, 4, [(1, 102, 1), (1, 999, 1), (1, 203, 2)]),
        (103, 0, 0, [(1, 201, 1), (5, 202, 2), (8, 203, 1)]),
    ]:
        records.append(record("LVLI", form_id,
                              subrecord("LVLD", bytes([chance])), subrecord("LVLF", bytes([flags])),
                              subrecord("LLCT", bytes([len(entries)])),
                              *(subrecord("LVLO", struct.pack("<HHIHH", level, 0, item, count, 0))
                                for level, item, count in entries)))
    for form_id in [201, 202, 203]:
        records.append(record("MISC", form_id,
                              subrecord("EDID", f"Item{form_id}\0".encode("ascii")),
                              subrecord("DATA", struct.pack("<If", 1, 1.0))))
    return record("TES4", 0, subrecord("HEDR", struct.pack("<fII", 1.34, len(records), 1000))) + b"".join(records)


def main() -> None:
    """Run bounded subprocesses and retain exact stdout, stderr, hashes and acceptance checks."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--no-gui", action="store_true", help="Explicitly select CLI routing from a Windows GUI bundle")
    args = parser.parse_args()
    binary = args.binary.resolve(strict=True)
    command = [str(binary), *(["--no-gui"] if args.no_gui else [])]
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    source = output / "FalloutNV.esm"
    source.write_bytes(create_fixture())
    checks = []

    def run(name: str, actor: int, *arguments: object, code: int = 0, machine: bool = True):
        """Require an exact exit code and reject contaminated JSON or unhandled exception diagnostics."""
        result = subprocess.run([*command, "esm", "actor-details", str(source), str(actor),
                                 *map(str, arguments)], capture_output=True, text=True,
                                encoding="utf-8", timeout=120, check=False)
        (output / f"{name}.stdout").write_text(result.stdout, encoding="utf-8")
        (output / f"{name}.stderr").write_text(result.stderr, encoding="utf-8")
        assert result.returncode == code, (name, result.returncode, result.stdout, result.stderr)
        assert "Unhandled exception" not in result.stderr and "   at " not in result.stderr, name
        checks.append({"name": name, "exitCode": result.returncode})
        return json.loads(result.stdout) if machine else result.stdout

    authored = run("authored", 1, "--level", 5)
    assert authored["inventoryMode"] == "authored-and-eligible-candidates" and "generation" not in authored
    assert [row["formId"] for row in authored["inventory"] if row["status"] == "Candidate"] == [201, 202, 203]
    generated = run("seed-seven", 1, "--level", 5, "--seed", 7)
    preview = generated["generation"]
    assert generated["inventoryMode"] == "seeded-preview"
    assert (preview["algorithm"], preview["seed"], preview["previewLevel"], preview["complete"]) == (
        "inventory-preview-sha256-v1", 7, 5, True)
    assert preview["assumptions"] and not preview["notices"]
    # Pin the portable draw order independently of the C# generator.
    assert [item["formId"] for item in preview["items"]] == [203, 201, 202, 203, 201, 201]
    assert all(item["count"] == 1 for item in preview["items"])
    assert run("repeat-seed", 1, "--level", 5, "--seed", 7) == generated
    assert run("different-seed", 1, "--level", 5, "--seed", 0)["generation"]["items"] != preview["items"]
    empty = run("empty-preview", 2, "--level", 5, "--seed", 7)["generation"]
    assert empty["complete"] and not empty["items"] and not empty["notices"]
    partial = run("unresolved-siblings", 3, "--level", 1, "--seed", 7)["generation"]
    assert not partial["complete"] and set(partial["notices"]) == {"Cycle", "Unresolved"}
    assert partial["items"] == [{"formId": 203, "count": 2}]
    for level, expected in [(1, [{"formId": 201, "count": 1}]), (5, [{"formId": 202, "count": 2}])]:
        assert run(f"tier-{level}", 4, "--level", level, "--seed", 7)["generation"]["items"] == expected
    assert not run("seed-needs-level", 1, "--seed", 7, code=1, machine=False).strip()
    assert not run("zero-level", 1, "--level", 0, "--seed", 7, code=1, machine=False).strip()
    report = output / "inventory.json"
    assert not run("file-output", 1, "--level", 5, "--seed", 7, "--output", report, machine=False).strip()
    assert json.loads(report.read_text(encoding="utf-8")) == generated
    before = report.read_bytes()
    assert not run("overwrite-refused", 1, "--level", 5, "--seed", 7, "--output", report,
                   code=1, machine=False).strip()
    assert report.read_bytes() == before
    with binary.open("rb") as stream:
        binary_hash = hashlib.file_digest(stream, "sha256").hexdigest()
    summary = {"binary": str(binary), "sha256": binary_hash,
               "fixtureSha256": hashlib.sha256(source.read_bytes()).hexdigest(),
               "checks": checks, "privateCorpusUsed": False}
    (output / "summary.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
