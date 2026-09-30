# SPDX-License-Identifier: 0BSD
"""Exercise the importer admission for static native hierarchy packages and malformed bound declarations."""

import ast
import copy
import math
from pathlib import Path
import unittest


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


if __name__ == "__main__":
    unittest.main()
