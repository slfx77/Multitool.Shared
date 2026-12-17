# SPDX-License-Identifier: 0BSD
"""Check the real importer's palette metadata and schema routing without launching Blender."""

import ast
from importer_sources import parse_source
import copy
import json
from pathlib import Path
import types
import unittest


IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
FUNCTIONS = {"_construction_version", "_clearcoat_declared", "_clearcoat_limitation", "_clearcoat_layer_projection", "PackageError", "RawJson", "_PagedRows", "_enum", "_optional_int", "_json", "_json_write", "_is_number_list",
             "_set_prop", "_native_owners", "_attach_native_states", "_check_manifest", "_evaluation_version",
             "_reflection_rule", "_animation_visibility_rest", "_source_transmission_declared", "_animation_sources_validate",
             "_static_native_hierarchy", "_animation_native_layout", "_animation_hierarchy_bounds", "_animation_normal_manifest"}
CONSTANTS = {"ELEMENT_KINDS", "LAYER_ROLES"}


class Owner(dict):
    """Expose only Blender's metadata identity and visibility properties."""

    def as_pointer(self):
        """Keep owners distinct even when their retained property dictionaries are equal."""
        return id(self)


class PaletteNativeStateTests(unittest.TestCase):
    """Exercise maintained schema and attachment helpers with narrow Blender ownership boundaries."""

    def setUp(self):
        """Load production helpers and supply only the Blender scene metadata owner."""
        self.scene = Owner()
        self.namespace = {"json": json, "PACKAGE_VERSION": 2, "BIND_PROJECTION_PACKAGE_VERSION": 3,
                          "bpy": types.SimpleNamespace(context=types.SimpleNamespace(scene=self.scene)),
                          "_progress": lambda _message: None}
        parsed = parse_source(IMPORTER)
        selected, found = [], set()
        for node in parsed.body:
            if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in FUNCTIONS:
                selected.append(node)
                found.add(node.name)
            elif isinstance(node, ast.Assign):
                names = {target.id for target in node.targets if isinstance(target, ast.Name)} & CONSTANTS
                if names:
                    selected.append(node)
                    found.update(names)
        self.assertEqual(FUNCTIONS | CONSTANTS, found)
        exec(compile(ast.Module(body=selected, type_ignores=[]), str(IMPORTER), "exec"), self.namespace)
        self.error = self.namespace["PackageError"]

    @staticmethod
    def manifest(layout=2):
        """Create a version-eight envelope that retains the established evaluation layout."""
        return {"packageVersion": 8, "evaluationVersion": layout,
                "nativeStates": [{"target": {"kind": "Palette", "index": 1}, "kind": "fixture.palette"}],
                "skins": [{"bindProjection": {}}] if layout == 3 else [],
                "animations": [{}] if layout == 4 else []}

    def test_version_eight_keeps_each_evaluation_layout_and_requires_it(self):
        """Palette metadata cannot implicitly switch between static, bind projection and numeric animation."""
        for layout in (2, 3, 4):
            with self.subTest(layout=layout):
                manifest = self.manifest(layout)
                self.namespace["_check_manifest"](manifest)
                self.assertEqual(layout, self.namespace["_evaluation_version"](manifest))
        for invalid in (None, True, 1, 5, 8, "2"):
            with self.subTest(invalid=invalid):
                manifest = self.manifest()
                manifest["evaluationVersion"] = invalid
                with self.assertRaises(self.error):
                    self.namespace["_check_manifest"](manifest)
        for layout in (3, 4):
            manifest = self.manifest(layout)
            manifest["skins" if layout == 3 else "animations"] = []
            with self.assertRaises(self.error):
                self.namespace["_check_manifest"](manifest)

    def test_palette_native_targets_require_the_new_revision(self):
        """Historical import protocols cannot silently accept a new native target domain."""
        for version in range(2, 8):
            with self.subTest(version=version):
                manifest = self.manifest()
                manifest["packageVersion"] = version
                with self.assertRaisesRegex(self.error, "Palette native-state targets require package version 8"):
                    self.namespace["_check_manifest"](manifest)
        manifest = self.manifest()
        manifest["nativeStates"] = []
        with self.assertRaisesRegex(self.error, "version 8 requires a palette native-state target"):
            self.namespace["_check_manifest"](manifest)

    def test_palette_rows_attach_to_scene_in_source_order_with_exact_targets(self):
        """Scene metadata preserves the original ordinal and raw JSON without constructing palettes or merging labels."""
        payload = '{ "name":"same", "value":1, "value":2 }'
        rows = [{"target": {"kind": "Palette", "index": index}, "kind": "fixture.palette", "version": 17,
                 "payload": self.namespace["RawJson"](payload),
                 "sourceLocation": {"sourceIdentity": "archive:3", "elementIdentity": "palette:%d" % index},
                 "hasRawContent": True, "rawByteLength": 3} for index in (1, 0)]
        rows.insert(1, {"target": {"kind": "Node", "index": 0}, "kind": "fixture.node", "payload": {}})
        before = copy.deepcopy(rows)
        node = Owner()
        context = types.SimpleNamespace(manifest=dict(self.manifest(), nativeStates=rows), root=Owner(),
                                        nodes=[types.SimpleNamespace(object=node)])
        self.namespace["_attach_native_states"](context)
        stored = json.loads(self.scene["mt_native"])
        self.assertEqual([1, 0], [row["target"]["index"] for row in stored])
        self.assertTrue(all(row["target"]["kind"] == "Palette" for row in stored))
        self.assertEqual(["palette:1", "palette:0"], [row["sourceLocation"]["elementIdentity"] for row in stored])
        self.assertIn(payload, self.scene["mt_native"])
        self.assertEqual("Node", json.loads(node["mt_native"])[0]["target"]["kind"])
        self.assertEqual(before, rows)
        self.assertEqual(["mt_native"], list(self.scene))
        self.assertEqual("Palette", self.namespace["ELEMENT_KINDS"][11])

    def test_palette_target_identity_must_be_a_nonnegative_top_level_index(self):
        """The metadata carrier does not repair malformed source identities or reinterpret mesh subindices."""
        context = types.SimpleNamespace(manifest=self.manifest())
        for target in ({"index": None}, {"index": -1}, {"index": True}, {"index": 1.5},
                       {"index": 1, "primitiveIndex": 0}, {"index": 1, "morphTargetIndex": 0}):
            with self.subTest(target=target):
                with self.assertRaises(self.error):
                    self.namespace["_native_owners"](context, dict(kind="Palette", **target))

if __name__ == "__main__":
    unittest.main()
