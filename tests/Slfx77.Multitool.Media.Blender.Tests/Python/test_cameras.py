# SPDX-License-Identifier: 0BSD
"""Check camera protocol and construction without claiming evaluated Blender projection fidelity."""

import ast
from importer_sources import parse_source
import math
from pathlib import Path
import types
import unittest

import numpy as np

from test_numeric_animation import load_module


class Data(dict):
    """Retain native fields and expose the RNA limits checked before assignment."""

    def __init__(self, name):
        super().__init__()
        self.name = name
        self.bl_rna = types.SimpleNamespace(properties={
            name: types.SimpleNamespace(hard_min=0.000001, hard_max=1e38)
            for name in ("sensor_height", "lens", "ortho_scale", "clip_start", "clip_end")})


class CameraTests(unittest.TestCase):
    """Preserve camera/source indices independently from nonunique labels and native carrier limits."""

    def setUp(self):
        """Load only maintained production functions and use an in-memory Blender data surface."""
        self.module, _ = load_module()
        source = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
        parsed = parse_source(source)
        functions = [node for node in parsed.body if isinstance(node, ast.FunctionDef)
                     and node.name in ("_camera_scalar", "_make_cameras")]
        exec(compile(ast.Module(body=functions, type_ignores=[]), str(source), "exec"), self.module)
        self.data, self.objects, self.links = [], [], []

        def create_data(name):
            value = Data(name)
            self.data.append(value)
            return value

        def create_object(name, data):
            value = Data(name)
            value.data = data
            self.objects.append(value)
            return value

        self.scene = Data("scene")
        self.scene.collection = types.SimpleNamespace(objects=types.SimpleNamespace(link=self.links.append))
        self.module["bpy"] = types.SimpleNamespace(context=types.SimpleNamespace(scene=self.scene),
            data=types.SimpleNamespace(cameras=types.SimpleNamespace(new=create_data),
                                       objects=types.SimpleNamespace(new=create_object)))

    def test_shared_data_instances_keep_source_node_parents_and_unused_declarations(self):
        """Camera objects remain independent children of original controllers, including mesh controllers."""
        cameras = [{"name": "same", "perspective": {"verticalFieldOfViewRadians": math.pi / 3, "nearPlane": .1},
                    "native": {"type": "PERSP", "lensMillimeters": 12 / math.tan(math.pi / 6),
                               "nearPlane": .1, "farPlane": 1e30}},
                   {"name": "same", "orthographic": {"xMagnitude": -2, "yMagnitude": 1, "nearPlane": 0, "farPlane": 10}},
                   {"name": "unused", "orthographic": {"xMagnitude": 2, "yMagnitude": 1, "nearPlane": 0, "farPlane": 10},
                    "native": {"type": "ORTHO", "orthographicScale": 2, "nearPlane": 1e-6,
                               "farPlane": 10, "aspectRatio": 2}}]
        nodes = [types.SimpleNamespace(index=index, entry={"camera": camera}, object=Data("same"),
                 attach=Data("attach"), child_inverse=np.eye(4), owned=[]) for index, camera in enumerate((0, 0, 1))]
        context = types.SimpleNamespace(manifest={"cameras": cameras}, nodes=nodes)
        self.module["_make_cameras"](context)
        self.assertEqual(2, len(self.data))
        self.assertEqual(2, len(self.objects))
        self.assertIs(self.objects[0].data, self.objects[1].data)
        self.assertIs(self.objects[0].parent, nodes[0].attach)
        self.assertIs(self.objects[1].parent, nodes[1].attach)
        self.assertEqual(0, self.objects[0]["mt_node_index"])
        self.assertEqual(1, self.objects[1]["mt_node_index"])
        self.assertEqual(cameras[1], nodes[2].object["mt_camera"])
        self.assertEqual(cameras, self.scene["mt_cameras"])
        self.assertTrue(self.data[1].use_fake_user)
        self.assertEqual("VERTICAL", self.data[0].sensor_fit)
        self.assertEqual(24, self.data[0].sensor_height)
        self.assertEqual(1e30, self.data[0].clip_end)
        self.assertEqual(2, self.data[1]["mt_camera_aspect_ratio"])

    def test_rna_range_rejects_before_mutating_lens(self):
        """A Blender version's narrower carrier fails explicitly before silently clamping the source lens."""
        data = Data("camera")
        data.bl_rna.properties["lens"].hard_max = 10
        with self.assertRaisesRegex(self.module["PackageError"], "RNA range"):
            self.module["_camera_scalar"](data, "lens", 20)
        self.assertFalse(hasattr(data, "lens"))

    def test_schema_requires_camera_revision_and_valid_indices(self):
        """v10 composes with hidden rest; historical revisions must not silently ignore camera declarations."""
        document = {"packageVersion": 10, "evaluationVersion": 2, "animationCount": 0,
                    "nodes": [{"camera": 0, "visible": False}],
                    "cameras": [{"perspective": {"verticalFieldOfViewRadians": 1, "nearPlane": .1}}]}
        self.module["_check_manifest"](document)
        for revision in (2, 8, 9):
            with self.subTest(revision=revision), self.assertRaisesRegex(self.module["PackageError"], "version 10"):
                self.module["_check_manifest"](dict(document, packageVersion=revision))
        for index in (-1, 1, True, "0"):
            with self.subTest(index=index), self.assertRaisesRegex(self.module["PackageError"], "absent camera"):
                self.module["_check_manifest"](dict(document, nodes=[{"camera": index}]))


if __name__ == "__main__":
    unittest.main()
