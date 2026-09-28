# SPDX-License-Identifier: 0BSD
"""Exercise source rest visibility through the maintained importer without claiming Blender rendering."""

import types
import unittest

from test_numeric_animation import Owner, Package, channel, clip, load_module, manifest


class NodeVisibilityTests(unittest.TestCase):
    """Verify static inheritance, schema rejection and per-clip hidden rest restoration."""

    def setUp(self):
        """Load production functions and record native driver wiring separately from evaluated Blender behavior."""
        self.module, self.actions = load_module()
        self.drivers = []
        self.module["_animation_driver"] = lambda owner, path, variables, expression: self.drivers.append(
            (owner, path, variables, expression))

    def test_static_hidden_parent_drives_child_geometry_without_hiding_controllers(self):
        """A static package still creates inherited drivers, using omitted true for the visible child."""
        parent, child, geometry = Owner(), Owner(), Owner()
        geometry.hide_render = False
        geometry.hide_viewport = False
        source = {"nodes": [{"visible": False}, {"parent": 0}], "meshes": [{"primitives": [{}]}], "materials": []}
        context = types.SimpleNamespace(manifest=source, animations=[],
            nodes=[types.SimpleNamespace(object=parent, entry=source["nodes"][0]),
                   types.SimpleNamespace(object=child, entry=source["nodes"][1])],
            primitive_objects=[(1, 0, 0, geometry)])
        self.module["_make_animations"](context)
        self.assertEqual(0.0, parent["mt_visibility"])
        self.assertEqual(1.0, child["mt_visibility"])
        self.assertEqual(["own", "own*parent", "visible<0.5", "visible<0.5"], [row[3] for row in self.drivers])
        self.assertIs(parent, self.drivers[1][2][1][1])
        self.assertTrue(all(row[0] is geometry for row in self.drivers[2:]))
        self.assertEqual([], self.actions)

    def test_switching_to_a_clip_without_visibility_restores_hidden_source_rest(self):
        """The absent channel receives zero rest keys rather than the former hard-coded one."""
        package = Package()
        visibility = channel(package, "NodeVisibility", values=(1, 0), interpolation="Step", width=1)
        visibility["sourceDomain"] = "property-tracks"
        visibility["target"] = {"kind": "NodeVisibility", "index": 0, "layerIndex": -1}
        source = manifest([clip(0, [visibility]), clip(1, [channel(package, node=1)])])
        source["nodes"][0]["visible"] = False
        context = types.SimpleNamespace(manifest=source, package=package,
            animations=self.module["_animation_prepare"](source, package),
            nodes=[types.SimpleNamespace(object=Owner(), entry=entry) for entry in source["nodes"]],
            primitive_objects=[], property_targets={}, property_bindings={}, material_keys=[], materials={})
        self.module["_make_animations"](context)
        rest_actions = [action for action in self.actions if action["mt_animation_index"] == 1]
        curves = [curve for action in rest_actions for curve in action.container.fcurves
                  if curve.data_path == '["mt_visibility"]']
        self.assertEqual(1, len(curves))
        self.assertTrue(all(point.co[1] == 0 for point in curves[0].keyframe_points))

    def test_hidden_rest_requires_revision_nine_and_a_boolean(self):
        """Older layouts default visible but cannot silently accept newly hidden source nodes."""
        check = self.module["_check_manifest"]
        source = {"packageVersion": 9, "evaluationVersion": 2, "nodes": [{"visible": False}]}
        check(source)
        for version in (2, 4, 8):
            with self.subTest(version=version), self.assertRaises(self.module["PackageError"]):
                check(dict(source, packageVersion=version))
        with self.assertRaises(self.module["PackageError"]):
            check(dict(source, nodes=[{"visible": 0}]))
        with self.assertRaises(self.module["PackageError"]):
            check(dict(source, nodes=[{}]))
        check({"packageVersion": 2, "nodes": [{}]})


if __name__ == "__main__":
    unittest.main()
