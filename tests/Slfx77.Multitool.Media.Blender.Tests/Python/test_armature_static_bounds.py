# SPDX-License-Identifier: 0BSD
"""Exercise conditional stored-factor guards with matrix readback doubles, without executing Blender."""

import ast
import copy
import json
import math
from pathlib import Path
from types import SimpleNamespace
import unittest
from unittest.mock import Mock

import numpy as np

from test_animation_sources import load_sources_module
import test_native_hierarchy_layout as hierarchy_tests
from test_numeric_animation import Package


def load_functions():
    """Load the production schema and matrix guards without importing bpy or invoking the command-line importer."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    required = {"_construction_version", "_clearcoat_declared", "_clearcoat_limitation", "_clearcoat_layer_projection", "PackageError", "_evaluation_version", "_armature_static_bounds", "_armature_static_manifest",
                "_verify_armature_static_matrix", "_verify_armature_evaluated_root", "_verify_armature_rest_channels"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef))
                and (node.name in required or node.name.startswith("_armature_static_"))]
    if not required.issubset({node.name for node in selected}):
        raise AssertionError("The importer no longer exposes the conditional armature guard functions.")
    namespace, _ = load_sources_module()
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace


def manifest(package=None):
    """Carry distinct factors in a complete version-fourteen hierarchy with exact original source identities."""
    rests = [np.eye(4), np.eye(4)]
    helpers = [np.eye(4), np.eye(4)]
    rests[0][0, 1], rests[0][3, 0], rests[1][3, 1] = .125, 3, -7
    helpers[0][0, 0], helpers[1][3, 2] = -2, 2.5
    minimum = [matrix.ravel().tolist() for matrix in rests]
    helper_minimum = [matrix.ravel().tolist() for matrix in helpers]
    bounds = {"skinIndex": 0, "optionScale": .125, "jointNodeIndices": [1, 0],
              "restMinimum": minimum, "restMaximum": copy.deepcopy(minimum),
              "helperMinimum": helper_minimum, "helperMaximum": copy.deepcopy(helper_minimum)}
    skin = {"name": "same", "joints": [1, 0], "bindMode": "JointLocalIdentity", "inverseBinds": [],
            "staticBounds": bounds}
    result = hierarchy_tests.source_manifest(package)
    result.update(packageVersion=14, root={"optionScale": .125}, skins=[skin])
    return result


class ArmatureStaticBoundsTests(unittest.TestCase):
    """Test carried numeric conditions independently of edit-bone projection or actual Blender RNA storage."""

    def setUp(self):
        """Give every test fresh production function globals and a complete original skin declaration."""
        self.module = load_functions()
        self.source = manifest()
        self.skin = self.source["skins"][0]
        self.bounds = self.skin["staticBounds"]

    def read_bounds(self, source=None, skin=None, index=0):
        """Validate the exact supplied skin object against its owning manifest, without copying that identity."""
        source = self.source if source is None else source
        return self.module["_armature_static_bounds"](source, index, source["skins"][index] if skin is None else skin)

    def verify(self, matrix, joint=0, helper=False):
        """Feed a column-vector matrix readback to the production row-vector envelope comparison."""
        return self.module["_verify_armature_static_matrix"](self.bounds, joint, matrix, helper)

    def matrix(self, joint=0, helper=False):
        """Represent stored Float32 mathutils rows; this stand-in does not simulate Blender's bone construction."""
        key = "helperMinimum" if helper else "restMinimum"
        return np.asarray(self.bounds[key][joint], dtype="<f4").reshape(4, 4).T.copy()

    def test_absent_or_null_field_preserves_legacy_path_before_new_validation(self):
        """An undeclared condition must not add version, source association or scale requirements to older skins."""
        guard = self.module["_armature_static_bounds"]
        self.assertIsNone(guard({}, -99, {}))
        self.assertIsNone(guard({"packageVersion": 2}, 42, {"staticBounds": None}))
        for version in range(2, 14):
            for skin in ({}, {"staticBounds": None}):
                with self.subTest(version=version, skin=skin):
                    self.assertIsNone(guard({"packageVersion": version}, -99, skin))

    def test_nonnull_bounds_require_a_supported_guarded_version(self):
        """Older importers cannot silently ignore a condition, and a future version cannot reuse this protocol."""
        for version in (*range(2, 14), 18, True):
            source = manifest()
            source["packageVersion"] = version
            with self.subTest(version=version), self.assertRaises(self.module["PackageError"]):
                self.read_bounds(source)
            with self.subTest(manifest_version=version), self.assertRaises(self.module["PackageError"]):
                self.module["_armature_static_manifest"](source)
        for version in (18, True):
            source = manifest()
            source["packageVersion"] = version
            with self.subTest(future_version=version), self.assertRaises(self.module["PackageError"]):
                self.module["_check_manifest"](source)

    def test_version_fourteen_requires_complete_bounds_for_every_original_skin(self):
        """The full importer gate rejects missing or malformed later skins before any scene data is created."""
        complete = manifest()
        second = copy.deepcopy(complete["skins"][0])
        second["staticBounds"]["skinIndex"] = 1
        complete["skins"].append(second)
        self.module["_check_manifest"](complete)
        original = copy.deepcopy(complete)
        self.module["_armature_static_manifest"](complete)
        self.assertEqual(original, complete)
        mutations = [lambda value: value.pop("skins"),
                     lambda value: value.update(skins=None),
                     lambda value: value.update(skins=[]),
                     lambda value: value["skins"].__setitem__(1, None),
                     lambda value: value["skins"][1].pop("staticBounds"),
                     lambda value: value["skins"][1].update(staticBounds=None),
                     lambda value: value["skins"][1]["staticBounds"].update(skinIndex=0),
                     lambda value: value["skins"][1]["staticBounds"]["restMaximum"][0].__setitem__(0, math.inf)]
        for index, mutate in enumerate(mutations):
            source = copy.deepcopy(complete)
            mutate(source)
            with self.subTest(case=index), self.assertRaises(self.module["PackageError"]):
                self.module["_check_manifest"](source)
        for absent in (True, False):
            source = manifest()
            if absent:
                source["skins"][0].pop("staticBounds")
            else:
                source["skins"][0]["staticBounds"] = None
            with self.subTest(absent=absent), self.assertRaises(self.module["PackageError"]):
                self.read_bounds(source)

    def test_measured_root_requires_version_sixteen_and_identical_complete_skin_measurements(self):
        """The additive protocol accepts exact stored roots and rejects missing, coerced or differing skin claims."""
        source = manifest()
        source["packageVersion"] = 16
        root = np.eye(4).ravel().tolist()
        source["skins"][0]["staticBounds"]["evaluatedRoot"] = root
        second = copy.deepcopy(source["skins"][0])
        second["staticBounds"]["skinIndex"] = 1
        source["skins"].append(second)
        self.module["_check_manifest"](source)
        for version in (14, 15):
            old = copy.deepcopy(source)
            old["packageVersion"] = version
            for value in (root, None):
                old["skins"][0]["staticBounds"]["evaluatedRoot"] = value
                with self.subTest(version=version, value=value), self.assertRaises(self.module["PackageError"]):
                    self.module["_armature_static_manifest"](old)
        mutations = [lambda b: b.pop("evaluatedRoot"), lambda b: b.update(evaluatedRoot=None),
                     lambda b: b.update(evaluatedRoot=root[:15]),
                     lambda b: b["evaluatedRoot"].__setitem__(0, True),
                     lambda b: b["evaluatedRoot"].__setitem__(0, 1 + 2 ** -30),
                     lambda b: b["evaluatedRoot"].__setitem__(0, math.inf),
                     lambda b: b["evaluatedRoot"].__setitem__(3, .25),
                     lambda b: b["evaluatedRoot"].__setitem__(1, -0.0),
                     lambda b: b["evaluatedRoot"].__setitem__(0, float(np.nextafter(np.float32(1), np.float32(2))))]
        for index, mutate in enumerate(mutations):
            candidate = copy.deepcopy(source)
            mutate(candidate["skins"][1]["staticBounds"])
            with self.subTest(case=index), self.assertRaises(self.module["PackageError"]):
                self.module["_check_manifest"](candidate)

    def test_actual_evaluated_root_matches_every_measured_float32_bit(self):
        """Final native root readback cannot differ by one ULP or a zero sign before hierarchy construction."""
        self.source["packageVersion"] = 16
        root = np.eye(4).ravel().tolist()
        root[1], root[12] = -0.0, 3.5
        self.bounds["evaluatedRoot"] = root
        # The package's NumberWriter deliberately spells the signed zero as -0.0.
        encoded = json.dumps(self.source)
        self.assertIn("-0.0", encoded)
        decoded = self.module["_parse_manifest_text"](encoded)
        self.assertEqual(-1, math.copysign(1, decoded["skins"][0]["staticBounds"]["evaluatedRoot"][1]))
        actual = np.asarray(root, dtype="<f4").reshape(4, 4).T.copy()
        verify = self.module["_verify_armature_evaluated_root"]
        verify(decoded, actual)
        for lane in range(16):
            changed = actual.copy()
            row, column = lane % 4, lane // 4
            changed[row, column] = np.nextafter(changed[row, column], np.float32(math.inf))
            with self.subTest(lane=lane), self.assertRaises(self.module["PackageError"]):
                verify(self.source, changed)
        actual[1, 0] = 0.0
        with self.assertRaises(self.module["PackageError"]):
            verify(self.source, actual)

    def channel_context(self):
        """Keep distinct full runtime channels in original reordered skin slots, with evaluated readback doubles."""
        self.source["packageVersion"] = 17
        self.bounds["evaluatedRoot"] = np.eye(4).ravel().tolist()
        channels = [np.eye(4, dtype="<f4"), np.eye(4, dtype="<f4")]
        channels[0][0, 3], channels[1][3, 1], channels[1][1, 0] = 9, .125, -0.0
        self.bounds["restChannels"] = [matrix.T.ravel().tolist() for matrix in channels]
        bones = {name: SimpleNamespace(matrix_channel=matrix) for name, matrix in zip(("second", "first"), channels)}
        obj = SimpleNamespace(evaluated_get=Mock(return_value=SimpleNamespace(pose=SimpleNamespace(bones=bones))))
        self.module["bpy"].context.view_layer = SimpleNamespace(update=Mock())
        self.module["bpy"].context.evaluated_depsgraph_get = lambda: "graph"
        return SimpleNamespace(manifest=self.source, armatures={0: (obj, ["second", "first"])}, package=Package())

    def test_rest_channels_require_version_seventeen_and_complete_exact_runtime_lanes(self):
        """Every skin needs all full Float32 channels; older versions may not silently ignore even a null claim."""
        self.channel_context()
        self.module["_check_manifest"](self.source)
        for version in (14, 15, 16):
            for value in (None, self.bounds["restChannels"]):
                source = copy.deepcopy(self.source)
                source["packageVersion"] = version
                if version < 16:
                    source["skins"][0]["staticBounds"].pop("evaluatedRoot")
                source["skins"][0]["staticBounds"]["restChannels"] = value
                with self.subTest(version=version, value=value), self.assertRaises(self.module["PackageError"]):
                    self.module["_check_manifest"](source)
        mutations = [lambda b: b.pop("restChannels"), lambda b: b.update(restChannels=None),
                     lambda b: b["restChannels"].pop(), lambda b: b["restChannels"].__setitem__(0, [0] * 15),
                     lambda b: b["restChannels"][0].__setitem__(0, True),
                     lambda b: b["restChannels"][0].__setitem__(0, math.inf),
                     lambda b: b["restChannels"][0].__setitem__(0, 1 + 2 ** -30)]
        second = copy.deepcopy(self.skin)
        second["staticBounds"]["skinIndex"] = 1
        self.source["skins"].append(second)
        self.module["_check_manifest"](self.source)
        for index, mutate in enumerate(mutations):
            source = copy.deepcopy(self.source)
            mutate(source["skins"][1]["staticBounds"])
            with self.subTest(case=index), self.assertRaises(self.module["PackageError"]):
                self.module["_check_manifest"](source)

    def test_actual_rest_channel_checks_every_bit_and_original_skin_joint_order(self):
        """A changed border, signed zero, joint order or missing armature fails the actual evaluated guard."""
        ctx = self.channel_context()
        verify = self.module["_verify_armature_rest_channels"]
        verify(ctx)
        obj, names = ctx.armatures[0]
        obj.evaluated_get.assert_called_once_with("graph")
        matrix = obj.evaluated_get.return_value.pose.bones[names[0]].matrix_channel
        for lane in range(16):
            row, column = lane % 4, lane // 4
            original = matrix[row, column]
            matrix[row, column] = np.nextafter(original, np.float32(math.inf))
            with self.subTest(lane=lane), self.assertRaises(self.module["PackageError"]):
                verify(ctx)
            matrix[row, column] = original
        names.reverse()
        with self.assertRaises(self.module["PackageError"]):
            verify(ctx)
        names.reverse()
        second = obj.evaluated_get.return_value.pose.bones[names[1]].matrix_channel
        second[1, 0] = 0.0
        with self.assertRaises(self.module["PackageError"]):
            verify(ctx)
        ctx.armatures.clear()
        with self.assertRaises(self.module["PackageError"]):
            verify(ctx)
        for version in (14, 15, 16):
            verify(SimpleNamespace(manifest={"packageVersion": version}))

    def test_build_checks_rest_channels_before_creating_any_animation(self):
        """The real build coordinator reaches the complete rest graph guard before the first action factory."""
        ctx = self.channel_context()
        self.module["bpy"].app = SimpleNamespace(version=(5, 1, 1))
        events = []
        steps = ("_clear_scene", "_apply_scene_settings", "_make_materials", "_make_meshes", "_make_objects",
                 "_make_armatures", "_bind_all", "_apply_billboards", "_apply_reflected_faces",
                 "_make_layer_collections", "_attach_native_states", "_apply_document_metadata",
                 "_make_animations", "_verify_bind_projections")
        for name in steps:
            self.module[name] = lambda *_args, name=name: events.append(name)
        self.module.update(_animation_prepare=lambda *_: [], _make_root=lambda _: None, _load_images=lambda _: [])
        self.module["_build"](ctx)
        self.assertIn("_make_animations", events)
        events.clear()
        self.bounds["restChannels"][0][12] = 10
        with self.assertRaisesRegex(self.module["PackageError"], "rest channel differs"):
            self.module["_build"](ctx)
        self.assertIn("_make_armatures", events)
        self.assertIn("_apply_document_metadata", events)
        self.assertNotIn("_make_animations", events)

    def test_static_protocol_inherits_explicit_layout_and_zero_clip_rules(self):
        """A zero-clip version fourteen package still needs evaluation four, selected nodes and all hierarchy bounds."""
        original = copy.deepcopy(self.source)
        self.module["_check_manifest"](self.source)
        package = Package()
        context = hierarchy_tests.NativeHierarchyLayoutTests.object_context(self, self.source, package)
        self.assertEqual([], context.animations)
        self.assertEqual(frozenset((0,)), self.module["_animation_native_layout"](self.source))
        parent, child = [record.object for record in context.nodes]
        self.assertEqual((0, 0, 0), parent.location)
        self.assertEqual((3, 4, 5), child.location)
        np.testing.assert_array_equal(parent.matrix_parent_inverse.astype("<f4").T.ravel().view("<u4"),
                                      np.asarray(self.source["nodes"][0]["localMatrix"], dtype="<f4").view("<u4"))
        self.module["_make_animations"](context)
        self.assertEqual([], self.module["bpy"].data.actions)
        self.assertEqual(0, package.opens)
        self.assertEqual(original, self.source)
        mutations = [lambda value: value.update(evaluationVersion=3),
                     lambda value: value.pop("evaluationVersion"),
                     lambda value: value["nodes"][0].pop("directMatrix"),
                     lambda value: value["nodes"][0].update(directMatrix=False),
                     lambda value: value.update(fidelity=value["fidelity"][:1]),
                     lambda value: value.update(animationSources=[]),
                     lambda value: value.update(animationCount=1)]
        for index, mutate in enumerate(mutations):
            source = manifest()
            mutate(source)
            with self.subTest(case=index), self.assertRaises(self.module["PackageError"]):
                self.module["_check_manifest"](source)

    def test_original_clip_metadata_persists_with_reordered_numeric_outputs(self):
        """Version fourteen retains duplicate-name source identities and metadata independently of executable order."""
        package = Package()
        source = manifest(package)
        for index in range(2):
            metadata = {"original": index, "bits": [-2147483648, 1, 1065353216], "text": "kept\r\n"}
            source["animationSources"][index]["metadata"] = copy.deepcopy(metadata)
            source["animations"][index]["metadata"] = copy.deepcopy(metadata)
        source["animations"].reverse()
        source["animationSources"][0]["outputAnimationIndex"] = 1
        source["animationSources"][1]["outputAnimationIndex"] = 0
        source = self.module["_parse_manifest_text"](json.dumps(source))
        self.module["_check_manifest"](source)
        context = hierarchy_tests.NativeHierarchyLayoutTests.object_context(self, source, package)
        self.assertEqual([1, 0], [entry["sourceIndex"] for entry in context.animations])
        self.module["_apply_document_metadata"](context)
        scene = self.module["bpy"].context.scene
        self.assertEqual(14, scene["mt_package_version"])
        before = scene["mt_animation_sources"]
        self.module["_make_animations"](context)
        self.assertEqual(before, scene["mt_animation_sources"])
        self.assertEqual(4, len(self.module["bpy"].data.actions))
        self.assertEqual({0, 1}, {action["mt_animation_index"] for action in self.module["bpy"].data.actions})
        saved = json.loads(before)
        self.assertEqual([0, 1], [entry["sourceIndex"] for entry in saved])
        self.assertEqual([1, 0], [entry["outputAnimationIndex"] for entry in saved])
        self.assertEqual(["same", "same"], [entry["name"] for entry in saved])
        self.assertEqual([-2147483648, 1, 1065353216], saved[0]["metadata"]["bits"])
        self.assertEqual("kept\r\n", saved[1]["metadata"]["text"])
        source["animationSources"][1]["outputAnimationIndex"] = 1
        with self.assertRaises(self.module["PackageError"]):
            self.module["_check_manifest"](source)

    def test_complete_schema_retains_exact_owner_order_and_both_factor_families(self):
        """The accepted dictionary is the supplied conditional declaration, including all sixteen stored lanes."""
        original = copy.deepcopy(self.source)
        self.assertIs(self.bounds, self.read_bounds())
        for helper in (False, True):
            for joint in range(2):
                with self.subTest(helper=helper, joint=joint):
                    self.verify(self.matrix(joint, helper), joint, helper)
        self.assertEqual(original, self.source)
        with self.assertRaises(self.module["PackageError"]):
            self.verify(self.matrix(0, False), 0, True)
        with self.assertRaises(self.module["PackageError"]):
            self.verify(self.matrix(1), 0)

    def test_closed_bounds_accept_both_endpoints_and_reject_adjacent_stored_values(self):
        """Boundary ownership is exact and comparison transposes actual matrix rows into source row-vector order."""
        for helper in (False, True):
            lower = "helperMinimum" if helper else "restMinimum"
            upper = "helperMaximum" if helper else "restMaximum"
            self.bounds[lower][0][12], self.bounds[upper][0][12] = -.25, .5
            self.assertIs(self.bounds, self.read_bounds())
            for value in (-.25, 0, .5):
                matrix = self.matrix(0, helper)
                matrix[0, 3] = value
                self.verify(matrix, helper=helper)
            for value in (np.nextafter(np.float32(-.25), np.float32(-np.inf)),
                          np.nextafter(np.float32(.5), np.float32(np.inf))):
                matrix = self.matrix(0, helper)
                matrix[0, 3] = value
                with self.subTest(helper=helper, value=value), self.assertRaises(self.module["PackageError"]):
                    self.verify(matrix, helper=helper)

    def test_every_stored_lane_is_checked_without_normalization_or_tolerance(self):
        """A single next-Float32 change fails in every lane of both palettes, including the exact affine border."""
        for helper in (False, True):
            for joint in range(2):
                for lane in range(16):
                    matrix = self.matrix(joint, helper)
                    row, column = lane % 4, lane // 4
                    matrix[row, column] = np.nextafter(matrix[row, column], np.float32(np.inf))
                    with self.subTest(helper=helper, joint=joint, lane=lane), self.assertRaises(self.module["PackageError"]):
                        self.verify(matrix, joint, helper)

    def test_stored_readback_requires_finite_float32_affine_values(self):
        """Invalid stored images cannot pass merely because wide intervals might contain their double values."""
        self.bounds["restMinimum"][0][0], self.bounds["restMaximum"][0][0] = -2, 2
        self.assertIs(self.bounds, self.read_bounds())
        for value in (math.nan, math.inf, -math.inf, 1 + 2 ** -30):
            matrix = self.matrix().astype(np.float64)
            matrix[0, 0] = value
            with self.subTest(value=value), self.assertRaises(self.module["PackageError"]):
                self.verify(matrix)
        matrix = self.matrix()
        matrix[3, 0] = np.float32(.125)
        with self.assertRaises(self.module["PackageError"]):
            self.verify(matrix)
        for shape in ((3, 4), (4, 3)):
            with self.subTest(shape=shape), self.assertRaises(self.module["PackageError"]):
                self.verify(np.zeros(shape, dtype="<f4"))

    def test_source_index_scale_version_and_joint_identity_are_exact(self):
        """Equivalent copies, Boolean indices and reordered palettes cannot acquire the original condition."""
        mutations = [lambda value: value.update(evaluationVersion=3),
                     lambda value: value.update(evaluationVersion=True),
                     lambda value: value["root"].update(optionScale=math.nextafter(.125, math.inf)),
                     lambda value: value["root"].update(optionScale=True),
                     lambda value: value.pop("root"),
                     lambda value: value["skins"][0]["staticBounds"].update(skinIndex=1),
                     lambda value: value["skins"][0]["staticBounds"].update(skinIndex=False),
                     lambda value: value["skins"][0]["staticBounds"].update(optionScale=0),
                     lambda value: value["skins"][0]["staticBounds"].update(optionScale=math.inf),
                     lambda value: value["skins"][0]["staticBounds"].update(optionScale=True),
                     lambda value: value["skins"][0]["staticBounds"].update(jointNodeIndices=[0, 1]),
                     lambda value: value["skins"][0]["staticBounds"].update(jointNodeIndices=[1, False]),
                     lambda value: value["skins"][0].update(joints=[1, 1]),
                     lambda value: value["skins"][0].update(joints=[1, 2]),
                     lambda value: value["skins"][0].update(joints=[1, False]),
                     lambda value: value.update(nodes=[])]
        for index, mutate in enumerate(mutations):
            source = manifest()
            mutate(source)
            with self.subTest(case=index), self.assertRaises(self.module["PackageError"]):
                self.read_bounds(source)
        with self.assertRaises(self.module["PackageError"]):
            self.read_bounds(skin=copy.deepcopy(self.skin))
        with self.assertRaises(self.module["PackageError"]):
            self.module["_armature_static_bounds"](self.source, True, self.skin)

    def test_all_four_palettes_require_complete_finite_ordered_stored_domains(self):
        """Every palette checks shape, endpoint type, order, Float32 image and exact affine border independently."""
        keys = ("restMinimum", "restMaximum", "helperMinimum", "helperMaximum")
        for key in keys:
            mutations = [lambda bounds: bounds.pop(key),
                         lambda bounds: bounds.update({key: None}),
                         lambda bounds: bounds.update({key: []}),
                         lambda bounds: bounds[key].__setitem__(0, None),
                         lambda bounds: bounds[key].__setitem__(0, [0] * 15),
                         lambda bounds: bounds[key][0].__setitem__(0, True),
                         lambda bounds: bounds[key][0].__setitem__(0, "1"),
                         lambda bounds: bounds[key][0].__setitem__(0, math.nan),
                         lambda bounds: bounds[key][0].__setitem__(0, math.inf),
                         lambda bounds: bounds[key][0].__setitem__(0, float(np.finfo(np.float32).max) * 2),
                         lambda bounds: bounds[key][0].__setitem__(3, .125),
                         lambda bounds: bounds[key][0].__setitem__(15, 0)]
            for index, mutate in enumerate(mutations):
                source = manifest()
                mutate(source["skins"][0]["staticBounds"])
                with self.subTest(palette=key, case=index), self.assertRaises(self.module["PackageError"]):
                    self.read_bounds(source)
        for prefix in ("rest", "helper"):
            for low, high in ((2, 1), (1 + 2 ** -25, 1 + 3 * 2 ** -25)):
                source = manifest()
                bounds = source["skins"][0]["staticBounds"]
                bounds[prefix + "Minimum"][0][0], bounds[prefix + "Maximum"][0][0] = low, high
                with self.subTest(palette=prefix, low=low, high=high), self.assertRaises(self.module["PackageError"]):
                    self.read_bounds(source)

    def test_condition_and_joint_count_have_bounded_nonempty_structure(self):
        """Present conditions must be dictionaries and joint palettes cannot be empty or exceed the declared cap."""
        for declaration in (False, [], 1, "bounds"):
            source = manifest()
            source["skins"][0]["staticBounds"] = declaration
            with self.subTest(declaration=declaration), self.assertRaises(self.module["PackageError"]):
                self.read_bounds(source)
        for count in (0, 65_537):
            source = manifest()
            source["skins"][0]["joints"] = list(range(count))
            source["skins"][0]["staticBounds"]["jointNodeIndices"] = list(range(count))
            with self.subTest(count=count), self.assertRaises(self.module["PackageError"]):
                self.read_bounds(source)


if __name__ == "__main__":
    unittest.main()
