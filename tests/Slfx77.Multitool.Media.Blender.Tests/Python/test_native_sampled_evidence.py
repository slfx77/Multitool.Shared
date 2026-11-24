# SPDX-License-Identifier: 0BSD
"""Exercise the matrix-controller rows the writer packages before it samples the saved file."""

import copy
import unittest

from test_animation_sources import load_sources_module
from test_native_hierarchy_layout import source_manifest

# Every rest-phase row is not measured before the saved file is sampled: Metadata, without bounds.
PHASES = (
    ("geometry/native-position", "native-geometry-rest-position-unmeasured", "Metadata", {}),
    ("geometry/native-normal", "native-geometry-normal-unmeasured", "Metadata", {}),
    ("geometry/native-normal-amplitude", "native-geometry-normal-amplitude-unmeasured", "Metadata", {}),
    ("geometry/native-zero-normals", "native-geometry-zero-normals-unmeasured", "Metadata", {}),
)


def sampled_manifest():
    """The explicit two-node layout fixture with its node and rest-phase rows in the pre-sampling form."""
    manifest = source_manifest()
    manifest["root"] = {"optionScale": 1}
    manifest["fidelity"] = [
        {"target": {"kind": "Node", "index": 0}, "featureId": "transform/world-composition", "pending": False,
         "outcome": "Degraded", "reasonCode": "native-world-composition-sample-pending", "description": "fixture"},
        {"target": {"kind": "Node", "index": 1}, "featureId": "transform/world-composition", "pending": False,
         "outcome": "Metadata", "reasonCode": "native-world-composition-unmeasured", "description": "fixture"}]
    for feature, reason, outcome, bounds in PHASES:
        manifest["fidelity"].append(dict({"target": {"kind": "Document"}, "featureId": feature, "pending": False,
                                          "outcome": outcome, "reasonCode": reason, "description": "fixture"},
                                         **bounds))
    return manifest


class NativeSampledEvidenceTests(unittest.TestCase):
    def setUp(self):
        self.module, _actions = load_sources_module()

    def test_pre_sampling_world_rows_admit_the_explicit_layout(self):
        self.assertEqual(frozenset({0}), self.module["_animation_native_layout"](sampled_manifest()))

    def test_world_rows_cannot_mix_proof_bounds_or_claim_a_measurement(self):
        bounded = {"outcome": "Approximated", "reasonCode": "node-world-composition-bounded",
                   "boundsUnit": "matrix-component", "maximumError": .001, "observedError": .001}
        for change in (bounded, {"observedError": 0.}, {"outcome": "Approximated"}, {"pending": True}):
            manifest = sampled_manifest()
            manifest["fidelity"][0].update(copy.deepcopy(change))
            with self.subTest(change=change), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_native_layout"](manifest)

    def test_a_world_row_that_is_not_measured_is_metadata_without_a_bound(self):
        for change in ({"outcome": "Converted"}, {"outcome": "Degraded"}, {"maximumError": .001}):
            manifest = sampled_manifest()
            manifest["fidelity"][1].update(copy.deepcopy(change))
            with self.subTest(change=change), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_native_layout"](manifest)

    def test_pre_sampling_phase_rows_are_native_geometry_without_measurements(self):
        self.assertEqual((True, frozenset()), self.module["_animation_native_geometry"](sampled_manifest()))

    def test_phase_rows_cannot_mix_relax_or_claim_a_measurement(self):
        bounded = {"outcome": "Approximated", "reasonCode": "native-geometry-position-bounded",
                   "observedError": .0001}
        for change in (bounded, {"observedError": 0.}, {"maximumError": .001}, {"outcome": "Approximated"},
                       {"outcome": "Degraded"}, {"reasonCode": "native-geometry-position-sample-pending"}):
            manifest = sampled_manifest()
            manifest["fidelity"][2].update(copy.deepcopy(change))
            with self.subTest(change=change), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_native_geometry"](manifest)

    def test_a_row_that_is_not_measured_cannot_declare_its_former_reference_limit(self):
        for index, bounds in ((2, {"boundsDomain": "position", "boundsUnit": "m", "maximumError": .0005}),
                              (3, {"boundsDomain": "angle", "boundsUnit": "deg", "maximumError": .1}),
                              (4, {"boundsDomain": "normal-length", "maximumError": 0.})):
            manifest = sampled_manifest()
            manifest["fidelity"][index].update(bounds)
            with self.subTest(index=index), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_native_geometry"](manifest)

    def test_unmeasured_rows_are_never_degraded(self):
        for index in (3, 4):
            manifest = sampled_manifest()
            manifest["fidelity"][index]["outcome"] = "Degraded"
            with self.subTest(index=index), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_native_geometry"](manifest)


if __name__ == "__main__":
    unittest.main()
