# SPDX-License-Identifier: 0BSD
"""Exercise the actual bounded checker with a small native-API double, not native fidelity evidence."""

import importlib.util
from pathlib import Path
from types import SimpleNamespace as NS
import unittest
from unittest.mock import patch


SOURCE = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/measure_bezier_clocks.py"
SPEC = importlib.util.spec_from_file_location("measure_bezier_clocks_tested", SOURCE)
CHECKER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CHECKER)


class Points(list):
    def add(self, count):
        self.extend(NS() for _ in range(count))


class Curve:
    def __init__(self, native):
        self.native = native
        self.keyframe_points = Points()
        self.modifiers = [object()] if native.modifier else []
        self.driver = object() if native.driver else None
        self.sampled_points = []
        self.integer = True

    def update_autoflags(self, owner):
        self.integer = owner.bl_rna.properties["location"].type != "FLOAT"
        self.native.autoflags += 1

    def update(self):
        if self.native.mutate:
            point = self.keyframe_points[0]
            point.handle_right = (CHECKER._frame(CHECKER._bits(point.handle_right[0]) + 1), 2.)

    def evaluate(self, frame):
        self.native.visited.append(CHECKER._bits(frame))
        if self.integer:
            raise AssertionError("The production checker did not clear integer flags.")
        if self.native.failure is not None:
            if isinstance(self.native.failure, Exception):
                raise self.native.failure
            return self.native.failure
        a, d = self.keyframe_points[0].co[0], self.keyframe_points[1].co[0]
        parameter = (frame - a) / (d - a) + self.native.bias
        return CHECKER._float32(1 + 3 * parameter)


class Native:
    """Only supplies native calls; all validation, enumeration and receipt logic is production code."""
    def __init__(self, *, bias=0., failure=None, mutate=False, modifier=False, driver=False, kind="FLOAT"):
        self.bias, self.failure, self.mutate = bias, failure, mutate
        self.modifier, self.driver, self.kind = modifier, driver, kind
        self.created, self.removed, self.visited, self.autoflags = [], [], [], 0
        self.app = NS(version=(5, 1, 1), build_hash=b"native-test-identity")
        self.data = NS(objects=NS(new=self._object, remove=self._remove),
                       actions=NS(new=self._action, remove=self._remove))

    def _object(self, name, _data):
        owner = NS(name=name, bl_rna=NS(properties={"location": NS(type=self.kind)}))
        self.created.append(owner)
        return owner

    def _action(self, _name):
        curve = Curve(self)
        bag = NS(fcurves=NS(new=lambda **_kwargs: curve))
        strip = NS(channelbag=lambda *_args, **_kwargs: bag)
        layer = NS(strips=NS(new=lambda **_kwargs: strip))
        action = NS(slots=NS(new=lambda **_kwargs: object()), layers=NS(new=lambda **_kwargs: layer))
        self.created.append(action)
        return action

    def _remove(self, item):
        self.removed.append(item)


class BezierClockMeasurementTests(unittest.TestCase):
    def request(self, count=5):
        first = CHECKER._bits(1.)
        return {"version": 1, "clocks": [{"id": 7, "frames": [0., 1., 2., 3.],
                                          "firstBits": first, "lastBits": first + count - 1}]}

    def test_complete_contiguous_chunks_and_upward_allowance(self):
        native = Native(bias=.125)
        with patch.object(CHECKER, "CHUNK_SIZE", 2):
            response = CHECKER.measure(self.request(), native)
        row, = response["clocks"]
        first = CHECKER._bits(1.)
        self.assertEqual(list(range(first, first + 5)), native.visited)
        self.assertEqual((7, first, first + 4, 5),
                         (row["id"], row["firstBits"], row["lastBits"], row["count"]))
        self.assertGreater(row["maxParameterError"], .125)
        self.assertLess(row["maxParameterError"], .125 + 2 * CHECKER.READBACK_ALLOWANCE)
        self.assertEqual("native-test-identity", response["buildHash"])
        self.assertEqual(1, native.autoflags)
        self.assertEqual(2, len(native.removed))

    def test_singleton_range_visits_one_frame(self):
        native = Native()
        row, = CHECKER.measure(self.request(1), native)["clocks"]
        self.assertEqual(1, row["count"])
        self.assertGreaterEqual(row["maxParameterError"], CHECKER.READBACK_ALLOWANCE)

    def test_endpoint_fuzzy_boundary_refuses_before_native_allocation(self):
        for frame in (0., CHECKER.ENDPOINT_TOLERANCE, 3., CHECKER._float32(3. - 5e-5)):
            with self.subTest(frame=frame):
                request, native = self.request(1), Native()
                request["clocks"][0]["firstBits"] = request["clocks"][0]["lastBits"] = CHECKER._bits(frame)
                self.assertEqual([], CHECKER.measure(request, native)["clocks"])
                self.assertEqual([], native.created)

    def test_first_float_outside_fuzzy_boundary_is_admitted(self):
        request, native = self.request(1), Native()
        first = CHECKER._bits(CHECKER.ENDPOINT_TOLERANCE) + 1
        request["clocks"][0].update(firstBits=first, lastBits=first)
        self.assertEqual(1, len(CHECKER.measure(request, native)["clocks"]))

    def test_changed_stored_xy_refuses_and_releases_native_data(self):
        native = Native(mutate=True)
        self.assertEqual([], CHECKER.measure(self.request(), native)["clocks"])
        self.assertEqual([], native.visited)
        self.assertEqual(2, len(native.removed))

    def test_failed_nonfinite_or_unsupported_witness_returns_no_partial_row(self):
        for failure in (0., float("nan"), float("inf"), 5., RuntimeError("native failure")):
            with self.subTest(failure=failure):
                native = Native(failure=failure)
                self.assertEqual([], CHECKER.measure(self.request(), native)["clocks"])
                self.assertEqual(2, len(native.removed))

    def test_modifier_driver_or_integer_property_is_unsupported(self):
        for options in ({"modifier": True}, {"driver": True}, {"kind": "INT"}):
            with self.subTest(options=options):
                native = Native(**options)
                self.assertEqual([], CHECKER.measure(self.request(), native)["clocks"])
                self.assertEqual([], native.visited)
                self.assertEqual(2, len(native.removed))

    def test_oversized_requests_rejected_before_any_native_work(self):
        many = {"version": 1, "clocks": [self.request()["clocks"][0]] * (CHECKER.MAXIMUM_CLOCKS + 1)}
        huge = self.request(CHECKER.MAXIMUM_FRAMES + 1)
        aggregate = self.request(CHECKER.MAXIMUM_FRAMES // 2 + 1)
        aggregate["clocks"].append(dict(aggregate["clocks"][0], id=8))
        for request in (many, huge, aggregate):
            with self.subTest(request_count=len(request["clocks"])):
                native = Native()
                with self.assertRaises(ValueError):
                    CHECKER.measure(request, native)
                self.assertEqual([], native.created)

    def test_invalid_storage_identity_and_reversed_domain_are_rejected(self):
        changes = (("id", True), ("frames", [0., .1, 2., 3.]), ("frames", [0., 1., 3., 2.]),
                   ("frames", [0., 1., 2., float("inf")]), ("firstBits", -1),
                   ("lastBits", 0x7f800000), ("lastBits", CHECKER._bits(.5)))
        for field, value in changes:
            with self.subTest(field=field, value=value):
                request = self.request()
                request["clocks"][0][field] = value
                with self.assertRaises(ValueError):
                    CHECKER.measure(request, Native())
        request = self.request()
        request["clocks"].append(dict(request["clocks"][0]))
        with self.assertRaises(ValueError):
            CHECKER.measure(request, Native())
        with self.assertRaises(ValueError):
            CHECKER._object([("version", 1), ("version", 1)])

    def test_other_native_version_does_not_claim_the_profile(self):
        native = Native()
        native.app.version = (5, 2, 0)
        self.assertEqual([], CHECKER.measure(self.request(), native)["clocks"])
        self.assertEqual([], native.created)


if __name__ == "__main__":
    unittest.main()
