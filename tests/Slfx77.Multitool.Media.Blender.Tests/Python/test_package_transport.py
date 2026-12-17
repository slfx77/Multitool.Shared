# SPDX-License-Identifier: 0BSD
"""Exercise actual transport helpers and independent saved-byte readback without Blender or the SDK."""

import ast
from importer_sources import parse_source
import base64
import copy
import hashlib
import io
import json
import math
from pathlib import Path
import re
import struct
import tempfile
import types
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[3]
IMPORTER = ROOT / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
READBACK = ROOT / "tools/blender/readback.py"


def load(path, names, namespace):
    parsed = parse_source(path)
    selected, found = [], set()
    for node in parsed.body:
        if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in names:
            selected.append(node)
            found.add(node.name)
        elif isinstance(node, ast.Assign):
            targets = {target.id for target in node.targets if isinstance(target, ast.Name)}
            if targets & names:
                selected.append(node)
                found.update(targets & names)
    if found != names:
        raise AssertionError("missing production helpers: " + str(names - found))
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace


def encoded(value):
    return json.dumps(value, ensure_ascii=False, allow_nan=False, separators=(",", ":")).encode("utf-8")


def fixture(header_sections=False, remaining_sections=False):
    payloads = {"streams/first.bin": bytes(range(251)) * 280,
                "streams/empty.bin": b"", "streams/last.bin": bytes(range(250, -1, -1)) * 280}
    members, ranges, offset = {}, [], 0
    for name, data in payloads.items():
        ranges.append([name, offset, len(data)])
        offset += len(data)
    members["streams/packed.bin"] = b"".join(payloads.values())
    members["streams/ranges.json"] = encoded({"schemaVersion": 1, "path": "streams/packed.bin",
                                              "byteLength": offset, "ranges": ranges})
    sections = {"meshes": [], "fidelity": []}
    streams = list(payloads.items())
    for ordinal, (name, data) in enumerate(streams):
        descriptor = {"path": name, "componentType": "Int32", "components": 1,
                      "count": len(data) // 4, "byteStride": 4, "byteLength": len(data)}
        mesh = {"name": "mesh-%d" % ordinal, "primitives": [{"position": descriptor}],
                "extras": {"path": "streams/opaque.bin", "componentType": "opaque", "negative": -0.0}}
        path = "metadata/meshes-%04d.json" % ordinal
        members[path] = encoded({"meshes": [mesh]})
        sections["meshes"].append({"path": path, "first": ordinal, "count": 1, "byteLength": len(members[path])})
    for ordinal in range(3):
        row = {"target": {"kind": "Primitive", "index": ordinal, "primitiveIndex": 0},
               "featureId": "source", "pending": False, "outcome": "Exact",
               "description": "Exact café row %d" % ordinal, "observedError": -0.0 if ordinal == 0 else 1.0e-12}
        path = "metadata/fidelity-%04d.json" % ordinal
        members[path] = encoded({"fidelity": [row]})
        sections["fidelity"].append({"path": path, "first": ordinal, "count": 1, "byteLength": len(members[path])})
    manifest = {"packageVersion": 2, "name": "source", "meshes": [], "fidelity": [],
                "sourceSnapshotPath": "source/model-document.json", "sourceSnapshotSchemaVersion": 1}
    selected = ("materials", "images") if header_sections else ()
    if remaining_sections:
        selected += ("nativeStates", "scenes", "layerSets", "samplers", "cameras")
    if selected:
        for section in selected:
            manifest[section], sections[section] = [], []
            for ordinal in range(3):
                row = {"name": section + "-%d" % ordinal, "source": {"ordinal": ordinal, "text": "Exact café provenance"}}
                if section == "materials":
                    row["texture"] = {"image": 2 - ordinal}
                elif section == "nativeStates":
                    row = {"target": {"kind": "Node", "index": ordinal % 2}, "kind": "source-%d" % ordinal,
                           "version": 1, "payload": {"negative": -0.0, "small": 1.2345678901234567e-12,
                                                     "path": "streams/opaque.bin", "componentType": "opaque"},
                           "hasRawContent": False, "rawByteLength": 0}
                elif section == "scenes":
                    row["rootNodes"] = [ordinal]
                elif section == "layerSets":
                    row.update({"id": "layer-%d" % ordinal, "members": [ordinal, ordinal], "defaultOn": ordinal == 0})
                elif section == "samplers":
                    row.update({"wrapU": "Repeat", "wrapV": "Clamp", "minFilter": "Linear", "magFilter": "Linear"})
                elif section == "cameras":
                    row["perspective"] = {"verticalFieldOfViewRadians": 0.9, "nearPlane": 0.01}
                path = "metadata/%s-%04d.json" % (section, ordinal)
                members[path] = encoded({section: [row]})
                sections[section].append({"path": path, "first": ordinal, "count": 1, "byteLength": len(members[path])})
    members["source/model-document.json"] = b'{"schemaVersion":1,"document":{"unchanged":true}}'
    members["manifest.json"] = encoded({"packageVersion": 19, "transportVersion": 1, "manifest": manifest,
                                         "sections": sections, "streamRanges": "streams/ranges.json"})
    return members, payloads


class TransportTests(unittest.TestCase):
    def setUp(self):
        names = {"_snapshot_null_tokens", "_check_source_snapshot", "Package", "PackageError", "RawJson", "AnimationMetadataJson", "_PagedRows", "_PackedRangeReader",
                 "_transport_json_guard", "_transport_validate_descriptors", "_read_transport_manifest",
                 "_parse_manifest_text", "_check_source_carrier_budget", "_stream_path", "_optional_int",
                 "_json", "_json_write", "_attach_native_states", "_RAW_MEMBERS", "_FAST_MEMBERS", "_WHITESPACE",
                 "SOURCE_CARRIER_CHUNK_BYTES", "SOURCE_CARRIER_MAXIMUM_BYTES", "SOURCE_CARRIER_MAXIMUM_JSON_BYTES",
                 "SOURCE_CARRIER_MAXIMUM_ENTRIES", "SOURCE_CARRIER_MAXIMUM_CHUNKS", "ANIMATION_SOURCE_MAXIMUM_VISITS",
                 "ANIMATION_SOURCE_MAXIMUM_DEPTH"}
        self.ns = load(IMPORTER, names, {"json": json, "io": io, "re": re, "zipfile": zipfile, "hashlib": hashlib,
                                        "COMPONENT_DTYPES": {"Int32": types.SimpleNamespace(itemsize=4)}})
        self.error = self.ns["PackageError"]
        self.temp = tempfile.TemporaryDirectory(prefix="mt-transport-test-")
        self.addCleanup(self.temp.cleanup)

    def package(self, members):
        path = Path(self.temp.name) / "fixture.zip"
        with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_STORED) as archive:
            for name, data in members.items():
                archive.writestr(name, data)
        package = self.ns["Package"](path)
        self.addCleanup(package.close)
        return package

    def test_exact_rows_and_original_streams_survive_paging(self):
        members, payloads = fixture()
        package = self.package(members)
        manifest = package.read_manifest()
        self.assertEqual(2, manifest["packageVersion"])
        self.assertEqual(3, len(manifest["meshes"]))
        self.assertEqual(["mesh-0", "mesh-1", "mesh-2"], [row["name"] for row in manifest["meshes"]])
        self.assertEqual(-1, math.copysign(1, manifest["fidelity"][0]["observedError"]))
        self.assertIn('"path":"streams/opaque.bin"', str(manifest["meshes"][0]["extras"]))
        self.assertEqual(members["source/model-document.json"], package.read("source/model-document.json"))
        for name, expected in payloads.items():
            self.assertTrue(package.has(name))
            self.assertEqual(expected, package.read(name))

    def test_paged_material_image_index_and_provenance_survive_page_eviction(self):
        members, _ = fixture(header_sections=True)
        package = self.package(members)
        manifest = package.read_manifest()
        for section in ("materials", "images"):
            rows = manifest[section]
            for index in (2, 0, 1, 2):
                expected = json.loads(members["metadata/%s-%04d.json" % (section, index)])[section][0]
                self.assertEqual(expected, rows[index])
                self.assertEqual([expected], rows._cached_rows)
        for material in manifest["materials"]:
            image = manifest["images"][material["texture"]["image"]]
            self.assertEqual(2 - material["source"]["ordinal"], image["source"]["ordinal"])

    def test_remaining_metadata_keeps_indices_raw_payload_and_owner_order_after_eviction(self):
        members, _ = fixture(remaining_sections=True)
        manifest = self.package(members).read_manifest()
        sections = ("nativeStates", "scenes", "layerSets", "samplers", "cameras")
        for section in sections:
            rows = manifest[section]
            for ordinal in (2, 0, 1, 2):
                expected = json.loads(members["metadata/%s-%04d.json" % (section, ordinal)])[section][0]
                self.assertEqual(expected, json.loads(self.ns["_json"](rows[ordinal])))
                self.assertEqual(1, len(rows._cached_rows))
        native = manifest["nativeStates"]
        self.assertIn('"negative":-0.0', str(native[0]["payload"]))

        class Owner(dict):
            def __init__(self, pointer):
                super().__init__()
                self.pointer = pointer
            def as_pointer(self):
                return self.pointer

        owners = [Owner(1), Owner(2)]
        self.ns["_native_owners"] = lambda ctx, target: [owners[target["index"]]]
        self.ns["_attach_native_states"](types.SimpleNamespace(manifest=manifest))
        self.assertEqual(["source-0", "source-2"], [row["kind"] for row in json.loads(owners[0]["mt_native"])])
        self.assertEqual(["source-1"], [row["kind"] for row in json.loads(owners[1]["mt_native"])])
        self.assertIn('"negative":-0.0', owners[0]["mt_native"])
        self.ns["SOURCE_CARRIER_MAXIMUM_BYTES"] = 16
        with self.assertRaisesRegex(self.error, "Reconstructed metadata text"):
            native.json_text([0, 2])

    def test_unsupported_native_animation_array_paging_is_not_silently_admitted(self):
        for section in ("nodes", "skins", "animations", "animationSources"):
            with self.subTest(section=section):
                members, _ = fixture()
                wrapper = json.loads(members["manifest.json"])
                wrapper["manifest"][section] = []
                wrapper["sections"][section] = []
                members["manifest.json"] = encoded(wrapper)
                with self.assertRaisesRegex(self.error, "page only its declared row arrays"):
                    self.package(members).read_manifest()

    def test_independent_readback_streams_all_paged_metadata_without_copy(self):
        members, _ = fixture(header_sections=True, remaining_sections=True)
        texts, entries = {}, {}
        for ordinal, (name, data) in enumerate(members.items()):
            chunks = []
            for start in range(0, len(data), 65536):
                key = "source_%d_%d" % (ordinal, start)
                text = base64.b64encode(data[start:start + 65536]).decode("ascii")
                texts[key] = types.SimpleNamespace(use_fake_user=True, lines=[types.SimpleNamespace(body=text)],
                                                  as_string=lambda value=text: value)
                chunks.append(key)
            entries[name] = {"path": name, "byteLength": len(data), "chunks": chunks, "sha256": hashlib.sha256(data).hexdigest()}
        bpy = types.SimpleNamespace(data=types.SimpleNamespace(texts=texts))
        names = {"_SourceTransportRows", "_SourceTransportEntries", "_source_transport_json", "_source_transport",
                 "_source_range_chunks", "_source_chunk_data", "_source_carrier_chunks", "_source_text_within",
                 "SOURCE_CARRIER_MAXIMUM_BYTES", "SOURCE_CARRIER_MAXIMUM_JSON_BYTES", "SOURCE_CARRIER_MAXIMUM_ENTRIES",
                 "SOURCE_CARRIER_MAXIMUM_CHUNKS", "SOURCE_CARRIER_MAXIMUM_VALUES"}
        ns = load(READBACK, names, {"json": json, "hashlib": hashlib, "base64": base64})
        manifest, _ = ns["_source_transport"](bpy, entries, json.loads(members["manifest.json"]))
        sections = ("materials", "images", "nativeStates", "scenes", "layerSets", "samplers", "cameras")
        for section in sections:
            rows = manifest[section]
            self.assertEqual(0, list.__len__(rows)) # No full row list is retained underneath the lazy reader.
            self.assertEqual(json.loads(members["metadata/%s-0002.json" % section])[section][0], rows[2])
            self.assertEqual(json.loads(members["metadata/%s-0000.json" % section])[section][0], rows[0])
        output = io.StringIO()
        json.dump({section: manifest[section] for section in sections}, output,
                  indent=1, sort_keys=True, ensure_ascii=True)
        decoded = json.loads(output.getvalue())
        for section in sections:
            expected = [json.loads(members["metadata/%s-%04d.json" % (section, index)])[section][0] for index in range(3)]
            self.assertEqual(expected, decoded[section])
            self.assertEqual([expected[-1]], manifest[section]._cached_rows)

    def test_open_stream_never_crosses_adjacent_range(self):
        members, payloads = fixture()
        package = self.package(members)
        manifest = package.read_manifest()
        descriptor = manifest["meshes"][0]["primitives"][0]["position"]
        with package.open_stream(descriptor, "Int32", 1, descriptor["count"], "first") as stream:
            actual = stream.read(65530) + stream.read(1000000)
            self.assertEqual(b"", stream.read(1))
        self.assertEqual(payloads["streams/first.bin"], actual)

    def test_sparse_fidelity_update_survives_page_eviction_without_changing_source(self):
        members, _ = fixture()
        package = self.package(members)
        rows = package.read_manifest()["fidelity"]
        first = rows[0]
        _ = rows[2]
        first["observedError"], first["description"] = 0.00001, "Verified exact row identity"
        rows.replace(first._transport_row_index, first)
        restored = json.loads(rows.json_text())
        self.assertEqual(0.00001, restored[0]["observedError"])
        self.assertEqual("Verified exact row identity", restored[0]["description"])
        self.assertEqual("Exact café row 2", restored[2]["description"])
        self.assertEqual(members["metadata/fidelity-0000.json"], package.read("metadata/fidelity-0000.json"))

    def test_overlapping_duplicate_boolean_and_uncovered_ranges_refuse(self):
        for kind in ("overlap", "duplicate", "boolean", "uncovered"):
            with self.subTest(kind=kind):
                members, _ = fixture()
                table = json.loads(members["streams/ranges.json"])
                if kind == "overlap": table["ranges"][1][1] -= 1
                elif kind == "duplicate": table["ranges"][1][0] = table["ranges"][0][0]
                elif kind == "boolean": table["ranges"][0][1] = False
                else: table["ranges"][-1][2] -= 1
                members["streams/ranges.json"] = encoded(table)
                package = self.package(members)
                with self.assertRaises(self.error): package.read_manifest()
                package.close()

    def test_alias_pages_wrong_counts_and_boolean_indices_refuse(self):
        for kind in ("alias", "count", "boolean"):
            with self.subTest(kind=kind):
                members, _ = fixture()
                wrapper = json.loads(members["manifest.json"])
                refs = wrapper["sections"]["fidelity"]
                if kind == "alias": refs[1]["path"] = refs[0]["path"]
                elif kind == "count": refs[-1]["count"] = 2
                else: refs[0]["first"] = False
                members["manifest.json"] = encoded(wrapper)
                package = self.package(members)
                with self.assertRaises(self.error): package.read_manifest()
                package.close()

    def test_descriptor_length_checked_before_native_construction(self):
        members, _ = fixture()
        page = json.loads(members["metadata/meshes-0000.json"])
        page["meshes"][0]["primitives"][0]["position"]["byteLength"] += 4
        members["metadata/meshes-0000.json"] = encoded(page)
        wrapper = json.loads(members["manifest.json"])
        wrapper["sections"]["meshes"][0]["byteLength"] = len(members["metadata/meshes-0000.json"])
        members["manifest.json"] = encoded(wrapper)
        with self.assertRaisesRegex(self.error, "stream length"):
            self.package(members).read_manifest()

    def test_deep_wrapper_refuses_before_recursive_json_decode(self):
        members, _ = fixture()
        members["manifest.json"] = b'{"packageVersion":19,"nested":' + b'[' * 2000 + b'0' + b']' * 2000 + b'}'
        with self.assertRaisesRegex(self.error, "nesting"):
            self.package(members).read_manifest()

    def test_independent_readback_refuses_deep_wrapper_before_json_decode(self):
        payload = b'{"packageVersion":19,"nested":' + b'[' * 2000 + b'0' + b']' * 2000 + b'}'
        ns = load(READBACK, {"_source_transport_json", "SOURCE_CARRIER_MAXIMUM_JSON_BYTES", "SOURCE_CARRIER_MAXIMUM_VALUES"},
                  {"json": json, "_source_carrier_chunks": lambda bpy, entry: iter([payload])})
        with self.assertRaisesRegex(ValueError, "nesting"):
            ns["_source_transport_json"](None, {"byteLength": len(payload)})

    def test_ordinary_manifest_remains_an_ordinary_list(self):
        members = {"manifest.json": encoded({"packageVersion": 2, "meshes": [], "fidelity": []})}
        manifest = self.package(members).read_manifest()
        self.assertIsInstance(manifest["meshes"], list)
        self.assertIsInstance(manifest["fidelity"], list)

    def test_independent_saved_range_readback_matches_original_bytes(self):
        members, payloads = fixture()
        texts, entries = {}, {}
        for ordinal, (name, data) in enumerate(members.items()):
            chunks = []
            for start in range(0, len(data), 65536):
                key = "source_%d_%d" % (ordinal, start)
                text = base64.b64encode(data[start:start + 65536]).decode("ascii")
                texts[key] = types.SimpleNamespace(use_fake_user=True, lines=[types.SimpleNamespace(body=text)],
                                                  as_string=lambda value=text: value)
                chunks.append(key)
            entries[name] = {"path": name, "byteLength": len(data), "chunks": chunks, "sha256": hashlib.sha256(data).hexdigest()}
        bpy = types.SimpleNamespace(data=types.SimpleNamespace(texts=texts))
        names = {"_SourceTransportRows", "_SourceTransportEntries", "_source_transport_json", "_source_transport",
                 "_source_range_chunks", "_source_chunk_data", "_source_carrier_chunks", "_source_text_within", "_source_stream",
                 "SOURCE_CARRIER_MAXIMUM_BYTES", "SOURCE_CARRIER_MAXIMUM_JSON_BYTES", "SOURCE_CARRIER_MAXIMUM_ENTRIES",
                 "SOURCE_CARRIER_MAXIMUM_CHUNKS", "SOURCE_CARRIER_MAXIMUM_VALUES"}
        ns = load(READBACK, names, {"json": json, "hashlib": hashlib, "base64": base64, "struct": struct})
        semantic, resolved = ns["_source_transport"](bpy, entries, json.loads(members["manifest.json"]))
        self.assertEqual(set(entries), set(resolved))
        for mesh in semantic["meshes"]:
            descriptor = mesh["primitives"][0]["position"]
            actual = ns["_source_stream"](bpy, resolved, descriptor, False, [100, 1000])
            self.assertEqual(hashlib.sha256(payloads[descriptor["path"]]).hexdigest(), actual["sha256"])
        self.assertLessEqual(len(entries["streams/packed.bin"]["_rangeChunkCache"]), 2)


    def snapshot_fixture(self, payload_size=17):
        members, _ = fixture()
        raw = bytes(range(251)) * (payload_size // 251) + bytes(range(payload_size % 251))
        value = {"container": "source\\quoted\"", "byteLength": len(raw),
                 "sha256": hashlib.sha256(raw).hexdigest(), "content": base64.b64encode(raw).decode("ascii")}
        payload = encoded(value)
        structure = bytearray(b'{"schemaVersion":1,"document":{"literal":null,"rows":[')
        refs = []
        for prefix, suffix, index in ((b"", b"", 0), (b',{"payload":', b"}", 0), (b",", b"", 1)):
            structure += prefix
            refs.append([len(structure), index])
            structure += b"null" + suffix
        structure += b"]}}"
        original = encoded({"schemaVersion": 1, "document": {"literal": None,
                           "rows": [value, {"payload": value}, value]}})
        parts = [("source/model-document.structure.bin", bytes(structure)),
                 ("source/model-document.payload-00000.bin", payload),
                 ("source/model-document.payload-00001.bin", payload)]
        declarations = []
        for path, data in parts:
            members[path] = data
            declarations.append({"path": path, "byteLength": len(data), "sha256": hashlib.sha256(data).hexdigest()})
        index = {"schemaVersion": 2, "encoding": "image-payload-null-spans/1", "logicalSchemaVersion": 1,
                 "logicalByteLength": len(original), "structure": declarations[0],
                 "payloads": declarations[1:], "references": refs}
        members["source/model-document.json"] = encoded(index)
        wrapper = json.loads(members["manifest.json"])
        wrapper["manifest"]["sourceSnapshotSchemaVersion"] = 2
        members["manifest.json"] = encoded(wrapper)
        return members, original, index

    def snapshot_readback(self, members):
        texts, entries = {}, {}
        for ordinal, (name, data) in enumerate(members.items()):
            chunks = []
            for start in range(0, len(data), 65536):
                key = "snapshot_%d_%d" % (ordinal, start)
                text = base64.b64encode(data[start:start + 65536]).decode("ascii")
                texts[key] = types.SimpleNamespace(use_fake_user=True, lines=[types.SimpleNamespace(body=text)],
                                                   as_string=lambda value=text: value)
                chunks.append(key)
            entries[name] = {"path": name, "byteLength": len(data), "chunks": chunks,
                             "sha256": hashlib.sha256(data).hexdigest()}
        bpy = types.SimpleNamespace(data=types.SimpleNamespace(texts=texts))
        names = {"_source_snapshot_null_tokens", "_source_snapshot", "_source_snapshot_parts", "_source_snapshot_replay", "_source_snapshot_v2",
                 "_source_transport_json", "_source_carrier_chunks", "_source_range_chunks", "_source_chunk_data",
                 "_source_text_within", "SOURCE_CARRIER_MAXIMUM_BYTES", "SOURCE_CARRIER_MAXIMUM_JSON_BYTES",
                 "SOURCE_CARRIER_MAXIMUM_ENTRIES", "SOURCE_CARRIER_MAXIMUM_VALUES"}
        ns = load(READBACK, names, {"json": json, "base64": base64, "hashlib": hashlib})
        return ns, bpy, entries

    def test_source_snapshot_v2_preserves_exact_replay_and_distinct_equal_pool_rows(self):
        members, original, _ = self.snapshot_fixture()
        package = self.package(members)
        manifest = package.read_manifest()
        self.ns["_check_source_snapshot"](package, manifest)
        ns, bpy, entries = self.snapshot_readback(members)
        path = Path(self.temp.name) / "independent-source.json"
        path.write_bytes(original)
        failures = []
        report = ns["_source_snapshot"](bpy, entries, manifest, True, str(path), failures)
        self.assertFalse(failures)
        self.assertEqual(2, report["schemaVersion"])
        self.assertEqual(1, report["logicalSchemaVersion"])
        self.assertEqual(2, report["payloadCount"])
        self.assertEqual(3, report["payloadReferenceCount"])
        self.assertEqual(len(original), report["byteLength"])
        self.assertEqual(hashlib.sha256(original).hexdigest(), report["sha256"])
        self.assertEqual(json.loads(original)["document"], report["document"])
        self.assertTrue(report["originalCompared"])
        output = io.StringIO()
        json.dump(report, output, indent=1)
        self.assertEqual(report, json.loads(output.getvalue()))
        self.assertLessEqual(len(entries["source/model-document.structure.bin"]["_rangeChunkCache"]), 2)
        for name, entry in entries.items():
            if name.startswith("source/model-document.payload-"):
                self.assertNotIn("_rangeChunkCache", entry)

    def test_source_snapshot_v2_refuses_malformed_refs_and_lengths_in_both_readers(self):
        changes = {
            "logical cap": lambda x: x.update(logicalByteLength=134217729),
            "understated": lambda x: x.update(logicalByteLength=x["logicalByteLength"] - 1),
            "out of range": lambda x: x["references"][0].__setitem__(1, 2),
            "overlap": lambda x: x["references"].__setitem__(1, x["references"][0]),
            "cycle": lambda x: x["references"][0].__setitem__(1, [0]),
            "bool offset": lambda x: x["references"][0].__setitem__(0, True),
            "non-token": lambda x: x["references"][0].__setitem__(0, 0),
            "unused pool": lambda x: x["references"].pop(),
            "duplicate identity": lambda x: x["payloads"][1].update(path=x["payloads"][0]["path"]),
            "missing identity": lambda x: x["structure"].update(path="source/missing.bin"),
            "altered digest": lambda x: x["payloads"][0].update(sha256="0" * 64),
            "too many refs": lambda x: x.update(references=[x["references"][0]] * 16385),
            "unknown schema": lambda x: x.update(encoding="recursive-tree/1"),
        }
        for name, change in changes.items():
            with self.subTest(name=name):
                members, _, index = self.snapshot_fixture()
                change(index)
                members["source/model-document.json"] = encoded(index)
                package = self.package(members)
                manifest = package.read_manifest()
                with self.assertRaises(self.error):
                    self.ns["_check_source_snapshot"](package, manifest)
                ns, bpy, entries = self.snapshot_readback(members)
                with self.assertRaises(ValueError):
                    ns["_source_snapshot"](bpy, entries, manifest, False, None, [])
                package.close()

    def test_source_snapshot_v2_refuses_null_substrings_inside_retained_text(self):
        for replacement, offset_in_text in ((b'"null"', 1), (b'nullify', 0)):
            with self.subTest(replacement=replacement):
                members, _, index = self.snapshot_fixture()
                path = index["structure"]["path"]
                first_offset = index["references"][0][0]
                old = members[path]
                members[path] = old[:first_offset] + replacement + old[first_offset + 4:]
                growth = len(replacement) - 4
                index["references"][0][0] += offset_in_text
                for reference in index["references"][1:]:
                    reference[0] += growth
                index["structure"].update(byteLength=len(members[path]), sha256=hashlib.sha256(members[path]).hexdigest())
                index["logicalByteLength"] += growth
                members["source/model-document.json"] = encoded(index)
                package = self.package(members)
                manifest = package.read_manifest()
                with self.assertRaisesRegex(self.error, "token"):
                    self.ns["_check_source_snapshot"](package, manifest)
                ns, bpy, entries = self.snapshot_readback(members)
                with self.assertRaisesRegex(ValueError, "token"):
                    ns["_source_snapshot"](bpy, entries, manifest, False, None, [])
                package.close()

    def test_source_snapshot_v2_checks_actual_unique_payload_bytes(self):
        members, _, _ = self.snapshot_fixture()
        path = "source/model-document.payload-00000.bin"
        members[path] = members[path][:-1] + b" "
        package = self.package(members)
        manifest = package.read_manifest()
        with self.assertRaisesRegex(self.error, "part bytes"):
            self.ns["_check_source_snapshot"](package, manifest)
        ns, bpy, entries = self.snapshot_readback(members)
        with self.assertRaisesRegex(ValueError, "altered bytes"):
            ns["_source_snapshot"](bpy, entries, manifest, False, None, [])

    def test_source_snapshot_v2_large_fragment_stays_streamed_and_omits_full_values(self):
        members, original, _ = self.snapshot_fixture(3 * 1024 * 1024 + 1)
        self.assertGreater(len(members["source/model-document.payload-00000.bin"]), 4 * 1024 * 1024)
        package = self.package(members)
        manifest = package.read_manifest()
        self.ns["_check_source_snapshot"](package, manifest)
        ns, bpy, entries = self.snapshot_readback(members)
        report = ns["_source_snapshot"](bpy, entries, manifest, True, None, [])
        self.assertNotIn("document", report)
        self.assertIn("valuesOmitted", report)
        self.assertEqual(len(original), report["byteLength"])
        self.assertEqual(hashlib.sha256(original).hexdigest(), report["sha256"])

    def test_source_snapshot_v1_behavior_remains_exact(self):
        original = encoded({"schemaVersion": 1, "document": {"literal": None}})
        members = {"source/model-document.json": original}
        ns, bpy, entries = self.snapshot_readback(members)
        manifest = {"sourceSnapshotSchemaVersion": 1, "sourceSnapshotPath": "source/model-document.json"}
        report = ns["_source_snapshot"](bpy, entries, manifest, True, None, [])
        self.assertEqual(1, report["schemaVersion"])
        self.assertEqual(len(original), report["byteLength"])
        self.assertEqual({"literal": None}, report["document"])


if __name__ == "__main__":
    unittest.main()
