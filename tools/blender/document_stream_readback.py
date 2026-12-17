# SPDX-License-Identifier: 0BSD
"""Read original geometry from the serialized ModelDocument retained in a saved Blender file."""

import hashlib
import io
import runpy
import struct
import sys
from pathlib import Path


class _ChunkReader(io.RawIOBase):
    """Expose saved Blender Text chunks as a forward-only file without joining them."""

    def __init__(self, chunks):
        super().__init__()
        self.chunks = iter(chunks)
        self.pending = memoryview(b"")

    def readable(self):
        return True

    def readinto(self, target):
        while not self.pending:
            chunk = next(self.chunks, None)
            if chunk is None:
                return 0
            self.pending = memoryview(chunk)
        length = min(len(target), len(self.pending))
        target[:length] = self.pending[:length]
        self.pending = self.pending[length:]
        return length


def _stream_summary(values, components, component_type, include_values, budget):
    """Summarize canonical lanes using the same little-endian representation as native stream summaries."""
    if values.itemsize != 4 or len(values) % components:
        raise ValueError("invalid canonical vertex or topology array")
    if sys.byteorder != "little":
        values = values[:]
        values.byteswap()
    data = memoryview(values).cast("B")
    stride = components * 4
    result = {"componentType": component_type, "components": components, "count": len(values) // components,
              "byteStride": stride, "sha256": hashlib.sha256(data).hexdigest()}
    if include_values and len(values) <= budget[0] and len(data) <= budget[1]:
        budget[0] -= len(values)
        budget[1] -= len(data)
        code = "f" if component_type == "Float32" else "i"
        result["values"] = [list(row) for row in struct.iter_unpack("<" + code * components, data)]
    elif include_values:
        result["valuesOmitted"] = "aggregate source value budget; exact bytes still compared independently"
    return result


def document_rows(chunks, meshes, include_values, budget):
    """Decode original primitive arrays once. Projected primary colors remain in the writer's stream."""
    module = (Path(__file__).resolve().parents[2] / "src" / "Slfx77.Multitool.Media.Blender" /
              "Python" / "blender_import" / "document_geometry.py")
    iter_geometry = runpy.run_path(str(module))["iter_document_geometry"]

    def primitive_row(mesh, primitive):
        return meshes[mesh]["primitives"][primitive]

    completed_meshes = 0

    def finish_mesh(mesh, count):
        nonlocal completed_meshes
        if mesh != completed_meshes or mesh >= len(meshes) or count != len(meshes[mesh]["primitives"]):
            raise ValueError("original mesh primitive count differs from the writer's mesh")
        completed_meshes += 1

    with io.BufferedReader(_ChunkReader(chunks)) as source:
        for mesh, primitive_index, lanes in iter_geometry(source, primitive_row=primitive_row, mesh_end=finish_mesh):
            primitive = meshes[mesh]["primitives"][primitive_index]
            if any(key in primitive for key in ("position", "normal", "indices", "faces", "points")):
                raise ValueError("duplicate geometry supplied alongside the original ModelDocument")
            if (lanes["primaryColorAttribute"] != primitive.get("primaryColorAttribute")
                    or (primitive.get("primaryColorAttribute") is None) == ("color" in primitive)):
                raise ValueError("primary vertex color source disagrees with the ModelDocument")
            vertex_count = primitive["vertexCount"]
            if (len(lanes["position"]) != vertex_count * 3 or len(lanes["normal"]) != vertex_count * 3
                    or len(lanes["uv0"]) != vertex_count * 2 or len(lanes["indices"]) != primitive["indexCount"]):
                raise ValueError("original ModelDocument vertex or index count differs from the writer's primitive")
            streams = {}

            def add(name, values, components, component_type):
                streams[name] = _stream_summary(values, components, component_type, include_values, budget)

            add("position", lanes["position"], 3, "Float32")
            add("normal", lanes["normal"], 3, "Float32")
            if "color" in lanes:
                add("color", lanes["color"], 4, "Float32")
            add("uv/0", lanes["uv0"], 2, "Float32")
            for index, values in enumerate(lanes["additionalUv"], start=1):
                add("uv/%d" % index, values, 2, "Float32")
            if lanes["tangent"] is not None:
                add("tangent", lanes["tangent"], 4, "Float32")
            add("indices", lanes["indices"], 1, "Int32")
            if lanes["faces"] is not None:
                add("faces/sizes", lanes["faces"]["sizes"], 1, "Int32")
                add("faces/corners", lanes["faces"]["corners"], 1, "Int32")
            points = lanes["points"]
            if points is not None:
                add("points/indices", points["indices"], 1, "Int32")
            yield mesh, primitive_index, streams, points["count"] if points is not None else None
    if completed_meshes != len(meshes):
        raise ValueError("original ModelDocument has a different mesh count")
