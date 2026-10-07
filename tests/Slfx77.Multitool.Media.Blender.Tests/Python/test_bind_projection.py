# SPDX-License-Identifier: 0BSD
"""Exercise the actual static bind-projection importer path without starting Blender or rendering."""

import ast
import copy
import io
import math
from pathlib import Path
import types
import unittest
import zipfile
from contextlib import closing

import numpy as np


def _load_functions():
    """Load only source definitions used by the recipe and runtime guard, with an explicit mocked Blender surface."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    wanted = {"_construction_version", "_clearcoat_declared", "_clearcoat_limitation", "_clearcoat_layer_projection", "Package", "PackageError", "_read_bind_projection", "_skin_joint_plan", "_row_major_array",
              "_to_matrix", "_from_matrix", "_is_rigid", "_rigid_part", "_measure_bind_projection",
              "_verify_bind_projections", "_check_manifest", "_evaluation_version", "_reflection_rule", "_summary", "_animation_visibility_rest",
              "_source_transmission_declared", "_animation_sources_validate",
              "_animation_native_layout", "_animation_hierarchy_bounds", "_animation_normal_manifest"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef))
                and (node.name in wanted or node.name.startswith("_projection_"))]
    if not wanted.issubset({node.name for node in selected}):
        raise AssertionError("The importer no longer exposes the expected bind-projection functions.")
    namespace = {
        "np": np, "math": math, "zipfile": zipfile, "closing": closing,
        "os": types.SimpleNamespace(path=types.SimpleNamespace(basename=lambda p: p)),
        "F32": np.dtype("<f4"), "I32": np.dtype("<i4"),
        "COMPONENT_DTYPES": {"Float32": np.dtype("<f4"), "Int32": np.dtype("<i4")},
        "PACKAGE_VERSION": 2, "BIND_PROJECTION_PACKAGE_VERSION": 3,
        "LAYER_ROLES": ("Transmission",),
        "RIGID_BIND_TOLERANCE": 0.0, "BIND_PROJECTION_TOLERANCE": 1e-5,
        "BIND_PROJECTION_BATCH_VERTICES": 4096, "BIND_PROJECTION_BATCH_BYTES": 1024 * 1024,
        "BIND_PROJECTION_MAXIMUM_JOINTS": 65536, "SKIN_BIND_MODES": ("InverseBind", "JointLocalIdentity"),
        "Matrix": lambda rows: np.asarray(rows, dtype=np.float32),
        "_enum": lambda value, choices, default=None, what=None: default if value is None else value,
        "_optional_int": lambda value, default=None: default if value is None else int(value),
        "_stream_path": lambda stream, what: stream["path"],
        "_is_identity": lambda matrix: np.array_equal(matrix, np.eye(4)),
        "_set_prop": lambda owner, name, value: owner.__setitem__(name, value),
        "_progress": lambda value: None,
        "bpy": types.SimpleNamespace(
            context=types.SimpleNamespace(view_layer=types.SimpleNamespace(update=lambda: None),
                                          evaluated_depsgraph_get=lambda: object()),
            app=types.SimpleNamespace(version_string="mock")),
    }
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace


def _matrix(matrix):
    """Serialize a column-vector test matrix in the package's row-vector order."""
    return [float(value) for value in np.asarray(matrix).T.ravel()]


def _context():
    """Create a near-rigid inverse bind with an explicit approved rest and source-world recipe."""
    identity = _matrix(np.eye(4))
    inverse_bind = np.eye(4)
    inverse_bind[0, 0] += 2 ** -22
    projection = {"restMatrices": [identity], "jointWorldMatrices": [identity],
                  "maximumErrorMeters": 0.000001, "maximumAllowedErrorMeters": 0.0005}
    skin = {"joints": [0], "inverseBinds": [_matrix(inverse_bind)], "bindMode": "InverseBind",
            "bindProjection": projection}
    row = {"target": {"kind": "Skin", "index": 0}, "featureId": "bind", "pending": False,
           "outcome": "Approximated", "reasonCode": "bind-rigid-projected", "description": "Static projection.",
           "boundsDomain": "position", "boundsUnit": "m", "maximumError": 0.0005, "observedError": 0.000001}
    manifest = {"packageVersion": 3, "nodes": [{"localMatrix": identity, "skin": 0}], "skins": [skin],
                "root": {"matrix": identity, "optionScale": 1}, "fidelity": [row]}
    return types.SimpleNamespace(manifest=manifest, nodes=[types.SimpleNamespace(child_inverse=np.eye(4), world=np.eye(4))],
                                 bind_projections={}, bind_projection_errors=[], bind_projection_worlds=None,
                                 root={}, armatures={0: ({}, ["joint"])}, primitive_objects=[], geometry={})


class _Package:
    """Supply checked test streams while recording each bounded read and ownership close."""

    def __init__(self, arrays):
        """Retain small immutable fixture arrays and read receipts."""
        self.arrays = arrays
        self.read_sizes = []
        self.closed = 0

    def open_stream(self, stream, component_type, components, count, what):
        """Create a fresh sequential cursor matching the production package contract."""
        owner = self

        class Cursor(io.BytesIO):
            """Record lifetime and requested size without retaining runtime geometry."""

            def read(self, size=-1):
                """Reject unbounded reads and retain requested batch sizes."""
                if size < 0:
                    raise AssertionError("Projection requested an unbounded stream read.")
                owner.read_sizes.append(size)
                return super().read(size)

            def close(self):
                """Count the once-only cursor close."""
                if not self.closed:
                    owner.closed += 1
                super().close()

        dtype = "<i4" if component_type == "Int32" else "<f4"
        array = np.asarray(self.arrays[stream], dtype=dtype)
        if array.shape != (count, components):
            raise AssertionError("Mismatched test fixture domain: " + what)
        return Cursor(array.tobytes())


class _Evaluated:
    """Represent evaluated Blender geometry and confirm temporary mesh retirement."""

    def __init__(self, positions, world=None):
        """Keep only the test positions and an optional nonidentity evaluated object world matrix."""
        self.matrix_world = np.eye(4) if world is None else world
        self.mesh = types.SimpleNamespace(vertices=[types.SimpleNamespace(co=point) for point in positions])
        self.cleared = 0

    def to_mesh(self):
        """Supply the mock evaluated mesh."""
        return self.mesh

    def to_mesh_clear(self):
        """Record release after success or failure."""
        self.cleared += 1


class BindProjectionTests(unittest.TestCase):
    """Check protocol admission, unchanged legacy choices, bounded source math and pre-save evaluated output checks."""

    def setUp(self):
        """Provide isolated actual function globals and an independent recipe for every case."""
        self.module = _load_functions()
        self.context = _context()
        self.skin = self.context.manifest["skins"][0]

    def test_recipe_uses_supplied_rest_and_keeps_only_parent_compensation(self):
        """A supplied rest never invokes Python projection and a nonidentity parent residual still receives its helper."""
        def forbidden_projection(value):
            """Fail if the recipe path silently runs an independent Gram-Schmidt algorithm."""
            raise AssertionError("Projected rest must come from the package.")

        self.module["_rigid_part"] = forbidden_projection
        plan = self.module["_skin_joint_plan"](self.context, 0, self.skin)[3]
        self.assertEqual("approximatedRigid", plan[0][2])
        np.testing.assert_array_equal(np.eye(4), plan[0][0])
        self.assertIsNone(plan[0][1])
        self.context.nodes[0].child_inverse[0, 1] = 0.25
        plan = self.module["_skin_joint_plan"](self.context, 0, self.skin)[3]
        np.testing.assert_array_equal(np.eye(4), plan[0][1])
        self.assertNotEqual(1.0, self.skin["inverseBinds"][0][0])

    def test_legacy_exact_gate_and_helper_route_remain_unchanged(self):
        """Absent projection leaves both the exact identity and the previous near-rigid helper path intact."""
        self.skin.pop("bindProjection")
        plan = self.module["_skin_joint_plan"](self.context, 0, self.skin)[3]
        self.assertEqual("helper", plan[0][2])
        self.skin["inverseBinds"] = [_matrix(np.eye(4))]
        plan = self.module["_skin_joint_plan"](self.context, 0, self.skin)[3]
        self.assertEqual("rigid", plan[0][2])
        self.assertIsNone(plan[0][1])
        self.assertEqual({}, self.context.bind_projections)

    def test_projection_requires_version_three_and_old_packages_remain_version_two(self):
        """A v2 importer cannot silently ignore the new skin behavior; v3 without the behavior is also rejected."""
        check = self.module["_check_manifest"]
        check(self.context.manifest)
        for version in (2, 1, 4, True, None):
            with self.subTest(version=version):
                self.assertRaises(self.module["PackageError"], check, {**self.context.manifest, "packageVersion": version})
        self.assertRaises(self.module["PackageError"], check, {"packageVersion": 3, "skins": []})
        check({"packageVersion": 2, "skins": []})

    def test_missing_tampered_or_stale_projection_is_rejected(self):
        """Malformed matrices, changed source worlds, inflated bounds and missing fidelity cannot enter the approximation path."""
        changes = [
            ("restMatrices", []), ("restMatrices", [[0] * 16]),
            ("restMatrices", [[float("nan")] * 16]),
            ("restMatrices", [_matrix(np.diag([-1, 1, 1, 1]))]),
            ("restMatrices", [_matrix(np.diag([2, 1, 1, 1]))]),
            ("jointWorldMatrices", []),
            ("jointWorldMatrices", [_matrix(np.diag([2, 1, 1, 1]))]),
            ("maximumErrorMeters", None), ("maximumErrorMeters", True),
            ("maximumErrorMeters", 0.001), ("maximumAllowedErrorMeters", 0.5),
        ]
        for name, value in changes:
            with self.subTest(name=name, value=value):
                context = _context()
                skin = context.manifest["skins"][0]
                skin["bindProjection"][name] = value
                self.assertRaises(self.module["PackageError"], self.module["_skin_joint_plan"], context, 0, skin)
        self.context.manifest["fidelity"] = []
        self.assertRaises(self.module["PackageError"], self.module["_skin_joint_plan"], self.context, 0, self.skin)
        for name, value in (("reasonCode", "bind-rigid"), ("observedError", 0.0)):
            with self.subTest(fidelity=name):
                context = _context()
                context.manifest["fidelity"][0][name] = value
                self.assertRaises(self.module["PackageError"], self.module["_skin_joint_plan"],
                                  context, 0, context.manifest["skins"][0])

    def test_reference_keeps_original_weight_sum_and_applies_world_and_root_once(self):
        """Expected positions retain source weight sums and full affine node worlds, independently of Blender normalization."""
        transform = np.eye(4)
        transform[0, 0] = 2
        transform[0, 3] = 10
        root = np.eye(4)
        root[:3, :3] *= 0.01
        root[0, 3] = 3
        result = self.module["_projection_expected_positions"](
            np.array([[1, 0, 0]]), np.array([[0, 0]], dtype=np.int32),
            np.array([[0.125, 0.125]], dtype=np.float32), np.array([transform]), root)
        np.testing.assert_allclose([[3.03, 0, 0]], result, rtol=0, atol=1e-15)
        self.assertRaises(self.module["PackageError"], self.module["_projection_expected_positions"],
                          np.array([[1, 0, 0]]), np.array([[0, 0]]), np.array([[0.75, 0.5]]),
                          np.array([transform]), root)

    def _instance(self, actual_delta=0.0, count=10):
        """Create an actual guard input with streaming source weights and explicitly expected evaluated positions."""
        self.module["_skin_joint_plan"](self.context, 0, self.skin)
        positions = np.tile(np.array([[1, 0, 0]], dtype=np.float32), (count, 1))
        geometry = types.SimpleNamespace(label="fixture primitive", vertex_count=count, positions=positions,
                                         representatives=np.arange(count), vertex_to_blender=np.arange(count))
        primitive = {"influences": {"influencesPerVertex": 1, "joints": "joints", "weights": "weights"}}
        self.context.manifest["meshes"] = [{"primitives": [primitive]}]
        self.context.geometry[(0, 0)] = geometry
        self.context.package = _Package({"joints": np.zeros((count, 1), dtype=np.int32),
                                         "weights": np.ones((count, 1), dtype=np.float32)})
        actual = positions.astype(np.float64)
        actual[:, 0] += 2 ** -22 + actual_delta
        evaluated = _Evaluated(actual)
        armature = self.context.armatures[0][0]
        obj = types.SimpleNamespace(modifiers=[types.SimpleNamespace(type="ARMATURE", object=armature)],
                                    evaluated_get=lambda graph: evaluated)
        self.context.primitive_objects = [(0, 0, 0, obj)]
        return evaluated, geometry, primitive

    def test_guard_measures_bounded_batches_and_updates_actual_error_after_all_instances(self):
        """Actual runtime error replaces only its observed value; cursors and evaluated geometry are retired."""
        evaluated, _, _ = self._instance(actual_delta=0.0001, count=11)
        self.module["BIND_PROJECTION_BATCH_VERTICES"] = 3
        self.module["_verify_bind_projections"](self.context)
        self.assertEqual(1, evaluated.cleared)
        self.assertEqual(2, self.context.package.closed)
        self.assertLessEqual(max(self.context.package.read_sizes), 12)
        receipt = self.context.bind_projection_errors[0]
        self.assertEqual(0, receipt["skinIndex"])
        self.assertAlmostEqual(0.0001, receipt["maximumErrorMeters"], places=12)
        row = self.context.manifest["fidelity"][0]
        self.assertAlmostEqual(0.0001, row["observedError"], places=12)
        self.assertEqual(0.0005, row["maximumError"])
        self.assertEqual("Approximated", row["outcome"])
        self.assertIn("measured output error", row["description"])
        self.assertEqual(self.context.manifest["fidelity"], self.context.root["mt_fidelity"])

    def test_failed_runtime_guard_releases_geometry_without_publishing_receipts(self):
        """Excess error, nonfinite positions and changed vertex counts cannot leave a successful fidelity result."""
        for failure in ("error", "nonfinite", "count", "morph", "points"):
            with self.subTest(failure=failure):
                self.context = _context()
                self.skin = self.context.manifest["skins"][0]
                evaluated, _, primitive = self._instance(actual_delta=0.001 if failure == "error" else 0.0)
                if failure == "nonfinite":
                    evaluated.mesh.vertices[0].co = (float("nan"), 0, 0)
                elif failure == "count":
                    evaluated.mesh.vertices.pop()
                elif failure == "morph":
                    primitive["morphs"] = [{"form": "relative"}]
                elif failure == "points":
                    primitive["points"] = {"pointCount": 10}
                row_before = copy.deepcopy(self.context.manifest["fidelity"])
                self.assertRaises(self.module["PackageError"], self.module["_verify_bind_projections"], self.context)
                self.assertEqual(0 if failure == "morph" else 1, evaluated.cleared)
                self.assertEqual([], self.context.bind_projection_errors)
                self.assertEqual(row_before, self.context.manifest["fidelity"])

    def test_real_package_batch_open_validates_bytes_before_cursor_creation(self):
        """The bounded stream path checks exact type, stride and zip length without reading an entire payload."""
        buffer = io.BytesIO()
        with zipfile.ZipFile(buffer, "w") as archive:
            archive.writestr("streams/weights.bin", np.array([0.25, 0.75], dtype="<f4").tobytes())
        buffer.seek(0)
        package = self.module["Package"](buffer)
        try:
            stream = {"path": "streams/weights.bin", "componentType": "Float32", "components": 1,
                      "count": 2, "byteStride": 4, "byteLength": 8}
            with package.open_stream(stream, "Float32", 1, 2, "weights") as cursor:
                values = self.module["_projection_read_batch"](cursor, np.dtype("<f4"), 1, 1, "weights")
                np.testing.assert_array_equal([[0.25]], values)
            self.assertRaises(self.module["PackageError"], package.open_stream,
                              {**stream, "byteLength": 12}, "Float32", 1, 2, "weights")
            self.assertRaises(self.module["PackageError"], package.open_stream,
                              {**stream, "count": 3, "byteLength": 12}, "Float32", 1, 3, "weights")
        finally:
            package.close()


if __name__ == "__main__":
    unittest.main()
