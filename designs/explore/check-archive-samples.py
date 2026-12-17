# SPDX-License-Identifier: 0BSD
"""Verify the two archive samples against the private fixtures and original CD index."""
import argparse
import gzip
import hashlib
import json
import struct
import zipfile
from pathlib import Path


def digest(data):
    return hashlib.sha256(data).hexdigest()


def pre_files(data):
    count, = struct.unpack_from("<I", data)
    pos = 4
    result = {}
    for _ in range(count):
        pos = (pos + 3) & ~3
        end = data.index(0, pos)
        name = data[pos:end].decode("ascii").replace("\\", "/")
        pos = (end + 4) & ~3
        size, = struct.unpack_from("<I", data, pos)
        pos += 4
        assert name not in result and pos + size <= len(data)
        result[name] = (pos, data[pos:pos + size])
        pos += size
    return result


def check_zip(path, entries):
    with zipfile.ZipFile(path) as z:
        assert z.namelist() == list(entries), path
        for key, data in entries.items():
            assert z.read(key) == data, key


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("public", type=Path, help="Private review public directory")
    args.add_argument("disc", type=Path, help="PS1 release folder containing CD.HED and CD.WAD")
    args.add_argument("--refresh", action="store_true")
    args.add_argument("--downloads", type=Path)
    opt = args.parse_args()
    models = opt.public / "demo/models"
    source = models / "neversoft-files"
    catalog = json.loads((source / "catalog.json").read_bytes())
    payload = gzip.decompress((source / "payload.gz").read_bytes())
    assert digest(payload) == catalog["sha256"]
    lookup = {}
    members = {}
    for f in catalog["files"]:
        if not f["path"].startswith("t2/"):
            continue
        blob = payload[f["offset"]:f["offset"] + f["size"]]
        if f["path"].count("/") == 1:
            assert digest(blob) == f["sha256"]
            lookup[f["path"]] = (f, blob)
        else:
            members[f["path"]] = (f["offset"], blob)
    nested = {}
    for key, (f, blob) in lookup.items():
        if key.endswith(".pre"):
            for name, (pos, data) in pre_files(blob).items():
                nested[key + "/" + name] = (f["offset"] + pos, data)
    assert nested == members
    hed = (opt.disc / "CD.HED").read_bytes()
    wad = (opt.disc / "CD.WAD").read_bytes()
    assert hed[-4:] == bytes(4)
    entries = list(struct.iter_unpack("<III", hed[:-4]))
    files = []
    by_hash = {f["sha256"]: key for key, (f, _) in lookup.items()}
    for code, offset, size in entries:
        assert offset + size <= len(wad)
        chunk = wad[offset:offset + size]
        path = by_hash.get(digest(chunk))
        if path is not None:
            assert chunk == lookup[path][1]
            files.append(dict(path=path, offset=offset, hash=f"{code:08X}"))
    assert len(entries) == 1531 and len(files) == len(lookup) == 20
    assert {m["path"] for m in files} == lookup.keys()
    index = dict(count=len(entries), catalog=catalog["sha256"], files=files)
    dest = Path(__file__).parent / "public/demo/models/neversoft-cd-index.json"
    if opt.refresh:
        dest.write_text(json.dumps(index, indent=2) + "\n", encoding="utf8", newline="\n")
    assert json.loads(dest.read_bytes()) == index
    if not opt.refresh:
        assert (models / dest.name).read_bytes() == dest.read_bytes()
    print(len(files), "of", len(entries), "CD.WAD files,", len(nested), "PRE members and offsets match")
    bsa = json.loads((models / "bethesda-archives/index.json").read_bytes())
    packed = gzip.decompress((models / "bethesda-archives/assets.gz").read_bytes())
    assert digest(packed) == bsa["sha256"]
    assert [s["key"] for s in bsa["sources"]] == ["misc", "scripts", "textures", "oldmars", "effects"]
    for source in bsa["sources"]:
        for entry in source["files"]:
            assert 0 <= entry["start"] <= entry["start"] + entry["length"] <= len(packed)
            if "texture" in entry:
                assert len(entry["chunks"]) == entry["texture"]["chunkCount"]
                assert sum(p["stored"] for p in entry["chunks"]) == entry["stored"]
    print("All five Bethesda sources and texture chunk sizes match the saved catalog")
    if opt.downloads:
        out = opt.downloads
        pre = lookup["t2/equipsel.pre"][1]
        selected = {"barrel.psx", "truck.psx", "equipsel.bin"}
        rows = {n: data for n, (_, data) in pre_files(pre).items()}
        assert (out / "equipsel.pre").read_bytes() == pre
        assert (out / "barrel.psx").read_bytes() == rows["barrel.psx"]
        check_zip(out / "equipsel.zip", rows)
        check_zip(out / "equipsel-checked.zip", {n: blob for n, blob in rows.items() if n in selected})
        check_zip(out / "CD-sample.zip", {Path(m["path"]).name: lookup[m["path"]][1] for m in files})
        print("Archive, single file and all three ZIPs match original bytes and source order")


if __name__ == "__main__":
    main()
