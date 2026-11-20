# SPDX-License-Identifier: 0BSD
"""Check original normal-slot admission and corner correspondence without executing Blender."""

import ast
from importer_sources import parse_source
import copy
from contextlib import ExitStack
import io
from pathlib import Path
from types import SimpleNamespace
import unittest
from unittest.mock import patch

import numpy as np

from test_armature_static_bounds import load_functions, manifest


class Package:
    """Retain exact packed source payloads and expose malformed/trailing byte cases without disk files."""

    def __init__(self):
        self.payloads = {}
        self.opens = 0

    def add(self, values, kind, width):
        dtype = {"Int32": "<i4", "Float32": "<f4", "UInt8": "u1"}[kind]
        values = np.asarray(values, dtype=dtype).reshape(-1, width)
        path = "streams/%d.bin" % len(self.payloads)
        self.payloads[path] = values.tobytes()
        return {"path": path, "componentType": kind, "components": width, "count": len(values),
                "byteStride": width * values.dtype.itemsize, "byteLength": values.nbytes}

    def open_stream(self, stream, kind, width, count, what):
        self.opens += 1
        return io.BytesIO(self.payloads[stream["path"]])

    def read_stream(self, stream, kind, width, count, what):
        dtype = "<i4" if kind == "Int32" else "<f4"
        return np.frombuffer(self.payloads[stream["path"]], dtype=dtype).reshape(count, width)


def fixture(raw=False):
    """Keep raw normal slots independent from a one-slot position skin, including duplicate and zero lanes."""
    package = Package()
    source = manifest()
    source["packageVersion"] = 15
    source["nodes"][1].update(mesh=0, skin=0)
    joints = [[1, 0, 1, 0], [0, 1, 0, 1], [1, 0, 1, 0], [0, 1, 0, 1]]
    bytes_ = [[64, 128, 32, 31], [0, 0, 0, 0], [255, 255, 255, 255], [1, 2, 3, 4]]
    scale = float(np.array([0x3b808081], dtype="<u4").view("<f4")[0])
    weights = (np.asarray(bytes_, dtype=np.float64) * scale).astype("<f4")
    normals = package.add([[1, 0, 0], [0, 1, 0], [0, 0, 1], [2, 3, 4]], "Float32", 3)
    normal = {"influencesPerVertex": 4, "joints": package.add(joints, "Int32", 4),
              "weights": package.add(weights, "Float32", 4)}
    if raw:
        normal["granny2FourWeightBytes"] = package.add(bytes_, "UInt8", 4)
    position = {"influencesPerVertex": 1, "joints": package.add([0] * 4, "Int32", 1),
                "weights": package.add([1] * 4, "Float32", 1)}
    primitive = {"vertexCount": 4, "indexCount": 6, "normalMode": "Vertex", "normal": normals,
                 "indices": package.add([0, 1, 2, 1, 2, 3], "Int32", 1),
                 "influences": position, "normalInfluences": normal, "morphs": []}
    source["meshes"] = [{"primitives": [primitive]}]
    return source, package


class NormalInfluenceTests(unittest.TestCase):
    """Exercise real schema, stream and mapping code; native node evaluation belongs to saved-file tests."""

    def setUp(self):
        self.module = load_functions()
        path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
        tree = parse_source(path)
        names = {"_stream_path", "_reversed_corner_order", "_faces_without_repeated_vertices"}
        selected = [node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name in names]
        exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), self.module)
        self.module["ExitStack"] = ExitStack
        self.source, self.package = fixture()
        self.primitive = self.source["meshes"][0]["primitives"][0]
        self.error = self.module["PackageError"]

    def preflight(self, source=None, package=None):
        self.module["_animation_normal_preflight"](self.source if source is None else source,
                                                    self.package if package is None else package)

    def test_v15_inherits_guarded_layout_and_retains_all_original_slots(self):
        original = copy.deepcopy(self.source)
        self.module["_check_manifest"](self.source)
        self.assertEqual([], self.module["_animation_prepare"](self.source, self.package))
        self.assertEqual(original, self.source)
        self.assertEqual(4, self.primitive["normalInfluences"]["influencesPerVertex"])
        self.assertEqual(1, self.primitive["influences"]["influencesPerVertex"])

    def test_older_versions_reject_even_null_normal_declarations_and_keep_absent_legacy_path(self):
        for version in range(2, 15):
            for value in (None, self.primitive["normalInfluences"]):
                source = copy.deepcopy(self.source)
                source["packageVersion"] = version
                source["meshes"][0]["primitives"][0]["normalInfluences"] = value
                with self.subTest(version=version, null=value is None), self.assertRaises(self.error):
                    self.preflight(source)
            source["meshes"][0]["primitives"][0].pop("normalInfluences")
            self.preflight(source)
        self.assertEqual(0, self.package.opens)

    def test_measured_root_version_keeps_complete_original_normal_admission(self):
        """Version sixteen upgrades either older guarded mode, but a declared normal protocol remains complete."""
        for version in (16, 17):
            for raw in (False, True):
                source, package = fixture(raw)
                source["packageVersion"] = version
                bounds = source["skins"][0]["staticBounds"]
                bounds["evaluatedRoot"] = np.eye(4).ravel().tolist()
                if version == 17:
                    bounds["restChannels"] = [np.eye(4).ravel().tolist() for _ in source["skins"][0]["joints"]]
                self.module["_check_manifest"](source)
                self.preflight(source, package)
                omitted = copy.deepcopy(source["meshes"][0]["primitives"][0])
                omitted.pop("normalInfluences")
                source["meshes"][0]["primitives"].append(omitted)
                with self.subTest(version=version, raw=raw), self.assertRaisesRegex(self.error, "Every bound"):
                    self.preflight(source, package)
            source["meshes"][0]["primitives"] = [omitted]
            self.module["_check_manifest"](source)
            self.assertEqual([], self.module["_animation_normal_manifest"](source))

    def test_v15_requires_normal_declaration_for_every_eligible_bound_primitive(self):
        self.primitive.pop("normalInfluences")
        with self.assertRaises(self.error):
            self.module["_check_manifest"](self.source)
        source, package = fixture()
        omitted = copy.deepcopy(source["meshes"][0]["primitives"][0])
        omitted.pop("normalInfluences")
        source["meshes"][0]["primitives"].append(omitted)
        with self.assertRaisesRegex(self.error, "Every bound"):
            self.preflight(source, package)
        source["meshes"][0]["primitives"] = []
        with self.assertRaisesRegex(self.error, "at least one"):
            self.preflight(source, package)

    def test_v15_requires_evaluation_four_and_complete_static_armature_bounds(self):
        for mutate in (lambda s: s.update(evaluationVersion=3), lambda s: s.update(packageVersion=15.0),
                       lambda s: s["skins"][0].pop("staticBounds"),
                       lambda s: s["nodes"][0].pop("directMatrix")):
            source = copy.deepcopy(self.source)
            mutate(source)
            with self.assertRaises(self.error):
                self.module["_check_manifest"](source)

    def test_schema_rejects_unknown_fields_coerced_counts_and_incomplete_streams(self):
        mutations = [lambda p: p.update(normalInfluences=None),
                     lambda p: p["normalInfluences"].update(unknown=1),
                     lambda p: p["normalInfluences"].pop("weights"),
                     lambda p: p["normalInfluences"].update(influencesPerVertex=True),
                     lambda p: p["normalInfluences"].update(influencesPerVertex=5),
                     lambda p: p["normalInfluences"]["weights"].update(count=4.0),
                     lambda p: p["normalInfluences"]["weights"].update(byteStride=12),
                     lambda p: p["normalInfluences"]["joints"].update(unknown=True),
                     lambda p: p["normalInfluences"]["joints"].update(path="../outside"),
                     lambda p: p.update(vertexCount=True)]
        for index, mutate in enumerate(mutations):
            source = copy.deepcopy(self.source)
            mutate(source["meshes"][0]["primitives"][0])
            with self.subTest(case=index), self.assertRaises(self.error):
                self.preflight(source)
        self.assertEqual(0, self.package.opens)

    def test_every_skinned_instance_palette_is_checked(self):
        second = copy.deepcopy(self.source["skins"][0])
        second["joints"] = [0]
        self.source["skins"].append(second)
        self.source["nodes"].append({"mesh": 0, "skin": 1})
        with self.assertRaisesRegex(self.error, "valid unmerged slots"):
            self.preflight()
        second["joints"] = [0] * 1025
        with self.assertRaisesRegex(self.error, "1,024"):
            self.preflight()

    def test_mixed_skinned_and_unskinned_instances_retain_original_normal_fields(self):
        self.source["nodes"].append({"mesh": 0})
        original = copy.deepcopy(self.source)
        self.preflight()
        self.assertEqual(original, self.source)
        declarations = self.module["_animation_normal_manifest"](self.source)
        self.assertEqual(1, len(declarations))
        self.assertEqual(2, declarations[0][3])

    def test_only_vertex_normals_and_no_normal_morph_substitution_are_admitted(self):
        for key in ("normalDeltas", "absoluteNormals"):
            self.primitive["morphs"] = [{key: {}}]
            with self.subTest(key=key), self.assertRaisesRegex(self.error, "morph normals"):
                self.preflight()
        self.primitive["morphs"] = [{"form": "relative", "positionDeltas": {}}]
        self.preflight()
        self.primitive["normalMode"] = "Flat"
        with self.assertRaises(self.error):
            self.preflight()

    def test_exact_raw_byte_decoding_preserves_zero_duplicate_and_nonunit_rows(self):
        source, package = fixture(raw=True)
        self.preflight(source, package)
        stream = source["meshes"][0]["primitives"][0]["normalInfluences"]["weights"]
        values = np.frombuffer(package.payloads[stream["path"]], dtype="<f4").copy()
        values[0] = np.nextafter(values[0], np.float32(np.inf))
        package.payloads[stream["path"]] = values.tobytes()
        with self.assertRaisesRegex(self.error, "exact Float32 decoding"):
            self.preflight(source, package)

    def test_invalid_unused_joint_slots_and_nonfinite_source_values_fail(self):
        for field, kind, bad in (("joints", "<i4", 2), ("joints", "<i4", -1),
                                  ("weights", "<f4", np.nan), ("weights", "<f4", -1),
                                  ("weights", "<f4", 2), ("normal", "<f4", np.inf)):
            source, package = fixture()
            primitive = source["meshes"][0]["primitives"][0]
            stream = primitive["normal"] if field == "normal" else primitive["normalInfluences"][field]
            values = np.frombuffer(package.payloads[stream["path"]], dtype=kind).copy()
            values[4] = bad
            package.payloads[stream["path"]] = values.tobytes()
            with self.subTest(field=field, bad=bad), self.assertRaises(self.error):
                self.preflight(source, package)

    def test_truncated_trailing_and_malformed_corner_streams_fail(self):
        for key in ("normal", "indices", "joints", "weights"):
            for suffix in (-1, 1):
                source, package = fixture()
                primitive = source["meshes"][0]["primitives"][0]
                stream = primitive[key] if key in ("normal", "indices") else primitive["normalInfluences"][key]
                payload = package.payloads[stream["path"]]
                package.payloads[stream["path"]] = payload[:-1] if suffix < 0 else payload + b"\0"
                with self.subTest(stream=key, suffix=suffix), self.assertRaises(self.error):
                    self.preflight(source, package)
        stream = self.primitive["indices"]
        self.package.payloads[stream["path"]] = np.asarray([0, 1, 4, 1, 2, 3], dtype="<i4").tobytes()
        with self.assertRaisesRegex(self.error, "absent original vertex"):
            self.preflight()

    def test_per_primitive_budget_accepts_boundary_without_becoming_a_scene_sum(self):
        limit = 4 * 4 * 8 + 6 * (4 * 16 + 40)
        with patch.dict(self.module, ANIMATION_NORMAL_MAXIMUM_BYTES=limit):
            self.source["meshes"][0]["primitives"].append(copy.deepcopy(self.primitive))
            self.preflight()
        with patch.dict(self.module, ANIMATION_NORMAL_MAXIMUM_BYTES=limit - 1):
            with self.assertRaisesRegex(self.error, "per-primitive"):
                self.preflight()

    def test_corner_write_uses_reversed_filtered_original_vertices_not_weld_representatives(self):
        written = {}
        class Values:
            def __init__(self, name):
                self.name = name
            def foreach_set(self, key, value):
                written[self.name] = np.asarray(value).copy()
        def attribute(name, kind, domain):
            self.assertEqual("CORNER", domain)
            return SimpleNamespace(name=name, data=Values(name))
        module = SimpleNamespace(JOINT_PREFIX="mt_skin_normal_joint_", WEIGHT_PREFIX="mt_skin_normal_weight_")
        mesh = SimpleNamespace(attributes=SimpleNamespace(new=attribute))
        corners = np.asarray([0, 1, 2, 3, 2, 1, 0, 3, 1])
        sizes = np.asarray([3, 3, 3])
        order = self.module["_reversed_corner_order"](sizes)
        corners = corners[order]
        welded = np.asarray([0, 1, 2, 0])
        keep = self.module["_faces_without_repeated_vertices"](sizes, welded[corners])
        corners = corners[np.repeat(keep, sizes)]
        self.assertEqual([0, 2, 1, 3, 1, 2], corners.tolist())
        with patch.dict(self.module, _animation_normal_module=lambda: module):
            self.module["_animation_normal_write"](SimpleNamespace(package=self.package), mesh,
                                                     self.primitive, corners, 4, "fixture")
        declaration = self.primitive["normalInfluences"]
        for prefix, field, dtype in ((module.JOINT_PREFIX, "joints", "<i4"), (module.WEIGHT_PREFIX, "weights", "<f4")):
            expected = np.frombuffer(self.package.payloads[declaration[field]["path"]], dtype=dtype).reshape(4, 4)
            for slot in range(4):
                np.testing.assert_array_equal(expected[corners, slot].view("<u4"), written[prefix + str(slot)].view("<u4"))


if __name__ == "__main__":
    unittest.main()
