# SPDX-License-Identifier: 0BSD
"""Check reflected-face policy admission without simulating Blender's geometry or normal evaluation.

The actual importer selects the route and resolves material culling. The native modifier builder is replaced only
at its construction boundary; rendered winding, custom-normal preservation and saved driver execution require the
real Blender integration checks.
"""

import ast
import copy
from pathlib import Path
import types
import unittest


IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
FUNCTIONS = {"_construction_version", "PackageError", "_enum", "_culling", "_reflection_rule", "_never_drawn", "_apply_reflected_faces"}
CONSTANTS = {"CULL_MODES", "FACE_WINDINGS", "STENCIL_DRAW_MODES"}


def _load_functions(boundaries):
    """Load the real policy and culling resolver with only Blender construction surfaces replaced."""
    parsed = ast.parse(IMPORTER.read_text(encoding="utf-8-sig"), filename=str(IMPORTER))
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
    missing = (FUNCTIONS | CONSTANTS) - found
    if missing:
        raise AssertionError("Missing importer definitions: %s." % sorted(missing))
    namespace = dict(boundaries)
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(IMPORTER), "exec"), namespace)
    return namespace


class _PrimitiveObject(dict):
    """Expose object visibility and metadata without pretending to implement evaluated Blender meshes."""

    def __init__(self, name, data):
        """Give linked instances shared geometry while keeping their presentation state separate."""
        super().__init__()
        self.name = name
        self.data = data
        self.hide_render = False
        self.hide_viewport = False


def _context(version=7, rule="DrawnWinding", material=None, primitive=None, nodes=None):
    """Build linked mesh instances with an explicit default material; callers may remove its primitive reference."""
    primitive_entry = {"material": 0}
    primitive_entry.update(primitive or {})
    entries = [dict(mesh=0, **entry) for entry in (nodes if nodes is not None else [{}])]
    manifest = {"packageVersion": version, "reflectedFaces": {"rule": rule}, "nodes": entries,
                "materials": [material if material is not None else {}],
                "meshes": [{"primitives": [primitive_entry]}]}
    shared_geometry = object()
    instances = [(index, 0, 0, _PrimitiveObject("instance_%d" % index, shared_geometry))
                 for index in range(len(entries))]
    return types.SimpleNamespace(manifest=manifest, primitive_objects=instances)


class ReflectedFacePolicyTests(unittest.TestCase):
    """Verify policy selection, ownership and explicit unsupported outcomes at importer boundaries."""

    def setUp(self):
        """Record calls to the native graph boundary without providing a fake node evaluator."""
        self.constructions = []

        def set_prop(owner, name, value):
            """Retain the importer's metadata on an otherwise ordinary object dictionary."""
            owner[name] = copy.deepcopy(value)

        def construct_modifier(ctx, obj):
            """Record per-instance construction without claiming the graph evaluates winding or normals correctly."""
            self.constructions.append((ctx, obj))

        self.module = _load_functions({"_set_prop": set_prop, "_reflected_face_modifier": construct_modifier})
        self.apply = self.module["_apply_reflected_faces"]
        self.culling = self.module["_culling"]

    def test_culling_precedence_is_resolved_before_reflection(self):
        """Explicit cull beats stencil and portable double-sided defaults, including declared no-draw culling."""
        both = {"doubleSided": True, "renderState": {"stencil": {"drawMode": "Both"}}}
        for mode, expected in (("None", (False, False, "none")),
                               ("Back", (True, False, "cullBack")),
                               ("Front", (True, True, "cullFront-reversed")),
                               ("FrontAndBack", (True, False, "frontAndBack"))):
            with self.subTest(mode=mode):
                material = copy.deepcopy(both)
                material["renderState"]["cull"] = mode
                self.assertEqual(expected, self.culling(material))
        self.assertEqual((False, False, "stencilBoth"), self.culling(both))
        self.assertEqual((False, False, "doubleSided"), self.culling({"doubleSided": True}))
        self.assertEqual((True, False, "singleSided"), self.culling({}))

    def test_front_face_and_stencil_preserve_their_winding_mapping(self):
        """Reflection routing consumes the already resolved source front face, without erasing cull-front behavior."""
        cases = (({"cull": "Back", "frontFace": "Clockwise"}, (True, True, "cullBack-reversed")),
                 ({"cull": "Front", "frontFace": "Clockwise"}, (True, False, "cullFront")),
                 ({"stencil": {"drawMode": "Clockwise"}}, (True, True, "stencilClockwise")),
                 ({"stencil": {"drawMode": "CounterClockwise"}}, (True, False, "stencilCounterClockwise")))
        for state, expected in cases:
            with self.subTest(state=state):
                self.assertEqual(expected, self.culling({"doubleSided": True, "renderState": state}))

    def test_versions_two_through_six_do_not_change_existing_instances(self):
        """Earlier package versions retain their prior rendering even when a reflection declaration is present."""
        for version in (2, 3, 4, 5, 6):
            with self.subTest(version=version):
                ctx = _context(version=version, material={"renderState": {"cull": "FrontAndBack"}})
                before = copy.deepcopy(ctx.manifest)
                obj = ctx.primitive_objects[0][3]
                self.apply(ctx)
                self.assertEqual({}, obj)
                self.assertFalse(obj.hide_render)
                self.assertFalse(obj.hide_viewport)
                self.assertEqual(before, ctx.manifest)
        self.assertEqual([], self.constructions)

    def test_version_seven_requires_an_explicit_supported_rule(self):
        """Missing and unknown rules must fail rather than infer a platform front-face convention."""
        for declaration in (None, {}, {"rule": None}, {"rule": "Unknown"}, "DrawnWinding"):
            with self.subTest(declaration=declaration):
                ctx = _context()
                ctx.manifest["reflectedFaces"] = declaration
                with self.assertRaisesRegex(self.module["PackageError"], "explicit AuthoredFront or DrawnWinding"):
                    self.apply(ctx)
                self.assertEqual({}, ctx.primitive_objects[0][3])
        self.assertEqual([], self.constructions)

    def test_authored_front_uses_native_rigid_behavior_and_reports_skinned_gap(self):
        """A rigid object's handedness does not establish a deformed skin's per-triangle front faces."""
        ctx = _context(rule="AuthoredFront", nodes=[{}, {"skin": 0}])
        self.apply(ctx)
        self.assertEqual("nativeAuthoredFront", ctx.primitive_objects[0][3]["mt_reflected_face_policy"])
        self.assertEqual("unresolvedSkinnedAuthoredFront", ctx.primitive_objects[1][3]["mt_reflected_face_policy"])
        self.assertEqual([], self.constructions)

    def test_drawn_winding_is_constructed_per_instance_without_mutating_shared_mesh_inputs(self):
        """Two uses of one mesh receive distinct modifier requests, including a skin's evaluated geometry."""
        ctx = _context(nodes=[{}, {"skin": 0}])
        before = copy.deepcopy(ctx.manifest)
        objects = [row[3] for row in ctx.primitive_objects]
        self.assertIs(objects[0].data, objects[1].data)
        original_data = objects[0].data
        self.apply(ctx)
        self.assertEqual(2, len(self.constructions))
        for index, obj in enumerate(objects):
            self.assertIs(ctx, self.constructions[index][0])
            self.assertIs(obj, self.constructions[index][1])
            self.assertIs(original_data, obj.data)
            self.assertEqual("drawnWinding", obj["mt_reflected_face_policy"])
        self.assertEqual(before, ctx.manifest)

    def test_both_sided_materials_bypass_the_modifier(self):
        """Visibility from both sides does not need an orientation correction, even for skinned instances."""
        cases = ({"doubleSided": True}, {"renderState": {"cull": "None"}},
                 {"renderState": {"stencil": {"drawMode": "Both"}}})
        for material in cases:
            with self.subTest(material=material):
                ctx = _context(material=material, nodes=[{"skin": 0}])
                self.apply(ctx)
                self.assertEqual("bothSides", ctx.primitive_objects[0][3]["mt_reflected_face_policy"])
        self.assertEqual([], self.constructions)

    def test_explicit_cull_overrides_both_sided_flags_in_the_instance_policy(self):
        """The modifier admission uses the actual material resolver rather than only portable doubleSided."""
        material = {"doubleSided": True,
                    "renderState": {"cull": "Back", "stencil": {"drawMode": "Both"}}}
        ctx = _context(material=material)
        self.apply(ctx)
        self.assertEqual("drawnWinding", ctx.primitive_objects[0][3]["mt_reflected_face_policy"])
        self.assertEqual(1, len(self.constructions))

    def test_no_draw_and_front_and_back_culling_hide_only_the_affected_primitive(self):
        """Source exclusions remain hidden and do not waste a normal-preserving modifier."""
        cases = ({"primitive": {"purpose": "NoDraw"}}, {"nodes": [{"role": "NoDraw"}]},
                 {"material": {"renderState": {"cull": "FrontAndBack"}}})
        for options in cases:
            with self.subTest(options=options):
                ctx = _context(**options)
                before = copy.deepcopy(ctx.manifest)
                self.apply(ctx)
                obj = ctx.primitive_objects[0][3]
                self.assertTrue(obj.hide_render)
                self.assertTrue(obj.hide_viewport)
                self.assertEqual("notDrawn", obj["mt_reflected_face_policy"])
                self.assertEqual(before, ctx.manifest)
        self.assertEqual([], self.constructions)

    def test_missing_material_stays_explicitly_unresolved(self):
        """A primitive without a material does not silently acquire an assumed source culling mode."""
        ctx = _context(primitive={"material": None})
        self.apply(ctx)
        obj = ctx.primitive_objects[0][3]
        self.assertEqual("unresolvedMissingMaterial", obj["mt_reflected_face_policy"])
        self.assertFalse(obj.hide_render)
        self.assertFalse(obj.hide_viewport)
        self.assertEqual([], self.constructions)

    def test_provenance_does_not_gate_the_declared_rule(self):
        """Evidence affects reporting; explicit DrawnWinding behavior is the same for each provenance label."""
        for provenance in (None, "Unknown", "Assumed", "Verified"):
            with self.subTest(provenance=provenance):
                ctx = _context()
                ctx.manifest["reflectedFaces"].update(provenance=provenance, evidence="test source")
                self.apply(ctx)
                self.assertEqual("drawnWinding", ctx.primitive_objects[0][3]["mt_reflected_face_policy"])
        self.assertEqual(4, len(self.constructions))

    def test_lowering_does_not_unhide_an_already_hidden_instance(self):
        """Layer or source visibility continues to own hiding when reflection requires a modifier."""
        ctx = _context()
        obj = ctx.primitive_objects[0][3]
        obj.hide_render = obj.hide_viewport = True
        self.apply(ctx)
        self.assertTrue(obj.hide_render)
        self.assertTrue(obj.hide_viewport)
        self.assertEqual("drawnWinding", obj["mt_reflected_face_policy"])


if __name__ == "__main__":
    unittest.main()
