# SPDX-License-Identifier: 0BSD
"""Check the actual optional static direct-parent operand admission and final comparison."""

import copy
import importlib.util
from pathlib import Path
from types import SimpleNamespace
import unittest

from test_armature_preparation_request import load_functions


class NativeDirectOperandsTests(unittest.TestCase):
    """No Blender launch or inference of animation fidelity from static operands."""

    @classmethod
    def setUpClass(cls):
        directory = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python"
        spec = importlib.util.spec_from_file_location("direct_rig_native_tested", directory / "direct_rig_native.py")
        cls.module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(cls.module)
        cls.model = load_functions()["model"]

    def payload(self):
        return {"version": 1, "profile": "FULL_LOCAL_UNCONNECTED",
                "localMatrices": [[1., 0., 0., 0., 0., 1., 0., 0., 0., 0., 1., 0., 2., 3., 4., 1.]],
                "lengths": [1.]}

    def test_optional_legacy_and_exact_stored_inputs(self):
        self.module.validate(self.model, None, 1)
        self.module.validate(self.model, self.payload(), 1)

    def test_rejects_unsupported_profile_shape_and_storage(self):
        changes = (("version", True), ("version", 2), ("profile", "FULL"),
                   ("localMatrices", []), ("lengths", [0]), ("lengths", [1e-50]))
        for key, value in changes:
            with self.subTest(key=key, value=value):
                payload = self.payload()
                payload[key] = value
                with self.assertRaises(self.model.PackageError):
                    self.module.validate(self.model, payload, 1)
        payload = self.payload()
        payload["localMatrices"][0][12] = 1e60
        with self.assertRaises(self.model.PackageError):
            self.module.validate(self.model, payload, 1)

    def test_final_native_comparison_refuses_changed_operand(self):
        matrix = SimpleNamespace()
        bone = SimpleNamespace(inherit_scale="FULL", use_inherit_rotation=True, use_local_location=True,
                               use_connect=False, bbone_segments=1, matrix=SimpleNamespace(to_4x4=lambda: matrix),
                               head=(2., 3., 4.), length=1.)
        model = SimpleNamespace(**vars(self.model),
                                _matrix_to_row_major=lambda value: self.payload()["localMatrices"][0])
        self.module.verify(model, [bone], self.payload())
        self.assertEqual(bone.head, matrix.translation)
        changed = copy.deepcopy(self.payload())
        changed["localMatrices"][0][12] = 3.
        with self.assertRaises(self.model.PackageError):
            self.module.verify(model, [bone], changed)

    def test_capture_refuses_other_native_parenting_modes(self):
        base = dict(inherit_scale="FULL", use_inherit_rotation=True, use_local_location=True,
                    use_connect=False, bbone_segments=1)
        for field, value in (("inherit_scale", "NONE"), ("use_inherit_rotation", False),
                             ("use_local_location", False), ("use_connect", True), ("bbone_segments", 2)):
            with self.subTest(field=field):
                bone = SimpleNamespace(**(base | {field: value}))
                with self.assertRaises(self.model.PackageError):
                    self.module.capture(self.model, [bone])

    def test_g9_transport_is_compared_as_stored_float32(self):
        import numpy as np
        payload = self.payload()
        payload["localMatrices"][0][12] = 0.939372718
        payload["lengths"][0] = 0.342897743
        decoded = self.module.validate(self.model, payload, 1)
        self.assertEqual(float(np.float32(0.939372718)), decoded["localMatrices"][0][12])
        self.assertEqual(float(np.float32(0.342897743)), decoded["lengths"][0])

    def test_optional_root_keeps_legacy_packages_on_existing_root_check(self):
        self.assertIsNone(self.module.validate_root(self.model, None))
        # An absent measured root must not attempt a native read or invent an observation.
        self.module.verify_root(self.model, None, None)

    def test_root_g9_values_retain_exact_float32_and_negative_zero(self):
        import numpy as np
        expected = self.payload()["localMatrices"][0]
        expected[0], expected[1] = 0.939372718, -0.0
        actual = [float(np.float32(value)) for value in expected]
        self.assertNotEqual(expected[0], actual[0])
        model = SimpleNamespace(**vars(self.model), _matrix_to_row_major=list)
        self.module.verify_root(model, actual, expected)
        changed = actual.copy()
        changed[1] = 0.0
        with self.assertRaises(model.PackageError):
            self.module.verify_root(model, changed, expected)
        changed = actual.copy()
        changed[0] = float(np.nextafter(np.float32(changed[0]), np.float32(1)))
        with self.assertRaises(model.PackageError):
            self.module.verify_root(model, changed, expected)

    def test_root_refuses_incomplete_nonfinite_and_nonaffine_storage(self):
        for invalid in ([], [0.] * 16, self.payload()["localMatrices"][0][:-1]):
            with self.subTest(value=invalid), self.assertRaises(self.model.PackageError):
                self.module.validate_root(self.model, invalid)
        for value in (float("nan"), float("inf"), 1e60):
            invalid = self.payload()["localMatrices"][0]
            invalid[0] = value
            with self.subTest(value=value), self.assertRaises(self.model.PackageError):
                self.module.validate_root(self.model, invalid)


if __name__ == "__main__":
    unittest.main()
