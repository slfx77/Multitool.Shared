"""Preview the branch's editable boards with the private Site's pinned review media."""
import argparse
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from collections import Counter
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path, PureWindowsPath
import shutil
import subprocess
import tempfile
from zipfile import ZipFile

here = Path(__file__).resolve().parent


def check_unused(demo):
    """Keep the native voice index, recording bank and scope totals aligned with the board."""
    usage = json.loads((demo / "models/unused.json").read_bytes())
    voice_rows = json.loads((demo / "models/panels.json").read_bytes())["unused/nv"][0]["rows"]
    bank = (demo / "models/unused-voice.bin").read_bytes()
    assert len(voice_rows) == len(usage["voices"]) == 17
    gallery = here.parents[1] / "tools/Slfx77.Multitool.ControlGallery/Assets/Samples/explore.json"
    findings = json.loads(gallery.read_bytes())["findings"]
    assert findings == [r["cells"] for r in voice_rows]
    # Three parts of one response share a line ID. Use the original file name as well.
    assert len({(r[0], r[2]) for r in findings}) == len(findings)
    assert sum(r[2] == "000CCFBA" for r in findings) == 3
    assert all(len(r) == 4 and r[0].endswith(".ogg") and r[3].endswith(" KB") for r in findings)
    assert [v["line"] for v in usage["voices"] if "vcg01docmitchell" in v["path"]] == [
        "0010557E", "001057E2", "001057E3", "001057E9"]
    offset = 0
    for clip, row in zip(usage["voices"], voice_rows):
        name, voice, line, _ = row["cells"]
        assert clip["path"].endswith(f"\\{voice}\\{name}") and clip["line"] == line
        assert offset == clip["offset"]
        chunk = bank[offset:offset + clip["bytes"]]
        assert chunk.startswith(b"OggS") and hashlib.sha256(chunk).hexdigest() == clip["sha256"]
        offset += clip["bytes"]
    assert offset == len(bank)
    missing = usage["missing"]
    assert len({item["path"] for item in missing}) == len(missing) == 217
    assert sum(item["loose"] for item in missing) == 48
    assert sum(bool(item["comparison"]) for item in missing if not item["loose"]) == 55
    assert all(item["sources"] and all(src["type"] in usage["types"] and src["field"]
                                       for src in item["sources"]) for item in missing)
    for loose, expected, references, sounds in [(False, 217, 240, 158), (True, 169, 192, 110)]:
        rows = [row for row in missing if not loose or not row["loose"]]
        assert len(rows) == expected
        assert sum(len(row["sources"]) for row in rows) == references
        assert sum(bool(row["comparison"]) for row in rows) == 55
        kinds = Counter(PureWindowsPath(row["path"]).suffix for row in rows)
        assert (kinds[".nif"], kinds[".kf"], kinds[".dds"], kinds[".wav"] + kinds[".mp3"]) == (29, 10, 20, sounds)
    assert usage["baseFiles"] == 153786 and usage["looseFiles"] == 48 and usage["records"] == 465016


def check_model_tools(root, tools):
    comparison = (root / "concept-comparison.html").read_text(encoding="utf8")
    assert 'id="nif-models"' in comparison
    for route in ("jukeboxclean01/blocks", "vendingmachine/animation/back", "jukeboxclean01/animation",
                  "jukeboxclean01/blocks/xbox", "hamradio02/render", "empty"):
        assert "./demo/index.html#models/nv/viewer/" + route + '"' in comparison
    for key, width, height in (("blocks", 1280, 920), ("vending", 1280, 920), ("idle", 1280, 920),
                               ("unlit", 1280, 920), ("xbox", 1280, 1440), ("render", 1280, 920),
                               ("mid", 853, 900), ("phone", 390, 1090)):
        name = f"nif-{key}.png"
        data = (root / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and data[16:24] == width.to_bytes(4, "big") + height.to_bytes(4, "big")
    expected = {
        "hamradio02": ((28782, 18), (19900, 19), None),
        "jukeboxclean01": ((79632, 78), (52606, 84), ("Idle", 6, 2, 53)),
        "vendingmachine": ((111942, 23), (66406, 24), ("SpecialIdle", 1, 7, 17)),
    }
    assert len(tools["meshes"]) == 6
    for key, (pc, console, timeline) in expected.items():
        glb = (root / "boards/assets/media" / (key + ".glb")).read_bytes()
        assert glb[:4] == b"glTF"
        scene = json.loads(glb[20:20 + int.from_bytes(glb[12:16], "little")])
        assert not scene.get("animations") and not scene.get("skins")
        materials = {m["name"] for m in scene["materials"]}
        entries = {r["platform"]: r for r in tools["meshes"] if Path(r["path"]).stem == key}
        assert entries["PC"]["path"] == entries["Xbox 360"]["path"]
        assert entries["PC"]["info"]["sequences"] == entries["Xbox 360"]["info"]["sequences"]
        for platform, profile, tag in (("PC", pc, "PC (LE)"), ("Xbox 360", console, "Xbox 360 (BE)")):
            source = entries[platform]
            info = source["info"]
            blocks = info["blocks"]
            assert info["format"] == tag and (info["bytes"], len(blocks)) == profile
            assert source["stored"] < info["bytes"] and re.fullmatch("[0-9a-f]{64}", info["sha256"])
            assert (info["version"], info["bsVersion"], info["userVersion"]) == ("20.2.0.7", 34, 11)
            assert info["types"] == sorted({b["type"] for b in blocks}, key=str.casefold)
            assert ("BSPackedAdditionalGeometryData" in info["types"]) == (platform == "Xbox 360")
            cursor = blocks[0]["offset"]
            for i, block in enumerate(blocks):
                assert block["index"] == i and block["offset"] == cursor and block["size"] > 0
                cursor += block["size"]
            assert cursor + 8 == info["bytes"] and info["roots"] == [0]
            if timeline is None:
                assert not info["sequences"]
                continue
            seq, = info["sequences"]
            assert blocks[seq["index"]]["type"] == "NiControllerSequence"
            assert seq["cycle"] == "Loop" and seq["frequency"] == 1
            assert (seq["name"], len(seq["targets"]), len(seq["keys"]),
                    sum(len(t["samples"]) for t in seq["targets"])) == timeline
            assert seq["keys"][0]["time"] == seq["start"] == 0
            assert abs(seq["keys"][-1]["time"] - seq["stop"]) < 1e-5
            for target in seq["targets"]:
                assert target["node"] in materials and blocks[target["reference"]]["type"] == target["controller"]
                samples = target["samples"]
                assert all(len(k) == {"Emissive": 10, "Texture U": 4}[target["channel"]] for k in samples)
                assert all(a[0] <= b[0] for a, b in zip(samples, samples[1:]))


def check_awe_grids(demo, comparison):
    folder = demo / "models/awe-worlds"
    grids = [w for w in json.loads((folder / "catalog.json").read_bytes()) if w["kind"] == "grid"]
    assert len(grids) == len({w["id"] for w in grids}) == len({w["path"].casefold() for w in grids}) == 16
    assert sum(w["objects"] for w in grids) == 5633
    assert sum(w["marked"] for w in grids) == 39469 and sum(not w["marked"] for w in grids) == 9
    assert {w["id"] for w in grids if w["path"].endswith("/hud")} == {"star1-hud", "star2-hud", "whale-hud"}
    for entry in grids:
        key = entry["id"]
        source = folder / key
        cells = (source / "cells.bin").read_bytes()
        values = Counter(cells)
        grid = json.loads((source / "grid.json").read_bytes())
        objects = json.loads((source / (key + ".json")).read_bytes())
        assert objects["complete"] and objects["name"] == entry["path"].split("/")[-1]
        assert len(cells) == 512 * 512
        assert len(cells) - values[0] == grid["marked"] == entry["marked"]
        assert objects["hasWalkGrid"] == bool(grid["marked"])
        assert dict(values) == {c["value"]: c["count"] for c in grid["counts"]}
        offsets = [item["offset"] for item in objects["objects"]]
        assert len(offsets) == len(set(offsets)) == entry["objects"]
        report = (source / (key + ".txt")).read_text(encoding="utf8").splitlines()[2:]
        assert [int(row.split("\t", 1)[0]) for row in report] == offsets
        assert all(m["offset"] in offsets and 0 <= m["column"] < 512 and 0 <= m["row"] < 512
                   for m in grid["markers"])
        for name in [key + ".png"] + (["markers.png"] if grid["marked"] else []):
            png = (source / name).read_bytes()
            assert png[:8] == b"\x89PNG\r\n\x1a\n" and png[16:24] == (512).to_bytes(4, "big") * 2
    for route in ("sbhappy", "star2-hud/inspection", "patfly/file", "whale-hud/grid", "star2-hud/export"):
        assert "./demo/index.html#maps/jimmy/nightmare/" + route in comparison
    for key, width in (("marked", 1280), ("hud", 1280), ("exports", 1280), ("snap", 1280),
                       ("table", 853), ("compact", 853), ("phone", 390)):
        name = f"awe-grid-{key}.png"
        shot = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and int.from_bytes(shot[16:20], "big") == width


def check_advance_maps(demo, comparison):
    import base64
    import gzip

    folder = demo / "models/neversoft-gba"
    catalog = json.loads((folder / "index.json").read_bytes())
    data = memoryview((folder / "maps.bin").read_bytes())
    assert hashlib.sha256(data).hexdigest() == catalog["sha256"]
    game, = catalog["games"]
    assert game["file"].endswith(".gba") and len(game["levels"]) == 9
    height_hash = hashlib.sha256()
    cells = offset = 0
    for level in game["levels"]:
        grid = level["grid"]
        compressed = base64.b64decode(grid["gzip"], validate=True)
        assert hashlib.sha256(compressed).hexdigest() == grid["sha256"]
        samples = gzip.decompress(compressed)
        count = level["columns"] * level["rows"]
        cells += count
        assert len(samples) == count * 101
        assert hashlib.sha256(samples[count:]).hexdigest() == grid["heights"]
        height_hash.update(samples[count:])
        assert all(len(rail["points"]) == 5 for rail in level["rails"])
        assert len({(r["x"], r["y"]) for r in level["rails"]}) == level["railCells"]
        state, = level["states"]
        for kind in ("art", "collision", "overlay"):
            plane = state[kind]
            assert plane["start"] == offset
            image = data[offset:offset + plane["length"]]
            assert image[:8] == b"\x89PNG\r\n\x1a\n"
            assert int.from_bytes(image[16:20], "big") == plane["width"]
            assert int.from_bytes(image[20:24], "big") == plane["height"]
            assert hashlib.sha256(image).hexdigest() == plane["sha256"]
            offset += plane["length"]
    # From the Neversoft GbaCollisionSurfaceTests and GbaLevelImagesTests fixtures.
    assert offset == len(data) and cells == 8520
    assert height_hash.hexdigest() == "aef9b116575130c3bd43bfbd3470f45142dba7a0ddc41d173420de8dd19bc629"
    first = game["levels"][0]
    assert len(first["entities"]) == 62 and first["railCells"] == 66 and len(first["rails"]) == 79
    assert [level["railCells"] for level in game["levels"]] == [66, 15, 25, 10, 58, 3, 19, 0, 1]
    assert first["states"][0]["overlay"]["omitted"] == 182
    for suffix in ("0/0/art", "0/0/art/3d/entities/rails", "0/0/overlay", "1/0/art/3d"):
        assert f'./demo/index.html#maps/t2/gba2/{suffix}"' in comparison
    for key, width in (("view", 1280), ("overlays", 1280), ("height", 1280), ("overlay", 1280),
                       ("tall", 1280), ("compact", 853), ("phone-list", 390), ("phone-3d", 390)):
        name = f"gbamap-{key}.png"
        shot = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and int.from_bytes(shot[16:20], "big") == width


def check_cartridge_maps(demo, comparison):
    folder = demo / "models/neversoft-gbc"
    data = json.loads((folder / "index.json").read_bytes())
    raw = memoryview((folder / "maps.bin").read_bytes())
    assert hashlib.sha256(raw).hexdigest() == data["sha256"]
    assert [len(g["levels"]) for g in data["games"]] == [5, 7, 9]
    copies, tiles, images = 0, 0, {}
    for game in data["games"]:
        for level in game["levels"]:
            initial = level["states"][0]
            assert initial["name"] == "Initial map"
            for state in level["states"]:
                if state["name"].startswith("Tile state"):
                    tiles += 1
                    assert state["collision"] == initial["collision"]
                copies += state["name"].startswith("Map copy")
                for image in (state["art"], state["collision"]):
                    start = image["start"]
                    size = image["length"]
                    png = raw[start:start + size]
                    assert png[:8] == b"\x89PNG\r\n\x1a\n" and hashlib.sha256(png).hexdigest() == image["sha256"]
                    assert int.from_bytes(png[16:20], "big") == image["width"]
                    assert int.from_bytes(png[20:24], "big") == image["height"]
                    images[start] = size
    assert (copies, tiles, len(images), sum(images.values())) == (21, 18, 94, len(raw))
    for layer in ("art", "collision"):
        assert f"./demo/index.html#maps/t2/gbc3/2/1/{layer}" in comparison
    for key, width in (("art", 1280), ("collision", 1280), ("tall", 1280), ("mid", 853), ("thumbs", 390)):
        name = f"gbc-{key}.png"
        shot = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and int.from_bytes(shot[16:20], "big") == width


def check_daggerfall_books(demo, comparison):
    import base64
    import gzip

    # DaggerfallBookPageRendererTests measures these indexed screens against the PC game.
    golden = {
        ("BOK00000.TXT", 0): "48212a57056a43e9d3e542c882c2eb04ae5a131159cc4b636cf1c1b0a1d69eec",
        ("BOK00103.TXT", 0): "c5bbee71a7e8c3339fffaa801decd820193dbfa090e45defe43aceefcd103a51",
        ("BOK00103.TXT", 1): "945f2a1b4bd9168723736573e2c8950f884539049bc2277c5e4aab1f1c09d416",
        ("BOK10000.TXT", 0): "c898177cfc40ed9bab406fb5354852d2b6a89f717f4b1ad682701e7c6e1249b5",
        ("BOK00000.TXT", 8): "17e9379b0cf078872ae3208434943ca07c563b496d0bd6760d65e55735a98625",
        ("BOK00108.TXT", 1): "c5036b1978ac90c1ff18e9952c924e847ec6e3ec692a14dd07d9452057ce6111",
        ("BOK00111.TXT", 0): "ee9ae7c61b92b8f3e10ae1985e8755bbc15a5b81a0e4cc46059f81d1cef6c61f",
    }
    data = json.loads((demo / "models/daggerfall-books/index.json").read_bytes())
    assert (data["width"], data["height"]) == (320, 200)
    palette, paper = (base64.b64decode(data[key], validate=True) for key in ("palette", "paper"))
    assert len(palette) == 1024 and len(paper) == 64000 and palette[3::4] == bytes([255]) * 256
    books = data["books"]
    assert len(books) == len({b["id"] for b in books}) == 91
    assert sum(len(b["pages"]) for b in books) == 844
    assert sum(p["unterminated"] for b in books for p in b["pages"]) == 26
    for book in books:
        assert book["id"] == f'{0x13000000 + int(book["file"][3:8]):08X}'
        overlay = gzip.decompress(base64.b64decode(book["overlay"], validate=True))
        assert len(overlay) == len(book["pages"]) * len(paper)
        for i, page in enumerate(book["pages"]):
            assert 236 + 4 * len(book["pages"]) <= page["offset"] < book["length"]
            layer = overlay[i * len(paper):(i + 1) * len(paper)]
            pixels = bytes(mark or base for mark, base in zip(layer, paper))
            expected = golden.pop((book["file"], i), None)
            if expected:
                assert hashlib.sha256(pixels).hexdigest() == expected
            rgba = bytearray(len(paper) * 4)
            for channel in range(4):
                rgba[channel::4] = pixels.translate(palette[channel::4])
            assert hashlib.sha256(rgba).hexdigest() == page["hash"], (book["file"], i)
    assert not golden
    for key in ("books", "records"):
        assert f'<article id="daggerfall-{key}"' in comparison
    for route in ("layouts/df/13000067/1", "layouts/df/13000067/2", "records/df/13000067/2",
                  "layouts/df/13000000/9", "records/df/1300001F/3", "records/df/13000000/1"):
        assert f'./demo/index.html#{route}"' in comparison
    for key, width, height in (("native", 835, 587), ("native-two", 835, 587), ("native-record", 1552, 921),
                               ("first", 1280, 950), ("second", 1280, 950), ("filtered", 1280, 950),
                               ("record", 1280, 950), ("1280", 1280, 1440), ("2560", 2560, 1440),
                               ("853", 853, 950), ("390", 390, 1030)):
        name = f"df-book-{key}.png"
        with (demo.parent / "boards/concept-comparison" / name).open("rb") as png:
            assert name in comparison and png.read(24)[16:] == width.to_bytes(4, "big") + height.to_bytes(4, "big")


def check_terminals(demo, comparison):
    board = comparison.split('<article id="fallout-terminals"', 1)[1].split("</article>", 1)[0]
    sources = json.loads((demo / "models/fallout-terminals.json").read_bytes())
    for game, count, choices, notes, links, places in (
            ("nv", 344, 895, 399, 86, 219), ("fo3", 378, 1339, 516, 101, 372)):
        source = sources[game]
        docs = source["terminals"]
        by_id = {t["id"]: t for t in docs}
        assert len(docs) == len(by_id) == count
        entries = [m for t in docs for m in t["items"]]
        assert len(entries) == choices
        assert sum(len(t["placements"]) for t in docs) == places
        assert len(source["notes"]) == notes
        assert {m["note"] for m in entries if m.get("note")} == set(source["notes"])
        targets = [m["terminal"] for m in entries if m.get("terminal")]
        assert len(targets) == links and all(target in by_id for target in targets)
        assert all("script" not in m for m in entries)
        if game == "nv":
            original = "0013A69E 0013A69D 000E9AC2 000E8B1E 000E88AC 000E88AB 000E88AA 000E88A9 000E88A8 000E6063 00099D13 000CCEF0"
            assert all(form in by_id for form in original.split())
            overseer = by_id["000E88AB"]["items"]
            assert overseer[0]["note"] == "000E88A3" and overseer[1]["conditions"] and overseer[1]["result"] == "Opening..."
        else:
            assert by_id["00075871"]["items"][0]["terminal"] == "00075893"
    for route in ("layouts/nv/5", "layouts/fo3/00075871", "layouts/nv/0011DD88", "layouts/nv/0013A69E/2/2", "records/nv/T/000E88AB"):
        assert f'./demo/index.html#{route}"' in board
    for key, width, height in (("previous", 1280, 950), ("current", 1280, 950), ("order", 1280, 950),
                               ("museum", 1280, 950), ("places", 1280, 950), ("1280", 1280, 1440),
                               ("2560", 2560, 1440), ("853", 853, 930), ("390", 390, 844)):
        name = f"terminal-{key}.png"
        png = demo.parent / "boards/concept-comparison" / name
        with png.open("rb") as f:
            assert name in board and f.read(24)[16:] == width.to_bytes(4, "big") + height.to_bytes(4, "big")


def check_repack_review(demo, comparison):
    from check_repack import check_repack

    board = comparison.split('<article id="repacker"', 1)[1].split("</article>", 1)[0]
    for route in ("repack/nv", "repack/nv/menus", "repack/nv/ini"):
        assert f'#{route}"' in board
    for name in ("bethesda-repack.js", "bethesda-repack-output.js"):
        assert (demo / name).is_file()
    for side in ("menus", "ini"):
        name = f"repacker-{side}.jpg"
        jpg = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in board and jpg.startswith(b"\xff\xd8") and jpg.endswith(b"\xff\xd9")
    check_repack(demo)


def check_hash_sessions(demo, comparison):
    import struct

    board = comparison.split('<article id="hash-sessions"', 1)[1].split("</article>", 1)[0]
    for route in ("hash/t2", "hash/t2/restore", "hash/t2/cd"):
        assert f'#{route}"' in board
    for name in ("neversoft-hashes.js", "neversoft-review-session.js", "neversoft-tools.css"):
        assert (demo / name).is_file()
    directory = demo / "models/neversoft-files"
    payload = (directory / "known-keys.bin").read_bytes()
    assert len(payload) == 429674 * 4
    keys = struct.unpack("<429674I", payload)
    assert all(a < b for a, b in zip(keys, keys[1:]))
    samples = json.loads((directory / "review_candidates.json").read_bytes())["hashes"]
    assert not set(keys).intersection(int(key, 16) for key in samples)
    for side in ("queue", "restore"):
        name = f"hash-{side}.jpg"
        jpg = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in board and jpg.startswith(b"\xff\xd8") and jpg.endswith(b"\xff\xd9")
        frame = next(i for i in range(2, len(jpg)-9) if jpg[i:i+2] in (b"\xff\xc0", b"\xff\xc2"))
        assert struct.unpack_from(">HH", jpg, frame+5) == (1440, 1280)


def check_awe_rooms(demo, comparison):
    board = comparison.split('<article id="awe-rooms"', 1)[1].split("</article>", 1)[0]
    for route in ("lights/l5d_digsite-ds_9/layers", "lights/l5d_digsite-ds_9/export/batch/reverse",
                  "employee/c1l5s1/layers"):
        assert f'#maps/jimmy/{route}"' in board
    for module in ("awe-room.js", "awe-room-panel.js", "png-chunks.js"):
        assert (demo / module).is_file()
    for family, expected, drawable in (("awe-chapters", 15, 13), ("awe-worlds", 2, 2)):
        folder = demo / "models" / family
        rooms = [room for room in json.loads((folder / "catalog.json").read_bytes()) if room["kind"] == "scene"]
        assert len(rooms) == expected
        count = 0
        for room in rooms:
            source = folder / room["id"]
            scene = json.loads((source / "scene.json").read_bytes())
            layers = [body["image"] for body in scene["layers"] if body.get("image")]
            if scene["background"]:
                layers.append("background.png")
            count += bool(layers)
            for name in [*layers, "room.png"]:
                with (source / name).open("rb") as stream:
                    header = stream.read(29)
                assert header[:8] == b"\x89PNG\r\n\x1a\n" and header[24:29] == bytes([8, 6, 0, 0, 0])
            for name in [*scene["grids"], room["id"] + ".json", room["id"] + ".txt"]:
                assert (source / name).is_file()
        assert count == drawable
    for side in ("layers", "batch"):
        name = f"awe-room-{side}.jpg"
        jpg = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in board and jpg.startswith(b"\xff\xd8") and jpg.endswith(b"\xff\xd9")
        frame = next(i for i in range(2, len(jpg)-9) if jpg[i:i+2] in (b"\xff\xc0", b"\xff\xc2"))
        assert int.from_bytes(jpg[frame+5:frame+7], "big") == 1440
        assert int.from_bytes(jpg[frame+7:frame+9], "big") == 1280


def check_map_export(demo, comparison):
    board = comparison.split('<article id="map-export"', 1)[1].split("</article>", 1)[0]
    assert '#maps/nv/export"' in board and '#maps/nv/export?extent=land&amp;tiled=1"' in board
    for module in ("bethesda-world-export.js", "bethesda-map-plan.js"):
        assert (demo / module).is_file()
    catalog = json.loads((demo / "models/bethesda-world/catalog.json").read_bytes())
    main = next(w for w in catalog["worlds"] if w["id"] == catalog["main"])
    cells = [c for c in catalog["cells"] if c[6] == main["id"] and c[3] is not None and c[4] is not None]
    assert main["bounds"] == [-64, 63, -64, 64]
    for column, limits in ((3, (-65, 64)), (4, (-65, 271))):
        values = [row[column] for row in cells]
        assert (min(values), max(values)) == limits
    for side in ("world", "land"):
        name = f"map-export-{side}.jpg"
        jpg = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in board and jpg.startswith(b"\xff\xd8") and jpg.endswith(b"\xff\xd9")
        frame = next(i for i in range(2, len(jpg)-9) if jpg[i:i+2] in (b"\xff\xc0", b"\xff\xc2"))
        assert int.from_bytes(jpg[frame+5:frame+7], "big") == 1440
        assert int.from_bytes(jpg[frame+7:frame+9], "big") == 1280


def check_map_performance(demo, comparison):
    board = comparison.split('<article id="map-performance"', 1)[1].split("</article>", 1)[0]
    profile = json.loads((demo / "models/new-vegas-performance.json").read_bytes())
    assert [p["name"] for p in profile["presets"]] == ["Faithful", "Performance", "Quality"]
    for p in profile["presets"]:
        assert p["draw"] in profile["drawModes"] and p["lod"] in profile["lodModes"]
        assert p["ground"] in profile["groundModes"]
        assert "#maps/nv/performance?view=2d&amp;preset=" + p["name"].lower() + '"' in board
    assert "#maps/nv/performance?view=3d&amp;preset=faithful" in board
    assert (demo / "bethesda-performance.js").is_file()
    for key, width, height in (("previous", 1280, 950), ("current", 1280, 950), ("custom", 1280, 1440),
                               ("terrain", 1280, 950), ("snap", 1280, 1440), ("wide", 2560, 1440),
                               ("mid", 853, 950), ("phone", 390, 1120), ("phone-detail", 390, 1120)):
        name = f"performance-{key}.png"
        png = demo.parent / "boards/concept-comparison" / name
        with png.open("rb") as f:
            assert name in board and f.read(24)[16:] == width.to_bytes(4, "big") + height.to_bytes(4, "big")


def check_folder_shortcuts(demo, comparison):
    assert 'id="folder-shortcuts"' in comparison
    board = comparison.split('<article id="folder-shortcuts"', 1)[1].split("</article>", 1)[0]
    for route in ("neversoft/folders", "neversoft/files", "awe/archive/sceneart", "oregon/converter/folder", "bethesda/gallery"):
        assert f'./demo/index.html#assets/{route}"' in board
    assert 'href="./location-chips.css"' in (demo / "index.html").read_text(encoding="utf8")
    assert all((demo / f"location-chips.{ext}").is_file() for ext in ("css", "js"))
    for key, width, height in (("search", 1280, 950), ("omt", 1280, 950), ("files", 1280, 950),
                               ("oregon", 1280, 950), ("snap", 1280, 1440), ("wide", 2560, 1440),
                               ("mid", 853, 950), ("phone", 390, 1070)):
        name = f"locations-{key}.png"
        data = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in board and data[16:24] == width.to_bytes(4, "big") + height.to_bytes(4, "big")


def check_archive_assets(demo, comparison, ddx_folders):
    catalog = json.loads((demo / "models/bethesda-archives/index.json").read_bytes())
    archives = {s["key"]: s for s in catalog["sources"]}
    assert archives["misc"]["count"] == len(archives["misc"]["files"]) == 142
    menus = [m for m in archives["misc"]["files"] if m["folder"].split("/")[0] == "menus"]
    assert len(menus) == 126
    assert {m["name"] for m in menus if not m["length"]} == {"do_not_delete.txt"}
    assert archives["scripts"]["count"] == 16434 and archives["textures"]["count"] == 22670
    [texture] = archives["textures"]["files"]
    [converted] = [r for folder in ddx_folders for r in folder["files"] if r.get("sha256") == texture["sha256"]]
    assert converted["outputSha256"] == texture["ddsSha256"] and converted["mips"] == 9
    assert archives["oldmars"]["count"] == 27 and archives["effects"]["count"] == 8
    assert sum(item["texture"]["mips"] for item in archives["effects"]["files"]) == 68
    assert {item["texture"]["format"] for item in archives["effects"]["files"]} == {72, 77, 80}
    assert 'id="bmt-ba2"' in comparison and all("#archive/nv/" + key in comparison for key in ("oldmars", "effects"))
    for side in ("archive", "assets"):
        name = f"bmt-ba2-{side}.png"
        image = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and image[:4] == b"\x89PNG"
        assert (int.from_bytes(image[16:20], "big"), int.from_bytes(image[20:24], "big")) == (1280, 1440)
    for path in ("bsa-misc", "bsa-scripts/folder", "bsa-textures", "bsa-effects"):
        assert "./demo/index.html#assets/bethesda/" + path in comparison
    for key in ("files", "script", "texture", "mobile"):
        name = "bsa-" + key + ".png"
        raw = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and int.from_bytes(raw[16:20], "big") == (390 if key == "mobile" else 1280)


def check_mobile_maps(demo, comparison):
    import base64
    import gzip

    folder = demo / "models/oblivion-mobile"
    catalog = json.loads(gzip.decompress((folder / "maps.gz").read_bytes()))
    data = gzip.decompress((folder / "tiles.gz").read_bytes())
    assert catalog["tile"] == 16 and len(data) == 11691 * 1024
    assert hashlib.sha256(data).hexdigest() == catalog["tileHash"]
    worlds = catalog["worlds"]
    assert len(worlds) == 49
    assert [s["build"] for s in catalog["sources"]] == ["en0714", "en0908", "cn0910", "cn0920", "cn1204"]
    assert [len(s["entries"]) for s in catalog["sources"]] == [17, 17, 18, 17, 17]
    for source in catalog["sources"]:
        placements = 0
        for entry in source["entries"]:
            world = worlds[entry["key"]]
            scripts = [l for l in world["layers"] if ".script-start." in l["id"]]
            assert all(l["visible"] == (len(scripts) == 1) for l in scripts)
            placements += sum(len(l["markers"]) for l in scripts)
            if entry["label"] == "l01_r":
                assert "Passability only" in entry["detail"]
        assert placements == (344 if source["build"] == "cn0910" else 306)
    planes = 0
    for world in worlds.values():
        width, height = world["width"], world["height"]
        assert world["frame"] == [-16 * height, 0, 16 * (width + height), 8 * (width + height)]
        for data_layer in [world["pass"], *world["tiles"]]:
            assert len(base64.b64decode(data_layer, validate=True)) == width * height
        assert sum(l["visible"] for l in world["layers"] if l["exclusive"]) == 1
        ids = set()
        for layer in world["layers"]:
            for m in layer["markers"]:
                assert 0 < int(m["id"]) < 2**64 and m["id"] not in ids
                ids.add(m["id"])
                assert m["title"] and 0 <= m["category"] < len(world["legend"])
                assert len(m["pos"]) == 2 and all(len(pair) == 2 for pair in m["fields"])
            for raster in layer["rasters"]:
                planes += 1
                w, h = raster["width"], raster["height"]
                assert raster["bounds"][2:] == [w, h]
                assert len(raster["ids"]) == ((w+15)//16) * ((h+15)//16)
                assert min(raster["ids"]) >= 0 and max(raster["ids"]) < len(data)//1024
                assert re.fullmatch("[0-9a-f]{64}", raster["sha256"])
    assert planes == 140
    for name, width in [("level", 1280), ("filters", 1280), ("cell", 1280), ("phone", 390)]:
        file = "mobile-" + name + ".png"
        raw = (demo.parent / "boards/concept-comparison" / file).read_bytes()
        assert file in comparison and int.from_bytes(raw[16:20], "big") == width
    assert "#maps/nv/mobile/en0714/l07_1/settings" in comparison and "#maps/nv/mobile/en0908/l05_1/filters" in comparison


def check_load_order(demo, comparison):
    folder = demo / "models/bethesda-files"
    catalog = json.loads((folder / "load-order.json").read_bytes())
    plugins = {entry["file"]: entry for entry in catalog["plugins"]}
    assert len(plugins) == len({p["id"] for p in plugins.values()}) == 10
    assert plugins["FalloutNV.esm"]["records"] == 465016
    assert plugins["DeadMoney.esm"]["records"] == 40084
    assert hashlib.sha256((folder / "GunRunnersArsenal.esm").read_bytes()).hexdigest() == plugins["GunRunnersArsenal.esm"]["sha256"]
    for file, plugin in plugins.items():
        assert sum(plugin["types"].values()) == plugin["records"]
        assert plugin["masters"] == ([] if file == "FalloutNV.esm" else ["FalloutNV.esm"])
    chosen = {"FalloutNV.esm", "DeadMoney.esm", "HonestHearts.esm", "OldWorldBlues.esm"}
    groups = catalog["overlaps"]
    assert sum(g["count"] for g in groups if len(chosen.intersection(g["files"])) > 1) == 619
    for group in groups:
        assert set(group["files"]) <= plugins.keys() and group["owner"] in plugins
        assert set(group["deleted"]) <= set(group["files"])
        assert all(re.fullmatch("[0-9A-F]{6}", row["local"]) for row in group["examples"])
    assert any(chosen.issubset(group["files"]) and {"local": "0000C8", "type": "DIAL"} in group["examples"]
               for group in groups)
    for part in ("?order=compare#overview/nv/master/folder", "?order=1#overview/nv/dump", "#batch/nv"):
        assert "./demo/index.html" + part in comparison
    for key in ("1280", "853", "390", "invalid", "applied", "batch"):
        name = "order-" + key + ".png"
        width = int(key) if key.isdigit() else 1280
        data = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and int.from_bytes(data[16:20], "big") == width


def check_shortcuts(demo, comparison):
    references = json.loads((demo / "models/keyboard-shortcuts.json").read_bytes())
    expected = {"bethesda": (58, "assets/bethesda/gallery"), "awe": (10, "maps/jimmy/nightmare"),
                "oregon": (12, "overview/ot")}
    assert set(references) == set(expected)
    for app, (count, route) in expected.items():
        rows = references[app]["rows"]
        assert len(rows) == len({(row["group"], row["keys"]) for row in rows}) == count
        assert sum(row["keys"] == "F1" for row in rows) == 1
        assert all(row["group"] and row["keys"] and row["action"] for row in rows)
        assert f"./demo/index.html?shortcuts=1#{route}" in comparison
    for sample in ("bmt-1280", "ot-1280", "awe-853", "ot-390"):
        name = f"key-{sample}.png"
        data = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and int.from_bytes(data[16:20], "big") == int(sample.split("-")[1])


def check_image_samples(demo, comparison, ddx_folders, ddx_data):
    images = demo / "models/awe-media"
    rows = json.loads((images / "planes/catalog.json").read_bytes())
    assert len(rows) == 13 and sum(len(r["planes"]) for r in rows) == 66
    assert len({r["name"] for r in rows}) == len(rows)
    assert sum(r["source"] == "Nighty Nightmare" and len(r["planes"]) == 1 for r in rows) == 5
    assert [len(r["planes"]) for r in rows if r["axis"] == "frame"] == [8]
    assert [r["name"] for r in rows if r["warning"]] == ["incomplete.dds"]
    sources = {Path(r["path"]).stem: r for source in ddx_folders for r in source["files"]}
    for row in rows:
        planes = row["planes"]
        assert planes[0]["file"] == row["file"]
        if row["source"] in ("Converted DDS", "Incomplete chain"):
            source = sources["terminalscreen01" if row["warning"] else Path(row["name"]).stem]
            start, length = source["offset"], source["length"]
            raw = ddx_data[start:start + length]
            assert raw.startswith(b"DDS ")
            if row["warning"]:
                raw = raw[:-8]
                assert len(planes) == 1
            else:
                assert len(planes) == source["mips"]
            assert hashlib.sha256(raw).hexdigest() == row["inputSha"]
            offset = 128
            for plane in planes:
                assert plane["offset"] == offset
                offset += plane["length"]
            assert offset < len(raw) if row["warning"] else offset == len(raw)
        for index, plane in enumerate(planes):
            assert plane["file"] == f"planes/{row['name']}-{index}.png"
            data = (images / plane["file"]).read_bytes()
            assert data[:8] == b"\x89PNG\r\n\x1a\n"
            assert hashlib.sha256(data).hexdigest() == plane["sha"]
            for dimension, pos in (("width", 16), ("height", 20)):
                size = max(1, row[dimension] >> (index if row["axis"] == "mip" else 0))
                assert plane[dimension] == size == int.from_bytes(data[pos:pos+4], "big")
    for route in ("images/2", "frames/4", "nighty", "images%2Fincomplete.dds"):
        assert f"#assets/awe/textures/{route}" in comparison
    for mode in ("mips", "frames"):
        for width in (853, 1280, 2560):
            name = f"ai-{mode}-{width}.png"
            data = (demo.parent / "boards/concept-comparison" / name).read_bytes()
            assert name in comparison and int.from_bytes(data[16:20], "big") == width


def check_dialogue_tables(sheet, root, layout):
    """Check gallery drawing data against the bundled sidecars, independent of the browser reader."""
    def rgba(raw):
        return "#" + raw[3:] + raw[1:3] if raw else "#00000000"

    brushes = {b.get("Index"): rgba(b.findtext("Color")) for b in root.findall("Resources/Brushes/Brush")
               if b.get("Type") == "Solid"}
    tables, cells = 0, 0
    assert root.get("Version") == "12"
    assert len(layout["nodes"]) == len(sheet["nodes"])
    for edge, paint in zip(root.findall("Links/Link"), layout["links"], strict=True):
        assert int(edge.findtext("ZIndex")) == paint["z"]
        assert rgba(edge.findtext("Pen/Color")) == paint["stroke"]

    for node in root.findall("Nodes/Node"):
        style = layout["nodes"][node.get("Id")]
        assert style["z"] == int(node.findtext("ZIndex"))
        table = style["table"]
        if node.get("Class") == "std:ShapeNode":
            assert table is None and style["bg"] == brushes[node.find("Brush").get("Id")]
            continue
        tables += 1
        assert node.get("Class") == "std:TableNode"
        _, _, width, height = map(float, node.findtext("Bounds").split(","))
        caption = float(node.findtext("CaptionHeight"))
        heights = [float(r.findtext("Height")) for r in node.findall("Rows/Row")]
        widths = [float(c.findtext("Width")) for c in node.findall("Columns/Column")]
        assert len(heights) == table["rows"] and len(widths) == table["columns"] == 2
        assert table["font"]["family"] == root.findtext("Properties/Font/Name") == "Arial"
        assert table["font"]["size"] == float(root.findtext("Properties/Font/Size"))
        parts = table["parts"]
        raw_cells = node.findall("Cells/Cell")
        assert len(raw_cells) == len(parts) - 1 == len(heights) * len(widths)
        cells += len(raw_cells)
        y = caption
        boxes = [(0, 0, width, caption)]
        for h in heights:
            boxes.extend(((0, y, widths[0], h), (widths[0], y, width-widths[0], h)))
            y += h
        assert y <= height
        for index, (part, box, source) in enumerate(zip(parts, boxes, [node, *raw_cells], strict=True)):
            assert tuple(part[k] for k in ("x", "y", "w", "h")) == box
            brush = source.find("Brush" if index else "CaptionBackBrush")
            assert part["background"] == brushes[(brush if brush is not None else node.find("Brush")).get("Id")]
            assert part["foreground"] == rgba(source.findtext("TextColor" if index else "CaptionColor") or node.findtext("TextColor"))
            fmt = source.find("TextFormat" if index else "CaptionFormat")
            assert [part["align"], part["vertical"]] == [int(fmt.findtext(k)) for k in ("Alignment", "LineAlignment")]
            raw = source.findtext("Text" if index else "Caption") or ""
            expected = re.sub(r"</?[biu]>", "", raw).replace("&lt;", "<").replace("&gt;", ">").replace("&amp;", "&")
            assert "".join(item["text"] for item in part["runs"]) == expected
            if "<b>" in raw and "</b>" in raw:
                assert any(item.get("bold") for item in part["runs"])
    return tables, cells


def check_dialogue_views(demo, comparison):
    folder = demo / "models/dialogue-views"
    catalog = json.loads((folder / "catalog.json").read_bytes())
    records = catalog["records"]
    views = catalog["views"]
    assert len(set(views)) == len(views) == 1136
    assert all(records[key]["type"] == "DLVW" for key in views)
    branch_ids = {target for key in views for target in records[key]["links"]
                  if records.get(target, {}).get("type") == "DLBR"}
    unlisted = {branch for group in catalog["outside"].values() for branch in group}
    assert len(unlisted) == 388 and not unlisted.intersection(branch_ids)
    for branch in branch_ids | unlisted:
        item = records[branch]
        assert item["count"] == sum(records[topic]["count"] for topic in item.get("topics", []))
    assert sum(records[branch]["count"] == 0 for branch in branch_ids) == 14
    assert [records[key]["count"] for key in records["0003964E"]["links"]] == [17, 0, 0, 0, 0, 0]
    assert records["020026B8"]["responses"] == ["020026E5"]
    assert records["020026E5"]["speaker"] == "02002804"
    assert records["02002804"]["name"] == "Stone-Tush Quicksilver"
    assert sum("shared" in r for r in records.values()) == 58
    for row in records.values():
        if "shared" in row:
            assert row["lines"] and row["lines"] == records[row["shared"]]["lines"]
    layouts = json.loads((folder / "authored.json").read_bytes())
    assert len(catalog["diagrams"]) == len(layouts) == 9
    tables = cells = 0
    with ZipFile(folder / "diagrams.zip") as archive:
        assert archive.testzip() is None
        for sheet in catalog["diagrams"]:
            root = ET.fromstring(archive.read("DialogueViews/" + sheet["file"]))
            t, c = check_dialogue_tables(sheet, root, layouts[sheet["file"]])
            tables += t
            cells += c
            nodes, links = root.findall("Nodes/Node"), root.findall("Links/Link")
            assert len(nodes) == len(sheet["nodes"]) and len(links) == len(sheet["links"])
            for node, projection in zip(nodes, sheet["nodes"]):
                assert node.attrib["Id"] == projection["id"]
                assert [float(n) for n in node.findtext("Bounds").split(",")] == projection["bounds"]
                assert all(key in node.findtext("ToolTip") for key in projection["forms"])
            for link, projection in zip(links, sheet["links"]):
                assert float(link.findtext("Pen/Width", "1")) == projection["width"]
                assert [[float(n) for n in p.text.split(",")] for p in link.findall("Points/Point")] == projection["points"]
    assert (tables, cells) == (131, 264)
    assert sum(len(sheet["links"]) for sheet in layouts.values()) == 136
    for route in ("tables/02002819.xml/6/details", "themed/02002819.xml/6/details", "cards/02002819.xml/6/details",
                  "tables/02002819.xml/16", "tables/020061F1.xml"):
        assert "./demo/index.html#views/skyrim/" + route + '"' in comparison
    for key, width, height in (("theme", 1280, 960), ("original", 1280, 960), ("double", 1280, 960),
                               ("compact", 1280, 960), ("fit", 1280, 960), ("snap", 1280, 1440),
                               ("mid", 853, 950), ("phone", 390, 900), ("phone-details", 390, 900)):
        name = f"skyrim-table-{key}.png"
        data = (demo.parent / "boards/concept-comparison" / name).read_bytes()
        assert name in comparison and data[16:24] == width.to_bytes(4, "big") + height.to_bytes(4, "big")
    assert all((demo.parent / "boards/dialogue-views-winui" / name).is_file()
               for name in ("reader.js", "views.js", "tables.js", "index.html"))
    assert (demo / "skyrim-records.js").is_file()
    assert "#views/skyrim/plugin/0003964E" in comparison and "#views/skyrim/xml/02002819.xml" in comparison


def copy_recordings(site, workspace, root):
    relative = Path("demo/models/oregon-assets")
    target = root / relative / "loose"
    tracks = json.loads((root / relative / "tracks.json").read_bytes())
    target.mkdir(exist_ok=True)
    originals = workspace / "OTWINRe/Sample/Oregon Trail CD/OTWIN32"
    for track in tracks:
        name = track["name"]
        if not re.fullmatch(r"[A-Za-z0-9]+\.[MS]", name):
            raise ValueError(f"Invalid recording name {name}")
        filename = name + ".wav"
        for source in (site / "public" / relative / "loose" / filename, originals / name):
            if not source.is_file() or source.stat().st_size != track["size"]:
                continue
            data = source.read_bytes()
            if hashlib.sha256(data).hexdigest() == track["sha256"]:
                (target / filename).write_bytes(data)
                break
        else:
            raise ValueError(f"Missing or changed recording {name}. Run python scripts/export-oregon-audio.py "
                             "<OTWINRe checkout> in the private Site checkout to rebuild local audio.")
    return tracks


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--site-checkout", type=Path, help="Local checkout of the private Multitool Concept Review Site")
    parser.add_argument("--port", type=int, default=0, help="Local port (default: choose an available port)")
    parser.add_argument("--check", action="store_true", help="Assemble the preview and check its entry points")
    args = parser.parse_args()
    common_dir = subprocess.check_output(
        ["git", "rev-parse", "--path-format=absolute", "--git-common-dir"], cwd=here, text=True
    ).strip()
    site = args.site_checkout or Path(common_dir).parent.parent / "sites" / "multitool-design-review"
    if not site.is_dir():
        parser.error("Provide the private Site source directory with --site-checkout.")
    revision = (here / "site-revision.txt").read_text().strip()
    with tempfile.TemporaryDirectory(prefix="multitool-design-") as scratch:
        archive = Path(scratch) / "media.zip"
        subprocess.run(["git", "-C", str(site), "archive", "--format=zip", "-o", str(archive), revision, "public"], check=True)
        with ZipFile(archive) as package:
            package.extractall(scratch)
        root = Path(scratch) / "public"
        shutil.copyfile(root / "review.html", root / "original-review.html")
        shutil.copytree(here / "public", root, dirs_exist_ok=True)
        recordings = copy_recordings(site, Path(common_dir).parent.parent, root)
        if args.check:
            import base64
            import gzip
            import wave
            from html.parser import HTMLParser
            from urllib.parse import urlsplit

            def tool_assets(folder):
                base = root / "demo/models" / folder
                model = json.loads((base / "index.json").read_bytes())
                data = gzip.decompress((base / "assets.gz").read_bytes())
                assert len(data) == model["length"] and hashlib.sha256(data).hexdigest() == model["sha256"]
                return model["sources"], data

            sources, data = tool_assets("bethesda-archives")
            assert {s["key"]: len(s["files"]) for s in sources} == {
                "misc": 142, "scripts": 4, "textures": 1, "oldmars": 27, "effects": 8
            }
            for source in sources:
                for row in source["files"]:
                    start, length = row["start"], row["length"]
                    assert 0 <= start <= start + length <= len(data)
                    if length == 0:
                        assert (source["key"], row["folder"], row["name"]) == ("misc", "menus", "do_not_delete.txt")
                    assert hashlib.sha256(data[start:start + length]).hexdigest() == row["sha256"]
                    if source["key"] == "scripts":
                        assert row["source"].startswith("Scriptname ") and row["listing"]
                    if source["key"] == "effects":
                        header = data[start:start + 148]
                        assert header[:4] == b"DDS "
                        texture = row["texture"]
                        assert int.from_bytes(header[28:32], "little") == texture["mips"]
                        assert len(row["chunks"]) == texture["chunkCount"]
                        assert sum(c["stored"] for c in row["chunks"]) == row["stored"]
                        size = sum(c["length"] for c in row["chunks"])
                        assert size + (148 if header[84:88] == b"DX10" else 128) == length
                    if source["key"] == "textures":
                        start, length = row["ddsStart"], row["ddsLength"]
                        assert 0 <= start < start + length <= len(data)
                        assert data[start:start + 4] == b"DDS "
                        assert hashlib.sha256(data[start:start + length]).hexdigest() == row["ddsSha256"]

            sources, data = tool_assets("awe-recovery")
            assert len(sources) == 100 and sum(s["unreferenced"] for s in sources) == 6969701
            rows = [row for source in sources for row in source["rows"]]
            visible = [r for r in rows if not r["duplicate"] and not r.get("silent")]
            assert len(visible) == 53 and sum(r["size"] for r in visible) == 424108
            assert len(rows) == 651
            for kind, signature, count in (("Shape", b"3DSP", 450), ("Canvas", b"\x89PNG", 63), ("Wave", b"RIFF", 138)):
                subset = [r for r in rows if r["kind"] == kind]
                assert len(subset) == count
                for row in subset:
                    start, length = row["start"], row["length"]
                    assert 0 <= start < start + length <= len(data)
                    assert data[start:start + 4] == signature
                    if kind == "Wave":
                        assert data[start + 8:start + 12] == b"WAVE"

            nmt = root / "demo/models/neversoft-files"
            catalog = json.loads((nmt / "catalog.json").read_bytes())
            data = gzip.decompress((nmt / "payload.gz").read_bytes())
            assert len(data) == catalog["length"] and hashlib.sha256(data).hexdigest() == catalog["sha256"]
            entries = {item["path"]: item for item in catalog["files"]}
            assert len(entries) == len(catalog["files"]) == 267
            assert len([key for key in entries if key.endswith(".pre")]) == 14
            assert len([key for key in entries if key.startswith("sm/")]) == 7
            assert len({f["loose"] for f in entries.values() if "loose" in f}) == 240
            assert sum(len(row.get("textures", [])) for row in entries.values()) == 34
            assert len(entries["t2/ware.vab"]["sounds"]) == 18
            for path, row in entries.items():
                start, size = row["offset"], row["size"]
                assert start >= 0 and start + size <= len(data)
                assert hashlib.sha256(data[start:start + size]).hexdigest() == row["sha256"]
                if "loose" in row:
                    parent = entries[path.rsplit("/", 1)[0]]
                    assert parent["offset"] <= start < start + size <= parent["offset"] + parent["size"]
                for image in row.get("textures", []):
                    assert image["start"] + image["height"] * image["pitch"] <= size
                    assert image["palette"] + image["colors"] * 2 <= size
                for sound in row.get("sounds", []):
                    assert 0 <= sound["start"] < sound["end"] <= size and sound["rate"] > 0

            # Match the review fixture to the original PS1 texture and mesh tables.
            import struct
            import zlib

            candidates = json.loads((nmt / "review_candidates.json").read_bytes())
            assert candidates["practice"] is True
            hashes = candidates["hashes"]
            expected = {}
            for path, row in entries.items():
                if not row.get("textures"):
                    continue
                block = data[row["offset"]:row["offset"] + row["size"]]

                def word(pos):
                    return struct.unpack_from("<I", block, pos)[0]

                pos = word(4)
                meshes = word(12 + 36 * word(8))
                while word(pos) != 0xffffffff:
                    pos += 8 + word(pos + 4)
                for i in range(meshes):
                    expected.setdefault(("mesh", f"0x{word(pos + 4 + 4 * i):08X}"), set()).add(path)
                for texture in row["textures"]:
                    expected.setdefault(("texture", "0x" + texture["hash"]), set()).add(path)
            assert {(item["type"], key): set(item["files"]) for key, item in hashes.items()} == expected
            assert len(hashes) == 43 and sum(row["type"] == "texture" for row in hashes.values()) == 29
            assert len(hashes["0x8EBB0ED8"]["candidates"]) == 12
            for key, item in hashes.items():
                for suggestion in item["candidates"]:
                    name = suggestion["name"].lower().encode("ascii")
                    assert len(name) == suggestion["length"]
                    assert (zlib.crc32(name) ^ 0xffffffff) == int(key, 16)

            negatron = root / "demo/models/awe-media"
            assets = json.loads((negatron / "catalog.json").read_bytes())
            images = [r for r in assets if r["kind"] == "textures"]
            sounds = [r for r in assets if r["kind"] == "sounds"]
            assert len({r["file"] for r in assets}) == 70 and len(images) == 65 and len(sounds) == 5
            assert sum(r["source"] == "level1.omt" for r in images) == 47
            assert sum(r["source"] == "Loose files" for r in images) == 4
            for row in assets:
                data = (negatron / row["file"]).read_bytes()
                if row["kind"] == "textures":
                    assert data[:8] == b"\x89PNG\r\n\x1a\n"
                    assert data[16:24] == row["width"].to_bytes(4, "big") + row["height"].to_bytes(4, "big")
                    if row["source"] != "Loose files":
                        continue
                else:
                    assert data[:4] == b"RIFF" and data[8:12] == b"WAVE"
                    assert all(0 <= first <= last < row["frames"] for first, last in row["loops"])
                assert hashlib.sha256(data).hexdigest() == row["sha"], row["file"]
            assert next(r for r in sounds if r["source"] == "musicppinside.omt")["loops"] == [[0, 42572]]

            cabinet_dir = root / "demo/models/awe-cabinet"
            cabinet = json.loads(gzip.decompress((cabinet_dir / "index.json.gz").read_bytes()))
            members = cabinet["members"]
            assert len(members) == 1440 and sum("children" in m for m in members) == 315
            assert sum(1 + len(m.get("children", [])) for m in members if m["path"].startswith("sceneart/")) == 2804
            member = members[cabinet["sample"]]
            assert member["path"] == "sceneart/c4l4s5.omt" and len(member["children"]) == 3
            whole = gzip.decompress((cabinet_dir / "sceneart-1026.omt.gz").read_bytes())
            assert hashlib.sha256(whole).hexdigest() == "961bc3fe31b19b58164b4518131460ded99817b968ba28a231658448fa04b9ae"
            _, _, name, start, size = member["children"][1]
            assert name == "background" and hashlib.sha256(whole[start:start+size]).hexdigest() == "88e9223b3e9b0b2f61fe9cb5a810eac3712dd7bc7a1ef5cd6ef7ef1f6284109a"
            assert (cabinet_dir / "background.png").read_bytes()[16:24] == bytes.fromhex("00000280000001e0")

            class ReviewLinks(HTMLParser):
                def handle_starttag(self, tag, attrs):
                    if tag == "a":
                        url = urlsplit(dict(attrs)["href"])
                        if not url.netloc and not (root / url.path).is_file():
                            raise FileNotFoundError(url.path)

            ReviewLinks().feed((root / "review.html").read_text(encoding="utf-8"))
            demo = root / "demo"
            tools = json.loads((demo / "models/bethesda-tools.json").read_bytes())
            check_model_tools(root, tools)
            for name in ("bethesda-nif.js", "bethesda-models.js", "bethesda-diagnostics.js", "bethesda-tools.js", "bethesda-tools.css"):
                assert (demo / name).is_file(), name
            assert {key: len(items) for key, items in tools["options"].items()} == {
                "batch": 6, "dmp": 10, "models": 3, "repack": 1
            }
            assert len(tools["types"]) == 12 and "DDS" in tools["types"]
            retail, prototype, pc = tools["installs"]
            assert retail["xex"] and prototype["xex"] and not pc["xex"]
            assert [len(f["archives"]) for f in (retail, prototype)] == [5, 8]
            assert (len(retail["music"]), len(prototype["music"])) == (154, 153)
            original, alternate = [(demo / "models/bethesda-files" / f"NewVegas-{name}.dmp").read_bytes()
                                   for name in ("Review", "Hair")]
            start = tools["textureOffset"]
            end = start + tools["textureBytes"]
            assert hashlib.sha256(original).hexdigest() == tools["dumpHash"]
            assert original[:start] == alternate[:start] and original[end:] == alternate[end:]
            assert original[start:end] != alternate[start:end]
            for raw, key in [(original, "textureHash"), (alternate, "secondHash")]:
                assert raw[start:start+4] == b"DDS " and hashlib.sha256(raw[start:end]).hexdigest() == tools[key]
            for side in ("native", "demo"):
                assert (root / "boards/concept-comparison" / f"model-tools-{side}.webp").read_bytes()[8:12] == b"WEBP"
            win95 = json.loads(gzip.decompress((demo / "models/oregon-dialogs.json.gz").read_bytes()))
            identity = {(r["module"], r["id"], r["language"]): r for r in win95}
            assert len(identity) == len(win95) == 46
            assert sum(r["module"] == "OREGON32.DLL" for r in win95) == 8
            assert sum(len(r["controls"]) for r in win95) == 482
            for ident, title, controls in (("0x00FA", "Guide Book", [23000, 306, 307, 300, 310, 315, 316]),
                                           ("0x00FB", "Guide Book Index", [23001, 300, 301])):
                dialog = identity["OREGON32.DLL", ident, "0x0409"]
                assert dialog["title"] == title and [int(c["id"], 16) for c in dialog["controls"]] == controls
            assert len(identity["Oregon32.exe", "0x00C8", "0x0409"]["controls"]) == 5
            assert len(identity["OREGON32.DLL", "0x00C8", "0x0409"]["controls"]) == 4
            hangar = demo / "models/neversoft-levels"
            park = json.loads((hangar / "index.json").read_bytes())
            base = gzip.decompress((demo / "models/neversoft-mesh/thps2-hangar-skhan-psx/skhan.glb.gz").read_bytes())
            assert hashlib.sha256(base).hexdigest() == park["baseSha256"]
            assert sum(park["collision"].values()) == 3038 and len(park["collision"]) == 6
            assert (park["terrainTriangles"], park["combinedTriangles"]) == (4015, 6833)
            assert set(park["frames"]) == {"all", "park", "all-collision", "park-collision"}
            for frames in park["frames"].values():
                assert len(frames) == 12 and all(min(f["width"], f["height"], f["far"]) > 0 for f in frames)
            for variant, ref in park["variants"].items():
                commands = gzip.decompress((hangar / ref["patch"]).read_bytes())
                scene = bytearray()
                cursor = 0
                while cursor < len(commands):
                    size = int.from_bytes(commands[cursor:cursor + 4], "little", signed=True)
                    assert size
                    cursor += 4
                    if size > 0:
                        start = int.from_bytes(commands[cursor:cursor + 4], "little")
                        scene.extend(base[start:start + size])
                        cursor += 4
                    else:
                        scene.extend(commands[cursor:cursor - size])
                        cursor -= size
                assert len(scene) == ref["length"] and hashlib.sha256(scene).hexdigest() == ref["sha256"]
                doc = json.loads(scene[20:20 + int.from_bytes(scene[12:16], "little")])
                collision = variant.endswith("-collision")
                assert len(doc["nodes"]) == (685 if variant.startswith("park") else 888) + int(collision)
                if collision:
                    faces = doc["meshes"][-1]["primitives"]
                    assert sum(doc["accessors"][f["indices"]]["count"] for f in faces) == 3038 * 3
            for image in ("hangar-live", "hangar-live-853", "hangar-collision", "hangar-nmt-246a8d20"):
                assert (root / "boards/concept-comparison" / (image + ".webp")).is_file()
            ddx = demo / "models/bethesda-ddx"
            folders = json.loads((ddx / "index.json").read_bytes())
            payload = gzip.decompress((ddx / "outputs.gz").read_bytes())
            assert [len(folder["files"]) for folder in folders] == [6, 6, 8, 3, 0]
            for folder in folders[:3]:
                for row in folder["files"]:
                    start, size = row["offset"], row["length"]
                    dds = payload[start:start + size]
                    assert dds.startswith(b"DDS ") and hashlib.sha256(dds).hexdigest() == row["outputSha256"], row["path"]
                    start, size = row["thumbnail"]
                    thumbnail = payload[start:start + size]
                    assert len(thumbnail) == size and thumbnail[:4] == b"RIFF" and thumbnail[8:12] == b"WEBP"
            assert [row["format"] for row in folders[3]["files"]] == ["Invalid", "3XDO", "3XDO"]
            comparison = (root / "concept-comparison.html").read_text(encoding="utf8")
            check_awe_grids(demo, comparison)
            check_cartridge_maps(demo, comparison)
            check_advance_maps(demo, comparison)
            check_archive_assets(demo, comparison, folders)
            check_folder_shortcuts(demo, comparison)
            check_daggerfall_books(demo, comparison)
            check_terminals(demo, comparison)
            check_map_performance(demo, comparison)
            check_repack_review(demo, comparison)
            check_hash_sessions(demo, comparison)
            check_awe_rooms(demo, comparison)
            check_map_export(demo, comparison)
            check_mobile_maps(demo, comparison)
            check_load_order(demo, comparison)
            check_shortcuts(demo, comparison)
            check_dialogue_views(demo, comparison)
            check_image_samples(demo, comparison, folders, payload)
            for key, route in (("bmt-archive", "archive/nv"), ("awe-recovery", "recovery/jimmy")):
                assert f'id="{key}"' in comparison and f'./demo/index.html#{route}' in comparison
                for side in ("before", "after"):
                    capture = root / "boards/concept-comparison" / f"{key}-{side}.webp"
                    assert capture.read_bytes()[8:12] == b"WEBP"
            for key in ("archive", "hash"):
                assert f'id="nmt-{key}"' in comparison and f'./demo/index.html#{key}/t2' in comparison
                for side in ("before", "after"):
                    capture = root / "boards/concept-comparison" / f"nmt-{key}-{side}.webp"
                    assert capture.read_bytes()[8:12] == b"WEBP"
            assert 'id="bethesda-ddx"' in comparison and './demo/index.html#ddx/nv' in comparison
            for capture in ("ddx-bmt-20261019.jpg", "ddx-review.webp", "ddx-review-853.webp"):
                assert (root / "boards/concept-comparison" / capture).is_file()
            resources = demo / "models/oregon-assets"
            assert len(recordings) == len({r["name"] for r in recordings}) == 179
            for track in recordings:
                assert track["channels"] == (1 if track["name"].endswith(".M") else 2)
                assert track["rate"] == 22050 and len(track["peaks"]) == 128
                with wave.open(str(resources / "loose" / (track["name"] + ".wav"))) as stream:
                    assert stream.getnchannels() == track["channels"] and stream.getsampwidth() == 1
                    assert stream.getframerate() == track["rate"] and stream.getnframes() == track["frames"]
                    assert len(stream.readframes(track["frames"])) == track["frames"] * track["channels"]
            extras = json.loads(gzip.decompress((resources / "extra-files.json.gz").read_bytes()))
            assert {row["name"] for row in extras} == {"OTCD.ICO", "Otwin.ico", "OREGON.HLP", "OREGON.INI"}
            for row in extras:
                data = base64.b64decode(row["original"], validate=True)
                assert len(data) == row["size"] and hashlib.sha256(data).hexdigest() == row["sha256"]
            executable = json.loads(gzip.decompress((resources / "exe-index.json.gz").read_bytes()))
            payload = memoryview(gzip.decompress((resources / "exe-resources.gz").read_bytes()))
            assert len(executable) == len({r["id"] for r in executable}) == 422
            assert sum(r["convertible"] for r in executable) == 238
            assert sum("image" in r for r in executable) == 162
            assert (resources / "exe-manifest.csv").stat().st_size > 0
            for row in executable:
                start, size = row["start"], row["size"]
                assert row["file"] == "Oregon32.exe" and 0 <= start <= len(payload) - size
                assert hashlib.sha256(payload[start:start + size]).hexdigest() == row["sha256"]
                if image := row.get("image"):
                    assert 0 <= image["pixels"] <= len(payload) - image["length"]
                    stride = image["width"] * 4 if image.get("direct") else (image["width"] + 3) // 4 * 4
                    assert image["length"] >= stride * image["height"]
            assert 'id="settings"' in comparison
            for page in ("bethesda", "neversoft", "awe", "oregon", "awe/unavailable"):
                assert f'#settings/{page}"' in comparison
            for side in ("before", "after"):
                assert (root / f"boards/concept-comparison/settings-{side}.webp").read_bytes()[8:12] == b"WEBP"
            assert 'id="oregon-folder"' in comparison and "#assets/oregon/converter/folder/audio" in comparison
            for side in ("before", "after"):
                assert (root / f"boards/concept-comparison/oregon-folder-{side}.webp").read_bytes()[8:12] == b"WEBP"
            songs = json.loads((resources / "midi.json").read_bytes())
            assert [(s["name"], s["tracks"], len(s["notes"])) for s in songs] == [
                ("GRUELING.MID", 7, 638), ("STEADY.MID", 7, 396), ("STREN.MID", 5, 766)]
            for song in songs:
                raw = base64.b64decode(song["original"], validate=True)
                assert hashlib.sha256(raw).hexdigest() == song["sha256"]
                assert raw.startswith(b"MThd") and raw.count(b"MTrk") == song["tracks"]
                assert int.from_bytes(raw[12:14], "big") == song["resolution"] == 480
                name = song["name"]
                assert song["directory"] == name + "-" + hashlib.sha256(name.encode()).hexdigest()[:16]
                assert all(0 <= n[0] <= n[1] <= song["frames"] and n[2] in (20, 24, 32, 110)
                           and len(n) == 8 for n in song["notes"])
            for stem in ("Dusk", "Frontier"):
                font = (resources / (stem + ".sf2")).read_bytes()
                assert font[:4] == b"RIFF" and font[8:12] == b"sfbk"
                assert int.from_bytes(font[4:8], "little") == len(font) - 8
                assert all(tag in font for tag in (b"phdr", b"smpl", b"shdr", b"EOS"))
            dls = (resources / "Riverside.dls").read_bytes()
            assert dls[:4] == b"RIFF" and dls[8:12] == b"DLS "
            assert int.from_bytes(dls[4:8], "little") == len(dls) - 8
            assert dls.count(b"insh") == dls.count(b"wlnk") == dls.count(b"wave") == 4
            assert 'id="oregon-banks"' in comparison and "#assets/oregon/converter/folder/banks" in comparison
            assert "#assets/oregon/converter/GRUELING.MID/banks" in comparison
            for side in ("before", "after", "phone"):
                assert (root / f"boards/concept-comparison/ot-bank-{side}.png").read_bytes().startswith(b"\x89PNG")
            assert 'id="oregon-batch"' in comparison and "#assets/oregon/converter/folder/batch" in comparison
            for side in ("before", "after"):
                image = (root / f"boards/concept-comparison/oregon-batch-{side}.png").read_bytes()
                assert image[:8] == b"\x89PNG\r\n\x1a\n" and image[12:16] == b"IHDR"
                assert (int.from_bytes(image[16:20], "big"), int.from_bytes(image[20:24], "big")) == (1280, 1440)
            assert 'id="oregon-midi"' in comparison and "#assets/oregon/converter/folder/midi" in comparison
            for side in ("before", "after"):
                assert (root / f"boards/concept-comparison/oregon-midi-{side}.webp").read_bytes()[8:12] == b"WEBP"

            entries = json.loads(gzip.decompress((resources / "index.json.gz").read_bytes()))
            original = memoryview(gzip.decompress((resources / "resources.gz").read_bytes()))
            assert len(entries) == len({row["id"] for row in entries}) == 521
            assert sum(row["convertible"] for row in entries) == 421
            assert len(entries) + len(executable) + len(recordings) + len(extras) + len(songs) == 1129
            assert sum("image" in row for row in entries) == 300
            assert len((resources / "palette.rgb").read_bytes()) % 3 == 0
            for row in entries:
                start, size = row["start"], row["size"]
                assert hashlib.sha256(original[start:start + size]).hexdigest() == row["sha256"], row["id"]
            assert (root / "boards/concept-comparison/ot-file-results.webp").is_file()
            dialogue = json.loads((demo / "models/bethesda-dialogue-data.json").read_bytes())
            hiding_place = next(t for t in dialogue["mw"] if t["name"] == "Fargoth's hiding place")
            assert sorted(line["story"] for line in hiding_place["rows"]) == list(range(1, 11))
            voice = next(t for t in dialogue["mw"] if t["name"] == "Hello")["rows"][0]
            assert hashlib.sha256((demo / voice["audio"]).read_bytes()).hexdigest() == (
                "f1a84bc84049e185c3afcb6403e3595f11b366a988e0eefff7c09bec4adc912f"
            )
            assert (root / "boards/concept-comparison/dialogue-morrowind-native.webp").is_file()
            book_dir = demo / "models/oregon-guidebook"
            book = json.loads((book_dir / "index.json").read_bytes())
            assert [page["id"] for page in book["pages"]] == list(range(0x5654, 0x5654 + 73))
            assert all((book_dir / f"{page['id']}.png").is_file() for page in book["pages"])
            assert len(book["buttons"]) == 12 and all((book_dir / f"button-{button['id']}.png").is_file() for button in book["buttons"])
            trail = json.loads((demo / "models/oregon-trail/catalog.json").read_bytes())
            art = json.loads((demo / "models/oregon-trail-art/index.json").read_bytes())["editions"]
            if len(trail["sources"]) != 7:
                raise ValueError("Missing Oregon Trail map scopes")
            for scope in trail["sources"]:
                for edition in scope["editions"]:
                    resources = art[edition["id"]]["resources"]
                    for binding in edition["art"]:
                        asset = resources[str(binding["id"])]
                        if asset["slug"] != binding["slug"]:
                            raise ValueError(f"Incorrect Oregon Trail resource for {binding['slug']}")
            for edition in art.values():
                for asset in edition["resources"].values():
                    encoded = (root / asset["url"].lstrip("/")).read_bytes()
                    if hashlib.sha256(encoded).hexdigest() != asset["encodedSha256"]:
                        raise ValueError(f"Incorrect Oregon Trail artwork for {asset['slug']}")
            import struct
            from collections import Counter
            records_dir = demo / "models/record-links"
            records = json.loads(gzip.decompress((records_dir / "index.json.gz").read_bytes()))
            edges = records["links"]["0008F21A"]
            groups = Counter(edge[0] for edge in edges)
            assert groups["Used by"] == 14 and groups["Placement"] == 3
            assert len(records["links"][next(ref for caption, ref, _ in edges if caption == "Ammo")]) == 4
            packed = gzip.decompress((records_dir / "models.pack.gz").read_bytes())
            header_size, = struct.unpack_from("<I", packed)
            models = json.loads(packed[4:4+header_size])
            linked_models = [records["assets"][ref]["model"] for _, ref, _ in edges if ref.endswith(".nif")]
            assert len(linked_models) == 9 and all(m["sha256"] in models for m in linked_models)
            clips = [clip for _, ref, _ in edges for clip in records["records"].get(ref, {}).get("audio", [])]
            assert len(clips) == 15 and all((records_dir / c["url"]).read_bytes().startswith(b"OggS") for c in clips)
            discovery = demo / "models/neversoft-mesh-discovery"
            bank = gzip.decompress((discovery / "skater-tracks.gz").read_bytes())
            offset = int.from_bytes(bank[:4], "little") + 4
            index = json.loads(bank[4:offset])
            assert hashlib.sha256(bank[offset:]).hexdigest() == index["body"]
            assert len(index["entries"]) == 647 and list(index["incompatible"].values()) == [11] * 7
            assert all(len(clip["counts"]) == 57 for clip in index["entries"])
            assert 'id="skater-clips"' in comparison and (demo / "neversoft-skater.js").is_file()
            for side in ("chosen", "crowd"):
                assert (root / f"boards/concept-comparison/skater-{side}.jpg").is_file()
            mesh_dir = demo / "models/neversoft-mesh"
            mesh_art = demo / "models/neversoft-mesh-art"
            meshes = json.loads((mesh_dir / "catalog.json").read_bytes())
            artwork = json.loads((mesh_art / "index.json").read_bytes())["rows"]
            assert index["base"] == artwork[index["row"]]["animation"]["sha256"]
            identifiers = {row["id"] for row in meshes["files"]}
            if len(meshes["sources"]) != 7 or identifiers != set(artwork):
                raise ValueError("Missing Neversoft mesh scopes or thumbnails")
            for source in meshes["sources"]:
                if not set(source["files"]) <= identifiers:
                    raise ValueError(f"Unresolved Neversoft mesh in {source['id']}")
            for row in meshes["files"]:
                for output in row["outputs"].values():
                    raw = gzip.decompress((mesh_dir / output["path"]).read_bytes())
                    if len(raw) != output["size"] or hashlib.sha256(raw).hexdigest() != output["sha256"]:
                        raise ValueError(f"Incorrect native mesh output: {row['id']}")
                media = artwork[row["id"]]
                if hashlib.sha256((mesh_art / media["thumbnail"]).read_bytes()).hexdigest() != media["thumbnailSha256"]:
                    raise ValueError(f"Incorrect Neversoft thumbnail: {row['id']}")
                if animation := media.get("animation"):
                    if hashlib.sha256(gzip.decompress((mesh_art / animation["model"]).read_bytes())).hexdigest() != animation["sha256"]:
                        raise ValueError(f"Incorrect animated preview: {row['id']}")
                    for modes in animation["checkedExports"]["selections"].values():
                        for outputs in modes.values():
                            for output in outputs.values():
                                if not (mesh_art / (output.get("pack") or output["url"])).is_file():
                                    raise FileNotFoundError(output["file"])
            scripts = demo / "models/neversoft-scripts"
            catalog = json.loads((scripts / "catalog.json").read_bytes())
            by_id = {item["id"]: item for item in catalog["files"]}
            menus = json.loads((demo / "models/thug2-layouts.json").read_bytes())
            assert len(menus) == 9 and sum(len(menu["items"]) for menu in menus) == 110
            for menu in menus:
                source = (scripts / by_id[menu["file"]]["output"]).read_text(encoding="utf-8-sig").splitlines()
                for call in menu["headers"] + menu["items"]:
                    assert 1 <= call["line"] <= call["end"] <= len(source)
                    assert source[call["line"] - 1].lstrip().startswith(call["command"] + " ")
            assert (demo.parent / "boards/concept-comparison/thug2-native.webp").is_file()
            for source in catalog["sources"]:
                for file_id in source["files"]:
                    item = by_id[file_id]
                    with gzip.open(scripts / item["model"]) as stream:
                        model = json.load(stream)
                    if len(model["nodes"]) != item["count"]:
                        raise ValueError(f"Script count mismatch in {file_id}")
                    for key, digest in (("output", "outputSha256"), ("bytes", "sha256")):
                        if item[key] and hashlib.sha256((scripts / item[key]).read_bytes()).hexdigest() != item[digest]:
                            raise ValueError(f"Invalid {key} for {file_id}")
            awe_scripts = demo / "models/awe-scripts"
            awe = json.loads((awe_scripts / "catalog.json").read_bytes())
            installs = json.loads((awe_scripts / "catalog.additions.json").read_bytes())
            for key in ("files", "sources"):
                awe[key].extend(installs[key])
            files = {f["id"]: f for f in awe["files"]}
            def check_script_output(path, output):
                payload = gzip.decompress((path / output["path"]).read_bytes())
                if len(payload) != output["size"] or hashlib.sha256(payload).hexdigest() != output["sha256"]:
                    raise ValueError(f"Invalid script export: {output['path']}")
            for scope in awe["sources"]:
                for file_id in scope["files"]:
                    script = files[file_id]
                    raw = gzip.decompress((awe_scripts / script["bytes"]).read_bytes())
                    model = json.loads(gzip.decompress((awe_scripts / script["model"]).read_bytes()))
                    if hashlib.sha256(raw).hexdigest() != script["sha256"] or len(model["rows"]) != script["count"]:
                        raise ValueError(f"Invalid AWE script: {file_id}")
                    for output in script["outputs"].values():
                        check_script_output(awe_scripts, output)
                for key in ("tsvAll", "tsvDialogue"):
                    if scope.get(key):
                        check_script_output(awe_scripts, scope[key])
            folder_data = json.loads((demo / "models/awe-folder-data/catalog.json").read_bytes())["sources"]
            folder_data.update(json.loads((demo / "models/awe-folder-data/catalog.additions.json").read_bytes())["sources"])
            for scope in folder_data.values():
                for report in scope["reports"]:
                    for output in [report] + ([report["json"]] if report.get("json") else []):
                        check_script_output(demo / "models", output)
            dialogue_dir = demo / "models/awe-folder-dialogue"
            actors = demo / "models/awe-actors"
            art = demo / "models/awe-actor-art"
            media = json.loads((art / "index.json").read_bytes())["sources"]
            scopes = {s["id"] for s in awe["sources"] if s.get("hasActors")}
            actor_sources = json.loads((actors / "catalog.json").read_bytes())["sources"]
            negatron_art = next(s for s in actor_sources if s["id"] == "jimmy-negatron")["actors"]
            assert len({r["artPath"].lower() for r in negatron_art if r["artPath"].lower().endswith(".grn")}) == 13
            if {s["id"] for s in actor_sources} != scopes or set(media) != scopes:
                raise ValueError("Actor availability differs between the folder picker and the artwork catalog.")
            for scope in actor_sources:
                for actor in scope["actors"]:
                    original = gzip.decompress((actors / actor["bytes"]).read_bytes())
                    if len(original) != actor["size"] or hashlib.sha256(original).hexdigest() != actor["sha256"]:
                        raise ValueError(f"Incorrect original artwork: {actor['artPath']}")
                    entry = media[scope["id"]][actor["artPath"].lower()]
                    for key in ("model", "thumbnail"):
                        if entry.get(key):
                            raw = (art / entry[key]).read_bytes()
                            if entry[key].endswith(".gz"):
                                raw = gzip.decompress(raw)
                            if hashlib.sha256(raw).hexdigest() != entry[key + "Sha256"]:
                                raise ValueError(f"Incorrect {key} for {actor['id']}")
                        elif not entry.get(key + "Reason"):
                            raise ValueError(f"Missing {key} outcome for {actor['id']}")
            for scope in json.loads((dialogue_dir / "index.json").read_bytes())["sources"]:
                conversation = json.loads(gzip.decompress((dialogue_dir / scope["model"]).read_bytes()))
                if len(conversation["lines"]) != scope["lineCount"] or bool(conversation["topics"]) != scope["hasDialogue"]:
                    raise ValueError(f"Incorrect folder conversation counts for {scope['id']}")
            archive = demo / "models/awe-archive"
            for row in json.loads((archive / "water.json").read_bytes())["entries"]:
                if hashlib.sha256(gzip.decompress((archive / row["bytes"]).read_bytes())).hexdigest() != row["sha256"]:
                    raise ValueError(f"Invalid archive record: {row['id']}")
            voices = awe_scripts / "audio"
            for manifest in voices.glob("*.json"):
                if manifest.name == "index.json":
                    continue
                lines = json.loads(manifest.read_bytes())
                for line in lines["rows"]:
                    clip = line.get("audio")
                    if clip and hashlib.sha256((voices / clip["file"]).read_bytes()).hexdigest() != clip["sha256"]:
                        raise ValueError(f"Incorrect dialogue recording: {line['id']}")
            worlds = demo / "models/awe-worlds"
            for world in json.loads((worlds / "catalog.json").read_text(encoding="utf-8")):
                folder = worlds / world["id"]
                if world["kind"] == "level":
                    for name in ("world", "preserved", "flat"):
                        with (folder / (name + ".glb")).open("rb") as model_file:
                            if model_file.read(4) != b"glTF":
                                raise ValueError(f"Invalid GLB in {folder}")
                elif world["kind"] == "scene":
                    room = json.loads((folder / "scene.json").read_text(encoding="utf-8"))
                    for name in room["grids"] + [layer["image"] for layer in room["layers"] if layer["image"]]:
                        if not (folder / name).is_file():
                            raise FileNotFoundError(folder / name)
            chapters_dir = demo / "models/awe-chapters"
            worlds_by_id = {room["id"]: room for room in json.loads((chapters_dir / "catalog.json").read_text())}
            for chapter in json.loads((chapters_dir / "chapters.json").read_text())["chapters"]:
                if not (chapters_dir / chapter["report"]).is_file():
                    raise FileNotFoundError(chapter["report"])
                for index, row in enumerate(chapter["rows"]):
                    if index != row["index"] or (row["world"] is not None) != (row["state"] == "Resolved"):
                        raise ValueError(f"Inconsistent chapter row {index} in {chapter['path']}")
                    if row["world"] is not None:
                        room_path = worlds_by_id[row["world"]]["path"]
                        if PureWindowsPath(room_path) != PureWindowsPath(row["path"]):
                            raise ValueError(f"Chapter reference {row['path']} opens {room_path}")
            for room_id in worlds_by_id:
                folder = chapters_dir / room_id
                room = json.loads((folder / "scene.json").read_text())
                images = ["room.png", *room["grids"], *(layer["image"] for layer in room["layers"] if layer["image"])]
                if room["background"]:
                    images.append("background.png")
                for name in images:
                    if not (folder / name).is_file():
                        raise FileNotFoundError(folder / name)
            for game in ("t2", "sm"):
                model = json.loads((demo / "models/neversoft-data" / (game + ".json")).read_text(encoding="utf-8"))
                records = [row for group in model["categories"] for row in group["rows"]]
                if not any(row["file"] == model["file"] for row in records) or len({r["key"] for r in records}) != len(records):
                    raise ValueError(f"Inconsistent decoded records for {game}")
            files_dir = demo / "models/bethesda-files"
            file_samples = json.loads((files_dir / "catalog.json").read_bytes())
            mixed = next(file for file in file_samples if file["id"] == "mixed")
            image = (files_dir / mixed["bytes"]).read_bytes()
            assert image[:4] == b"MDMP" and hashlib.sha256(image).hexdigest() == mixed["sha256"]
            regions = mixed["coverage"]["regions"]
            count, cursor = struct.unpack_from("<QQ", image, 120)
            assert count == len(regions) - 1 == 6 and cursor == regions[0]["length"] == 136 + count * 16
            sources = {
                "glassesblackrimmed_s.dds": (files_dir / "NewVegas-Review.dmp").read_bytes()[2264:13328],
                "eyebrow_s.dds": (files_dir / "NewVegas-Hair.dmp").read_bytes()[2264:13328],
                "doc-mitchell.wav": (root / "boards/assets/media/doc-mitchell.wav").read_bytes(),
                "0012019D-3.ogg": (demo / "models/record-links/0012019D-3.ogg").read_bytes(),
            }
            for index, region in enumerate(regions[1:]):
                length = struct.unpack_from("<Q", image, 144 + index * 16)[0]
                assert region["offset"] == cursor and region["length"] == length
                if region["kind"] == "asset":
                    payload = image[cursor:cursor + length]
                    assert sources.pop(region["filename"]) == payload
                    assert hashlib.sha256(payload).hexdigest() == region["sha256"]
                cursor += length
            assert not sources and cursor == len(image)
            assert 'id="bethesda-raw"' in comparison and "#file/nv/mixed/raw/2280" in comparison
            for side in ("before", "after"):
                assert (root / f"boards/concept-comparison/bethesda-raw-{side}.webp").read_bytes()[8:12] == b"WEBP"
            check_unused(demo)
            assert "#unused/nv/compare" in comparison and "#unused/nv/setup" in comparison
            for name in ("raw-hex.js", "raw-results.js", "unused.js", "unused.css"):
                assert (demo / name).is_file()
            for file in file_samples:
                if file["bytes"]:
                    size = (files_dir / file["bytes"]).stat().st_size
                coverage = file["coverage"]
                if coverage is None:
                    continue
                if not file["bytes"] or not coverage["summary"] or not coverage["classifications"]:
                    raise ValueError(f"Incomplete coverage for {file['file']}")
                gaps = {(g["rawFileOffset"], g["rawSize"]) for g in coverage["gaps"]}
                spans = {(r["offset"], r["length"]) for r in coverage["regions"] if r["kind"] == "gap"}
                if gaps != spans or any(r["offset"] < 0 or r["length"] <= 0 or r["offset"] + r["length"] > size
                                        for r in coverage["regions"]):
                    raise ValueError(f"Inconsistent Raw View ranges for {file['file']}")
            report_dir = demo / "models/reports"
            report_sets = json.loads((report_dir / "catalog.json").read_text(encoding="utf-8"))
            if set(report_sets) != {"master", "plugin", "dump", "mixed", "oregon-file", "oregon-folder", "oregon-exe"}:
                raise ValueError("Missing report source")
            for scope, rows in report_sets.items():
                if not rows or len({r["name"] for r in rows}) != len(rows):
                    raise ValueError(f"Inconsistent report names for {scope}")
                for row in rows:
                    path = (report_dir / row["path"]).resolve()
                    if path.parent != (report_dir / scope).resolve():
                        raise ValueError(f"Unexpected report path {path}")
                    digest, length = hashlib.sha256(), 0
                    with gzip.open(path, "rb") as original:
                        while block := original.read(1024 * 1024):
                            digest.update(block)
                            length += len(block)
                    if length != row["size"] or digest.hexdigest() != row["sha256"]:
                        raise ValueError(f"Invalid report bytes for {scope}/{row['name']}")
            catalog = json.loads((demo / "models/oregon-catalog.json").read_text(encoding="utf-8"))
            identities = set()
            for entry in catalog["rows"]:
                original = base64.b64decode(entry["bytes"], validate=True)
                if (entry["id"] in identities or len(original) != entry["size"]
                        or hashlib.sha256(original).hexdigest() != entry["sha256"]):
                    raise ValueError(f"Invalid catalog original: {entry['id']}")
                identities.add(entry["id"])
            for script in ("workspace.js", "settings.js", "maps.js", "panels.js", "panes.js", "panes.css", "bethesda-world.js", "bethesda-world.css", "bethesda-world-inspector.js", "bethesda-terrain.js", "models/world-category-colors.json", "models/bethesda-world/catalog.json"):
                if not (demo / script).is_file():
                    raise FileNotFoundError(script)
            samples = json.loads((demo / "models/panels.json").read_text(encoding="utf-8"))
            operations = json.loads((demo / "models/operation-samples.json").read_text(encoding="utf-8"))
            for script in ("game-unpacker.js", "game-setup.js", "operation-ui.js", "operations.css"):
                if not (demo / script).is_file():
                    raise FileNotFoundError(script)
            for sample in operations["roots"]:
                paths = {row["path"] for row in sample["archives"]}
                if len(paths) != len(sample["archives"]) or any(
                    row.get("parent") and row["parent"] not in paths for row in sample["archives"]
                ):
                    raise ValueError(f"Inconsistent archive paths for {sample['title']}")
            for route, tables in samples.items():
                if not tables:
                    raise ValueError(f"No source list for {route}")
                for table in tables:
                    names = table["columns"]
                    if not table["rows"] or len(names) != len(set(names)):
                        raise ValueError(f"Invalid sample schema for {route}")
                    for row in table["rows"]:
                        if len(row["cells"]) != len(names) or dict(row["fields"]) != dict(zip(names, row["cells"])):
                            raise ValueError(f"Inconsistent row in {route}")
            print(f"All branch review entry points and {len(samples)} table samples checked.")
            return
        handler = partial(SimpleHTTPRequestHandler, directory=str(root))
        with ThreadingHTTPServer(("127.0.0.1", args.port), handler) as server:
            print(f"Review at http://127.0.0.1:{server.server_port}/review.html", flush=True)
            try:
                server.serve_forever()
            except KeyboardInterrupt:
                pass


if __name__ == "__main__":
    main()
