# SPDX-License-Identifier: 0BSD
"""Exercise direct prepare's selection of the raw-slot validator and the pre-sampling fidelity row check."""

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
        names = {"_require", "_qualified_raw_primitives", "prepare", "_check_fidelity"}
        constants = {"DIRECT_GEOMETRY", "DIRECT_WORLD", "LEGACY_REASONS"}
        scope = {"check_manifest": lambda model, manifest: []}
        body = [node for node in source.body
                if isinstance(node, ast.FunctionDef) and node.name in names
                or isinstance(node, ast.Assign) and any(getattr(target, "id", None) in constants
                                                        for target in node.targets)]
        exec(compile(ast.Module(body, type_ignores=[]), str(path), "exec"), scope)
        cls.prepare = staticmethod(scope["prepare"])
        cls.check_fidelity = staticmethod(scope["_check_fidelity"])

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


class DirectFidelityRowTests(unittest.TestCase):
    """The package carries geometry and world rows in the form the writer gives them before sampling the file."""

    check_fidelity = None

    @classmethod
    def setUpClass(cls):
        DirectWeightPreparationTests.setUpClass()
        cls.check_fidelity = staticmethod(DirectWeightPreparationTests.check_fidelity)

    @staticmethod
    def row(feature, kind, reason, outcome, index=None, **extra):
        target = {"kind": kind} if index is None else {"kind": kind, "index": index}
        return dict({"featureId": feature, "target": target, "pending": False, "reasonCode": reason,
                     "outcome": outcome, "description": "fixture"}, **extra)

    def rows(self):
        return [
            self.row("geometry/native-position", "Document", "direct-geometry-rest-position-unmeasured", "Metadata"),
            self.row("geometry/native-position", "Animation", "direct-geometry-position-sample-pending", "Degraded",
                     0, boundsDomain="position", boundsUnit="m", maximumError=.0005),
            # The direct sampling reads corner normals, so each clip's normal row is pending its sample too.
            self.row("geometry/native-normal", "Animation", "direct-geometry-normal-sample-pending", "Degraded", 0,
                     boundsDomain="angle", boundsUnit="deg", maximumError=.1),
            self.row("geometry/native-normal-amplitude", "Animation",
                     "direct-geometry-normal-amplitude-unmeasured", "Metadata", 0),
            self.row("geometry/native-zero-normals", "Animation", "direct-geometry-zero-normals-unmeasured",
                     "Metadata", 0),
            self.row("transform/world-composition", "Node", "direct-world-composition-sample-pending", "Degraded",
                     0),
            self.row("transform/world-composition", "Node", "direct-world-composition-unmeasured", "Metadata", 1),
            self.row("export/blender-route", "Document", "blend-route-direct-actions", "Metadata"),
            self.row("geometry/native-normal", "Document", "direct-geometry-normal-unmeasured", "Metadata"),
        ]

    def check(self, rows):
        self.check_fidelity(SimpleNamespace(PackageError=ValueError), rows)

    def test_pre_sampling_rows_are_accepted(self):
        self.check(self.rows())

    def test_proof_evidence_and_a_premature_measurement_are_refused(self):
        changes = [
            (1, {"reasonCode": "direct-geometry-position-bounded", "outcome": "Approximated"}),
            (1, {"observedError": .0001}),
            (1, {"pending": True}),
            (0, {"reasonCode": "direct-geometry-position-sample-pending"}),
            (2, {"outcome": "Approximated"}),
            (2, {"observedError": .01}),
            (8, {"reasonCode": "direct-geometry-normal-sample-pending", "outcome": "Degraded"}),
            (5, {"reasonCode": "direct-world-composition-bounded", "outcome": "Approximated"}),
            (5, {"reasonCode": "node-world-composition-bounded"}),
            (7, {"reasonCode": "bind-native-measured"}),
        ]
        for index, change in changes:
            rows = self.rows()
            rows[index] = dict(rows[index], **change)
            with self.subTest(index=index, change=change), self.assertRaises(ValueError):
                self.check(rows)

    def test_rows_that_are_not_measured_are_metadata_without_a_bound(self):
        changes = [
            (0, {"outcome": "Degraded"}),
            (0, {"boundsDomain": "position", "boundsUnit": "m", "maximumError": .0005}),
            (8, {"outcome": "Degraded"}),
            (8, {"boundsDomain": "angle", "boundsUnit": "deg", "maximumError": .1}),
            (3, {"outcome": "Degraded"}),
            (6, {"outcome": "Converted"}),
            (6, {"maximumError": .001}),
        ]
        for index, change in changes:
            rows = self.rows()
            rows[index] = dict(rows[index], **change)
            with self.subTest(index=index, change=change), self.assertRaises(ValueError):
                self.check(rows)

    def test_a_clip_normal_row_is_pending_its_sample(self):
        rows = self.rows()
        rows[2] = self.row("geometry/native-normal", "Animation", "direct-geometry-normal-unmeasured", "Metadata", 0)
        with self.assertRaises(ValueError):
            self.check(rows)

    def test_an_unknown_geometry_feature_is_refused(self):
        rows = self.rows()
        rows.append(self.row("geometry/native-tangent", "Animation", "direct-geometry-normal-unmeasured",
                             "Metadata", 0))
        with self.assertRaises(ValueError):
            self.check(rows)


if __name__ == "__main__":
    unittest.main()
