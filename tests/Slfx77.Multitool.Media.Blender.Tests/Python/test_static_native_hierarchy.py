# SPDX-License-Identifier: 0BSD
"""Exercise the importer admission for static native hierarchy packages and malformed bound declarations."""

import copy
import math
import unittest

from test_numeric_animation import Package, load_module


def _load():
    """Load actual admission and its production dependencies without replacing their decisions."""
    return load_module()[0]["_static_native_hierarchy"]


def _manifest():
    """Represent one native node and its ordinary descendant with independently indexed complete bounds."""
    return {"animationCount": 0, "animations": None,
            "nodes": [{"worldComposition": "Granny1Pc53"}, {}],
            "fidelity": [{"target": {"kind": "Node", "index": index},
                          "featureId": "transform/world-composition", "pending": False,
                          "outcome": "Approximated", "reasonCode": "node-world-composition-bounded",
                          "boundsUnit": "matrix-component", "maximumError": .001, "observedError": .001}
                         for index in range(2)]}


class StaticNativeHierarchyTests(unittest.TestCase):
    """Keep the new static path narrow and refuse incomplete or invalid evidence."""

    def test_native_static_hierarchy_needs_no_fabricated_clip(self):
        """A complete all-node report admits an actually empty clip domain."""
        self.assertTrue(_load()(_manifest()))

    def test_incomplete_duplicate_and_nonfinite_rows_are_refused(self):
        """A matching reason string alone cannot authorize the matrix-preserving static path."""
        source = _manifest()
        cases = [source["fidelity"][:1], [source["fidelity"][0]] * 2]
        for value in (math.inf, math.nan, -1, True, None):
            rows = copy.deepcopy(source["fidelity"])
            rows[1]["maximumError"] = value
            cases.append(rows)
        for rows in cases:
            with self.subTest(rows=rows):
                self.assertFalse(_load()(source | {"fidelity": rows}))

    def test_ordinary_and_counted_but_unpackaged_clips_do_not_enter_static_path(self):
        """Ordinary packages retain their established revision and original clips cannot be erased to gain admission."""
        source = _manifest()
        for replacement in ({"nodes": [{}, {}]}, {"animationCount": 1}, {"animations": [{}]},
                            {"nodes": [{"worldComposition": "unknown"}, {}]}):
            self.assertFalse(_load()(source | replacement))

    def test_actual_static_preparation_retains_preflight_without_animation_owners(self):
        """Run actual preparation and its helpers: no fabricated clip, stream, native action or source mutation."""
        module, actions = load_module()
        source = self._preparation_manifest()
        original = copy.deepcopy(source)
        package = Package()
        self.assertEqual([], module["_animation_prepare"](source, package))
        self.assertEqual(original, source)
        self.assertEqual([], actions)
        self.assertEqual(0, package.opens)

    def test_actual_static_preparation_still_refuses_malformed_source_matrices(self):
        """Empty animation ownership must not bypass finite affine source-matrix validation."""
        module, actions = load_module()
        valid = self._preparation_manifest()["nodes"][1]["localMatrix"]
        malformed = [None, valid[:-1]]
        for index, value in ((0, math.nan), (0, math.inf), (0, 1e40), (3, .25), (15, 0)):
            matrix = valid.copy()
            matrix[index] = value
            malformed.append(matrix)
        for matrix in malformed:
            source = self._preparation_manifest()
            source["nodes"][1]["localMatrix"] = matrix
            package = Package()
            with self.subTest(matrix=matrix):
                with self.assertRaisesRegex(module["PackageError"], "native matrix node 1"):
                    module["_animation_prepare"](source, package)
                self.assertEqual(0, package.opens)
                self.assertEqual([], actions)

    def test_authored_trs_is_retained_beside_the_validated_direct_matrix(self):
        """A nonidentity authored declaration is metadata; the unchanged complete matrix drives native rest."""
        module, actions = load_module()
        source = self._preparation_manifest()
        source["nodes"][0]["trs"] = {"translation": [1, 0, 0], "rotation": [-.70710677, 0, 0, .70710677],
                                       "scale": [1, 1, 1]}
        original = copy.deepcopy(source)
        self.assertTrue(module["_animation_native_hierarchy"](source))
        self.assertEqual([], module["_animation_prepare"](source, Package()))
        self.assertEqual(original, source)
        self.assertEqual([], actions)
        source["nodes"][0]["localMatrix"][3] = .25
        with self.assertRaisesRegex(module["PackageError"], "native matrix node 0"):
            module["_animation_prepare"](source, Package())
        source = copy.deepcopy(original)
        source["nodes"][0]["trs"]["rotation"] = [0, 0, 0, 0]
        with self.assertRaises(module["PackageError"]):
            module["_animation_prepare"](source, Package())
        source["nodes"][0]["trs"] = [1, 2, 3]
        with self.assertRaisesRegex(module["PackageError"], "malformed authored TRS"):
            module["_animation_prepare"](source, Package())

    def test_certified_hierarchy_cannot_hide_component_or_basis_channels(self):
        """All clips are checked before choosing a layout that would otherwise discard component execution."""
        module, _ = load_module()
        for property_name in ("Translation", "Rotation", "Scale", "EulerRotation", "PostTransform"):
            source = self._preparation_manifest()
            source["animationCount"] = 2
            source["animations"] = [{"channels": [{"property": "LocalMatrix"}]},
                                    {"channels": [{"property": property_name}]}]
            package = Package()
            with self.subTest(property=property_name):
                with self.assertRaisesRegex(module["PackageError"], "component, Euler or basis"):
                    module["_animation_prepare"](source, package)
                self.assertEqual(0, package.opens)

    def test_partial_animated_proof_refuses_while_ordinary_layout_remains_unchanged(self):
        """Missing node evidence cannot partially activate direct TRS matrices; an ordinary package has no such claim."""
        module, _ = load_module()
        source = self._preparation_manifest()
        source["animations"] = [{"channels": [{"property": "LocalMatrix"}]}]
        source["animationCount"] = 1
        source["fidelity"] = source["fidelity"][:1]
        with self.assertRaisesRegex(module["PackageError"], "every original node"):
            module["_animation_prepare"](source, Package())
        source["fidelity"] = []
        self.assertFalse(module["_animation_native_hierarchy"](source))

    @staticmethod
    def _preparation_manifest():
        """Keep actual source matrices and ancestry beside the independently indexed admission evidence."""
        source = _manifest() | {"packageVersion": 4, "skins": [], "meshes": []}
        for index, node in enumerate(source["nodes"]):
            matrix = [1 if lane % 5 == 0 else 0 for lane in range(16)]
            matrix[12] = index + 1
            node["localMatrix"] = matrix
        source["nodes"][1]["parent"] = 0
        return source


if __name__ == "__main__":
    unittest.main()
