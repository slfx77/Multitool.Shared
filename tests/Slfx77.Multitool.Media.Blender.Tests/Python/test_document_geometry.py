# SPDX-License-Identifier: 0BSD
"""Exercise the original ModelDocument mesh reader and native stream access without bpy."""

import importlib.util
import io
import json
import os
from pathlib import Path
import runpy
import struct
import sys
import tempfile
import types
import unittest
import zipfile

from test_package_transport import IMPORTER, load


spec = importlib.util.spec_from_file_location("document_geometry", IMPORTER.parent / "blender_import/document_geometry.py")
geometry = importlib.util.module_from_spec(spec)
spec.loader.exec_module(geometry)


def primitive(projected=False):
    vertex = {"position": [-0.0, 1.40129846e-45, 3.4028235e38], "normal": [0, 0, 1],
              "color": [1, .5, -1.5, 1], "texCoord": [-0.0, .25]}
    return {"vertices": [vertex] * 3, "indices": [0, 1, 2],
            "faces": {"faceSizes": [3], "cornerIndices": [2, 1, 0]},
            "pointIndices": {"pointCount": 5, "values": [1, 3, 4]}, "primaryColorAttributeIndex": 0 if projected else None}


def document(meshes):
    return json.dumps({"schemaVersion": 1, "document": {"sourceIdentity": 'escaped \\"[]{}', "nodes": [],
        "meshes": [{"primitives": items} for items in meshes], "images": ["A" * 70000]}},
        separators=(",", ":")).replace("-0.0", "-0").encode()


def projection(projected=False):
    row = {"vertexCount": 3, "indexCount": 3, "triangleCount": 1, "uv": [{"path": "streams/extra-uv.bin"}]}
    if projected:
        row.update(primaryColorAttribute=0, color={"path": "streams/projected-color.bin"})
    return row


class DocumentGeometryTests(unittest.TestCase):
    def setUp(self):
        classes = {"DocumentStream", "_PackedRangeReader", "Package", "_optional_int", "_stream_path",
                   "PackageError", "read_document_geometry", "_GeometryMeshes", "_project_primitive", "_store_primitive"}
        dtype = types.SimpleNamespace(itemsize=4)
        self.worker = load(IMPORTER, classes, {"sys": sys, "os": os, "zipfile": zipfile,
            "SOURCE_CARRIER_MAXIMUM_BYTES": 128 << 20, "iter_document_geometry": geometry.iter_document_geometry,
            "COMPONENT_DTYPES": {"Float32": dtype, "Int32": dtype}})

    def test_signed_zero_subnormal_maximum_and_chunk_boundaries(self):
        raw = document([[primitive()], [], [primitive(True)]])
        class Chunks(io.BytesIO):
            def read(self, size=-1):
                if not 0 < size <= 65536:
                    raise AssertionError("Unbounded read of original geometry")
                return super().read(min(size, 3))
        stream = Chunks(raw)
        counts = []
        meshes = list(geometry.iter_document_geometry(stream, primitive_row=lambda m, p: {} if m == 0 else {"primaryColorAttribute": 0},
                            mesh_end=lambda m, n: counts.append((m, n))))
        self.assertEqual([(0, 1), (1, 0), (2, 1)], counts)
        self.assertEqual([(0, 0), (2, 0)], [(m, p) for m, p, lanes in meshes])
        lanes = meshes[0][2]
        self.assertEqual(struct.pack("<III", 0x80000000, 1, 0x7f7fffff), struct.pack("<fff", *lanes["position"][:3]))
        self.assertEqual(-1.5, lanes["color"][2])
        self.assertEqual([2, 1, 0], list(lanes["faces"]["corners"]))
        self.assertEqual(5, lanes["points"]["count"])
        self.assertNotIn("color", meshes[1][2])
        self.assertLess(stream.tell(), raw.index(b'"images"') + 3)

    def test_native_readers_reuse_offsets_and_retain_projected_color(self):
        raw = document([[primitive(), primitive(True)], [primitive()]])
        for version in (1, 2):
            with self.subTest(version=version), tempfile.TemporaryDirectory() as directory:
                source_path = "source/model-document.json"
                entry = source_path if version == 1 else "source/model-document.structure.bin"
                archive = Path(directory) / "tiny.zip"
                with zipfile.ZipFile(archive, "w") as z:
                    z.writestr(entry, raw)
                package = self.worker["Package"](archive)
                try:
                    manifest = {"readDocumentGeometry": True, "sourceSnapshotSchemaVersion": version,
                        "sourceSnapshotPath": source_path, "meshes": [{"primitives": [projection(), projection(True)]},
                                                                    {"primitives": [projection()]}]}
                    self.worker["read_document_geometry"](package, manifest, directory)
                    rows = manifest["meshes"]
                    first = rows[0]["primitives"][0]
                    self.assertEqual("streams/extra-uv.bin", first["uv"][1]["path"])
                    self.assertEqual("streams/projected-color.bin", rows[0]["primitives"][1]["color"]["path"])
                    with package.open_stream(first["position"], "Float32", 3, 3, "positions") as positions:
                        self.assertEqual(struct.pack("<I", 0x80000000), positions.read(4))
                        with package.open_stream(rows[1]["primitives"][0]["indices"], "Int32", 1, 3, "index") as indices:
                            self.assertEqual(struct.pack("<iii", 0, 1, 2), indices.read())
                        self.assertEqual(struct.pack("<I", 1), positions.read(4))
                    self.assertEqual(first["position"].offset, rows[0]["primitives"][0]["position"].offset)
                    self.assertEqual([], [p for p in package._zip.namelist() if p.startswith("document/")])
                finally:
                    package.close()

    def test_invalid_domains_and_ambiguous_sources_are_rejected(self):
        for field, bad in (("indices", [0, 1, 3]), ("faces", {"faceSizes": [4], "cornerIndices": [0, 1, 2]}),
                           ("pointIndices", {"pointCount": 1, "values": [0, 1, 2]}), ("primaryColorAttributeIndex", 0)):
            with self.subTest(field=field):
                source = primitive()
                source[field] = bad
                lanes = next(geometry.iter_document_geometry(io.BytesIO(document([[source]]))))[2]
                with self.assertRaises(ValueError):
                    self.worker["_store_primitive"](io.BytesIO(), projection(), lanes)

    def test_legacy_package_without_marker_does_not_open_a_source(self):
        self.worker["read_document_geometry"](None, {"meshes": []}, None)

    def test_additional_uvs_and_signed_tangents_reach_worker_and_saved_document_readback(self):
        source = primitive()
        uvs = [[[-0.0, .25], [2, -1], [.5, -.125]], [[4, 5], [6, 7], [8, 9]]]
        tangents = [[1, -0.0, 0, -1], [0, 1, 0, 1], [0, 0, -1, -1]]
        source.update(additionalTextureCoordinates=[{"values": layer} for layer in uvs], tangents={"values": tangents})
        raw = document([[source, dict(source, additionalTextureCoordinates=[], tangents=None)]])
        meshes = [{"primitives": [dict(projection(), uv=[]), dict(projection(), uv=[])]}]
        readback_path = IMPORTER.parents[3] / "tools/blender/document_stream_readback.py"
        rows = list(runpy.run_path(str(readback_path))["document_rows"]([raw], meshes, True, [512, 4096]))
        self.assertEqual(uvs[1], rows[0][2]["uv/2"]["values"])
        self.assertEqual(tangents, rows[0][2]["tangent"]["values"])
        self.assertNotIn("tangent", rows[1][2])
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "source.zip"
            entry = "source/model-document.json"
            with zipfile.ZipFile(path, "w") as archive:
                archive.writestr(entry, raw)
            package = self.worker["Package"](path)
            try:
                manifest = dict(readDocumentGeometry=True, sourceSnapshotSchemaVersion=1, sourceSnapshotPath=entry,
                                meshes=meshes)
                self.worker["read_document_geometry"](package, manifest, directory)
                first, second = manifest["meshes"][0]["primitives"]
                self.assertEqual(3, len(first["uv"]))
                self.assertEqual(1, len(second["uv"]))
                self.assertNotIn("tangent", second)
                for descriptor, values, width in [(first["uv"][1], uvs[0], 2), (first["uv"][2], uvs[1], 2),
                                                  (first["tangent"], tangents, 4)]:
                    expected = b"".join(struct.pack("<" + "f" * width, *value) for value in values)
                    with package.open_stream(descriptor, "Float32", width, 3, "source") as stored:
                        self.assertEqual(expected, stored.read())
            finally:
                package.close()

    def test_explicit_legacy_descriptors_and_invalid_source_arrays(self):
        source = primitive()
        source.update(tangents={"values": [[0, 1, 1, -1]]}, additionalTextureCoordinates=[{"values": [[0, 0]]}])
        row = dict(projection(), tangent={"path": "streams/tangent.bin"})
        raw = document([[source]])
        lanes = next(geometry.iter_document_geometry(io.BytesIO(raw), primitive_row=lambda m, p: row))[2]
        output = io.BytesIO()
        projected = self.worker["_project_primitive"](row, self.worker["_store_primitive"](output, row, lanes), 0, 0)
        self.assertEqual(row["tangent"], projected["tangent"])
        self.assertEqual(row["uv"], projected["uv"][1:])
        for name, bad in (("tangents", {"values": [[1, 0, 0]] * 3}),
                          ("additionalTextureCoordinates", [{"values": [[0, 1]]}])):
            with self.subTest(field=name), self.assertRaises(ValueError):
                list(geometry.iter_document_geometry(io.BytesIO(document([[dict(primitive(), **{name: bad})]]))))
