# SPDX-License-Identifier: 0BSD
"""Exercise conditional stored-factor guards with matrix readback doubles, without executing Blender."""

import ast
import copy
import math
from pathlib import Path
import unittest

import numpy as np


def load_functions():
    """Load the production schema and matrix guards without importing bpy or invoking the command-line importer."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    required = {"PackageError", "_evaluation_version", "_armature_static_bounds", "_verify_armature_static_matrix"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef))
                and (node.name in required or node.name.startswith("_armature_static_"))]
    if not required.issubset({node.name for node in selected}):
        raise AssertionError("The importer no longer exposes the conditional armature guard functions.")
    namespace = {"np": np, "math": math, "F32": np.dtype("<f4")}
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace


def manifest():
    """Create distinct rest/helper factors in reversed source-node order so transposition and ownership matter."""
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
    return {"packageVersion": 13, "evaluationVersion": 4, "root": {"optionScale": .125},
            "nodes": [{"name": "same"}, {"name": "same"}], "skins": [skin]}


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
