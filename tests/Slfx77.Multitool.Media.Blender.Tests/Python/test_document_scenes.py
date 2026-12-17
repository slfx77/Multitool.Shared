# SPDX-License-Identifier: 0BSD
"""Check ordinary scene-header consumption without Blender or a scene-sized allocation."""

import base64
import io
import json
import types
import unittest

from test_package_transport import IMPORTER, READBACK, load


class DocumentSceneTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        helpers = load(IMPORTER.parent / "blender_import/document_scenes.py",
                       {"_display_text", "_scene_header", "_read_document_scenes"},
                       dict(base64=base64, io=io, json=json, PackageError=ValueError, RawJson=str))
        cls.read = staticmethod(helpers["_read_document_scenes"])

    def test_source_header_supplies_identity_roots_and_verbatim_extras(self):
        extras = '{"mixed": [1, 1.00e-2]}'
        source = {"sourceFormat": "gr2", "name": "reporter", "sourceIdentity": None, "sourceProvenance": None,
                  "scenes": [{"name": "A", "rootNodeIndices": [4, 0], "extrasJson": extras},
                             {"name": {"encoding": "utf16le", "codeUnits": "ANg="}, "rootNodeIndices": [],
                              "extrasJson": None}]}
        header = json.dumps({"schemaVersion": 1, "document": source}, separators=(",", ":"))[:-2]
        data = (header + ',"nodes":[' + '0,' * 100000 + '0]}}').encode()
        for version, filename in ((1, "source/model-document.json"), (2, "source/model-document.structure.bin")):
            with self.subTest(version=version):
                class Prefix(io.BytesIO):
                    def close(self):
                        if not self.closed:
                            self.consumed = self.tell()
                        super().close()

                stream = Prefix(data)
                def open_source(path):
                    self.assertEqual(filename, path)
                    return stream
                package = types.SimpleNamespace(_zip=types.SimpleNamespace(open=open_source))
                manifest = {"scenes": [], "sourceSnapshotSchemaVersion": version, "readDocumentSceneHeader": True}
                self.read(package, manifest)
                self.assertLess(stream.consumed, len(data))
                self.assertEqual("reporter", manifest["name"])
                self.assertEqual("gr2", manifest["sourceFormat"])
                self.assertNotIn("sourceIdentity", manifest)
                self.assertEqual([{"name": "A", "rootNodes": [4, 0], "extras": extras},
                                  {"name": "\ufffd", "rootNodes": []}], manifest["scenes"])

    def test_inspection_keeps_its_fields_and_dual_sources_are_rejected(self):
        manifest = {"name": "historical", "scenes": [{"name": "one", "rootNodes": [0]}]}
        self.read(None, manifest)
        self.assertEqual("historical", manifest["name"])
        with self.assertRaisesRegex(ValueError, "single original"):
            self.read(None, dict(manifest, readDocumentSceneHeader=True, sourceSnapshotSchemaVersion=1))

    def test_saved_chunk_readback_keeps_source_identity_when_projection_is_changed(self):
        values = {"sourceFormat": "gr2", "name": "reporter", "sourceIdentity": "original",
                  "sourceProvenance": None,
                  "scenes": [{"name": "room", "rootNodeIndices": [1], "extrasJson": '{"nodes":[7]}'}],
                  "nodes": []}
        data = json.dumps({"schemaVersion": 1, "document": values}, separators=(",", ":")).encode()
        split = data.index(b',"nodes":') + 4
        def chunks(bpy, entry):
            yield data[:split]
            yield data[split:]
            self.fail("readback consumed data after the original scene header")
        read = load(READBACK, {"_source_document_scenes"},
                    dict(json=json, base64=base64, _source_carrier_chunks=chunks))["_source_document_scenes"]
        for version, member in ((1, "source/model-document.json"), (2, "source/model-document.structure.bin")):
            manifest = {"readDocumentSceneHeader": True, "sourceSnapshotSchemaVersion": version, "sourceIdentity": "bad",
                        "sourceSnapshotPath": "source/model-document.json", "scenes": []}
            failures = []
            read(None, {member: {}}, manifest, failures)
            self.assertEqual(["saved manifest duplicates source document scene values"], failures)
            self.assertEqual("original", manifest["sourceIdentity"])
            self.assertEqual([{"name": "room", "rootNodes": [1], "extras": {"nodes": [7]}}], manifest["scenes"])
