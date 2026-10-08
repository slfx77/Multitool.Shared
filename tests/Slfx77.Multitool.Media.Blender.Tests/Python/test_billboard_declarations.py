# SPDX-License-Identifier: 0BSD
"""Keep typed-facing admission explicit while preserving earlier package behavior."""

import ast
import copy
import math
from pathlib import Path
import types
import unittest


IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"


class DirectionVector:
    """Supply only the vector arithmetic needed by the importer's real axis admission helper."""

    def __init__(self, values):
        """Copy the three components so normalization cannot mutate the source declaration."""
        self.values = list(values)

    @property
    def length(self):
        """Return the Euclidean magnitude used by the real axis classifier."""
        return math.sqrt(sum(value * value for value in self.values))

    def normalize(self):
        """Normalize a nonzero vector in place, as mathutils.Vector does."""
        length = self.length
        self.values = [value / length for value in self.values]

    def __getitem__(self, index):
        """Return one component for the importer's axis comparisons."""
        return self.values[index]


class BillboardDeclarationTests(unittest.TestCase):
    """Exercise the importer's actual early admission before it can create a Blender constraint."""

    @classmethod
    def setUpClass(cls):
        """Load the real builder; Blender access would fail because no Blender namespace is supplied."""
        parsed = ast.parse(IMPORTER.read_text(encoding="utf-8-sig"), filename=str(IMPORTER))
        names = {"_construction_version", "_clearcoat_declared", "_clearcoat_limitation", "_clearcoat_layer_projection", "_typed_billboard_constraints", "_typed_facing_kind", "_axis",
                 "_evaluation_version", "_check_manifest", "_reflection_rule", "_optional_int", "PackageError", "_animation_visibility_rest",
                 "_source_transmission_declared", "_animation_sources_validate", "_enum",
                 "_animation_native_layout", "_animation_hierarchy_bounds", "_animation_normal_manifest"}
        selected = [node for node in parsed.body
                    if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in names]
        if len(selected) != len(names):
            raise AssertionError("Expected maintained typed-billboard and package admission functions.")
        constants = [node for node in parsed.body if isinstance(node, ast.Assign) and
                     any(isinstance(target, ast.Name) and target.id in ("BILLBOARD_AIMS", "LAYER_ROLES") for target in node.targets)]
        if len(constants) != 2:
            raise AssertionError("Expected the maintained billboard aim catalog.")
        namespace = {"PACKAGE_VERSION": 2, "BIND_PROJECTION_PACKAGE_VERSION": 3,
                     "Vector": DirectionVector, "_progress": lambda _text: None,
                     "_typed_facing_constraints": lambda _ctx, _record, _source, kind:
                         ([{"constructedKind": kind}], "version-six construction")}
        selected = constants + selected
        exec(compile(ast.Module(body=selected, type_ignores=[]), str(IMPORTER), "exec"), namespace)
        cls.build = staticmethod(namespace["_typed_billboard_constraints"])
        cls.check = staticmethod(namespace["_check_manifest"])
        cls.evaluation = staticmethod(namespace["_evaluation_version"])
        cls.classify = staticmethod(namespace["_typed_facing_kind"])
        cls.error = namespace["PackageError"]

    def test_new_schema_retains_each_existing_evaluation_layout(self):
        """Extended declarations do not turn a static or projected-bind package into numeric animation."""
        for version in (5, 6, 7):
            for layout in (2, 3, 4):
                with self.subTest(version=version, layout=layout):
                    manifest = {"packageVersion": version, "evaluationVersion": layout,
                                "reflectedFaces": {"rule": "DrawnWinding"},
                                "skins": [{"bindProjection": {}}] if layout == 3 else [],
                                "animations": [{}] if layout == 4 else []}
                    self.check(manifest)
                    self.assertEqual(layout, self.evaluation(manifest))

    def test_legacy_evaluation_layouts_remain_accepted(self):
        """Packages two through four retain their original layouts without a new evaluation field."""
        for version in (2, 3, 4):
            with self.subTest(version=version):
                manifest = {"packageVersion": version,
                            "skins": [{"bindProjection": {}}] if version == 3 else [],
                            "animations": [{}] if version == 4 else []}
                self.check(manifest)
                self.assertEqual(version, self.evaluation(manifest))

    def test_old_schema_cannot_silently_ignore_new_semantics(self):
        """Both reflected culling and extended facing require a new importer rather than ignored optional fields."""
        for version in (2, 3, 4):
            for extension in ({"reflectedFaces": {"rule": "DrawnWinding"}},
                              {"nodes": [{"billboard": {"lockedAxisFrame": "Node"}}]}):
                with self.subTest(version=version, extension=extension):
                    with self.assertRaisesRegex(self.error, "require package version 5"):
                        self.check(dict(packageVersion=version, **extension))
        for version in (5, 6, 7):
            for layout in (None, True, 1, 5, 6, 7, "2"):
                with self.subTest(version=version, layout=layout):
                    with self.assertRaises(self.error):
                        self.check({"packageVersion": version, "evaluationVersion": layout,
                                    "reflectedFaces": {"rule": "DrawnWinding"}})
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

    def test_versions_six_through_eleven_construct_while_version_five_only_retains(self):
        """Later camera, visibility and transmission schema revisions retain the established typed constraints."""
        source = {"aim": "CameraPosition", "rigid": True, "front": [0, 0, 1], "up": [0, 1, 0],
                  "roll": "CameraSwung", "planeFallbackCosine": .999, "unfacedDistanceSquared": .01}
        before = copy.deepcopy(source)
        record = types.SimpleNamespace(presentation=object())
        rows, note = self.build(types.SimpleNamespace(manifest={"packageVersion": 5}), record, source)
        self.assertEqual([], rows)
        self.assertIn("extended facing declaration retained", note)
        for version in (6, 7, 8, 9, 10, 11):
            with self.subTest(version=version):
                context = types.SimpleNamespace(manifest={"packageVersion": version,
                                                          "reflectedFaces": {"rule": "DrawnWinding"}})
                rows, note = self.build(context, record, source)
                self.assertEqual([{"constructedKind": "PositionCameraSwung"}], rows)
                self.assertEqual("version-six construction", note)
                self.assertEqual(before, source)

    def test_supported_facing_constructions(self):
        """Cover distinct camera, node, fixed-up, locked and minimum-arc meanings with stated outcomes."""
        base = {"aim": "CameraPosition", "rigid": True, "front": [0, 0, 1], "up": [0, 1, 0]}
        cases = (
            ("PlaneCamera", {"aim": "CameraPlane", "roll": "Camera"}),
            ("PositionCameraSwung", {"roll": "CameraSwung"}),
            ("PlaneNodeUp", {"aim": "CameraPlane", "roll": "NodeUp"}),
            ("PositionNodeUp", {"roll": "NodeUp"}),
            ("PlaneFixedUp", {"aim": "CameraPlane", "roll": "FixedUp"}),
            ("PositionFixedUp", {"roll": "FixedUp"}),
            ("PlaneMinimumArc", {"aim": "CameraPlane", "rigid": False, "up": None}),
            ("PositionMinimumArc", {"rigid": False, "up": None}),
            ("NodeLocked", {"lockedAxisFrame": "Node", "lockedAxis": [0, -2, 0], "up": None}),
            ("DocumentLocked", {"lockedAxisFrame": "Document", "lockedAxis": [1, 2, 3]}),
            ("PositionNodeUp", {"roll": "NodeUp", "front": [-3, 0, 0], "up": [0, 0, -2],
                                "reflection": [0, -4, 0]}),
        )
        for expected, additions in cases:
            with self.subTest(expected=expected, additions=additions):
                source = dict(base, **additions)
                before = copy.deepcopy(source)
                self.assertEqual(expected, self.classify(source))
                self.assertEqual(before, source)

    def test_unresolved_or_unsupported_facing_is_not_admitted(self):
        """Invalid orientation choices must not become a nearby supported camera policy."""
        base = {"aim": "CameraPosition", "rigid": True, "front": [0, 0, 1], "up": [0, 1, 0],
                "roll": "NodeUp"}
        cases = ({"aim": None}, {"aim": "Unknown"}, {"rigid": None}, {"front": None},
                 {"front": [0, 0, 0]}, {"front": [1, 0, 1]}, {"up": None},
                 {"up": [0, 0, -1]}, {"up": [1, 1, 0]}, {"roll": None}, {"roll": "Unknown"},
                 {"roll": "Camera"}, {"aim": "CameraPlane", "roll": "CameraSwung"},
                 {"reflection": [1, 1, 0]}, {"reflection": [0, 0, 0]},
                 {"lockedAxis": [0, 1, 0]}, {"lockedAxisFrame": "Unknown", "lockedAxis": [0, 1, 0]},
                 {"lockedAxisFrame": "Node", "lockedAxis": [1, 1, 0]},
                 {"lockedAxisFrame": "Node", "lockedAxis": [0, 0, -1]},
                 {"lockedAxisFrame": "Document", "lockedAxis": [1, 2, 3], "up": None})
        for additions in cases:
            with self.subTest(additions=additions):
                self.assertEqual("None", self.classify(dict(base, **additions)))

    def test_unsupported_extended_declaration_remains_unfaced_in_versions_six_and_seven(self):
        """A schema upgrade does not let an oblique reflection fall back to legacy rotation."""
        source = {"aim": "CameraPosition", "rigid": True, "front": [0, 0, 1], "up": [0, 1, 0],
                  "roll": "NodeUp", "reflection": [1, 1, 0]}
        for version in (6, 7):
            with self.subTest(version=version):
                context = types.SimpleNamespace(manifest={"packageVersion": version,
                                                          "reflectedFaces": {"rule": "DrawnWinding"}})
                rows, note = self.build(context, types.SimpleNamespace(presentation=object()), source)
                self.assertEqual([], rows)
                self.assertIn("extended facing declaration retained", note)

    def test_facing_provenance_does_not_change_execution(self):
        """Declared behavior executes identically regardless of evidence labels or engine mode metadata."""
        base = {"aim": "CameraPlane", "rigid": True, "front": [0, 0, 1], "up": [0, 1, 0], "roll": "NodeUp"}
        for provenance in (None, "Unknown", "Assumed", "Verified"):
            with self.subTest(provenance=provenance):
                source = dict(base, facingProvenance=provenance, facingEvidence="test evidence",
                              scheduleEvidence="unverified", rawMode=99)
                self.assertEqual("PlaneNodeUp", self.classify(source))


if __name__ == "__main__":
    unittest.main()
