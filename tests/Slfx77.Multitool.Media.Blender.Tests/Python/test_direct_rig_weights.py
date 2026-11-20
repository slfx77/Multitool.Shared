# SPDX-License-Identifier: 0BSD
"""Exercise direct prepare's actual selection of the existing raw-slot validator."""

import ast
import copy
from pathlib import Path
from types import SimpleNamespace
import unittest


class DirectWeightPreparationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/armature_actions.py"
        source = ast.parse(path.read_text(encoding="utf-8"))
        names = {"_require", "_qualified_raw_primitives", "prepare"}
        scope = {"check_manifest": lambda model, manifest: []}
        exec(compile(ast.Module([node for node in source.body if isinstance(node, ast.FunctionDef)
                                 and node.name in names], type_ignores=[]), str(path), "exec"), scope)
        cls.prepare = staticmethod(scope["prepare"])

    def payload(self, reason=None):
        row = {"reasonCode": reason, "featureId": "skin/vertexGroups",
               "target": {"kind": "Primitive", "index": 0, "primitiveIndex": 0}}
        return {"nodes": [{"mesh": 0, "skin": 0}], "meshes": [{"primitives": [{}, {}]}],
                "skins": [{"joints": [0]}], "fidelity": [] if reason is None else [row]}

    def run_prepare(self, manifest):
        calls = []
        model = SimpleNamespace(PackageError=ValueError, _animation_normal_preflight=lambda *args: None,
                                _animation_skin_weights=lambda *args, **kwargs: calls.append(kwargs["native_raw"]))
        self.prepare(model, SimpleNamespace(manifest=manifest, package=object()))
        return calls

    def test_complete_direct_row_selects_only_its_primitive(self):
        self.assertEqual([True, False], self.run_prepare(self.payload("direct-geometry-raw-weights")))

    def test_unqualified_or_legacy_rows_keep_ordinary_validation(self):
        self.assertEqual([False, False], self.run_prepare(self.payload()))
        self.assertEqual([False, False], self.run_prepare(self.payload("native-geometry-raw-weights")))

    def test_foreign_target_or_feature_is_refused(self):
        original = self.payload("direct-geometry-raw-weights")
        for key, value in (("kind", "Document"), ("index", True), ("index", 1), ("primitiveIndex", -1)):
            payload = copy.deepcopy(original)
            payload["fidelity"][0]["target"][key] = value
            with self.subTest(key=key, value=value), self.assertRaises(ValueError):
                self.run_prepare(payload)
        original["fidelity"][0]["featureId"] = "clip"
        with self.assertRaises(ValueError):
            self.run_prepare(original)


if __name__ == "__main__":
    unittest.main()
