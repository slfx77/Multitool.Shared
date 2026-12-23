"""Verify the original Win95 Oregon resources with and without the adjacent palette.

Requires the April 1996 English PC game files. The new private output folder
will contain copies of the original modules and all their converted resources.
"""
import argparse
import hashlib
import json
import shutil
import subprocess
from collections import Counter
from pathlib import Path

DLL = "OREGON32.DLL"
EXE = "Oregon32.exe"
SOURCE = {
    DLL: "44982bcff6a5339e99e43ac07d4f41c144f1ab634deb8eba55f59afc0f06000d",
    EXE: "c81585430a7918f64e4f1af13177c4b533a42179b508c43bb2ab5bcced24c35f",
}
# Retained Windows CLI 42e78e64. Hash sorted rows so filesystem order is irrelevant.
CATALOG = "9572692282530b7dd78c6850954622b3ded2c5a42bb80ec8d7755df9b036e2eb"
OUTPUTS = "695e619b6caa15cf0222001c2e49832f4197fccdcb9ae4964b28464f48acdf78"


def digest(rows):
    data = json.dumps(sorted(rows), separators=(",", ":"), ensure_ascii=False)
    return hashlib.sha256(data.encode("utf-8")).hexdigest()


def file_hash(path):
    data = path.read_bytes()
    if path.suffix.lower() == ".csv":
        data = data.replace(b"\r\n", b"\n")
    return hashlib.sha256(data).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("game", type=Path, help="Directory containing both Win95 modules")
    parser.add_argument("output", type=Path, help="New private scratch directory")
    args = parser.parse_args()
    if not __debug__:
        parser.error("Run without -O to enable all assertions.")
    cli = args.binary.resolve(strict=True)
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    pair, single, dest = root / "pair", root / "single", root / "exports"
    pair.mkdir()
    single.mkdir()
    for name, expected in SOURCE.items():
        shutil.copyfile(args.game / name, pair / name)
        assert file_hash(pair / name) == expected, f"Unexpected source edition for {name}"
    shutil.copyfile(pair / DLL, single / DLL)

    def run(label, *command):
        result = subprocess.run([cli, *command, "--json"], capture_output=True, timeout=180)
        (root / (label + ".json")).write_bytes(result.stdout)
        (root / (label + ".stderr")).write_bytes(result.stderr)
        assert result.returncode == 0, (label, result.returncode, result.stderr[-400:])
        return json.loads(result.stdout)

    def scan(folder):
        rows = run(folder.name, "scan", folder / DLL)
        by_id = {r["Id"]: r for r in rows}
        assert len(rows) == len(by_id) == 521
        return by_id

    alone, paired = scan(single), scan(pair)
    assert alone.keys() == paired.keys()
    assert digest((key, r["Kind"], r["SizeBytes"], r["CanConvert"]) for key, r in paired.items()) == CATALOG
    changes = Counter()
    for key, row in paired.items():
        if alone[key] != row:
            assert row["CanConvert"] and alone[key] == dict(row, Kind="Resource", CanConvert=False), key
            changes[row["Kind"]] += 1
    assert changes == {"RawBitmap": 265, "BitmapDescriptor": 35}, changes
    print("521 entries in both scans. The adjacent executable enabled 300 images.")

    results = run("converted", "convert", pair / DLL, "-o", dest)
    assert len(results) == 421 and all(r["Success"] for r in results)
    assert {r["Id"] for r in results} == {key for key, r in paired.items() if r["CanConvert"]}
    named = {Path(r["OutputPath"]).resolve() for r in results}
    files = {f for f in dest.rglob("*") if f.is_file()}
    assert len(named) == 309 and named <= files
    manifest, = files - named
    assert manifest.name == "manifest_OREGON32.DLL.csv"
    assert Counter(f.suffix.lower() for f in files) == {".png": 301, ".wav": 6, ".csv": 3}
    assert digest((f.relative_to(dest).as_posix(), file_hash(f)) for f in files) == OUTPUTS
    print("421 operations matched 309 output files plus the resource manifest.")


if __name__ == "__main__":
    main()
