# SPDX-License-Identifier: 0BSD
"""Index the two private Xbox 360 menu containers, shipped INIs and archive directories."""

import argparse
from collections import Counter
import gzip
from hashlib import sha256
import json
from pathlib import Path
import re
import struct


def archive(path):
    with path.open("rb") as stream:
        magic, version, start, flags, folders, count, _, size, _ = struct.unpack("<4s8I", stream.read(36))
        assert magic == b"BSA\0" and version == 104 and flags & 3 == 3
        stream.seek(start)
        counts = [struct.unpack("<QII", stream.read(16))[1] for _ in range(folders)]
        for members in counts:
            stream.seek(stream.read(1)[0] + members * 16, 1)
        names = stream.read(size).decode("cp1252").rstrip("\0").split("\0")
    assert len(names) == count == sum(counts)
    types = Counter(n.lower().rsplit(".", 1)[-1] for n in names)
    return dict(name=path.name, count=count, xma=types["xma"], ddx=types["ddx"],
                models=sum(types[k] for k in ("nif", "kf", "psa")))


def sample(root, item, data, folders):
    ini = (root / "Fallout.ini").read_bytes().decode("utf-8-sig")
    assert not re.search(r"(?i)\\users\\|[a-z]:\\documents|https?://", ini)
    source = root / "Data"
    raw = (source / "final_master_xml.dat").read_bytes()
    version, count, payload = struct.unpack_from(">III", raw)
    assert 1 <= version <= 1000 and payload == len(raw) - 12 and count <= 4096
    offset = 12
    menus = []
    for _ in range(count):
        name, length = struct.unpack_from(">128sI", raw, offset)
        name = name.split(b"\0")[0].decode("ascii").replace("\\", "/").split("/")[-1]
        assert re.fullmatch(r"[\w -]+\.xml", name, re.I), name
        folder = folders.get(name[:-4].lower())
        path = f"menus/{folder}/{name}" if folder else f"menus/{name}"
        offset += 132
        xml = raw[offset:offset+length]
        assert len(xml) == length
        menus.append(dict(path=path, start=len(data)+offset, length=length, sha256=sha256(xml).hexdigest()))
        offset += length
    assert offset == len(raw) and len({m["path"].lower() for m in menus}) == len(menus)
    data.extend(raw)
    archives = [archive(source / name) for name in item["archives"]]
    return dict(title=item["title"], ini=ini, menus=menus, archives=archives)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("bethesda", type=Path)
    cli.add_argument("public", type=Path)
    cli.add_argument("--check", action="store_true")
    args = cli.parse_args()
    core = args.bethesda / "src/BethesdaMultitool/Core"
    layout = (core / "Formats/Menus/FinalMasterXmlLayout.cs").read_text(encoding="utf-8-sig")
    processor = (core / "Repack/Processors/MenuProcessor.cs").read_text(encoding="utf-8-sig")
    folders = dict(re.findall(r'\["(\w+)"\] = "(\w+)"', layout))
    overrides = [line.replace("\\", "/") for line in re.findall(r'@"(menus\\[^"]+\.xml)"', processor)]
    absent = [line.replace("\\\\", "/") for line in re.findall(r'"(menus\\\\[^"]+\.xml)"', layout)]
    assert len(folders) == 17 and len(overrides) == 6 and len(absent) == 9
    models = args.public / "demo/models"
    inputs = json.loads((models / "bethesda-tools.json").read_bytes())["installs"]
    builds = args.bethesda / "Sample/Builds"
    folders360 = [builds / "Fallout - New Vegas (2010-8-22, X360 - Final)",
                  builds / "Fallout - New Vegas (2010-7-21, X360 - Prototype)/FalloutNV"]
    data = bytearray()
    sources = [sample(root, entry, data, folders) for root, entry in zip(folders360, inputs)]
    profile = (builds / "Fallout - New Vegas (2022-5-24, Steam - Final)/Fallout_default.ini").read_bytes().decode("ascii")
    assert not re.search(r"(?i)\\users\\|[a-z]:\\documents|https?://", profile)
    index = dict(sha256=sha256(data).hexdigest(), length=len(data), sources=sources, profile=profile,
                 overrides=overrides, absent=absent)
    dest = models / "bethesda-repack"
    if args.check:
        assert json.loads((dest / "index.json").read_bytes()) == index
        assert gzip.decompress((dest / "assets.gz").read_bytes()) == data
    else:
        dest.mkdir(exist_ok=True)
        (dest / "index.json").write_bytes(json.dumps(index, separators=(",", ":")).encode())
        (dest / "assets.gz").write_bytes(gzip.compress(data, mtime=0))
    for row in sources:
        print(row["title"], len(row["menus"]), "menus", sum(a["count"] for a in row["archives"]), "members",
              sum(a["xma"] for a in row["archives"]), "XMA")


if __name__ == "__main__":
    main()
