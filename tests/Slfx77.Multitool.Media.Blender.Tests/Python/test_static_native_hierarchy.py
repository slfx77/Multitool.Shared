# SPDX-License-Identifier: 0BSD
"""Exercise the importer admission for static native hierarchy packages and malformed bound declarations."""

import ast
import copy
import math
from pathlib import Path
import unittest

from test_numeric_animation import Package, load_module


def _load():
    """Load the actual pure admission function without importing Blender or replacing its decisions."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    selected = [node for node in parsed.body if isinstance(node, ast.FunctionDef) and node.name == "_static_native_hierarchy"]
    if len(selected) != 1:
        raise AssertionError("Static native hierarchy admission is missing.")
    namespace = {"math": math}
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace["_static_native_hierarchy"]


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
