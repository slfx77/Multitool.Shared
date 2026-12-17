# SPDX-License-Identifier: 0BSD
"""Verify New Vegas Game Repacker review data and optional browser exports."""
import argparse
import gzip
from hashlib import sha256
import json
from pathlib import Path
import re
from zipfile import ZipFile


def settings(text, archives, *, profile=False):
    """Expected Windows output for the two Xbox samples and shipped PC defaults."""
    if not profile:
        text = text.replace("bUseMyGamesDirectory=0", "bUseMyGamesDirectory=1")
        text = text.replace("sIntroMovie=Fallout INTRO Vsk.bik", "sIntroMovie=FNV_FE_Intro.bik")
        archives = archives | {f"Fallout - Voices{i}.bsa" for i in range(2, 5)}
    current, = re.findall(r"^SArchiveList=([^\r\n]*)", text, re.M)
    merged = archives | {name.strip() for name in current.split(",")}
    text = text.replace("SArchiveList=" + current, "SArchiveList=" + ", ".join(sorted(merged)))
    return (text + ("\r\n" if profile else "\r\n\r\n")).encode("utf-8-sig")


def member(raw, item):
    start = item["start"]
    data = raw[start:start + item["length"]]
    assert len(data) == item["length"] and sha256(data).hexdigest() == item["sha256"]
    return data


def check_repack(demo, exports=None):
    root = demo / "models/bethesda-repack"
    index = json.loads((root / "index.json").read_bytes())
    raw = gzip.decompress((root / "assets.gz").read_bytes())
    assert len(raw) == index["length"] and sha256(raw).hexdigest() == index["sha256"]
    pc = demo / "models/bethesda-archives"
    sources = json.loads((pc / "index.json").read_bytes())["sources"]
    misc, = (source for source in sources if source["key"] == "misc")
    donor = gzip.decompress((pc / "assets.gz").read_bytes())
    pc_files = {}
    for item in misc["files"]:
        path = item["folder"] + "/" + item["name"]
        if path.lower().startswith("menus/") and path.lower() != "menus/falloutdict.txt":
            pc_files[path.lower()] = (path, member(donor, item))
    replace = {p.lower() for p in index["overrides"]}
    absent = {p.lower() for p in index["absent"]}
    assert len(replace) == 6 and len(absent) == 9 and absent <= pc_files.keys()
    retail, july = index["sources"]
    for name, source, use_pc in (("retail", retail, False), ("donor", retail, True), ("july", july, True)):
        files = {m["path"].lower(): (m["path"], member(raw, m)) for m in source["menus"]}
        assert len(files) == 41 and replace <= files.keys() and not absent.intersection(files)
        assert replace <= pc_files.keys() and len(pc_files.keys() - files.keys()) == 84
        archives = {item["name"] for item in source["archives"]}
        assert len(archives) == (8 if source is july else 5)
        assert sum(a["xma"] for a in source["archives"]) == (73242 if source is july else 59159)
        if use_pc:
            files = pc_files | {key: value for key, value in files.items() if key not in replace}
        if exports is None:
            continue
        expected = {"Data/" + path: data for path, data in files.values()}
        expected["Fallout_default.ini"] = settings(source["ini"], archives)
        if name == "july":
            expected["Profile sample/Fallout.ini.backup"] = index["profile"].encode()
            expected["Profile sample/Fallout.ini"] = settings(index["profile"], archives, profile=True)
            assert (exports / "rp63-default.ini").read_bytes() == expected["Fallout_default.ini"]
        if name == "donor":
            assert (exports / "rp63-hud.xml").read_bytes() == expected["Data/menus/main/hud_main_menu.xml"]
        with ZipFile(exports / f"rp63-{name}.zip") as archive:
            assert archive.testzip() is None
            assert sorted(archive.namelist()) == sorted(expected)
            for path, data in expected.items():
                assert archive.read(path) == data, (name, path)
        print(name, len(expected), "files matched")
    if exports:
        plan = json.loads((exports / "rp63-empty.json").read_bytes())
        assert plan["processBsa"] is False
        assert any("empty archive filter" in warning for warning in plan["warnings"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("public", type=Path)
    parser.add_argument("--exports", type=Path, help="Folder with the rp63-* browser downloads")
    args = parser.parse_args()
    check_repack(args.public / "demo", args.exports)
