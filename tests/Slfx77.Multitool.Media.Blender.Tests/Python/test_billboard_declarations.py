# SPDX-License-Identifier: 0BSD
"""Prevent legacy Blender constraints from silently replacing extended facing declarations."""

import ast
import copy
from pathlib import Path
import types
import unittest


IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"


class BillboardDeclarationTests(unittest.TestCase):
    """Exercise the importer's actual early admission before it can create a Blender constraint."""

    @classmethod
    def setUpClass(cls):
        """Load the real builder; Blender access would fail because no Blender namespace is supplied."""
        parsed = ast.parse(IMPORTER.read_text(encoding="utf-8-sig"), filename=str(IMPORTER))
        names = {"_typed_billboard_constraints", "_evaluation_version", "_check_manifest", "_optional_int", "PackageError"}
        selected = [node for node in parsed.body
                    if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in names]
        if len(selected) != len(names):
            raise AssertionError("Expected maintained typed-billboard and package admission functions.")
        namespace = {"PACKAGE_VERSION": 2, "BIND_PROJECTION_PACKAGE_VERSION": 3, "_progress": lambda _text: None}
        exec(compile(ast.Module(body=selected, type_ignores=[]), str(IMPORTER), "exec"), namespace)
        cls.build = staticmethod(namespace["_typed_billboard_constraints"])
        cls.check = staticmethod(namespace["_check_manifest"])
        cls.evaluation = staticmethod(namespace["_evaluation_version"])
        cls.error = namespace["PackageError"]

    def test_new_schema_retains_each_existing_evaluation_layout(self):
        """Extended declarations do not turn a static or projected-bind package into numeric animation."""
        for layout in (2, 3, 4):
            with self.subTest(layout=layout):
                manifest = {"packageVersion": 5, "evaluationVersion": layout,
                            "reflectedFaces": {"rule": "DrawnWinding"},
                            "skins": [{"bindProjection": {}}] if layout == 3 else [],
                            "animations": [{}] if layout == 4 else []}
                self.check(manifest)
                self.assertEqual(layout, self.evaluation(manifest))

    def test_old_schema_cannot_silently_ignore_new_semantics(self):
        """Both reflected culling and extended facing require a new importer rather than ignored optional fields."""
        for version in (2, 3, 4):
            for extension in ({"reflectedFaces": {"rule": "DrawnWinding"}},
                              {"nodes": [{"billboard": {"lockedAxisFrame": "Node"}}]}):
                with self.subTest(version=version, extension=extension):
                    with self.assertRaisesRegex(self.error, "require package version 5"):
                        self.check(dict(packageVersion=version, **extension))
        for layout in (None, True, 1, 5, "2"):
            with self.subTest(layout=layout):
                with self.assertRaises(self.error):
                    self.check({"packageVersion": 5, "evaluationVersion": layout})
        with self.assertRaises(self.error):
            self.check({"packageVersion": 2, "evaluationVersion": 2})

    def test_extended_semantics_do_not_acquire_a_legacy_constraint(self):
        """Every new behavior-bearing field is preserved instead of approximated by a legacy stack."""
        declarations = ({"lockedAxisFrame": "Document"}, {"lockedAxisFrame": "Node"},
                        {"reflection": [1, 0, 0]}, {"planeFallbackCosine": .999},
                        {"unfacedDistanceSquared": 0}, {"roll": "NodeUp"}, {"roll": "cAmErAsWuNg"})
        for additions in declarations:
            with self.subTest(additions=additions):
                source = dict(aim="CameraPosition", rigid=True, front=[0, 0, 1], up=[0, 1, 0], **additions)
                before = copy.deepcopy(source)
                rows, note = self.build(None, types.SimpleNamespace(presentation=object()), source)
                self.assertEqual([], rows)
                self.assertIn("extended facing declaration retained", note)
                self.assertEqual(before, source)

    def test_provenance_alone_does_not_select_extended_behavior(self):
        """Evidence is not a feature flag; unresolved old declarations retain the old diagnostic."""
        source = {"facingProvenance": "Assumed", "facingEvidence": "unverified", "scheduleEvidence": "unknown"}
        rows, note = self.build(None, types.SimpleNamespace(presentation=object()), source)
        self.assertEqual([], rows)
        self.assertIn("unresolved aim or rotation policy", note)


if __name__ == "__main__":
    unittest.main()
