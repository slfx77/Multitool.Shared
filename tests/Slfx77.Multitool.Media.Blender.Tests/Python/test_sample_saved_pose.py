# SPDX-License-Identifier: 0BSD
"""Exercise the saved-pose sampler with a small native-API double, not native fidelity evidence."""

import hashlib
import importlib.util
import io
import json
from pathlib import Path
import struct
from types import SimpleNamespace as NS
import unittest

import numpy as np


SOURCE = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/sample_saved_pose.py"
SPEC = importlib.util.spec_from_file_location("sample_saved_pose_tested", SOURCE)
SAMPLER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(SAMPLER)


def bits(value):
    return struct.unpack("<I", struct.pack("<f", value))[0]


class Bulk(list):
    """A native collection whose foreach_get flattens its rows."""

    def __init__(self, rows, width):
        super().__init__(rows)
        self.width = width

    def foreach_get(self, _name, out):
        out[:] = [part for row in self for part in (row if self.width > 1 else (row,))]


class Mesh:
    def __init__(self, rows, points=None, props=None, corners=(), normals=()):
        self.vertices = Bulk(rows, 3)
        self.loops = Bulk(corners, 1)
        self.corner_normals = Bulk(normals, 3)
        self.attributes = {}
        self.props = dict(props or {})
        if points is not None:
            self.attributes[SAMPLER.POINT_ATTRIBUTE] = NS(domain="POINT", data_type="INT", data=Bulk(points, 1))

    def get(self, key):
        return self.props.get(key)


class Evaluated:
    def __init__(self, owner):
        self.owner = owner
        x, y, z = owner.offset
        (a, b, c), (d, e, f), (g, h, i) = owner.linear
        self.matrix_world = [[a, b, c, x], [d, e, f, y], [g, h, i, z], [0, 0, 0, 1]]

    def to_mesh(self, preserve_all_data_layers=False, depsgraph=None):
        owner = self.owner
        owner.meshes += 1
        action = owner.rig.animation_data.action if owner.rig.animation_data is not None else None
        shift = (action.speed if action is not None else 0.) * owner.scene.ctime
        # A shown depth-bias modifier pushes every vertex along +Y, standing in for its normal.
        lift = sum(item.strength for item in owner.modifiers if item.show_viewport)
        rows = [(x + shift, y + lift, z) for x, y, z in owner.rest]
        return Mesh(rows, owner.points if preserve_all_data_layers else None, corners=owner.corners,
                    normals=owner.normals)

    def to_mesh_clear(self):
        self.owner.cleared += 1


class MeshObject:
    type = "MESH"

    def __init__(self, scene, name, rest, rig, points=None, identity=(0, 0, 0), offset=(10., 0., 0.),
                 corners=(), normals=(), mode=None, linear=((1, 0, 0), (0, 1, 0), (0, 0, 1))):
        node, mesh, primitive = identity
        self.scene, self.name, self.rest, self.rig, self.points, self.offset = scene, name, rest, rig, points, offset
        self.corners, self.normals, self.linear = list(corners), list(normals), linear
        self.props = {"mt_node_index": node, "mt_mesh_index": mesh, "mt_primitive_index": primitive,
                      "mt_source_rig": rig}
        props = {"mt_mesh_index": mesh, "mt_primitive_index": primitive}
        if mode is not None:
            props["mt_normal_mode"] = mode
        self.data = Mesh(rest, points, props, self.corners, self.normals)
        self.modifiers = []
        self.meshes = self.cleared = 0
        self.hide_viewport = False
        self.animation_data = None
        self.removed = []

    def driver_remove(self, path):
        self.removed.append(path)
        self.animation_data.drivers = [item for item in self.animation_data.drivers if item.data_path != path]

    def get(self, key):
        return self.props.get(key)

    def evaluated_get(self, _graph):
        return Evaluated(self)


class Rig:
    type = "ARMATURE"

    def __init__(self, name, skin, bind=SAMPLER.DIRECT_BIND):
        self.name = name
        self.props = {"mt_bind": bind, "mt_skin_index": skin}
        self.animation_data = None

    def get(self, key):
        return self.props.get(key)

    def animation_data_create(self):
        if self.animation_data is None:
            self.animation_data = NS(action=None, action_slot=None, nla_tracks=[NS(mute=True)])
        return self.animation_data


class Action:
    def __init__(self, name, skin, clip, speed=0., paths=('pose.bones["root"].location',)):
        self.name, self.speed = name, speed
        self.props = {"mt_skin_index": skin, "mt_animation_index": clip}
        self.slots = [NS(name="OB" + name)]
        self.is_empty, self.is_action_layered = not paths, True
        bag = NS(fcurves=[NS(data_path=path) for path in paths])
        self.layers = [NS(strips=[NS(type="KEYFRAME", channelbags=[bag])])]

    def get(self, key):
        return self.props.get(key)


class NodeAction:
    """One matrix-controller object action for one node and clip, as actions._animation_action names it."""

    def __init__(self, node, clip, speed=0.):
        self.name, self.speed = "mt_clip_%04d_node_%04d" % (clip, node), speed
        self.props = {"mt_animation_index": clip, "mt_node_index": node}
        self.slots = [NS(name="OB" + self.name)]

    def get(self, key):
        return self.props.get(key)


class Controller:
    """A node controller holding one muted stashed track per clip action, the first clip active."""
    type = "EMPTY"

    def __init__(self, name, node, actions, muted=True):
        self.name = name
        self.props = {"mt_node_index": node}
        tracks = [NS(mute=muted, strips=[NS(action=action, action_slot=action.slots[0])]) for action in actions]
        self.animation_data = NS(action=actions[0], action_slot=actions[0].slots[0], nla_tracks=tracks)

    def get(self, key):
        return self.props.get(key)


class Scene:
    def __init__(self):
        self.objects, self.calls, self.ctime = [], [], 0.
        self.render = NS(fps=32, fps_base=1., frame_map_old=100, frame_map_new=100)
        self.props = {"mt_animation_fps": 32}

    def get(self, key):
        return self.props.get(key)

    def frame_set(self, frame, subframe=0.):
        self.calls.append((frame, subframe))
        self.ctime = frame + subframe


class Native:
    """Only supplies native calls; validation, structure, assignment and layout are production code."""

    def __init__(self, scene, actions, shape_keys=(), collections=()):
        self.app = NS(version=(5, 1, 1))
        self.context = NS(scene=scene, evaluated_depsgraph_get=lambda: "graph")
        self.data = NS(actions=actions, shape_keys=list(shape_keys), collections=list(collections))


class Recorder(io.BytesIO):
    def __init__(self):
        super().__init__()
        self.sizes = []

    def write(self, data):
        self.sizes.append(len(data))
        return super().write(data)


def request(times=(0., .5), clips=(0,), maximum=1 << 30, route=SAMPLER.DIRECT_ROUTE, normals=False):
    payload = {"version": 3, "route": route, "normals": normals, "framesPerSecond": 32,
               "maximumReceiptBytes": maximum, "maximumVertices": 1 << 22,
               "clips": [{"clipIndex": clip, "timeBits": [bits(time) for time in times]} for clip in clips]}
    raw = json.dumps(payload).encode("utf-8")
    return payload, raw


def scene_with(actions, objects=1, points=None):
    scene, rig = Scene(), Rig("Rig", 0)
    scene.objects.append(rig)
    for index in range(objects):
        rest = [(0., 0., 0.), (1., 0., 0.)] if index == 0 else [(0., 1., 0.), (0., 2., 0.), (0., 3., 0.)]
        scene.objects.append(MeshObject(scene, "Body.%03d" % index, rest, rig, points if index == 0 else None,
                                        (2, 0, index)))
    return scene, rig, Native(scene, actions)


def matrix_scene(actions, skinned=True, muted=True):
    """A matrix-controller scene: one animated controller and one mesh deformed through an inverse-bind rig."""
    scene, controller = Scene(), Controller("root", 0, actions, muted)
    scene.objects.append(controller)
    body = MeshObject(scene, "triangle.000", [(0., 0., 0.), (1., 0., 0.)], controller, identity=(1, 0, 0))
    del body.props["mt_source_rig"]
    if skinned:
        rig = Rig("skin", 0, "inverseBind")
        scene.objects.append(rig)
        body.modifiers.append(NS(name="Armature", type="ARMATURE", object=rig, show_viewport=True, strength=0.))
    scene.objects.append(body)
    return scene, controller, Native(scene, [])


class ShapeKeys:
    """One primitive's shape-key datablock with one muted stashed track per clip action, the first clip active."""

    def __init__(self, name, node, actions):
        self.name = name
        self.props = {"mt_node_index": node}
        tracks = [NS(mute=True, strips=[NS(action=action, action_slot=action.slots[0])]) for action in actions]
        self.animation_data = NS(action=actions[0], action_slot=actions[0].slots[0], nla_tracks=tracks)

    def get(self, key):
        return self.props.get(key)


def ordinary_scene(actions, key_actions=(), mode="Vertex", points=None):
    """An ordinary scene: one animated node object, an inverse-bind rig, and a deformed triangle with normals."""
    scene, controller = Scene(), Controller("root", 0, actions)
    scene.objects.append(controller)
    rig = Rig("skin", 0, "inverseBind")
    scene.objects.append(rig)
    body = MeshObject(scene, "triangle.000", [(0., 0., 0.), (1., 0., 0.), (0., 1., 0.)], controller,
                      points=points, identity=(1, 0, 0), corners=(0, 1, 2), mode=mode,
                      normals=((0., 0., 1.), (1., 1., 0.), (0., 0., 2.)), linear=((2, 0, 0), (0, 1, 0), (0, 0, 1)))
    del body.props["mt_source_rig"]
    body.modifiers.append(NS(name="Armature", type="ARMATURE", object=rig, show_viewport=True, strength=0.))
    scene.objects.append(body)
    keys = [ShapeKeys("Key", 1, list(key_actions))] if key_actions else []
    return scene, controller, body, keys, Native(scene, [], keys)


class OrdinaryRouteTests(unittest.TestCase):
    def test_each_clip_activates_its_object_and_shape_key_actions(self):
        first, second = NodeAction(0, 0, speed=.125), NodeAction(0, 1, speed=.25)
        key_first, key_second = NodeAction(1, 0), NodeAction(1, 1)
        _scene, controller, _body, keys, native = ordinary_scene([first, second], [key_first, key_second])
        payload, raw = request(clips=(0, 1), route=SAMPLER.ORDINARY_ROUTE, normals=True)
        index = SAMPLER.sample(payload, raw, native, Recorder())
        structure = index["structure"]
        self.assertTrue(structure["valid"])
        self.assertEqual((2, 4), (structure["ownerCount"], structure["actionCount"]))
        self.assertIs(second, controller.animation_data.action)
        self.assertIs(key_second, keys[0].animation_data.action)
        self.assertIs(key_second.slots[0], keys[0].animation_data.action_slot)
        self.assertEqual(SAMPLER.ORDINARY_ROUTE, index["route"])

    def test_a_shape_key_action_of_another_node_is_reported_as_extra(self):
        _scene, _controller, _body, _keys, native = ordinary_scene([NodeAction(0, 0)], [NodeAction(5, 0)])
        payload, raw = request(route=SAMPLER.ORDINARY_ROUTE)
        structure = SAMPLER.sample(payload, raw, native, Recorder())["structure"]
        self.assertFalse(structure["valid"])
        self.assertEqual(["mt_clip_0000_node_0005"], structure["extraActions"])

    def test_vertex_normals_follow_positions_as_corner_indices_and_world_normals(self):
        _scene, _controller, _body, _keys, native = ordinary_scene([NodeAction(0, 0, speed=.125)])
        positions = Recorder()
        payload, raw = request(times=(.5,), route=SAMPLER.ORDINARY_ROUTE, normals=True)
        index = SAMPLER.sample(payload, raw, native, positions)
        row, = index["objects"]
        self.assertEqual((True, 3), (row["normalsRead"], row["cornerCount"]))
        # Identity 36 bytes; one block: 36 position bytes, 12 corner bytes, 36 normal bytes.
        self.assertEqual((36, 84, 120), (index["identityBytes"], index["blockBytes"], index["length"]))
        data = positions.getvalue()
        placed = np.frombuffer(data[36:72], dtype="<f4").tolist()
        corners = np.frombuffer(data[72:84], dtype="<i4").tolist()
        normals = np.frombuffer(data[84:120], dtype="<f4").tolist()
        # The world doubles X: (x + 2) * 2 + 10 for the shifted rest; normals move by diag(1/2, 1, 1).
        self.assertEqual([14, 0, 0, 16, 0, 0, 14, 1, 0], placed)
        self.assertEqual([0, 1, 2], corners)
        self.assertEqual([0, 0, 1, .5, 1, 0, 0, 0, 2], normals)
        self.assertEqual(len(data), index["length"])

    def test_flat_welded_and_unrequested_objects_read_no_normals(self):
        for mode, points, normals in (("Flat", None, True), ("Vertex", [4, 5, 6], True), ("Vertex", None, False)):
            with self.subTest(mode=mode, points=points, normals=normals):
                _scene, _controller, _body, _keys, native = ordinary_scene([NodeAction(0, 0)], mode=mode,
                                                                           points=points)
                payload, raw = request(times=(0.,), route=SAMPLER.ORDINARY_ROUTE, normals=normals)
                index = SAMPLER.sample(payload, raw, native, Recorder())
                row, = index["objects"]
                self.assertEqual((False, 3), (row["normalsRead"], row["cornerCount"]))
                self.assertEqual(36, index["blockBytes"])

    def test_hidden_objects_and_collections_are_revealed_before_evaluation(self):
        _scene, _controller, body, _keys, native = ordinary_scene([NodeAction(0, 0)])
        body.hide_viewport = True
        body.animation_data = NS(drivers=[NS(data_path="hide_viewport"), NS(data_path="hide_render")],
                                 nla_tracks=[])
        layer = NS(hide_viewport=True)
        native.data.collections.append(layer)
        graphs = []
        native.context.evaluated_depsgraph_get = lambda: graphs.append((body.hide_viewport, layer.hide_viewport)) \
            or "graph"
        payload, raw = request(times=(0.,), route=SAMPLER.ORDINARY_ROUTE)
        index = SAMPLER.sample(payload, raw, native, Recorder())
        self.assertEqual((2, 1), (index["hiddenCleared"], index["visibilityDriversRemoved"]))
        self.assertEqual(["hide_viewport"], body.removed)
        self.assertEqual(["hide_render"], [item.data_path for item in body.animation_data.drivers])
        self.assertTrue(graphs and all(state == (False, False) for state in graphs))

    def test_the_receipt_bound_counts_corner_normals(self):
        _scene, _controller, _body, _keys, native = ordinary_scene([NodeAction(0, 0)])
        # Identity bound 48 (16 per vertex) and one 84-byte block: 132 is enough and 131 is not.
        payload, raw = request(times=(0.,), route=SAMPLER.ORDINARY_ROUTE, normals=True, maximum=132)
        self.assertTrue(SAMPLER.sample(payload, raw, native, Recorder())["sampled"])
        _scene, _controller, _body, _keys, native = ordinary_scene([NodeAction(0, 0)])
        positions = Recorder()
        payload, raw = request(times=(0.,), route=SAMPLER.ORDINARY_ROUTE, normals=True, maximum=131)
        with self.assertRaises(ValueError):
            SAMPLER.sample(payload, raw, native, positions)
        self.assertEqual([], positions.sizes)


class TimeToFrameTests(unittest.TestCase):
    def test_a_key_a_time_between_keys_and_the_last_time(self):
        self.assertEqual((16, 0.), SAMPLER.frame_of(bits(.5), 32))
        self.assertEqual((16, .5), SAMPLER.frame_of(bits(.515625), 32))
        self.assertEqual((32, 0.), SAMPLER.frame_of(bits(1.), 32))

    def test_an_inexact_decimal_time_keeps_its_float32_frame(self):
        stored = struct.unpack("<f", struct.pack("<f", .1))[0]
        whole, subframe = SAMPLER.frame_of(bits(.1), 32)
        self.assertEqual(3, whole)
        self.assertEqual(stored * 32, whole + subframe)
        self.assertEqual(subframe, struct.unpack("<f", struct.pack("<f", subframe))[0])

    def test_invalid_times_and_rates_are_refused(self):
        for value, fps in ((0x80000000, 32), (0x7fc00000, 32), (bits(40000.), 32), (bits(1.), 30), (-1, 32)):
            with self.subTest(value=value, fps=fps), self.assertRaises(ValueError):
                SAMPLER.frame_of(value, fps)


class StructureTests(unittest.TestCase):
    def test_an_extra_action_is_reported_and_nothing_is_sampled(self):
        scene, _rig, native = scene_with([Action("Walk", 0, 0), Action("Extra", 0, 7)])
        positions = Recorder()
        payload, raw = request()
        index = SAMPLER.sample(payload, raw, native, positions)
        structure = index["structure"]
        self.assertFalse(structure["valid"])
        self.assertFalse(index["sampled"])
        self.assertEqual(["Extra"], structure["extraActions"])
        self.assertEqual(1, structure["extraActionCount"])
        self.assertEqual([], positions.sizes)
        self.assertEqual([], scene.calls)

    def test_an_f_curve_on_an_object_path_is_reported(self):
        _scene, _rig, native = scene_with([Action("Walk", 0, 0, paths=('pose.bones["root"].scale', "location"))])
        payload, raw = request()
        structure = SAMPLER.sample(payload, raw, native, Recorder())["structure"]
        self.assertFalse(structure["valid"])
        self.assertEqual([{"action": "Walk", "dataPath": "location"}], structure["foreignCurves"])
        self.assertEqual((2, 1), (structure["curveCount"], structure["foreignCurveCount"]))

    def test_a_missing_and_a_repeated_clip_action_are_reported(self):
        _scene, _rig, native = scene_with([Action("A", 0, 0), Action("B", 0, 0)])
        payload, raw = request(clips=(0, 1))
        structure = SAMPLER.sample(payload, raw, native, Recorder())["structure"]
        self.assertEqual(([[0, 1]], [[0, 0]]), (structure["missing"], structure["duplicated"]))
        self.assertFalse(structure["valid"])

    def test_a_matrix_route_rig_is_not_a_direct_rig(self):
        scene, _controller, native = matrix_scene([NodeAction(0, 0)])
        payload, raw = request()
        structure = SAMPLER.sample(payload, raw, native, Recorder())["structure"]
        self.assertFalse(structure["valid"])
        self.assertEqual([], structure["rigs"])
        self.assertEqual([], scene.calls)


class MatrixRouteTests(unittest.TestCase):
    def test_each_clip_activates_its_stashed_controller_action_and_samples_the_deformed_mesh(self):
        first, second = NodeAction(0, 0, speed=.125), NodeAction(0, 1, speed=.25)
        scene, controller, native = matrix_scene([first, second])
        positions = Recorder()
        payload, raw = request(clips=(0, 1), route=SAMPLER.MATRIX_ROUTE)
        index = SAMPLER.sample(payload, raw, native, positions)
        structure = index["structure"]
        self.assertTrue(structure["valid"])
        self.assertEqual((1, 2), (structure["ownerCount"], structure["actionCount"]))
        self.assertEqual([{"name": "skin", "skinIndex": 0}], structure["rigs"])
        self.assertIs(second, controller.animation_data.action)
        self.assertIs(second.slots[0], controller.animation_data.action_slot)
        self.assertEqual([(0, 0.), (16, 0.)] * 2, scene.calls)
        data = positions.getvalue()
        blocks = [np.frombuffer(data[start:start + 24], dtype="<f4").tolist() for start in range(24, 120, 24)]
        self.assertEqual([[10, 0, 0, 11, 0, 0], [12, 0, 0, 13, 0, 0],
                          [10, 0, 0, 11, 0, 0], [14, 0, 0, 15, 0, 0]], blocks)
        row, = index["objects"]
        self.assertEqual((1, 0, 0, 0, False), (row["nodeIndex"], row["meshIndex"], row["primitiveIndex"],
                                               row["rigSkinIndex"], row["welded"]))
        self.assertEqual(SAMPLER.MATRIX_ROUTE, index["route"])

    def test_an_unskinned_matrix_scene_needs_no_rig(self):
        _scene, _controller, native = matrix_scene([NodeAction(0, 0)], skinned=False)
        payload, raw = request(route=SAMPLER.MATRIX_ROUTE)
        index = SAMPLER.sample(payload, raw, native, Recorder())
        self.assertTrue(index["structure"]["valid"])
        self.assertIsNone(index["objects"][0]["rigSkinIndex"])

    def test_a_missing_clip_action_and_an_unmuted_track_are_reported(self):
        _scene, _controller, native = matrix_scene([NodeAction(0, 0)], muted=False)
        positions = Recorder()
        payload, raw = request(clips=(0, 1), route=SAMPLER.MATRIX_ROUTE)
        index = SAMPLER.sample(payload, raw, native, positions)
        structure = index["structure"]
        self.assertFalse(structure["valid"])
        self.assertEqual([[0, 1]], structure["missing"])
        self.assertEqual(["root"], structure["unmutedTracks"])
        self.assertEqual([], positions.sizes)

    def test_an_action_of_another_node_is_reported_as_extra(self):
        _scene, _controller, native = matrix_scene([NodeAction(0, 0), NodeAction(5, 0)])
        payload, raw = request(route=SAMPLER.MATRIX_ROUTE)
        structure = SAMPLER.sample(payload, raw, native, Recorder())["structure"]
        self.assertFalse(structure["valid"])
        self.assertEqual(["mt_clip_0000_node_0005"], structure["extraActions"])


class LayoutTests(unittest.TestCase):
    def test_identity_then_one_block_per_time_in_world_space(self):
        action = Action("Walk", 0, 0, speed=.125)
        scene, rig, native = scene_with([action], points=[5, 7])
        positions = Recorder()
        payload, raw = request()
        index = SAMPLER.sample(payload, raw, native, positions)
        self.assertTrue(index["structure"]["valid"])
        self.assertIs(action, rig.animation_data.action)
        self.assertIs(action.slots[0], rig.animation_data.action_slot)
        self.assertEqual([(0, 0.), (16, 0.)], scene.calls)
        data = positions.getvalue()
        rest = np.frombuffer(data[:24], dtype="<f4")
        points = np.frombuffer(data[24:32], dtype="<i4")
        first = np.frombuffer(data[32:56], dtype="<f4")
        second = np.frombuffer(data[56:80], dtype="<f4")
        self.assertEqual([0, 0, 0, 1, 0, 0], rest.tolist())
        self.assertEqual([5, 7], points.tolist())
        self.assertEqual([10, 0, 0, 11, 0, 0], first.tolist())
        self.assertEqual([12, 0, 0, 13, 0, 0], second.tolist())
        self.assertEqual((32, 24, 80, 80), (index["identityBytes"], index["blockBytes"], index["length"], len(data)))
        self.assertEqual(hashlib.sha256(raw).hexdigest(), index["requestHash"])
        self.assertEqual([{"clipIndex": 0, "timeCount": 2}], index["clips"])
        row, = index["objects"]
        self.assertEqual(("Body.000", 2, 0, 0, 0, 0, 0, 2, True, True),
                         tuple(row[key] for key in ("name", "nodeIndex", "meshIndex", "primitiveIndex",
                                                    "dataMeshIndex", "dataPrimitiveIndex", "rigSkinIndex",
                                                    "vertexCount", "welded", "pointsRead")))
        json.dumps(index, allow_nan=False)

    def test_writes_one_object_block_at_a_time_and_releases_every_mesh(self):
        scene, _rig, native = scene_with([Action("Walk", 0, 0, speed=1.)], objects=2)
        positions = Recorder()
        payload, raw = request(times=(0., .25, .5))
        index = SAMPLER.sample(payload, raw, native, positions)
        # Identity: two rest blocks (no point identities); then three times of two object blocks each.
        self.assertEqual([24, 36] + [24, 36] * 3, positions.sizes)
        self.assertEqual(index["length"], len(positions.getvalue()))
        bodies = [item for item in scene.objects if item.type == "MESH"]
        self.assertTrue(all(body.meshes == body.cleared == 4 for body in bodies))

    def test_the_depth_bias_offset_is_hidden_before_evaluation_and_reported(self):
        scene, _rig, native = scene_with([Action("Walk", 0, 0)])
        body = next(item for item in scene.objects if item.type == "MESH")
        bias = NS(name=SAMPLER.DEPTH_BIAS_MODIFIER, type="DISPLACE", show_viewport=True, strength=.5)
        other = NS(name="Other", type="DISPLACE", show_viewport=True, strength=.25)
        body.modifiers.extend([bias, other])
        graphs = []
        native.context.evaluated_depsgraph_get = lambda: graphs.append(bias.show_viewport) or "graph"
        positions = Recorder()
        payload, raw = request(times=(0.,))
        index = SAMPLER.sample(payload, raw, native, positions)
        self.assertEqual(1, index["depthBiasHidden"])
        self.assertFalse(bias.show_viewport)
        self.assertTrue(other.show_viewport)
        self.assertTrue(graphs and not any(graphs))
        block = np.frombuffer(positions.getvalue()[24:48], dtype="<f4")
        self.assertEqual([10, .25, 0, 11, .25, 0], block.tolist())

    def test_the_receipt_states_the_blender_that_measured_it(self):
        """Any Blender may sample; the receipt carries its version and build for the writer's measured rows."""
        for app, version, build in [(NS(version=(5, 3, 0), build_hash=b"02f0899d78e3"), [5, 3, 0], "02f0899d78e3"),
                                    (NS(version=(5, 1, 1), build_hash="b70da489d7f4"), [5, 1, 1], "b70da489d7f4"),
                                    (NS(version=(5, 0, 0)), [5, 0, 0], "unknown"),
                                    (NS(version=(5, 2, 0), build_hash=b"not a hash"), [5, 2, 0], "unknown")]:
            with self.subTest(version=version):
                _scene, _rig, native = scene_with([Action("Walk", 0, 0)])
                native.app = app
                payload, raw = request(times=(0.,))
                index = SAMPLER.sample(payload, raw, native, Recorder())
                self.assertEqual((3, version, build), (index["version"], index["blenderVersion"], index["buildHash"]))
                self.assertEqual(SAMPLER.RECEIPT_VERSION, index["version"])
                json.dumps(index, allow_nan=False)

    def test_an_oversized_receipt_is_refused_before_any_write(self):
        _scene, _rig, native = scene_with([Action("Walk", 0, 0)])
        positions = Recorder()
        payload, raw = request(maximum=40)
        with self.assertRaises(ValueError):
            SAMPLER.sample(payload, raw, native, positions)
        self.assertEqual([], positions.sizes)

    def test_malformed_requests_are_refused(self):
        payload, _raw = request()
        for change in ({"version": 2}, {"route": "other"}, {"route": None}, {"framesPerSecond": 30},
                       {"normals": None}, {"normals": 1},
                       {"clips": []},
                       {"clips": [{"clipIndex": 0, "timeBits": [bits(.5), bits(.25)]}]},
                       {"clips": [{"clipIndex": 1, "timeBits": [0]}, {"clipIndex": 0, "timeBits": [0]}]}):
            with self.subTest(change=change), self.assertRaises(ValueError):
                SAMPLER._validate(dict(payload, **change))
        with self.assertRaises(ValueError):
            SAMPLER._object([("version", 1), ("version", 1)])


if __name__ == "__main__":
    unittest.main()
