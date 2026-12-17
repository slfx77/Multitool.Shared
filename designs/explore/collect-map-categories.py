# SPDX-License-Identifier: 0BSD
"""Derive category corrections for the pinned Mojave map samples. No raw records are written."""
import argparse
import json
import mmap
import struct
import zlib
from collections import Counter, defaultdict
from pathlib import Path

# Match the FNV types in ObjectBoundsIndex.BuildCombined. The older map exporter
# also used the model folder to reclassify activators, flora and collections.
GROUPS = {
    "Activator": "ACTI TACT TERM CSNO", "Plants": "FLOR", "Trees": "TREE",
    "Static": "SCOL LSCR DOBJ", "Sound": "SOUN ASPC MSET", "Door": "DOOR",
    "Landscape": "PWAT", "NPC": "NPC_ LVLN", "Creature": "CREA LVLC",
    "Light": "LIGH", "Container": "CONT", "Furniture": "FURN",
    "Item": "AMMO ARMO WEAP MISC BOOK ALCH KEYM NOTE IMOD LVLI CHIP",
    "Effects": "TXST ADDN CAMS ANIO IPDS EFSH RGDL IMAD IDLM",
}
TYPES = {s.encode(): name for name, values in GROUPS.items() for s in values.split()}
FOLDERS = {
    "Architecture": "architecture", "Landscape": "landscape rocks water", "Clutter": "clutter",
    "Dungeon": "dungeon dungeons", "Effects": "effects decals markers marker animobjects gore interface",
    "Vehicles": "vehicles", "Traps": "traps", "Furniture": "furniture", "Item": "armor weapons",
    "Creature": "creatures", "NPC": "characters", "Light": "lights", "Activator": "terminals",
    "Sky": "sky", "Static": "scol",
}
BY_DIR = {d: key for key, values in FOLDERS.items() for d in values.split()}
VEGETATION = {"plants", "shrubs", "flowers", "cactus", "grass", "bushes", "tumbleweed"}


def model_category(path):
    parts = path.rstrip(b"\0").decode("cp1252", "replace").lower().replace("\\", "/").split("/")
    if parts[0] == "meshes" and len(parts) > 1:
        parts.pop(0)
    if len(parts) > 1 and len(parts[0]) > 3 and parts[0].startswith("dlc"):
        parts.pop(0)
    if "trees" in parts:
        return "Trees"
    if VEGETATION.intersection(parts):
        return "Plants"
    return BY_DIR.get(parts[0], "Static") if len(parts) > 1 else "Static"


def field(source, pos, size, flags, wanted):
    data = source[pos:pos + size]
    if flags & 0x40000:
        data = zlib.decompress(data[4:])
    i, extended = 0, None
    while i + 6 <= len(data):
        kind, n = struct.unpack_from("<4sH", data, i)
        i += 6
        if extended is not None:
            n, extended = extended, None
        if kind == b"XXXX":
            extended = struct.unpack_from("<I", data, i)[0]
        if kind == wanted:
            return data[i:i+n]
        i += n
    return b""


def records(source):
    # GRUP sizes include the header. Each child starts immediately after that header.
    pos = 0
    while pos + 24 <= len(source):
        kind, size, flags, fid = struct.unpack_from("<4sIII", source, pos)
        pos += 24
        if kind != b"GRUP":
            if pos + size > len(source):
                raise ValueError("Truncated plugin")
            yield fid, kind, pos, size, flags
            pos += size


def collect(master, public):
    root = public / "demo/models/bethesda-world"
    catalog = json.loads((root / "catalog.json").read_text(encoding="utf8"))
    colors = list(json.loads((root.parent / "world-category-colors.json").read_text(encoding="utf8")))
    old = {int(o[0], 16): o[7] for rows in catalog["objects"].values() for o in rows}
    for world in catalog["worlds"]:
        if world["sampledObjects"]:
            points = (root / (world["id"] + "-references.bin")).read_bytes()
            for fid, cat in struct.iter_unpack("<12xIBx", points):
                if old.setdefault(fid, colors[cat]) != colors[cat]:
                    raise ValueError(f"Conflicting category for {fid:08X}")
    targets = {}
    with master.open("rb") as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as source:
        for fid, kind, pos, size, flags in records(source):
            if fid in old and kind in {b"REFR", b"ACHR", b"ACRE"}:
                base = field(source, pos, size, flags, b"NAME")
                targets[fid] = int.from_bytes(base, "little")
        if targets.keys() != old.keys() or targets.get(0x00153FC7) is None:
            raise ValueError("The plugin does not match the map samples.")
        wanted = set(targets.values())
        resolved = {0x17: "Effects", 0x20: "Effects"}
        for fid, kind, pos, size, flags in records(source):
            if fid not in wanted:
                continue
            if kind in {b"STAT", b"MSTT", b"FLOR"}:
                cat = model_category(field(source, pos, size, flags, b"MODL"))
                if kind == b"FLOR" and cat != "Trees":
                    cat = "Plants"
                resolved[fid] = cat
            elif kind in TYPES:
                resolved[fid] = TYPES[kind]
    if resolved[targets[0x00153FC7]] != "Activator":
        raise ValueError("Unexpected control box category")
    changes = defaultdict(list)
    for fid, base in sorted(targets.items()):
        category = resolved.get(base, old[fid])
        if category != old[fid]:
            if category not in colors:
                raise ValueError(category)
            changes[category].append(fid)
    print(f"{len(old)} unique placements, {sum(map(len, changes.values()))} corrections")
    print(Counter({key: len(items) for key, items in changes.items()}))
    return json.dumps(changes, sort_keys=True, separators=(",", ":")) + "\n"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("plugin", type=Path)
    parser.add_argument("private_public", type=Path)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    result = collect(args.plugin, args.private_public)
    out = Path(__file__).parent / "public/demo/models/new-vegas-map-categories.json"
    if args.check:
        if out.read_text(encoding="utf8") != result:
            raise SystemExit("Map category corrections changed.")
    else:
        out.write_text(result, encoding="utf8", newline="\n")
