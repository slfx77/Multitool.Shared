# SPDX-License-Identifier: 0BSD
"""Exercise the actual native numeric importer with a bounded, explicit fake Blender surface."""

import ast
import copy
import io
import json
import math
from pathlib import Path
import types
import unittest
from contextlib import closing

import numpy as np


class Collection(list):
    """Represent a Blender collection whose new operation returns a typed fake datablock."""

    def __init__(self, factory):
        super().__init__()
        self.factory = factory

    def new(self, *args, **kwargs):
        item = self.factory(*args, **kwargs)
        self.append(item)
        return item


class Points(list):
    """Retain the exact Float32 coordinates written through foreach_set."""

    def add(self, count):
        self.extend(types.SimpleNamespace() for _ in range(count))

    def foreach_set(self, name, values):
        for point, value in zip(self, np.asarray(values).reshape((-1, 2)), strict=True):
            setattr(point, name, tuple(value))


class Curve:
    """Record the native data path, component, interpolation and handles."""

    def __init__(self, data_path, index):
        self.data_path, self.array_index = data_path, index
        self.keyframe_points = Points()

    def update(self):
        self.updated = True


class Action(dict):
    """Provide the strict Blender 5 layer/strip/slot/channelbag route used by production."""

    def __init__(self, name):
        super().__init__()
        self.name = name
        self.container = types.SimpleNamespace(fcurves=Collection(Curve))
        self.slots = Collection(lambda **kwargs: types.SimpleNamespace(**kwargs))
        self.layers = Collection(lambda **kwargs: types.SimpleNamespace(strips=Collection(
            lambda **unused: types.SimpleNamespace(channelbag=lambda slot, ensure: self.container))))


class Owner(dict):
    """Keep animation state and action-slot assignments separate for every object or shape-key owner."""

    def __init__(self):
        super().__init__()
        self.animation_data = None
        self.location, self.scale = (3, 4, 5), (1, 2, 3)
        self.rotation_quaternion = (1, 0, 0, 0)

    def animation_data_create(self):
        if self.animation_data is None:
            self.animation_data = types.SimpleNamespace(action=None, nla_tracks=Collection(
                lambda: types.SimpleNamespace(strips=Collection(
                    lambda name, frame, action: types.SimpleNamespace(name=name, action=action)))))
        return self.animation_data


class Block:
    """Expose source-order shape keys with escaped Blender RNA paths."""

    def __init__(self, name, value=0):
        self.name, self.value = name, value
        self.slider_min, self.slider_max = 0, 1

    def path_from_id(self, property_name):
        return "key_blocks[%s].%s" % (json.dumps(self.name), property_name)


class Mesh:
    """Copy associated shape-key data so tests can detect a shared-instance animation leak."""

    def __init__(self):
        self.users = 2
        self.shape_keys = Owner()
        self.shape_keys.key_blocks = [Block("Basis"), Block('duplicate"name', .1), Block("other", .2)]

    def copy(self):
        result = copy.deepcopy(self)
        result.users = 1
        return result


class Package:
    """Own stream bytes and enforce matching sizes before returning a bounded cursor."""

    def __init__(self):
        self.streams, self.opens = {}, 0

    def add(self, values):
        path = "streams/animation_%d.bin" % len(self.streams)
        payload = np.asarray(values, dtype="<f4").ravel().tobytes()
        self.streams[path] = payload
        return {"path": path, "componentType": "Float32", "components": 1,
                "count": len(payload) // 4, "byteStride": 4, "byteLength": len(payload)}

    def open_stream(self, stream, component_type, components, count, what):
        self.opens += 1
        if (component_type != stream["componentType"] or components != 1
                or len(self.streams[stream["path"]]) != count * 4):
            raise RuntimeError("Invalid fixture stream declaration: " + what)
        return io.BytesIO(self.streams[stream["path"]])


def load_module():
    """Load production definitions without importing bpy or running the importer's command-line entry point."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    names = {"PackageError", "_make_animations", "_check_manifest", "_build"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef))
                and (node.name in names or node.name.startswith("_animation_"))]
    actions = Collection(Action)
    scene = {"frames": []}
    surface = types.SimpleNamespace(render=types.SimpleNamespace(), frame_set=scene["frames"].append)

    def set_prop(owner, name, value):
        if isinstance(owner, dict):
            owner[name] = value
        else:
            setattr(owner, name, value)

    namespace = {"np": np, "math": math, "closing": closing, "F32": np.dtype("<f4"),
                 "ANIMATION_FPS": 32, "ANIMATION_MAXIMUM_FRAME": 1_048_574,
                 "ANIMATION_MAXIMUM_KEYS": 1_048_576, "ANIMATION_MAXIMUM_BYTES": 128 * 1024 * 1024,
                 "PACKAGE_VERSION": 2, "BIND_PROJECTION_PACKAGE_VERSION": 3,
                 "_clip_name": lambda value: value, "_set_prop": set_prop, "_progress": lambda text: None,
                 "_optional_int": lambda value, default=None: default if value is None else int(value),
                 "bpy": types.SimpleNamespace(data=types.SimpleNamespace(actions=actions),
                                              context=types.SimpleNamespace(scene=surface))}
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace, actions


def channel(package, property_name="Translation", node=0, times=(0, 1), values=(1, 2, 3, 4, 5, 6),
            interpolation="Linear", width=3, offset=0):
    """Construct the actual scalar-stream channel contract, keeping source indices independent of names."""
    return {"sourceDomain": "test-source", "sourceTrack": 7, "node": node, "property": property_name,
            "componentOffset": offset, "width": width, "interpolation": interpolation,
            "times": package.add(times), "values": package.add(values)}


def manifest(clips, nodes=2):
    """Create rigid authored-TRS nodes with duplicate display names and complete clip identities."""
    return {"packageVersion": 4, "animationCount": max(item["sourceIndex"] for item in clips) + 1, "animations": clips,
            "nodes": [{"name": "same", "trs": {}} for _ in range(nodes)], "skins": []}


def clip(source_index, channels, duration=1):
    """Retain source order and original metadata under a deliberately nonunique display label."""
    return {"sourceIndex": source_index, "name": "same", "durationSeconds": duration,
            "channels": channels, "metadata": {"original": source_index}}


class NumericAnimationTests(unittest.TestCase):
    """Check scalar representation, source identity, rest restoration and isolated instance ownership."""

    def setUp(self):
        self.module, self.actions = load_module()
        self.package = Package()

    def context(self, source):
        nodes = [types.SimpleNamespace(object=Owner(), entry=entry) for entry in source["nodes"]]
        prepared = self.module["_animation_prepare"](source, self.package)
        return types.SimpleNamespace(manifest=source, package=self.package, animations=prepared,
                                     nodes=nodes, primitive_objects=[])

    def test_cubic_free_handles_retain_seconds_derivatives_in_frame_units(self):
        raw = channel(self.package, times=(.125, .75), values=(0, 2, 3, -4, 7, 0),
                      interpolation="CubicSpline", width=1, property_name="EulerRotation", offset=2)
        prepared = self.module["_animation_prepare"](manifest([clip(0, [raw])]), self.package)[0]["channels"][0]
        container = types.SimpleNamespace(fcurves=Collection(Curve))
        curve = self.module["_animation_fcurve"](container, "rotation_euler", 2, prepared, 0)
        first, last = curve.keyframe_points
        self.assertEqual((4, 2), first.co)
        self.assertEqual((24, 7), last.co)
        self.assertEqual("BEZIER", first.interpolation)
        self.assertEqual("FREE", first.handle_right_type)
        self.assertAlmostEqual(2 + 3 * .625 / 3, first.handle_right[1], places=6)
        self.assertAlmostEqual(7 + 4 * .625 / 3, last.handle_left[1], places=6)
        self.assertAlmostEqual(4 + 20 / 3, first.handle_right[0], places=6)
        self.assertEqual("CONSTANT", curve.extrapolation)

    def test_first_clip_is_global_and_absent_components_receive_only_rest_keys(self):
        source = manifest([clip(11, [channel(self.package)]),
                           clip(19, [channel(self.package, "Scale", node=1)])])
        context = self.context(source)
        self.module["_make_animations"](context)
        self.assertEqual(11, context.nodes[0].object.animation_data.action["mt_animation_index"])
        self.assertIsNone(context.nodes[1].object.animation_data.action)
        self.assertEqual(2, len(self.actions))
        for action in self.actions:
            self.assertTrue(action.use_fake_user)
            self.assertEqual(1, len(action.slots))
            self.assertEqual(1, len(action["mt_animation_channels"]))
        self.assertTrue(context.nodes[1].object.animation_data.nla_tracks[0].mute)
        second = self.actions[1]
        rest = {curve.array_index: curve.keyframe_points[0].co[1]
                for curve in second.container.fcurves if curve.data_path == "location"}
        self.assertEqual({0: 3, 1: 4, 2: 5}, rest)
        self.assertEqual(7, len(second["mt_animation_rest_components"]))

    def test_each_clip_resets_components_animated_only_in_another_clip(self):
        source = manifest([clip(0, [channel(self.package)]), clip(1, [channel(self.package, "Scale")])])
        context = self.context(source)
        self.module["_make_animations"](context)
        second_location = [curve for curve in self.actions[1].container.fcurves if curve.data_path == "location"]
        self.assertEqual([3, 4, 5], [curve.keyframe_points[0].co[1] for curve in second_location])
        self.assertTrue(all(curve.keyframe_points[0].interpolation == "CONSTANT" for curve in second_location))
        self.assertEqual(0, context.nodes[0].object.animation_data.action["mt_animation_index"])

    def test_morph_actions_cover_all_primitives_without_driving_shared_instances(self):
        raw = channel(self.package, "MorphWeights", values=(-.5, .75), width=1, offset=1)
        source = manifest([clip(0, [raw])])
        source["meshes"] = [{"morphWeights": [.1, .2], "primitives": [{"morphs": [{}, {}]}, {"morphs": [{}, {}]}]}]
        source["nodes"][0].update(mesh=0, morphWeights=[.25, -.5])
        source["nodes"][1].update(mesh=0)
        context = self.context(source)
        originals = [Mesh(), Mesh()]
        for node in range(2):
            for primitive, mesh in enumerate(originals):
                obj = Owner()
                obj.data = mesh
                context.primitive_objects.append((node, 0, primitive, obj))
        self.module["_make_animations"](context)
        self.assertEqual(2, len(self.actions))
        for index, action in enumerate(self.actions):
            self.assertEqual("KEY", action.slots[0].id_type)
            self.assertEqual(index, action["mt_primitive_index"])
            animated_mesh = context.primitive_objects[index][3].data
            self.assertIsNot(animated_mesh.shape_keys, originals[index].shape_keys)
            self.assertIsNone(originals[index].shape_keys.animation_data)
            self.assertEqual(.2, originals[index].shape_keys.key_blocks[2].value)
            rest = next(curve for curve in action.container.fcurves if 'duplicate\\"name' in curve.data_path)
            self.assertEqual(.25, rest.keyframe_points[0].co[1])

    def test_invalid_animation_is_rejected_before_scene_clear(self):
        source = manifest([clip(0, [channel(self.package, times=(0, 0))])])
        touched = []
        self.module["_clear_scene"] = lambda: touched.append(True)
        context = types.SimpleNamespace(manifest=source, package=self.package)
        with self.assertRaises(self.module["PackageError"]):
            self.module["_build"](context)
        self.assertEqual([], touched)
        self.assertEqual([], self.actions)

    def test_duplicate_targets_cubic_morph_overshoot_and_budget_are_rejected(self):
        raw = channel(self.package)
        with self.assertRaises(self.module["PackageError"]):
            self.context(manifest([clip(0, [raw, raw])]))
        raw = channel(self.package, "MorphWeights", values=(0, 0, 40, 0, 0, 0), width=1,
                      interpolation="CubicSpline")
        source = manifest([clip(0, [raw])])
        source["nodes"][0]["mesh"] = 0
        source["meshes"] = [{"primitives": [{"morphs": [{}]}]}]
        with self.assertRaises(self.module["PackageError"]):
            self.context(source)
        self.module["ANIMATION_MAXIMUM_BYTES"] = 32
        self.package.opens = 0
        with self.assertRaises(self.module["PackageError"]):
            self.context(manifest([clip(0, [channel(self.package)])]))
        self.assertEqual(0, self.package.opens)

    def test_version_four_requires_payload_and_static_versions_remain_admitted(self):
        check = self.module["_check_manifest"]
        check({"packageVersion": 2})
        check({"packageVersion": 3, "skins": [{"bindProjection": {}}]})
        with self.assertRaises(self.module["PackageError"]):
            check({"packageVersion": 4})
        with self.assertRaises(self.module["PackageError"]):
            check({"packageVersion": 2, "animations": [{}]})


if __name__ == "__main__":
    unittest.main()
