"""Compare a published Neversoft CLI with the original US PS1 THPS1–4 Records exports.

Pass the four disc roots in release order or use --builds with the original Sample/Builds folder. Output includes game data and must stay private.
"""
import argparse
import json
import subprocess
from hashlib import sha256
from pathlib import Path

DISC_FOLDERS = (
    "Tony Hawk's Pro Skater (1999-8-22, PSX - Final)",
    "Tony Hawk's Pro Skater 2 (2000-9-19, PSX - Final)",
    "Tony Hawk's Pro Skater 3 (2001-10-3, PSX - Final)",
    "Tony Hawk's Pro Skater 4 (2002-9-28, PSX - Final)",
)

# Windows Records reference 6621f601 on Shared 23cf1564. Each tuple records the disc
# executable, level count, link count, distinct targets and SHA-256 digests
# of the executable, complete Records document and linked file inventory.
DISCS = [
    ("SLUS_008.60", 9, 157, 155,
     "57563b709bcf3d6213a21879a594383ce0829236c7a277f15b0e24c17a6cb3f6",
     "5a9dd6ef441d7ad0bbd86abb0325a4a67f6a5bde6ff81448fb3e17e9f1389110",
     "d1c64fe0ed5dbea8d5843ff1d3bdc8b8b614049c63e43d4fcfe676c44355bd7a"),
    ("SLUS_010.66", 10, 270, 246,
     "29f7f46814ab963822eb7505b27a15ded0eddb2516a487acc41f678c49262344",
     "5de349d9faea0159939a51b03bcb3b59d089d6bfa64d5b85709c1ca8592bce2a",
     "6499b2136f299df933a3310be5640dfd632dead32df07a0b0f5989550e3868be"),
    ("SLUS_014.19", 9, 262, 242,
     "77510d86085bc99598cf2f3a16056a56da8afd80e09277ea4c5148a536664601",
     "0b9d60a798795e6adc8a2da9dd23edb9724c23a6209ea22335d6dd33f36a8724",
     "22129928da9252349fc06fa8b6ccd162571df5fedfb64f602671cf533c5f0736"),
    ("SLUS_014.85", 8, 231, 213,
     "8c9f090b70ece698858ed406bab66cafeb102badc961b605489333e3e72d2bb3",
     "627eb2b9b8dcb6f0007180fe3a8d4f78d20abc6d5e322cc2bc7d0b9fc335f7f8",
     "2b2faa1a449069038fe662035ce09146a72a5280c9d5aaee861b2229b6a8d24f"),
]


def targets(node):
    if isinstance(node, dict):
        if node.get("link"):
            yield node["link"]
        for child in node.values():
            yield from targets(child)
    elif isinstance(node, list):
        for child in node:
            yield from targets(child)


def fingerprint(value):
    return sha256(json.dumps(value, sort_keys=True, separators=(",", ":")).encode()).hexdigest()


def hash_file(path):
    digest = sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def asset_digest(source, files):
    # Resolve via the actual directory entries so Windows cannot hide case mismatches.
    actual = {p.relative_to(source).as_posix(): p for p in source.rglob("*") if p.is_file()}
    missing = files - actual.keys()
    if missing:
        raise ValueError(f"{len(missing)} missing or differently cased targets, e.g. {min(missing)}")
    return fingerprint({name: hash_file(actual[name]) for name in sorted(files)})


def check_disc(binary, source, out, disc):
    exe, levels, links, distinct, exe_hash, document_hash, assets_hash = disc
    if hash_file(source / exe) != exe_hash:
        raise ValueError(f"Wrong original executable for {exe}")
    result = subprocess.run([binary, "records", source, "--json"], capture_output=True, timeout=240)
    (out / f"{exe}.stdout").write_bytes(result.stdout)
    (out / f"{exe}.stderr").write_bytes(result.stderr)
    result.check_returncode()
    # Records at 6621f601 prints the standard CLI banner even with --json.
    # Keep the full output and parse exactly one document after that banner.
    raw = result.stdout.decode("utf-8-sig").replace("\r\n", "\n")
    if not raw.lstrip().startswith("{"):
        prefix, marker, raw = raw.partition("Neversoft Game Data Extraction Utilities - CLI Mode\n")
        if not marker or "{" in prefix:
            raise ValueError("Unexpected text before Records output")
    doc = json.loads(raw)
    # Only the label of the mounted folder varies. Preserve array ordering,
    # every field, case, record ownership and repeated references.
    if doc.pop("source") != source.name:
        raise ValueError("Unexpected source folder")
    counts = [row["count"] for row in doc["decodedRecords"] if row["category"] == "Levels"]
    if counts != [levels]:
        raise ValueError(f"Expected {levels} levels, got {counts}")
    names = list(targets(doc))
    files = set(names)
    if len(names) != links or len(files) != distinct:
        raise ValueError(f"Found {len(names)}/{links} links, {len(files)}/{distinct} distinct files")
    if fingerprint(doc) != document_hash:
        raise ValueError("Records fields or link assignments changed")
    if asset_digest(source, files) != assets_hash:
        raise ValueError("Linked file inventory or content changed")
    print(f"{exe} passed with {levels} levels, {links} links and {distinct} verified files", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("output", type=Path, help="New private directory")
    parser.add_argument("discs", type=Path, nargs="*")
    parser.add_argument("--builds", type=Path, help="Local Sample/Builds containing the four US PS1 originals")
    args = parser.parse_args()
    if args.builds is not None:
        if args.discs:
            parser.error("Choose either --builds or explicit disc folders.")
        args.discs = [args.builds / folder for folder in DISC_FOLDERS]
    if len(args.discs) != len(DISCS):
        parser.error("Expected four disc folders in release order.")
    binary = args.binary.resolve(strict=True)
    args.output.mkdir(parents=True, exist_ok=False)
    print("CLI SHA-256", hash_file(binary), flush=True)
    failures = 0
    for source, disc in zip(args.discs, DISCS):
        try:
            check_disc(binary, source.resolve(strict=True), args.output, disc)
        except (ValueError, OSError, subprocess.SubprocessError) as error:
            print(f"{disc[0]} failed. {error}", flush=True)
            failures += 1
    if failures:
        raise SystemExit(f"{failures} disc checks failed")


if __name__ == "__main__":
    main()
