# SPDX-License-Identifier: 0BSD
"""Collect the THPS3 character bank for the private review. Never write under Sample/Builds."""
import argparse
from collections import Counter
import gzip
from hashlib import sha256
import json
import math
from pathlib import Path
import struct

ROW = "thps3-skater-male-skater-m-skn"
IDLE = "skater_m_Idle.ska"


def unpack(data, size):
    # PRE v2, same initial ring and overlapping back-references as LzssDecodeState.
    ring = bytearray(b" " * 4078 + bytes(18))
    cursor, flags, pos = 4078, 0, 0
    result = bytearray()
    while len(result) < size:
        flags >>= 1
        if not (flags & 256):
            flags = data[pos] | 0xff00
            pos += 1
        if flags & 1:
            value = data[pos]
            pos += 1
            result.append(value)
            ring[cursor] = value
            cursor = (cursor + 1) & 4095
        else:
            lo, hi = data[pos:pos+2]
            pos += 2
            offset = lo | (hi & 240) << 4
            for n in range((hi & 15) + 3):
                value = ring[(offset+n) & 4095]
                result.append(value)
                ring[cursor] = value
                cursor = (cursor + 1) & 4095
    assert len(result) == size
    return result


def archive(path):
    data = path.read_bytes()
    total, version, count = struct.unpack_from("<3I", data)
    assert total == len(data) and version == 0xabcd0002
    pos = 12
    for _ in range(count):
        size, packed, length = struct.unpack_from("<3I", data, pos)
        pos += 12
        name = data[pos:pos+length].rstrip(b"\0").decode("ascii").replace("\\", "/")
        pos += length
        payload = data[pos:pos+(packed or size)]
        pos += (len(payload) + 3) & ~3
        if name.lower().endswith(".ska"):
            yield "anims.pre::" + name, unpack(payload, size) if packed else payload
    assert pos == total


def dedup(track):
    # The first record in each 60 Hz bucket wins.
    keys = {}
    for values in track:
        tick = round(struct.unpack("<f", struct.pack("<f", values[-1]*60))[0])
        keys.setdefault(tick, values)
    return [keys[t] for t in sorted(keys)]


def decode(data):
    # Mirrors SkaThps3Parser's runtime rotation assignment and previous-key translation chains.
    version, flags, duration, nq, nt = struct.unpack_from("<IIfII", data)
    assert flags == 0x80000000 and version > 0 and duration > 0
    qend = 40 + (nq-1)*24
    assert qend + 4 + 20*nt == len(data)
    trans, owners = [], []
    for x, y, z, t, prev in struct.iter_unpack("<4fi", data[qend+4:]):
        if 0 <= prev < len(owners)*20 and prev % 20 == 0:
            owner = owners[prev//20]
        else:
            owner = len(trans)
            trans.append([])
        owners.append(owner)
        trans[owner].append((x, y, z, t))
    if len(trans) != 29:
        return duration, len(trans), []
    keys = [row[1:] for row in struct.iter_unpack("<i5f", data[40:qend])]
    rotations = [[q] for q in keys[:28]]
    x, y, z, w, time = keys[28]
    marker = max(abs(x), abs(y), abs(z), abs(abs(w)-1)) <= 0.0001 and abs(time-duration) <= 1/30
    for key in keys[28+int(marker):]:
        best = None
        for track in rotations:
            t = track[-1][-1]
            if t <= key[-1]+0.0001 and (best is None or t < best[-1][-1]-0.0001):
                best = track
        if best is None:
            best = min(rotations, key=lambda track: track[-1][-1])
        best.append(key)
    result = [dedup(trans[0])]
    for rot, translation in zip(rotations, trans[1:], strict=True):
        channel = []
        for x, y, z, w, time in dedup(rot):
            # SkaAnimationWriter.Thps3Runtime uses conjugated unit quaternions with continuous signs.
            q = (-x, -y, -z, w)
            length = math.sqrt(sum(v*v for v in q))
            if channel and sum(v*p for v,p in zip(q, channel[-1])) < 0:
                length = -length
            channel.append((*[v/length for v in q], time))
        result.extend([channel, dedup(translation)])
    return duration, len(trans), result


def glb(raw):
    size, = struct.unpack_from("<I", raw, 12)
    return json.loads(raw[20:20+size]), raw[28+size:]


def channels(doc, body, animation):
    for c in animation["channels"]:
        sampler = animation["samplers"][c["sampler"]]
        assert sampler.get("interpolation", "LINEAR") == "LINEAR"
        def values(prop):
            a = doc["accessors"][sampler[prop]]
            v = doc["bufferViews"][a["bufferView"]]
            assert a["componentType"] == 5126
            offset = v.get("byteOffset", 0) + a.get("byteOffset", 0)
            width = {"SCALAR":1, "VEC3":3, "VEC4":4}[a["type"]]
            return struct.unpack_from(f'<{a["count"]*width}f', body, offset)
        yield c["target"]["node"], c["target"]["path"], values("input"), values("output")


def compare(tracks, native):
    count = 0
    for i, (keys, (node, path, times, values)) in enumerate(zip(tracks, native, strict=True)):
        assert node == (i+1)//2+1 and path == ("rotation" if i%2 else "translation")
        assert times == tuple(k[-1] for k in keys), (i, times[:3], keys[:1])
        expected = [v for key in keys for v in key[:-1]]
        error = max(abs(x-y) for x,y in zip(values, expected, strict=True))
        assert error <= 0.000002, (i, error, values[:4], expected[:4])
        count += len(times)
    return count


def build(pre, public):
    root = public / "demo/models/neversoft-mesh-discovery"
    row = json.loads((root/"catalog.json").read_bytes())["rows"][ROW]
    discovery = json.loads(gzip.decompress((root/row["model"]).read_bytes()))
    source = dict(archive(pre/"anims.pre"))
    source.update({f.name:f.read_bytes() for f in (pre/"anims/anims/Crowd_A").glob("*.ska")})
    source[IDLE] = (pre/"anims/anims/skater_m"/IDLE).read_bytes()
    assert source[IDLE] == source["anims.pre::anims/skater_m/"+IDLE]
    base = gzip.decompress((root.parent/"neversoft-mesh-art/skater_m_Idle.glb.gz").read_bytes())
    doc, body = glb(base)
    assert len(doc["skins"][0]["joints"]) == 29 and len(doc["animations"]) == 1
    blob = bytearray()
    entries, rejected = [], {}
    for index, entry in enumerate(discovery["clips"]):
        name = entry["name"]
        if not entry["matches"]:
            continue
        raw = source[name]
        duration, count, tracks = decode(raw)
        assert math.isclose(duration, entry["seconds"], rel_tol=1e-6)
        if count != 29:
            assert entry["bones"] is None
            rejected[str(index)] = count
            continue
        if name == IDLE:
            assert compare(tracks, channels(doc, body, doc["animations"][0])) == 229
        assert len(tracks) == 57 and math.isclose(max(t[-1][-1] for t in tracks), duration, abs_tol=1e-6)
        offset = len(blob)
        for keys in tracks:
            times = [k[-1] for k in keys]
            assert times == sorted(set(times)) and times[0] >= 0 and times[-1] <= duration+1e-6
            data = times + [v for k in keys for v in k[:-1]]
            assert all(math.isfinite(x) for x in data)
            blob.extend(struct.pack(f"<{len(data)}f", *data))
        entries.append(dict(index=index, source=name, offset=offset, length=len(blob)-offset,
                            counts=[len(k) for k in tracks], original=sha256(raw).hexdigest()))
    assert len(entries) == 647 and Counter(rejected.values()) == {11:7}
    table = dict(row=ROW, base=sha256(base).hexdigest(), body=sha256(blob).hexdigest(),
                 entries=entries, incompatible=rejected)
    header = json.dumps(table, separators=(",", ":")).encode()
    return root/"skater-tracks.gz", struct.pack("<I", len(header)) + header + blob


def verify_exports(public, exports, bank):
    length, = struct.unpack_from("<I", bank)
    index = json.loads(bank[4:length+4])
    keyed = {e["source"]:e for e in index["entries"]}
    base, basebin = glb(gzip.decompress((public/"demo/models/neversoft-mesh-art/skater_m_Idle.glb.gz").read_bytes()))
    for path in exports:
        doc, body = glb(path.read_bytes())
        assert doc["buffers"][0]["byteLength"] == len(body) and body.startswith(basebin)
        for key in ("skins", "meshes", "materials", "images", "nodes", "textures", "scenes"):
            assert doc[key] == base[key]
        checked = set()
        for animation in doc["animations"]:
            name = animation["extras"]["source"]
            assert name not in checked
            checked.add(name)
            e = keyed[name]
            offset = 4 + length + e["offset"]
            tracks = []
            for i, count in enumerate(e["counts"]):
                width = 4 if i%2 else 3
                t = struct.unpack_from(f"<{count}f", bank, offset)
                offset += count*4
                v = struct.unpack_from(f"<{width*count}f", bank, offset)
                offset += width*count*4
                tracks.append([(*v[j*width:(j+1)*width], t[j]) for j in range(count)])
            assert offset == 4 + length + e["offset"] + e["length"]
            compare(tracks, channels(doc, body, animation))
        assert checked
        print(path.name, len(checked), "clips verified against the sample SKAs")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pre", type=Path, help="Retail THPS3 PS2 SKATE3/pre directory")
    parser.add_argument("public", type=Path, help="Private review Site public directory")
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--exports", nargs="+", type=Path)
    args = parser.parse_args()
    dest, raw = build(args.pre, args.public)
    if args.check:
        assert gzip.decompress(dest.read_bytes()) == raw
    else:
        dest.write_bytes(gzip.compress(raw, compresslevel=6, mtime=0))
    if args.exports:
        verify_exports(args.public, args.exports, raw)
    print("646 archive clips and loose idle verified,", dest.stat().st_size, "bytes")
