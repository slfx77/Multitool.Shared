"""Check a published AWE CLI against the English Lights, Camera, Pants! PC DATA1 folder."""
import argparse
import json
import subprocess
from collections import Counter
from hashlib import sha256
from pathlib import Path

EXPECTED = {"Unsupported": 1913, "Matched": 1082, "Missing": 140, "Ambiguous": 13}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("data", type=Path, help="PC 2005-09-16 DATA1 folder with Dialogue and VO")
    parser.add_argument("output", type=Path, help="New private directory for original audio and reports")
    args = parser.parse_args()
    if not __debug__:
        parser.error("Run without -O to enable all assertions.")
    cli, root = (path.resolve(strict=True) for path in (args.binary, args.data))
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)
    tables = sorted((root / "Dialogue").glob("*.sbt"), key=lambda p: p.name.casefold())
    assert len(tables) == 99, len(tables)

    def run(table, label, *options, code=0):
        proc = subprocess.run([cli, "dialogue-audio", table, *options], capture_output=True, timeout=120)
        (out / (label + ".json")).write_bytes(proc.stdout)
        assert proc.returncode == code, (table.name, proc.returncode, proc.stderr[-400:])
        data = json.loads(proc.stdout)
        assert data["schemaVersion"] == 1 and data["tableSha256"] == sha256(table.read_bytes()).hexdigest()
        return data

    counts = Counter()
    digest = sha256()
    cases = [("BM_Front", 1, "Matched"), ("ml_caveexit", 1, "Ambiguous"),
             ("ml_caveexit", 30, "Matched"), ("ml_caveexit", 31, "Missing")]
    for stem, number, status in cases:
        label = f"{stem}-{number}"
        table = root / "Dialogue" / (stem + ".sbt")
        dest = out / label
        command = ("--row", str(number), "-o", dest)
        data = run(table, label, *command, code=0 if status == "Matched" else 1)
        row, = data["rows"]
        assert row["lineIndex"] == number and row["status"] == status
        exports = [p for p in dest.rglob("*") if p.is_file()]
        if status == "Matched":
            candidate, = row["candidates"]
            output, = exports
            original = (root / candidate["path"]).read_bytes()
            assert output == Path(data["exportedPath"]) and output.read_bytes() == original
            if stem == "BM_Front":
                assert sha256(original).hexdigest() == "9019ca3385dbf7c7ad6bbc0950274a714aaf242b4eb0e76fc6a538e84ce81f63"
            refusal = run(table, label + "-existing", *command, code=1)
            assert refusal["exportError"] and not refusal["exportedPath"] and output.read_bytes() == original
        else:
            assert not exports and data["exportError"] and not data["exportedPath"]
            assert len(row["candidates"]) == (1 if status == "Ambiguous" else 0)
        print(label, status, len(exports), "exports", flush=True)

    for table in tables:
        data = run(table, table.stem)
        for row in data["rows"]:
            counts[row["status"]] += 1
            if row["status"] == "Matched":
                candidate, = row["candidates"]
                assert sha256((root / candidate["path"]).read_bytes()).hexdigest() == candidate["sha256"]
        # Keep all per-row fields in the comparison and omit the machine-specific source root.
        digest.update(json.dumps([data["tablePath"], data["tableSha256"], data["rows"]],
                                 sort_keys=True).encode("utf-8"))
    assert counts == EXPECTED, counts
    print(len(tables), "tables", counts, "combined SHA256", digest.hexdigest())


if __name__ == "__main__":
    main()
