"""Check real AWT/NMT CLI artifacts against independently authored native mesh fixtures."""
from __future__ import annotations

import argparse
import hashlib
import json
import struct
import subprocess
from pathlib import Path


def ddm_fixture() -> bytes:
    """Build one DDM v1 triangle from explicit native record offsets, without using either application writer."""
    data = bytearray(428)
    struct.pack_into("<5I", data, 0, 1, 416, 1, 20, 408)
    struct.pack_into("<I", data, 24, 0x12345678)
    data[48:56] = b"triangle"
    struct.pack_into("<4I", data, 140, 1, 3, 3, 1)
    data[156:159] = b"mat"
    data[220:234] = b"No_Texture_Map"
    data[288:292] = bytes([255] * 4)
    struct.pack_into("<I", data, 284, 17)
    for index, (x, y, u, v) in enumerate([(0, 0, 0, 0), (1, 0, 1, 0), (0, 1, 0, 1)]):
        struct.pack_into("<6f4B2f", data, 308 + index * 36, x, y, 0, 0, 0, 1,
                         255, 255, 255, 255, u, v)
    struct.pack_into("<6H", data, 416, 0, 1, 2, 0, 0, 3)
    return bytes(data)


def ase_fixture() -> str:
    """Author a two-pose Max-space triangle whose expected Y-up morph delta is exactly (0, 1, 0)."""
    frames = []
    for tick, height in [(0, 0), (4800, 1)]:
        frames.append(f"""*MESH {{
 *TIMEVALUE {tick}
 *MESH_NUMVERTEX 3
 *MESH_NUMFACES 1
 *MESH_VERTEX_LIST {{
  *MESH_VERTEX 0 0 0 {height}
  *MESH_VERTEX 1 1 0 {height}
  *MESH_VERTEX 2 0 1 {height}
 }}
 *MESH_FACE_LIST {{
  *MESH_FACE 0: A: 0 B: 1 C: 2 AB: 1 BC: 1 CA: 1 *MESH_SMOOTHING 1 *MESH_MTLID 0
 }}
}}""")
    return ('*3DSMAX_ASCIIEXPORT 200\n*SCENE {\n*SCENE_FIRSTFRAME 0\n*SCENE_LASTFRAME 30\n'
            '*SCENE_FRAMESPEED 30\n*SCENE_TICKSPERFRAME 160\n}\n'
            '*GEOMOBJECT {\n*NODE_NAME "triangle"\n*MESH_ANIMATION {\n' +
            "\n".join(frames) + "\n}\n}\n")


def parse_glb(path: Path) -> tuple[dict, bytes]:
    """Parse the actual GLB container independently of SharpGLTF."""
    data = path.read_bytes()
    magic, version, length = struct.unpack_from("<3I", data)
    assert (magic, version, length) == (0x46546C67, 2, len(data))
    json_size, kind = struct.unpack_from("<2I", data, 12)
    assert kind == 0x4E4F534A
    document = json.loads(data[20:20 + json_size])
    offset = 20 + json_size
    binary_size, binary_kind = struct.unpack_from("<2I", data, offset)
    assert binary_kind == 0x004E4942 and offset + 8 + binary_size == len(data)
    return document, data[offset + 8:]


def accessor(document: dict, binary: bytes, index: int) -> list[tuple]:
    """Read a typed scalar/vector accessor while respecting interleaved stride and both offsets."""
    entry = document["accessors"][index]
    view = document["bufferViews"][entry["bufferView"]]
    assert view["buffer"] == 0
    component = {5121: "B", 5123: "H", 5125: "I", 5126: "f"}[entry["componentType"]]
    width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[entry["type"]]
    layout = "<" + component * width
    start = view.get("byteOffset", 0) + entry.get("byteOffset", 0)
    stride = view.get("byteStride", struct.calcsize(layout))
    return [struct.unpack_from(layout, binary, start + row * stride) for row in range(entry["count"])]


def run(binary: Path, command: list[str], output: Path) -> dict:
    """Invoke only the selected binary and retain complete output plus its exit status."""
    result = subprocess.run([str(binary), *command], capture_output=True, text=True, timeout=180, check=False)
    receipt = {"command": [str(binary), *command], "exitCode": result.returncode,
               "stdout": result.stdout, "stderr": result.stderr}
    output.write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    assert result.returncode == 0, receipt
    return receipt


def main() -> None:
    """Exercise both pilot CLI routes in a new owned output directory and emit a hash-backed receipt."""
    parser = argparse.ArgumentParser()
    parser.add_argument("--awt", type=Path, required=True)
    parser.add_argument("--nmt", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    ddm_directory = output / "ddm-input"
    ddm_directory.mkdir()
    ddm = ddm_directory / "neutral-static.ddm"
    ase = output / "neutral-morph.ASE"
    ddm.write_bytes(ddm_fixture())
    ase.write_text(ase_fixture(), encoding="utf-8", newline="\n")
    run(args.nmt.resolve(), ["ddm", str(ddm_directory), "-o", str(output / "nmt")], output / "nmt-command.json")
    run(args.awt.resolve(), ["ase", str(ase), "--no-textures", "-o", str(output / "awt")], output / "awt-command.json")
    receipts = {}
    for application, format_name in [("nmt", "DDM"), ("awt", "ASE")]:
        paths = list((output / application).glob("*.glb"))
        assert len(paths) == 1, paths
        document, binary = parse_glb(paths[0])
        assert document["extras"]["multitoolSceneSource"]["format"] == format_name
        assert len(document["meshes"]) == 1
        primitive = document["meshes"][0]["primitives"][0]
        assert accessor(document, binary, primitive["indices"]) == [(0,), (1,), (2,)]
        expected_positions = ([(0.0, 0.0, 0.0), (-1.0, 0.0, 0.0), (0.0, -1.0, 0.0)]
                              if application == "nmt" else
                              [(0.0, 0.0, 0.0), (1.0, 0.0, 0.0), (0.0, 0.0, -1.0)])
        assert accessor(document, binary, primitive["attributes"]["POSITION"]) == expected_positions
        expected_normal = (0.0, 0.0, 1.0) if application == "nmt" else (0.0, 1.0, 0.0)
        assert accessor(document, binary, primitive["attributes"]["NORMAL"]) == [expected_normal] * 3
        if application == "nmt":
            assert document["materials"][0]["extras"]["neversoftDdmBlend"]["records"][0]["drawOrder"] == 17
            assert document["accessors"][primitive["attributes"]["COLOR_0"]]["componentType"] == 5123
        else:
            assert document["extras"]["multitoolSceneSource"]["identity"] == ase.as_uri()
            assert len(primitive["targets"]) == 1
            assert accessor(document, binary, primitive["targets"][0]["POSITION"]) == [(0.0, 1.0, 0.0)] * 3
            animation = document["animations"][0]
            assert animation["channels"][0]["target"] == {"node": 0, "path": "weights"}
            assert accessor(document, binary, animation["samplers"][0]["input"]) == [(0.0,), (1.0,)]
            assert accessor(document, binary, animation["samplers"][0]["output"]) == [(0.0,), (1.0,)]
        application_binary = getattr(args, application).resolve()
        managed_payload = application_binary.with_suffix(".dll")
        receipts[application] = {"glbBytes": paths[0].stat().st_size,
                                 "glbSha256": hashlib.sha256(paths[0].read_bytes()).hexdigest(),
                                 "binarySha256": hashlib.sha256(application_binary.read_bytes()).hexdigest(),
                                 "managedPayloadSha256": (hashlib.sha256(managed_payload.read_bytes()).hexdigest()
                                                          if managed_payload.is_file() else None)}
    receipts["fixtures"] = {path.name: hashlib.sha256(path.read_bytes()).hexdigest() for path in [ddm, ase]}
    receipts["cliInvocationsPassed"] = 2
    print(json.dumps(receipts, indent=2))


if __name__ == "__main__":
    main()
