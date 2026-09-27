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

    def add(self, values, component_type="Float32", components=1):
        path = "streams/animation_%d.bin" % len(self.streams)
        payload = np.asarray(values, dtype="<f4" if component_type == "Float32" else "<i4").ravel().tobytes()
        self.streams[path] = payload
        return {"path": path, "componentType": component_type, "components": components,
                "count": len(payload) // (4 * components), "byteStride": 4 * components, "byteLength": len(payload)}

    def open_stream(self, stream, component_type, components, count, what):
        self.opens += 1
        if (component_type != stream["componentType"] or components != stream["components"]
                or len(self.streams[stream["path"]]) != count * components * 4):
            raise RuntimeError("Invalid fixture stream declaration: " + what)
        return io.BytesIO(self.streams[stream["path"]])

    def read_stream(self, stream, component_type, components, count, what):
        with closing(self.open_stream(stream, component_type, components, count, what)) as cursor:
            values = np.frombuffer(cursor.read(), dtype="<f4" if component_type == "Float32" else "<i4")
        return values.reshape(count, components) if components != 1 else values


def load_module():
    """Load production definitions without importing bpy or running the importer's command-line entry point."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    names = {"PackageError", "_make_animations", "_check_manifest", "_build", "_skin_joint_plan", "_rigid_part",
             "_NodeRecord", "_create_node_object", "_make_objects", "_is_identity", "_bind_skin",
             "_PrimitiveGeometry", "_weld"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef))
                and (node.name in names or node.name.startswith("_animation_"))]
    # The importer's own ANIMATION_* constants, in file order (the property-kind tables are built from each other).
    constants = [node for node in parsed.body if isinstance(node, ast.Assign)
                 and all(isinstance(target, ast.Name) and target.id.startswith("ANIMATION_") for target in node.targets)]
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
                 "ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES": 4_194_304,
                 "ANIMATION_MAXIMUM_QUATERNION_PROOF_DEPTH": 32,
                 "PACKAGE_VERSION": 2, "BIND_PROJECTION_PACKAGE_VERSION": 3,
                 "_clip_name": lambda value: value, "_set_prop": set_prop, "_progress": lambda text: None,
                 "_optional_int": lambda value, default=None: default if value is None else int(value),
                 "bpy": types.SimpleNamespace(data=types.SimpleNamespace(actions=actions),
                                              context=types.SimpleNamespace(scene=surface))}
    exec(compile(ast.Module(body=constants + selected, type_ignores=[]), str(path), "exec"), namespace)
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


# The C# BlendNativeOrdinateTests sweep and tie vectors, shared verbatim so both sides pin the same erased set.
ERASED_SWEEP_KEYS = (0x3F7FFE53, 0x3F800000, 0x00000000, 0xB99EC400, 0x4B189680)  # 0.9999744, 1, 0, -0.0003028214, 1e7
ERASED_SWEEP_SPANS = (0x3D088889, 0x3F800000)  # 1/30 s and 1 s
ERASED_SWEEP_COUNT = 9876
TIE_WINDOW_VECTORS = ((0x3F800000, 0x3F99FDAA, 0x341F9808), (0x3F800000, 0x3F5A382C, 0x34613DBE),
                      (0x3F800000, 0x3F44E863, 0x34799E92), (0x3F400000, 0x3FCB2FD5, 0xB371E7CA),
                      (0x3F400000, 0x3FF7CE1F, 0xB3465971))


def from_bits(bits):
    """Return the Float32 with the given IEEE bits as an exact Python float."""
    return float(np.array([bits], dtype="<u4").view("<f4")[0])


def key_gap(value, upward):
    """Return the exact binary64 gap from a Float32 key to its Float32 neighbor, independently of the importer."""
    key = np.float32(value)
    return abs(float(np.nextafter(key, np.float32(np.inf if upward else -np.inf))) - float(key))


def writer_erases(value, derivative, seconds):
    """Restate BlendAnimationNativeOrdinates.Erased: binary64 value + derivative * seconds, then Float32, equals the key."""
    return derivative != 0 and float(np.float32(value + derivative * seconds)) == value


class NumericAnimationTests(unittest.TestCase):
    """Check scalar representation, source identity, rest restoration and isolated instance ownership."""

    def setUp(self):
        self.module, self.actions = load_module()
        self.package = Package()

    def context(self, source):
        nodes = [types.SimpleNamespace(object=Owner(), entry=entry) for entry in source["nodes"]]
        prepared = self.module["_animation_prepare"](source, self.package)
        return types.SimpleNamespace(manifest=source, package=self.package, animations=prepared,
                                     nodes=nodes, primitive_objects=[], visibility_enabled=False,
                                     property_targets={}, property_bindings={}, material_keys=[], materials={})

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
        self.assertEqual(11, context.nodes[1].object.animation_data.action["mt_animation_index"])
        self.assertEqual(4, len(self.actions))
        for action in self.actions:
            self.assertTrue(action.use_fake_user)
            self.assertEqual(1, len(action.slots))
        self.assertEqual([1, 0, 0, 1], [len(action["mt_animation_channels"]) for action in self.actions])
        self.assertEqual(26, len(self.actions[1]["mt_animation_rest_components"]))
        self.assertEqual(26, len(self.actions[2]["mt_animation_rest_components"]))
        self.assertTrue(context.nodes[1].object.animation_data.nla_tracks[0].mute)
        second = self.actions[3]
        rest = {curve.array_index: curve.keyframe_points[0].co[1]
                for curve in second.container.fcurves if curve.data_path == "location"}
        self.assertEqual({0: 3, 1: 4, 2: 5}, rest)
        self.assertEqual(23, len(second["mt_animation_rest_components"]))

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

    def test_quaternion_curves_map_xyzw_to_wxyz_without_changing_amplitudes(self):
        raw = channel(self.package, "Rotation", width=4, values=(0, 0, 0, 2, 0, .5, 0, .5))
        source = manifest([clip(0, [raw]), clip(1, [channel(self.package)])])
        context = self.context(source)
        self.module["_make_animations"](context)
        self.assertEqual("QUATERNION", context.nodes[0].object.rotation_mode)
        curves = {curve.array_index: curve for curve in self.actions[0].container.fcurves
                  if curve.data_path == "rotation_quaternion"}
        self.assertEqual({0, 1, 2, 3}, set(curves))
        self.assertEqual([2, .5], [point.co[1] for point in curves[0].keyframe_points])
        self.assertEqual([0, .5], [point.co[1] for point in curves[2].keyframe_points])
        self.assertTrue(all(point.interpolation == "LINEAR" for curve in curves.values()
                            for point in curve.keyframe_points))
        rest = {curve.array_index: curve.keyframe_points[0].co[1]
                for curve in self.actions[1].container.fcurves if curve.data_path == "rotation_quaternion"}
        self.assertEqual({0: 1, 1: 0, 2: 0, 3: 0}, rest)

    def test_quaternion_step_retains_signs_and_mixed_rotation_modes_refuse(self):
        raw = channel(self.package, "Rotation", width=4, interpolation="Step", values=(0, 0, 0, 1, 0, 0, 0, -1))
        context = self.context(manifest([clip(0, [raw])]))
        self.module["_make_animations"](context)
        curve = next(curve for curve in self.actions[0].container.fcurves
                     if curve.data_path == "rotation_quaternion" and curve.array_index == 0)
        self.assertEqual([1, -1], [point.co[1] for point in curve.keyframe_points])
        raw["interpolation"] = "Linear"
        with self.assertRaises(self.module["PackageError"]):
            self.context(manifest([clip(0, [raw])]))
        raw["interpolation"] = "Step"
        euler = channel(self.package, "EulerRotation", width=1, values=(0, 1))
        with self.assertRaises(self.module["PackageError"]):
            self.context(manifest([clip(0, [raw]), clip(1, [euler])]))
        for amplitude in (0, 1e-30, 1e30):
            invalid = channel(self.package, "Rotation", width=4, values=(0, 0, 0, amplitude), times=(0,))
            with self.subTest(amplitude=amplitude), self.assertRaises(self.module["PackageError"]):
                self.context(manifest([clip(0, [invalid])]))

    def test_component_polynomial_retains_raw_step_linear_and_cubic_values_and_sign_paths(self):
        fixtures = (
            ("Step", (2, 0, 0, 0, -1, 0, 0, 0), (2, -1)),
            ("Linear", (1, 0, 0, 1, -1, 0, 0, .5), (1, -1)),
            ("CubicSpline", (0, 0, 0, 0, 1, 0, 0, 1, 0, 6, 0, -4.5,
                              0, -6, 0, 4.5, -1, 0, 0, 1, 0, 0, 0, 0), (1, -1)))
        for interpolation, values, expected_x in fixtures:
            with self.subTest(interpolation=interpolation):
                raw = channel(self.package, "Rotation", width=4, interpolation=interpolation, values=values)
                raw["rotationCurve"] = "ComponentPolynomial"
                context = self.context(manifest([clip(0, [raw])]))
                prepared = context.animations[0]["channels"][0]
                np.testing.assert_array_equal(prepared["values"], np.asarray(values, dtype="<f4"))
                self.module["_make_animations"](context)
                curves = {curve.array_index: curve for curve in self.actions[-1].container.fcurves
                          if curve.data_path == "rotation_quaternion"}
                self.assertEqual(list(expected_x), [point.co[1] for point in curves[1].keyframe_points])
                self.assertEqual("ComponentPolynomial", self.actions[-1]["mt_animation_channels"][0]["rotationCurve"])
                if interpolation == "CubicSpline":
                    self.assertEqual(-.5, curves[0].keyframe_points[0].handle_right[1])
                    self.assertEqual(-.5, curves[0].keyframe_points[1].handle_left[1])
                    self.assertEqual(2, curves[2].keyframe_points[0].handle_right[1])
                elif interpolation == "Linear":
                    self.assertLess(np.dot(prepared["values"][:4], prepared["values"][4:]), 0)
                    del raw["rotationCurve"]
                    with self.assertRaises(self.module["PackageError"]):
                        self.context(manifest([clip(0, [raw])]))

    def test_component_polynomial_zero_crossing_and_unsafe_conditioning_refuse_before_mutation(self):
        zero = channel(self.package, "Rotation", width=4, interpolation="CubicSpline",
                       values=(0, 0, 0, 0, 1, 0, 0, 0, -2, 0, 0, 0,
                               -2, 0, 0, 0, -1, 0, 0, 0, 0, 0, 0, 0))
        zero["rotationCurve"] = "ComponentPolynomial"
        touched = []
        self.module["_clear_scene"] = lambda: touched.append(True)
        context = types.SimpleNamespace(manifest=manifest([clip(0, [zero])]), package=self.package)
        with self.assertRaises(self.module["PackageError"]):
            self.module["_build"](context)
        self.assertEqual([], touched)
        self.assertEqual([], self.actions)
        for amplitude in (.0625, 9):
            raw = channel(self.package, "Rotation", width=4, interpolation="Step", times=(0,),
                          values=(0, 0, 0, amplitude))
            raw["rotationCurve"] = "ComponentPolynomial"
            with self.subTest(amplitude=amplitude), self.assertRaises(self.module["PackageError"]):
                self.context(manifest([clip(0, [raw])]))
        # Endpoints alone are insufficient: these cubic handles create an interior raw amplitude above eight.
        overshoot = channel(self.package, "Rotation", width=4, interpolation="CubicSpline",
                            values=(0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 36,
                                    0, 0, 0, -36, 0, 0, 0, 1, 0, 0, 0, 0))
        overshoot["rotationCurve"] = "ComponentPolynomial"
        with self.assertRaises(self.module["PackageError"]):
            self.context(manifest([clip(0, [overshoot])]))

    def test_component_polynomial_proof_work_and_discriminator_are_explicitly_bounded(self):
        raw = channel(self.package, "Rotation", width=4, values=(1, 0, 0, .5, -1, 0, 0, .5))
        raw["rotationCurve"] = "ComponentPolynomial"
        self.assertEqual(4_194_304, self.module["ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES"])
        # The whole interval's component box already proves this nonzero curve; one source span consumes one node.
        self.module["ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES"] = 0
        with self.assertRaises(self.module["PackageError"]):
            self.context(manifest([clip(0, [raw])]))
        self.module["ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES"] = 4_194_304
        for discriminator in (True, 1, "componentpolynomial", "Unknown", {}, []):
            raw["rotationCurve"] = discriminator
            with self.subTest(discriminator=discriminator), self.assertRaises(self.module["PackageError"]):
                self.context(manifest([clip(0, [raw])]))
        translation = channel(self.package)
        translation["rotationCurve"] = "ComponentPolynomial"
        with self.assertRaises(self.module["PackageError"]):
            self.context(manifest([clip(0, [translation])]))

    def test_loop_wrap_bridge_requires_the_writers_continuous_quaternion_signs(self):
        # A Loop wrap is two keys one Float32 step apart. Between q and -q (the same orientation) a LINEAR bridge passes
        # through a zero-length quaternion, so both rules refuse it; with the later key negated, as the writer's
        # BlendAnimationQuaternionSigns packages it, both import. A STEP bridge is never interpolated and imports either way.
        bridge_end = float(np.nextafter(np.float32(.25), np.float32(1)))
        q = (0, 0, .6, .8)
        zero = (0, 0, 0, 0)
        for sign in (-1, 1):
            flipped = tuple(sign * value for value in q)
            polynomial = channel(self.package, "Rotation", width=4, interpolation="CubicSpline", times=(0, .25, bridge_end),
                                 values=zero + (0, 0, 0, 1) + zero + zero + q + zero + zero + flipped + zero)
            polynomial["rotationCurve"] = "ComponentPolynomial"
            polynomial["segmentInterpolations"] = ["CubicSpline", "Linear"]
            ordinary = channel(self.package, "Rotation", width=4, times=(0, .25, bridge_end),
                               values=(0, 0, 0, 1) + q + flipped)
            for raw in (polynomial, ordinary):
                source = manifest([clip(0, [raw])])
                with self.subTest(sign=sign, curve=raw.get("rotationCurve")):
                    if sign < 0:
                        with self.assertRaises(self.module["PackageError"]) as refused:
                            self.context(source)
                        self.assertIn("Polynomial quaternion conditioning cannot retain" if raw is polynomial
                                      else "certified nonnegative hemisphere", str(refused.exception))
                    else:
                        prepared = self.context(source).animations[0]["channels"][0]
                        self.assertEqual(3, len(prepared["times"]))
            if sign < 0:
                polynomial["segmentInterpolations"] = ["CubicSpline", "Step"]
                self.assertEqual(3, len(self.context(manifest([clip(0, [polynomial])])).animations[0]["channels"][0]["times"]))

    def skin_source(self, mode="InverseBind", weights=(.25, .75, 1, 0), joints=(0, 1, 0, 1)):
        """Build two exact palette entries with unclamped source lanes and a separately placed mesh owner."""
        source = manifest([clip(0, [channel(self.package, node=1)])], nodes=3)
        source["nodes"][1]["parent"] = 0
        source["nodes"][2].update(mesh=0, skin=0, trs={"translation": [15, 0, 0]})
        bind = np.eye(4)
        bind[0, 3] = -2
        source["skins"] = [{"joints": [0, 1], "bindMode": mode,
                            "inverseBinds": [np.eye(4).T.ravel().tolist(), bind.T.ravel().tolist()]
                            if mode == "InverseBind" else []}]
        source["meshes"] = [{"primitives": [{"vertexCount": 2, "influences": {
            "influencesPerVertex": 2, "joints": self.package.add(joints, "Int32", 2),
            "weights": self.package.add(weights, components=2)}}]}]
        return source

    def test_posed_preflight_admits_rigid_and_identity_palettes_and_separate_mesh_animation(self):
        for mode in ("InverseBind", "JointLocalIdentity"):
            with self.subTest(mode=mode):
                source = self.skin_source(mode)
                source["animations"][0]["channels"].append(channel(self.package, node=2))
                prepared = self.module["_animation_prepare"](source, self.package)
                self.assertEqual([1, 2], [item["node"] for item in prepared[0]["channels"]])
                self.assertEqual({0, 1}, self.module["_animation_skin_preflight"](source, self.package))

    def test_posed_preflight_rejects_normalization_projection_malformed_points_and_nonaffine_binds(self):
        invalid_sources = [self.skin_source(weights=(.25, .5, 1, 0)),
                           self.skin_source(weights=(1.25, -.25, 1, 0)),
                           self.skin_source(joints=(0, 0, 0, 1))]
        source = self.skin_source()
        source["skins"][0]["inverseBinds"][0][3] = .125
        invalid_sources.append(source)
        source = self.skin_source()
        source["skins"][0]["bindProjection"] = {}
        invalid_sources.append(source)
        source = self.skin_source()
        source["meshes"][0]["primitives"][0]["points"] = {}
        invalid_sources.append(source)
        for index, source in enumerate(invalid_sources):
            with self.subTest(case=index), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_prepare"](source, self.package)

    def test_posed_preflight_admits_float32_weight_sums_within_tolerance_and_refuses_beyond(self):
        """Blender divides by the weight sum; only Float32 storage deviations, 2^-17 per positive lane, are admitted."""
        admitted = self.skin_source(weights=(.25, .75 - 2.0 ** -24, 1, 0))
        self.module["_animation_prepare"](admitted, self.package)
        self.assertEqual({0, 1}, self.module["_animation_skin_preflight"](admitted, self.package))
        # Two positive lanes admit 2^-16; one admits 2^-17; a deliberate partial weight is never admitted.
        for weights in ((.25, .75 - 2.0 ** -15, 1, 0), (1, 0, 1 - 2.0 ** -12, 0), (.5, 0, 1, 0)):
            with self.subTest(weights=weights), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_prepare"](self.skin_source(weights=weights), self.package)

    def point_skin_source(self):
        """Use permuted sparse IDs, seam duplicates and an unrelated point at an identical position."""
        source = self.skin_source()
        primitive = source["meshes"][0]["primitives"][0]
        primitive.update(vertexCount=5,
                         position=self.package.add(((1, 0, 0), (0, 0, 0), (1, 0, 0),
                                                    (1, 0, 0), (0, 0, 0)), components=3),
                         points={"pointCount": 2_147_483_647,
                                 "indices": self.package.add((17, 3, 17, 999_999_999, 3), "Int32")},
                         influences={"influencesPerVertex": 3,
                                     "joints": self.package.add(((1, 0, 1), (0, 1, 0), (1, 0, 1),
                                                                  (0, 1, 1), (0, 1, 0)), "Int32", 3),
                                     "weights": self.package.add(((.75, .25, 0), (1, 0, 0), (.75, .25, 0),
                                                                   (.5, .5, 0), (1, 0, 0)), components=3)},
                         morphs=[{"form": "relative", "positionDeltas": self.package.add(
                             ((0, 1, 0), (0, 0, 1), (0, 1, 0), (0, 2, 0), (0, 0, 1)), components=3)},
                                 {"form": "absolute", "absolutePositions": self.package.add(
                             ((1, 2, 0), (0, 0, 3), (1, 2, 0), (1, 4, 0), (0, 0, 3)), components=3)}])
        return source, primitive

    def test_point_skin_preflight_admits_sparse_permutations_and_exact_seam_duplicates(self):
        source, primitive = self.point_skin_source()
        original_streams = dict(self.package.streams)
        self.module["_animation_prepare"](source, self.package)
        self.assertEqual([], self.actions)
        self.assertEqual(original_streams, self.package.streams)
        positions = self.package.read_stream(primitive["position"], "Float32", 3, 5, "positions")
        mapping, representatives, points, welded = self.module["_weld"](
            types.SimpleNamespace(package=self.package), primitive, positions, 5, "point fixture")
        np.testing.assert_array_equal((1, 0, 1, 2, 0), mapping)
        np.testing.assert_array_equal((1, 0, 3), representatives)
        np.testing.assert_array_equal((3, 17, 999_999_999), points)
        geometry = self.module["_PrimitiveGeometry"](None, "point fixture", 5, mapping,
                                                    representatives, welded, positions)
        joints = self.package.read_stream(primitive["influences"]["joints"], "Int32", 3, 5, "joints")
        weights = self.package.read_stream(primitive["influences"]["weights"], "Float32", 3, 5, "weights")
        # Reduction retains original lane order and zero-weight joint identities.
        np.testing.assert_array_equal(((0, 1, 0), (1, 0, 1), (0, 1, 1)), geometry.to_blender(joints, "joints"))
        np.testing.assert_array_equal(((1, 0, 0), (.75, .25, 0), (.5, .5, 0)),
                                      geometry.to_blender(weights, "weights"))

    def test_point_skin_preflight_refuses_source_position_morph_and_ordered_lane_mismatches(self):
        for field in ("position", "relative", "absolute", "joints", "zero_joint", "weights"):
            source, primitive = self.point_skin_source()
            declaration = (primitive["position"] if field == "position" else
                           primitive["morphs"][0]["positionDeltas"] if field == "relative" else
                           primitive["morphs"][1]["absolutePositions"] if field == "absolute" else
                           primitive["influences"]["joints" if field in ("joints", "zero_joint") else "weights"])
            dtype = "<i4" if field in ("joints", "zero_joint") else "<f4"
            values = np.frombuffer(self.package.streams[declaration["path"]], dtype=dtype).copy().reshape(5, 3)
            if field == "zero_joint":
                values[2, 2] = 0  # Still a valid zero lane; its source identity must not disappear.
            elif field in ("joints", "weights"):
                values[2, :2] = values[2, 1::-1]
            else:
                values[2, 0] += .125
            self.package.streams[declaration["path"]] = values.tobytes()
            touched = []
            self.module["_clear_scene"] = lambda: touched.append(True)
            with self.subTest(field=field), self.assertRaisesRegex(self.module["PackageError"], "source point"):
                self.module["_build"](types.SimpleNamespace(manifest=source, package=self.package))
            self.assertEqual([], touched)
            self.assertEqual([], self.actions)

    def test_point_skin_preflight_rejects_malformed_point_declarations_and_indices(self):
        cases = [("pointCount", value) for value in (-1, True, 1.5, None, 2_147_483_648)]
        cases += [(field, value) for field, value in (("componentType", "Float32"), ("components", 2),
                                                    ("count", 4), ("count", True), ("byteStride", 8),
                                                    ("byteLength", 16), ("indices", None),
                                                    ("points", []), ("index", -1), ("index", 2_147_483_647))]
        for field, value in cases:
            source, primitive = self.point_skin_source()
            if field in ("pointCount", "indices"):
                primitive["points"][field] = value
            elif field == "points":
                primitive["points"] = value
            elif field == "index":
                primitive["points"]["indices"] = self.package.add((17, 3, value, 999_999_999, 3), "Int32")
            else:
                primitive["points"]["indices"][field] = value
            with self.subTest(field=field, value=value), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_prepare"](source, self.package)

    def test_point_skin_preflight_checks_truncated_and_trailing_streams(self):
        for field in ("points", "position", "relative", "absolute", "joints", "weights"):
            for extra in (False, True):
                source, primitive = self.point_skin_source()
                declaration = (primitive["points"]["indices"] if field == "points" else
                               primitive["position"] if field == "position" else
                               primitive["morphs"][0]["positionDeltas"] if field == "relative" else
                               primitive["morphs"][1]["absolutePositions"] if field == "absolute" else
                               primitive["influences"][field])
                payload = self.package.streams[declaration["path"]]
                self.package.streams[declaration["path"]] = payload + b"\x00" if extra else payload[:-1]
                # Exercise the importer's own short-read and trailing-byte checks independently of ZIP size checks.
                self.package.open_stream = lambda stream, *unused: io.BytesIO(self.package.streams[stream["path"]])
                with self.subTest(field=field, extra=extra), self.assertRaises(self.module["PackageError"]):
                    self.module["_animation_prepare"](source, self.package)

    def test_point_skin_correspondence_respects_control_budget_and_reuses_bounded_column_scratch(self):
        _, primitive = self.point_skin_source()
        self.module["ANIMATION_MAXIMUM_BYTES"] = 40  # Exactly five packed point/index pairs.
        self.module["_animation_skin_points"](self.package, primitive, 5, 3)
        self.assertGreater(self.package.opens, 10)  # Three scalar passes for each POSITION and lane stream.
        previous_opens = self.package.opens
        with self.assertRaisesRegex(self.module["PackageError"], "bounded"):
            self.module["_animation_point_representatives"](self.package, primitive["points"], 6)
        self.assertEqual(previous_opens, self.package.opens)

    def test_point_representatives_cover_duplicate_groups_across_batch_boundaries(self):
        points = {"pointCount": 2_147_483_647,
                  "indices": self.package.add(([999_999_999, 3] * 5000) + [17], "Int32")}
        storage = self.module["_animation_point_representatives"](self.package, points, 10_001)
        expected = ([0, 1] * 5000) + [10_000]
        np.testing.assert_array_equal(expected, storage[:10_001])
        self.assertEqual(10_001 * 8, storage.nbytes)

    def test_empty_point_domain_preflight_still_checks_all_stream_extents(self):
        primitive = {"points": {"pointCount": 0, "indices": self.package.add([], "Int32")},
                     "position": self.package.add([], components=3),
                     "morphs": [{"form": "relative", "positionDeltas": self.package.add([], components=3)}],
                     "influences": {"joints": self.package.add([], "Int32", 2),
                                    "weights": self.package.add([], components=2)}}
        self.module["_animation_skin_points"](self.package, primitive, 0, 2)
        self.assertEqual(5, self.package.opens)
        primitive["position"]["count"] = 1
        with self.assertRaises(self.module["PackageError"]):
            self.module["_animation_skin_points"](self.package, primitive, 0, 2)

    def test_joint_local_identity_plan_defers_helper_until_native_rest_is_available(self):
        source = self.skin_source("JointLocalIdentity")
        world = np.eye(4)
        world[0, 3] = 8
        context = types.SimpleNamespace(manifest=source, nodes=[types.SimpleNamespace(
            child_inverse=np.eye(4), world=world) for _ in source["nodes"]])
        self.module.update(_enum=lambda value, allowed, default, what: value or default,
                           _read_bind_projection=lambda ctx, skin_index, skin, joints, binds: None,
                           _is_identity=lambda value: np.array_equal(value, np.eye(4)),
                           SKIN_BIND_MODES={"InverseBind", "JointLocalIdentity"})
        _, _, _, plans = self.module["_skin_joint_plan"](context, 0, source["skins"][0])
        for rest, helper, method in plans:
            np.testing.assert_array_equal(np.eye(4), rest)
            self.assertIsNone(helper)
            self.assertEqual("jointLocalIdentityAffineHelper", method)

    def test_affine_skin_preflight_admits_reflection_shear_singular_binds_and_scale_animation(self):
        for linear in (((-1, .5, 0), (0, 2, 0), (0, 0, 3)),
                       ((1, .5, 0), (0, 0, 0), (0, 0, 1))):
            with self.subTest(linear=linear):
                source = self.skin_source()
                inverse_bind = np.eye(4)
                inverse_bind[:3, :3] = linear
                inverse_bind[:3, 3] = (2, -3, 4)
                source["skins"][0]["inverseBinds"][0] = inverse_bind.T.ravel().tolist()
                source["nodes"][0]["trs"]["scale"] = [1, 2, -1]
                source["animations"][0]["channels"] = [channel(self.package, "Scale", node=0)]
                prepared = self.module["_animation_prepare"](source, self.package)
                self.assertEqual("Scale", prepared[0]["channels"][0]["property"])

    def test_affine_helper_uses_stored_rest_and_preserves_full_bind_equation(self):
        angle = .37
        requested_rest = np.array(((math.cos(angle), -math.sin(angle), 0, .1),
                                   (math.sin(angle), math.cos(angle), 0, -.7),
                                   (0, 0, 1, 2.3), (0, 0, 0, 1)))
        stored_rest = requested_rest.astype("<f4").astype(np.float64)
        joint = np.array(((2, .3, 0, 4), (0, -1, .4, -2), (0, 0, .5, 1), (0, 0, 0, 1)))
        for singular in (False, True):
            inverse_bind = np.array(((-2, .2, 0, -3), (0, .5, 0, 2),
                                     (0, 0, 0 if singular else 1.5, 1), (0, 0, 0, 1)))
            helper = self.module["_animation_skin_helper"](inverse_bind, stored_rest)
            np.testing.assert_allclose(joint @ helper @ np.linalg.inv(stored_rest), joint @ inverse_bind,
                                       rtol=1e-14, atol=1e-14)
            self.assertFalse(np.array_equal(helper, inverse_bind @ requested_rest))
            rest = self.module["_animation_skin_rest"](inverse_bind)
            np.testing.assert_allclose(rest[:3, :3].T @ rest[:3, :3], np.eye(3), atol=1e-14)
            self.assertGreater(np.linalg.det(rest[:3, :3]), 0)
            if singular:
                np.testing.assert_array_equal(rest, np.eye(4))

    def test_nonrepresentable_bind_rest_falls_back_to_identity_without_dropping_the_bind(self):
        inverse_bind = np.eye(4)
        inverse_bind[0, 0] = np.nextafter(np.float32(0), np.float32(1))
        rest = self.module["_animation_skin_rest"](inverse_bind)
        np.testing.assert_array_equal(rest, np.eye(4))
        np.testing.assert_array_equal(self.module["_animation_skin_helper"](inverse_bind, rest), inverse_bind)

    def test_static_matrix_skin_ancestors_retain_affine_domain_without_admitting_matrix_animation(self):
        source = self.skin_source()
        affine = np.array(((1, .4, 0, 3), (0, -2, 0, 0), (0, 0, 0, -1), (0, 0, 0, 1)))
        source["nodes"][0].pop("trs")
        source["nodes"][0]["localMatrix"] = affine.T.ravel().tolist()
        self.module["_animation_prepare"](source, self.package)
        source["animations"][0]["channels"][0]["node"] = 0
        with self.assertRaises(self.module["PackageError"]):
            self.module["_animation_prepare"](source, self.package)
        source["animations"][0]["channels"][0]["node"] = 1
        source["nodes"][0]["billboard"] = {}
        with self.assertRaises(self.module["PackageError"]):
            self.module["_animation_prepare"](source, self.package)

    def test_v4_matrix_parenting_keeps_complete_local_matrix_and_identity_basis(self):
        parent_matrix = np.array(((2, .25, 0, 1), (0, 1, .5, 2), (0, 0, 1, 3), (0, 0, 0, 1)))
        child_matrix = np.array(((-1, 0, .2, 5), (0, 0, 0, -1), (0, 0, 1, 2), (0, 0, 0, 1)))
        source = {"packageVersion": 4, "nodes": [
            {"localMatrix": parent_matrix.T.ravel().tolist()},
            {"localMatrix": child_matrix.T.ravel().tolist(), "parent": 0, "mesh": 0}],
            "meshes": [{"primitives": [{}]}]}
        mesh = object()
        context = types.SimpleNamespace(manifest=source, nodes=[], root=Owner(), primitive_objects=[],
                                        geometry={(0, 0): types.SimpleNamespace(mesh=mesh)}, visibility_enabled=False)

        def make_object(name, data):
            obj = Owner()
            obj.name, obj.data, obj.matrix_parent_inverse = name, data, np.eye(4)
            return obj

        self.module["bpy"].data.objects = Collection(make_object)
        self.module["bpy"].context.scene.collection = types.SimpleNamespace(objects=types.SimpleNamespace(link=lambda obj: None))
        self.module.update(Matrix=types.SimpleNamespace(Identity=lambda width: np.eye(width)),
                           _to_matrix=lambda value: value.copy(), _billboard_offset=lambda entry: None,
                           _display_size=lambda ctx: 1, _node_worlds=lambda ctx: [parent_matrix, parent_matrix @ child_matrix],
                           _place_billboard_anchor=lambda ctx, record: None,
                           _create_primitive_objects=lambda ctx, record, primitives: None)
        self.module["_make_objects"](context)
        first, second = context.nodes
        self.assertIs(first.object.parent, context.root)
        self.assertIs(second.object.parent, first.object)
        np.testing.assert_array_equal(first.object.matrix_parent_inverse, parent_matrix.astype("<f4"))
        np.testing.assert_array_equal(second.object.matrix_parent_inverse, child_matrix.astype("<f4"))
        for record in context.nodes:
            self.assertEqual((0, 0, 0), record.object.location)
            self.assertEqual((1, 0, 0, 0), record.object.rotation_quaternion)
            self.assertEqual((1, 1, 1), record.object.scale)
            np.testing.assert_array_equal(record.child_inverse, np.eye(4))
        self.assertIs(second.object.data, mesh)
        self.assertEqual([(1, 0, 0, second.object)], context.primitive_objects)

    def test_matrix_and_trs_actions_reset_complete_basis_without_changing_component_order(self):
        first = np.eye(4)
        first[3, :3] = (7, 8, 9)
        last = first.copy()
        last[0, 1] = .5
        matrix = channel(self.package, "LocalMatrix", width=16, values=np.stack((first, last)))
        source = manifest([clip(0, [matrix]), clip(1, [channel(self.package, "Scale")])])
        context = self.context(source)
        self.module["_make_animations"](context)
        matrix_curves = {curve.array_index: curve for curve in self.actions[0].container.fcurves
                         if curve.data_path == "matrix_parent_inverse"}
        self.assertEqual(set(range(16)), set(matrix_curves))
        self.assertEqual([7, 7], [point.co[1] for point in matrix_curves[12].keyframe_points])
        self.assertEqual([0, .5], [point.co[1] for point in matrix_curves[1].keyframe_points])
        first_rest = {(item["dataPath"], item["component"]): item["restValue"]
                      for item in self.actions[0]["mt_animation_rest_components"]}
        self.assertEqual(0, first_rest["location", 0])
        self.assertEqual(1, first_rest["scale", 1])
        self.assertEqual(1, first_rest["rotation_quaternion", 0])
        second_rest = {(item["dataPath"], item["component"]): item["restValue"]
                       for item in self.actions[1]["mt_animation_rest_components"]}
        self.assertEqual(3, second_rest["location", 0])
        self.assertEqual([float(value) for value in np.eye(4).ravel()],
                         [second_rest["matrix_parent_inverse", index] for index in range(16)])
        self.assertEqual(26, len(self.actions[0].container.fcurves))
        self.assertEqual(26, len(self.actions[1].container.fcurves))

    def test_basis_channel_composes_with_trs_and_is_restored_by_other_clips(self):
        basis = np.eye(4)
        basis[1, 0], basis[3, 2] = .25, -4
        raw = channel(self.package, "PostTransform", width=16, times=(0,), values=basis, interpolation="Step")
        source = manifest([clip(0, [raw, channel(self.package)]), clip(1, [channel(self.package)])])
        context = self.context(source)
        self.module["_make_animations"](context)
        first = {curve.array_index: curve.keyframe_points[0].co[1]
                 for curve in self.actions[0].container.fcurves if curve.data_path == "matrix_parent_inverse"}
        self.assertEqual(list(basis.ravel()), [first[index] for index in range(16)])
        self.assertEqual(3, next(item["restValue"] for item in self.actions[0]["mt_animation_rest_components"]
                                 if item["dataPath"] == "scale" and item["component"] == 2))
        second = {curve.array_index: curve.keyframe_points[0].co[1]
                  for curve in self.actions[1].container.fcurves if curve.data_path == "matrix_parent_inverse"}
        self.assertEqual(list(np.eye(4).ravel()), [second[index] for index in range(16)])

    def test_matrix_clip_uses_identity_euler_rest_when_other_clip_owns_xyz_rotation(self):
        matrix = channel(self.package, "LocalMatrix", width=16, values=np.stack((np.eye(4), np.eye(4))))
        euler = channel(self.package, "EulerRotation", width=1, offset=1, values=(.5, .75))
        context = self.context(manifest([clip(0, [matrix]), clip(1, [euler])]))
        context.nodes[0].object.rotation_quaternion = types.SimpleNamespace(to_euler=lambda mode: (.2, .3, .4))
        self.module["_make_animations"](context)
        matrix_rotation = [curve for curve in self.actions[0].container.fcurves if curve.data_path == "rotation_euler"]
        self.assertEqual([0, 0, 0], [curve.keyframe_points[0].co[1] for curve in matrix_rotation])
        euler_rest = {item["component"]: item["restValue"] for item in self.actions[1]["mt_animation_rest_components"]
                      if item["dataPath"] == "rotation_euler"}
        self.assertEqual({0: .2, 2: .4}, euler_rest)

    def test_per_segment_modes_ignore_cubic_handles_on_a_float32_linear_bridge(self):
        bridge_end = float(np.nextafter(np.float32(1), np.float32(2)))
        raw = channel(self.package, "EulerRotation", width=1, times=(0, 1, bridge_end, 2),
                      values=(0, 0, 1, 1, 1, 1e30, 1e30, 2, 1, 1, 3, 0), interpolation="CubicSpline")
        raw["segmentInterpolations"] = ["CubicSpline", "Linear", "Step"]
        prepared = self.module["_animation_prepare"](manifest([clip(0, [raw], duration=2)]), self.package)
        container = types.SimpleNamespace(fcurves=Collection(Curve))
        curve = self.module["_animation_fcurve"](container, "rotation_euler", 0, prepared[0]["channels"][0], 0)
        self.assertEqual(["BEZIER", "LINEAR", "CONSTANT"], [point.interpolation for point in curve.keyframe_points[:3]])
        self.assertEqual(curve.keyframe_points[1].co, curve.keyframe_points[1].handle_right)
        self.assertEqual(curve.keyframe_points[2].co, curve.keyframe_points[2].handle_left)
        raw["segmentInterpolations"][1] = "CubicSpline"
        with self.assertRaises(self.module["PackageError"]):
            self.module["_animation_prepare"](manifest([clip(0, [raw], duration=2)]), self.package)

    def test_erased_cubic_ordinate_refuses_unless_the_writer_zeroed_it(self):
        """The gate's one-ULP Gamebryo span must arrive with its erased derivatives zeroed.

        Both handles of that span sit at 0.3395 of the key's Float32 spacing, so their Float32 ordinates round onto the
        keys. The writer (BlendAnimationNativeOrdinates) writes those derivatives as zero with a native-ordinates row, so a
        package still carrying them broke that contract and is refused. Zeroed, each handle ordinate equals its key bit for
        bit and its time is the ordinary third of the span. Control: twice the derivative (0.679 of the spacing) survives
        rounding and is accepted with handle ordinates distinct from the keys.
        """
        start, stop = from_bits(0x4198CD3A), from_bits(0x4199117F)
        first, second, derivative = from_bits(0x3F7FFE53), from_bits(0x3F7FFE52), from_bits(0xB5F46806)

        def fcurve(outgoing, incoming):
            raw = channel(self.package, "EulerRotation", width=1, times=(start, stop),
                          values=(derivative, first, outgoing, incoming, second, derivative), interpolation="CubicSpline")
            prepared = self.module["_animation_prepare"](manifest([clip(0, [raw], duration=20)]), self.package)
            container = types.SimpleNamespace(fcurves=Collection(Curve))
            return self.module["_animation_fcurve"](container, "rotation_euler", 0, prepared[0]["channels"][0], 0)

        def bits(value):
            return int(np.array([value], dtype="<f4").view("<u4")[0])

        with self.assertRaisesRegex(self.module["PackageError"], "not zeroed and reported by the writer"):
            fcurve(derivative, derivative)
        head, tail = fcurve(0.0, 0.0).keyframe_points
        f0, f1 = start * 32, stop * 32
        self.assertEqual(bits(head.co[1]), bits(head.handle_right[1]))
        self.assertEqual(bits(tail.co[1]), bits(tail.handle_left[1]))
        self.assertEqual(bits(f0 + (f1 - f0) / 3), bits(head.handle_right[0]))
        self.assertEqual(bits(f1 - (f1 - f0) / 3), bits(tail.handle_left[0]))
        doubled = from_bits(0xB6746806)
        self.assertEqual(2 * derivative, doubled)
        head, tail = fcurve(doubled, doubled).keyframe_points
        self.assertNotEqual(bits(head.co[1]), bits(head.handle_right[1]))
        self.assertNotEqual(bits(tail.co[1]), bits(tail.handle_left[1]))

    def test_erased_ordinate_set_matches_the_writer_predicate(self):
        """The importer refuses exactly the handles the C# writer zeroes, over the C# test's own vectors.

        The vectors are BlendNativeOrdinateTests' sweep (4,096 derivatives across plus and minus four key spacings on keys
        0.9999744, 1, 0, -0.0003028214 and 1e7, over 1/30 s and 1 s spans, on both handle sides, generated by the same
        binary64 formula, so the same Float32 derivatives) and its five tie-window vectors verbatim. Both tests pin the
        same erased count. The two predicates agree bit for bit only because ANIMATION_FPS (32) is a power of two: the
        importer's frames = seconds * 32 and delta * (derivative / 32) round exactly as the writer's
        derivative * ((t1 - t0) / 3); a frame rate that is not a power of two would desynchronize them. Control: each tie
        vector's derivative one Float32 ULP farther from zero survives on both sides, so the vectors sit on the tie edge,
        and each observed ratio lies above the design's first maximum 0.5 + 2^-52 and within 0.5 + 2^-29.
        """
        self.assertEqual(32, self.module["ANIMATION_FPS"])
        coordinates, error = self.module["_animation_coordinates"], self.module["PackageError"]

        def refuses(value, stop, side, derivative):
            values = (0, value, derivative, 0, value, 0) if side == 0 else (0, value, 0, derivative, value, 0)
            source = {"times": np.array((0, stop), dtype="<f4"), "values": np.array(values, dtype="<f4"),
                      "interpolation": "CubicSpline", "width": 1}
            try:
                coordinates(source, 0)
            except error:
                return True
            return False

        erased = 0
        for value in map(from_bits, ERASED_SWEEP_KEYS):
            for stop in map(from_bits, ERASED_SWEEP_SPANS):
                for side in (0, 1):
                    seconds = (stop - 0.0) / 3 if side == 0 else -(stop - 0.0) / 3
                    for step in range(4096):
                        ratio = -4 + 8.0 * step / 4095
                        derivative = float(np.float32(ratio * key_gap(value, ratio > 0) / seconds))
                        expected = writer_erases(value, derivative, seconds)
                        erased += expected
                        if refuses(value, stop, side, derivative) != expected:
                            self.fail("key %r, span %r, side %d, derivative %r: writer erases %s, importer disagrees"
                                      % (value, stop, side, derivative, expected))
        self.assertEqual(ERASED_SWEEP_COUNT, erased)

        for value, stop, derivative in TIE_WINDOW_VECTORS:
            value, stop, derivative = from_bits(value), from_bits(stop), from_bits(derivative)
            seconds = (stop - 0.0) / 3
            farther = float(np.nextafter(np.float32(derivative), np.float32(np.inf if derivative > 0 else -np.inf)))
            with self.subTest(value=value, stop=stop, derivative=derivative):
                self.assertTrue(writer_erases(value, derivative, seconds))
                self.assertTrue(refuses(value, stop, 0, derivative))
                ratio = abs(derivative * seconds) / key_gap(value, derivative > 0)
                self.assertGreater(ratio, 0.5 + 2.0 ** -52)
                self.assertLessEqual(ratio, 0.5 + 2.0 ** -29)
                self.assertFalse(writer_erases(value, farther, seconds))
                self.assertFalse(refuses(value, stop, 0, farther))

    def test_matrix_perspective_collisions_and_malformed_segment_policies_refuse_atomically(self):
        matrix = channel(self.package, "LocalMatrix", width=16, values=np.stack((np.eye(4), np.eye(4))))
        translation = channel(self.package)
        for channels in ([matrix, translation], [translation, matrix]):
            with self.assertRaises(self.module["PackageError"]):
                self.context(manifest([clip(0, channels)]))
        for policies in ([], ["CubicSpline"], ["Unknown"]):
            matrix["segmentInterpolations"] = policies
            with self.subTest(policies=policies), self.assertRaises(self.module["PackageError"]):
                self.context(manifest([clip(0, [matrix])]))
        perspective = np.eye(4)
        perspective[0, 3] = .2
        matrix = channel(self.package, "LocalMatrix", width=16, times=(0,), values=perspective, interpolation="Step")
        with self.assertRaises(self.module["PackageError"]):
            self.context(manifest([clip(0, [matrix])]))

    def test_matrix_only_targets_are_admitted_but_camera_ancestors_are_not(self):
        local = np.eye(4)
        local[0, 1], local[3, 0] = .25, 3
        raw = channel(self.package, "LocalMatrix", width=16, values=np.stack((local, local)))
        source = manifest([clip(0, [raw])])
        source["nodes"][0].pop("trs")
        source["nodes"][0]["localMatrix"] = local.ravel().tolist()
        context = self.context(source)
        self.module["_make_animations"](context)
        self.assertEqual(16, sum(curve.data_path == "matrix_parent_inverse" for curve in self.actions[0].container.fcurves))
        source["nodes"][0]["parent"] = 1
        source["nodes"][1]["billboard"] = {}
        with self.assertRaises(self.module["PackageError"]):
            self.context(source)

    def test_untargeted_matrix_owner_gets_its_authored_affine_rest_in_every_clip(self):
        rest_matrix = np.eye(4)
        rest_matrix[3, :3], rest_matrix[0, 1] = (1, 2, 3), .5
        changed = rest_matrix.copy()
        changed[3, 0] = 99
        matrix = channel(self.package, "LocalMatrix", width=16, values=np.stack((rest_matrix, changed)))
        source = manifest([clip(0, [matrix]), clip(1, [channel(self.package, node=1)])])
        source["nodes"][0].pop("trs")
        source["nodes"][0]["localMatrix"] = rest_matrix.ravel().tolist()
        context = self.context(source)
        context.nodes[0].object.location, context.nodes[0].object.scale = (0, 0, 0), (1, 1, 1)
        self.module["_make_animations"](context)
        rest_action = next(action for action in self.actions
                           if action["mt_animation_index"] == 1 and action["mt_node_index"] == 0)
        self.assertEqual([], rest_action["mt_animation_channels"])
        values = {curve.array_index: curve.keyframe_points[0].co[1] for curve in rest_action.container.fcurves
                  if curve.data_path == "matrix_parent_inverse"}
        self.assertEqual(list(rest_matrix.ravel()), [values[index] for index in range(16)])
        self.assertTrue(all(len(curve.keyframe_points) == 1 for curve in rest_action.container.fcurves))

    def test_untargeted_morph_owner_gets_complete_rest_on_every_primitive(self):
        morph = channel(self.package, "MorphWeights", width=1, offset=1, values=(-.5, .75))
        source = manifest([clip(0, [morph]), clip(1, [channel(self.package, node=1)])])
        source["nodes"][0].update(mesh=0, morphWeights=[.25, -.5])
        source["meshes"] = [{"primitives": [{"morphs": [{}, {}]}, {"morphs": [{}, {}]}]}]
        context = self.context(source)
        for primitive_index in range(2):
            obj = Owner()
            obj.data = Mesh()
            context.primitive_objects.append((0, 0, primitive_index, obj))
        self.module["_make_animations"](context)
        rest_actions = [action for action in self.actions
                        if action["mt_animation_index"] == 1 and action["mt_node_index"] == 0]
        self.assertEqual(2, len(rest_actions))
        for action in rest_actions:
            self.assertEqual([], action["mt_animation_channels"])
            self.assertEqual([.25, -.5], [curve.keyframe_points[0].co[1] for curve in action.container.fcurves])
            self.assertEqual(2, len(action["mt_animation_rest_components"]))

    def test_global_owner_clip_rest_budget_refuses_before_opening_animation_streams(self):
        source = manifest([clip(0, [channel(self.package)]), clip(1, [channel(self.package, node=1)])])
        self.module["ANIMATION_MAXIMUM_BYTES"] = 26 * 2 * 2 * 80 - 1
        with self.assertRaises(self.module["PackageError"]):
            self.context(source)
        self.assertEqual(0, self.package.opens)
        self.assertEqual([], self.actions)

    def test_shared_skin_data_reuses_exact_palette_and_isolates_a_different_binding(self):
        class Groups(list):
            def new(self, name):
                self.append(types.SimpleNamespace(name=name, index=len(self)))

        class Data:
            def __init__(self):
                self.groups = Groups()

            def copy(self):
                return copy.deepcopy(self)

        class Instance(Owner):
            def __init__(self, data):
                super().__init__()
                self.data = data
                self.modifiers = Collection(lambda **values: types.SimpleNamespace(**values))

            @property
            def vertex_groups(self):
                return self.data.groups

        names = ["joint_%d" % index for index in range(6)]
        other_names = list(reversed(names))
        data = Data()
        first, second, different = Instance(data), Instance(data), Instance(data)
        context = types.SimpleNamespace(manifest={"packageVersion": 4}, weighted_meshes=set(),
                                        armatures={0: (object(), names), 1: (object(), other_names)})
        geometry = types.SimpleNamespace(label="shared", mesh=data)
        writes = []
        self.module["_write_weights"] = lambda ctx, obj, geometry, influences, count: writes.append(obj.data) or 0
        bind = self.module["_bind_skin"]
        bind(context, first, geometry, {"influences": {}}, 0)
        bind(context, second, geometry, {"influences": {}}, 0)
        self.assertIs(first.data, second.data)
        self.assertEqual(names, [group.name for group in data.groups])
        self.assertEqual(1, len(writes))
        bind(context, different, geometry, {"influences": {}}, 1)
        self.assertIsNot(different.data, data)
        self.assertEqual(names, [group.name for group in first.vertex_groups])
        self.assertEqual(other_names, [group.name for group in different.vertex_groups])
        self.assertEqual([data, different.data], writes)
        for obj in (first, second, different):
            self.assertEqual(6, len(obj.vertex_groups))
            self.assertEqual(1, len(obj.modifiers))
            self.assertFalse(obj.modifiers[0].use_deform_preserve_volume)


if __name__ == "__main__":
    unittest.main()
