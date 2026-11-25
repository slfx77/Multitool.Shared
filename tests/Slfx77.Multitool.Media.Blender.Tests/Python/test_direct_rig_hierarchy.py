# SPDX-License-Identifier: 0BSD
"""Check source-helper admission and real importer ownership without launching Blender."""

import ast
import copy
import importlib.util
from pathlib import Path
from types import SimpleNamespace
import unittest
from unittest.mock import patch

import numpy as np

from test_armature_preparation_request import load_functions


class Object(dict):
    def __init__(self, name, data=None):
        super().__init__()
        self.name, self.data, self.parent = name, data, None
        self.matrix_basis = np.eye(4, dtype=np.float32)
        self.matrix_parent_inverse = np.eye(4, dtype=np.float32)

    @property
    def matrix_world(self):
        parent = self.parent.matrix_world if self.parent is not None else np.eye(4, dtype=np.float32)
        return parent @ self.matrix_parent_inverse @ self.matrix_basis


class Collection(dict):
    def __init__(self, name):
        super().__init__()
        self.name, self.linked = name, []
        self.objects = self.children = SimpleNamespace(link=self.linked.append)


class DirectSourceHierarchyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.directory = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python"
        spec = importlib.util.spec_from_file_location("direct_rig_hierarchy_tested", cls.directory / "direct_rig_hierarchy.py")
        cls.module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(cls.module)
        cls.validators = load_functions()["model"]

    def payload(self):
        def matrix(x=0, y=0, z=0):
            result = np.eye(4, dtype=np.float32).ravel().tolist()
            result[12:15] = [x, y, z]
            return result

        nodes = [{"name": "joint", "parent": 3, "children": [1], "localMatrix": matrix()},
                 {"name": "child", "parent": 0, "children": [], "localMatrix": matrix()},
                 {"name": "mesh carrier", "parent": 3, "children": [], "localMatrix": matrix(), "mesh": 0, "skin": 0},
                 {"name": "helper", "parent": 4, "children": [0, 2], "localMatrix": matrix(2, 3, 4)},
                 {"name": "axis root", "children": [3], "localMatrix": matrix(7, -2, 5)}]
        return {"nodes": nodes, "directRigs": [{"skin": 0, "boneNodes": [0, 1]}],
                "meshes": [{"primitives": [{}]}],
                "directHierarchy": {"version": 1, "nodes": [
                    {"node": 2, "localMatrix": matrix(), "worldMatrix": matrix(9, 1, 9)},
                    {"node": 3, "localMatrix": matrix(2, 3, 4), "worldMatrix": matrix(9, 1, 9)},
                    {"node": 4, "localMatrix": matrix(7, -2, 5), "worldMatrix": matrix(7, -2, 5)}]}}

    def test_complete_original_order_and_legacy_absence(self):
        payload = self.payload()
        rows = self.module.validate(self.validators, payload, payload["directRigs"])
        self.assertIs(rows, payload["directHierarchy"]["nodes"])
        del payload["directHierarchy"]
        self.assertIsNone(self.module.validate(self.validators, payload, payload["directRigs"]))
        self.assertEqual({}, self.module.create(self.validators, SimpleNamespace(manifest=payload), payload["directRigs"]))

    def test_missing_repeated_bone_and_reordered_rows_are_refused(self):
        rows = self.payload()["directHierarchy"]["nodes"]
        invalid = (rows[:-1], [rows[0], rows[0], rows[2]], list(reversed(rows)),
                   [{"node": 0, "worldMatrix": rows[0]["worldMatrix"]}, *rows])
        for replacement in invalid:
            with self.subTest(nodes=replacement):
                payload = self.payload()
                payload["directHierarchy"]["nodes"] = replacement
                with self.assertRaises(self.validators.PackageError):
                    self.module.validate(self.validators, payload, payload["directRigs"])

    def test_source_parent_disagreement_and_cycles_are_refused(self):
        for mode in ("parent", "duplicate", "cycle"):
            with self.subTest(mode=mode):
                payload = self.payload()
                nodes = payload["nodes"]
                if mode == "parent":
                    nodes[2]["parent"] = 4
                elif mode == "duplicate":
                    nodes[4]["children"].append(2)
                else:
                    nodes[4]["parent"] = 3
                    nodes[3]["children"].append(4)
                with self.assertRaises(self.validators.PackageError):
                    self.module.validate(self.validators, payload, payload["directRigs"])

    def test_helper_below_a_joint_needs_a_different_attachment(self):
        payload = self.payload()
        payload["nodes"][3]["children"].remove(2)
        payload["nodes"][0]["children"].append(2)
        payload["nodes"][2]["parent"] = 0
        with self.assertRaisesRegex(self.validators.PackageError, "source-bone"):
            self.module.validate(self.validators, payload, payload["directRigs"])

    def split_payload(self):
        """A Granny 1 split rig: joint a, the identity split node, joint b, a root bone node and a mesh carrier."""
        def matrix(x=0, y=0, z=0):
            result = np.eye(4, dtype=np.float32).ravel().tolist()
            result[12:15] = [x, y, z]
            return result

        nodes = [{"name": "bone0_scaleShear", "parent": 3, "children": [1], "localMatrix": matrix(0, 1, 0)},
                 {"name": "bone1", "parent": 0, "children": [2], "localMatrix": matrix()},
                 {"name": "bone1_scaleShear", "parent": 1, "children": [], "localMatrix": matrix(0, 2, 0)},
                 {"name": "bone0", "children": [0], "localMatrix": matrix()},
                 {"name": "mesh", "children": [], "localMatrix": matrix(), "mesh": 0, "skin": 0}]
        return {"nodes": nodes, "directRigs": [{"skin": 0, "boneNodes": [0, 2]}],
                "meshes": [{"primitives": [{}]}],
                "directHierarchy": {"version": 1, "folded": [1], "nodes": [
                    {"node": 3, "localMatrix": matrix(), "worldMatrix": matrix()},
                    {"node": 4, "localMatrix": matrix(), "worldMatrix": matrix()}]}}

    def test_folded_split_node_needs_no_row_and_no_bone_attachment(self):
        payload = self.split_payload()
        rows = self.module.validate(self.validators, payload, payload["directRigs"])
        self.assertEqual([3, 4], [row["node"] for row in rows])
        unfolded = self.split_payload()
        del unfolded["directHierarchy"]["folded"]
        with self.assertRaisesRegex(self.validators.PackageError, "source-bone"):
            self.module.validate(self.validators, unfolded, unfolded["directRigs"])

    def test_a_folded_node_must_be_an_identity_split_node_below_a_joint(self):
        def moved(payload):
            payload["nodes"][1]["localMatrix"][12] = 1.0

        def meshed(payload):
            payload["nodes"][1]["mesh"] = 0

        def unsorted(payload):
            payload["directHierarchy"]["folded"] = [1, 1]

        def joint(payload):
            payload["directHierarchy"]["folded"] = [0, 1]

        def root(payload):
            payload["directHierarchy"]["folded"] = [1, 3]
            payload["directHierarchy"]["nodes"] = payload["directHierarchy"]["nodes"][1:]

        def helper_below_split(payload):
            payload["nodes"][1]["children"].append(4)
            payload["nodes"][4]["parent"] = 1

        for change in (moved, meshed, unsorted, joint, root, helper_below_split):
            with self.subTest(change=change.__name__):
                payload = self.split_payload()
                change(payload)
                with self.assertRaises(self.validators.PackageError):
                    self.module.validate(self.validators, payload, payload["directRigs"])

    def test_granny1_bind_metadata_reaches_the_bone_and_the_pose_bone(self):
        names = ["joint a", "joint b"]
        owner = Object("rig")
        owner.data = SimpleNamespace(bones={name: Object(name) for name in names})
        owner.pose = SimpleNamespace(bones={name: Object(name) for name in names})
        bind = '{"version":1,"policy":"GRANNY1_1_2B_PC53_BIND","frameBits":[0]}'
        rigs = [{"skin": 0, "boneNodes": [0, 2], "granny1Binds": [bind, None]}]
        ctx = SimpleNamespace(manifest={"nodes": []}, armatures={0: (owner, names)})
        model = SimpleNamespace(_set_prop=lambda obj, key, value: obj.__setitem__(key, value)
                                if value is not None else None)
        self.module.link_rigs(model, ctx, {}, rigs)
        for bones in (owner.data.bones, owner.pose.bones):
            self.assertEqual(bind, bones["joint a"]["mt_granny1_bind"])
            self.assertNotIn("mt_granny1_bind", bones["joint b"])
        for invalid in ([bind], [bind, 7], "text", [bind, "x" * 1025]):
            with self.subTest(binds=invalid):
                payload = self.split_payload()
                payload["directRigs"][0]["granny1Binds"] = invalid
                with self.assertRaises(self.validators.PackageError):
                    self.module.validate(self.validators, payload, payload["directRigs"])

    def test_invalid_local_and_source_world_storage_are_refused(self):
        for field in ("localMatrix", "worldMatrix"):
            with self.subTest(field=field):
                payload = self.payload()
                row = payload["nodes"][2] if field == "localMatrix" else payload["directHierarchy"]["nodes"][0]
                row[field][0] = float("nan")
                with self.assertRaises(self.validators.PackageError):
                    self.module.validate(self.validators, payload, payload["directRigs"])

    def test_source_objects_link_real_geometry_without_double_transform(self):
        payload = self.payload()
        original = copy.deepcopy(payload)
        created, collections = [], []

        def new_object(name, data):
            result = Object(name, data)
            created.append(result)
            return result

        def new_collection(name):
            result = Collection(name)
            collections.append(result)
            return result

        scene_collection = Collection("scene")
        bpy = SimpleNamespace(data=SimpleNamespace(objects=SimpleNamespace(new=new_object),
                                                  collections=SimpleNamespace(new=new_collection)),
                              context=SimpleNamespace(scene=SimpleNamespace(collection=scene_collection)))
        matrix = SimpleNamespace(Identity=lambda _: np.eye(4, dtype=np.float32))
        root, owner = Object("mt_root"), Object("rig")
        owner.parent = root
        names = ["joint", "child"]
        owner.data = SimpleNamespace(bones={name: Object(name) for name in names})
        owner.pose = SimpleNamespace(bones={name: Object(name) for name in names})
        ctx = SimpleNamespace(manifest=payload, root=root, armatures={0: (owner, names)}, nodes=[],
                              geometry={(0, 0): SimpleNamespace(mesh=SimpleNamespace(name="geometry"))},
                              primitive_objects=[], direct_node_owners={0: [owner.data.bones["joint"]],
                                                                        1: [owner.data.bones["child"]]})
        model = SimpleNamespace(**vars(self.validators), BONE_DISPLAY_METERS=.1, _root_scale=lambda _: 1,
                                _clip_name=lambda name: name,
                                _matrix_from_row_major=lambda values: np.asarray(values, dtype=np.float32).reshape(4, 4).T,
                                _matrix_to_row_major=lambda value: value.T.ravel().tolist(),
                                _set_prop=lambda obj, key, value: obj.__setitem__(key, value) if value is not None else None,
                                _NodeRecord=lambda index, entry, obj, world, inverse:
                                SimpleNamespace(index=index, entry=entry, object=obj, world=world, child_inverse=inverse))
        path = self.directory / "armature_actions.py"
        tree = ast.parse(path.read_text(encoding="utf-8"))
        function = next(node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name == "_make_objects")
        namespace = {"bpy": bpy, "Matrix": matrix, "direct_rig_hierarchy": self.module}
        exec(compile(ast.Module(body=[function], type_ignores=[]), str(path), "exec"), namespace)
        with patch.dict("sys.modules", {"bpy": bpy, "mathutils": SimpleNamespace(Matrix=matrix)}):
            namespace["_make_objects"](model, ctx)
        self.assertEqual(original, payload)
        self.assertEqual(1, len(collections))
        self.assertEqual("Source hierarchy", collections[0].name)
        self.assertEqual(3, len(collections[0].linked))
        self.assertEqual(4, len(created))  # Three source carriers, one original primitive, no duplicate bones.
        carrier, helper, axis = (ctx.nodes[index].object for index in (2, 3, 4))
        mesh = ctx.primitive_objects[0][3]
        self.assertIs(carrier.parent, helper)
        self.assertIs(helper.parent, axis)
        self.assertIs(axis.parent, root)
        np.testing.assert_array_equal(carrier.matrix_world[:3, 3], [9, 1, 9])
        np.testing.assert_array_equal(helper.matrix_parent_inverse.T.ravel(), payload["nodes"][3]["localMatrix"])
        np.testing.assert_array_equal(ctx.nodes[2].world.T.ravel(), carrier["mt_source_world_matrix"])
        self.assertIs(mesh.parent, root)
        self.assertIs(owner.parent, root)
        np.testing.assert_array_equal(mesh.matrix_world, np.eye(4))
        self.assertIs(carrier["mt_mesh_0000"], mesh)
        self.assertIs(mesh["mt_source_node"], carrier)
        self.assertIs(helper["mt_rig_0000"], owner)
        self.assertEqual("joint", helper["mt_joint_0000_0000"])
        self.assertIs(owner["mt_source_parent_0000"], helper)
        self.assertEqual(3, owner.data.bones["joint"]["mt_source_parent_index"])
        self.assertEqual([carrier, mesh], ctx.direct_node_owners[2])


if __name__ == "__main__":
    unittest.main()
