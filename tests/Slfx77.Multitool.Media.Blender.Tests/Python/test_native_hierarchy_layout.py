# SPDX-License-Identifier: 0BSD
"""Exercise explicit mixed matrix/component layout and complete action resets through the actual importer."""

import copy
import json
import types
import unittest

import numpy as np

from test_animation_sources import load_sources_module
from test_numeric_animation import Collection, Owner, Package, channel, clip


def source_manifest(package=None):
    """Keep exact indices despite duplicate names, with one direct parent and an ordinary authored-TRS child."""
    matrix = np.eye(4, dtype="<f4")
    matrix[0, 1], matrix[0, 3], matrix[1, 0] = .25, 2, -0.0
    trs = {"translation": [3, 4, 5], "rotation": [0, 0, 0, 1], "scale": [1, 2, 3]}
    nodes = [{"name": "same", "directMatrix": True, "trs": copy.deepcopy(trs),
              "localMatrix": matrix.T.ravel().tolist()},
             {"name": "same", "parent": 0, "trs": copy.deepcopy(trs),
              "localMatrix": np.eye(4).ravel().tolist()}]
    result = {"packageVersion": 13, "evaluationVersion": 4, "animationCount": 0, "nodes": nodes,
              "skins": [], "meshes": [], "fidelity": [
                  {"target": {"kind": "Node", "index": index}, "featureId": "transform/world-composition",
                   "pending": False, "outcome": "Approximated", "reasonCode": "node-world-composition-bounded",
                   "boundsUnit": "matrix-component", "maximumError": .001, "observedError": .001}
                  for index in range(2)]}
    if package is not None:
        moved = matrix.copy()
        moved[0, 3] = 7
        outputs = [clip(0, [channel(package, "LocalMatrix", width=16,
                                   values=np.stack((matrix.T, moved.T)).ravel())]),
                   clip(1, [channel(package, node=1)])]
        result.update(animationCount=2, animations=outputs, animationSources=[
            {"sourceIndex": index, "name": output["name"], "outputAnimationIndex": index,
             "metadata": copy.deepcopy(output["metadata"])} for index, output in enumerate(outputs)])
    return result


class NativeHierarchyLayoutTests(unittest.TestCase):
    """Keep selection separate from source policies and reject unsafe declarations before numeric streams."""

    def setUp(self):
        """Use the established real importer and fake native object/action surface without launching Blender."""
        self.module, self.actions = load_sources_module()

    def object_context(self, source, package):
        """Run actual object construction with only mathutils and scene datablocks represented by test doubles."""
        self.module["_check_manifest"](source)
        prepared = self.module["_animation_prepare"](source, package)

        def make_object(name, data):
            obj = Owner()
            obj.name, obj.data, obj.parent = name, data, None
            return obj

        def local(entry, index):
            self.assertEqual(1, index, "Only the ordinary child may enter component construction.")
            trs = entry["trs"]
            return None, tuple(trs["translation"]), (1, 0, 0, 0), tuple(trs["scale"]), np.eye(4)

        self.module["bpy"].data.objects = Collection(make_object)
        self.module["bpy"].context.scene.collection = types.SimpleNamespace(objects=types.SimpleNamespace(link=lambda obj: None))
        self.module.update(Matrix=types.SimpleNamespace(Identity=np.eye), _to_matrix=lambda value: value.copy(),
                           _display_size=lambda ctx: 1, _node_local=local,
                           _node_worlds=lambda ctx: [np.eye(4), np.eye(4)],
                           _matrix_to_row_major=lambda value: np.asarray(value).T.ravel().tolist())
        context = types.SimpleNamespace(manifest=source, package=package, animations=prepared, nodes=[], root=Owner(),
                                        native_hierarchy=self.module["_animation_native_hierarchy"](source),
                                        direct_matrix_nodes=self.module["_animation_native_layout"](source),
                                        primitive_objects=[], geometry={}, visibility_enabled=False,
                                        property_targets={}, property_bindings={}, material_keys=[], materials={})
        self.module["_make_objects"](context)
        return context

    def test_actual_mixed_objects_and_actions_preserve_both_absent_track_rests(self):
        """The direct parent keeps raw matrix bits; its child keeps components and each missing clip resets both."""
        package = Package()
        source = source_manifest(package)
        context = self.object_context(source, package)
        parent, child = [record.object for record in context.nodes]
        self.assertIs(child.parent, parent)
        self.assertEqual((0, 0, 0), parent.location)
        self.assertEqual((1, 1, 1), parent.scale)
        self.assertEqual((3, 4, 5), child.location)
        self.assertEqual((1, 2, 3), child.scale)
        np.testing.assert_array_equal(parent.matrix_parent_inverse.astype("<f4").T.ravel().view("<u4"),
                                      np.asarray(source["nodes"][0]["localMatrix"], dtype="<f4").view("<u4"))
        np.testing.assert_array_equal(child.matrix_parent_inverse, np.eye(4))
        self.module["_apply_document_metadata"](context)
        self.module["_make_animations"](context)
        self.assertEqual(4, len(self.actions))
        parent_rest = self.action(1, 0)
        child_rest = self.action(0, 1)
        self.assertEqual(source["nodes"][0]["localMatrix"], self.values(parent_rest, "matrix_parent_inverse"))
        self.assertEqual([0, 0, 0], self.values(parent_rest, "location"))
        self.assertEqual([3, 4, 5], self.values(child_rest, "location"))
        self.assertEqual([1, 2, 3], self.values(child_rest, "scale"))
        self.assertEqual([0, 1], [entry["sourceIndex"] for entry in json.loads(
            self.module["bpy"].context.scene["mt_animation_sources"])])

    def test_static_explicit_layout_has_no_invented_clip_or_source_carrier(self):
        """A complete zero-clip version thirteen package builds mixed rest objects without actions or streams."""
        package = Package()
        source = source_manifest()
        context = self.object_context(source, package)
        self.module["_make_animations"](context)
        self.assertFalse(context.native_hierarchy)
        self.assertEqual(frozenset((0,)), context.direct_matrix_nodes)
        self.assertEqual([], context.animations)
        self.assertEqual([], self.actions)
        self.assertEqual(0, package.opens)
        self.assertNotIn("animationSources", source)

    def test_certified_empty_clip_reserves_and_executes_all_original_owner_resets(self):
        """Actual preparation admits a complete empty phase, but missing evidence or hidden driven content refuses it."""
        package = Package()
        source = source_manifest(package)
        reset = clip(2, [], duration=0)
        reset["metadata"].update(channels=[], events=[{"timeBits": 0, "text": "rest event"}])
        source["animations"].append(reset)
        source["animationSources"].append({"sourceIndex": 2, "name": reset["name"], "outputAnimationIndex": 2,
                                           "metadata": copy.deepcopy(reset["metadata"])})
        source.update(animationCount=3, root={"optionScale": 1})
        rows = (("position", "Approximated", "native-geometry-position-bounded", "position", "m", .0005),
                ("normal", "Approximated", "native-geometry-normal-bounded", "angle", "deg", .1),
                ("normal-amplitude", "Exact", "native-geometry-normal-amplitude",
                 "stored raw normal length versus emitted unit length", "normal-length", 0),
                ("zero-normals", "Metadata", "native-geometry-zero-normals",
                 "undefined stored-zero normal pairs", "count", 0))
        for phase in range(-1, 3):
            target = {"kind": "Document"} if phase < 0 else {"kind": "Animation", "index": phase}
            for feature, outcome, reason, domain, unit, maximum in rows:
                source["fidelity"].append({"target": target, "featureId": "geometry/native-" + feature,
                                           "pending": False, "outcome": outcome, "reasonCode": reason,
                                           "description": "Complete original synthetic phase.",
                                           "boundsDomain": domain, "boundsUnit": unit,
                                           "maximumError": maximum, "observedError": 0})
        context = self.object_context(source, package)
        self.module["_make_animations"](context)
        self.assertEqual(6, len(self.actions))
        self.assertEqual(source["nodes"][0]["localMatrix"], self.values(self.action(2, 0), "matrix_parent_inverse"))
        self.assertEqual([3, 4, 5], self.values(self.action(2, 1), "location"))
        self.assertEqual([1, 2, 3], self.values(self.action(2, 1), "scale"))
        for invalid in ("unqualified", "incomplete", "driven"):
            changed = copy.deepcopy(source)
            if invalid == "unqualified":
                changed["fidelity"] = changed["fidelity"][:2]
            elif invalid == "incomplete":
                changed["fidelity"].pop()
            else:
                for metadata in (changed["animations"][2]["metadata"], changed["animationSources"][2]["metadata"]):
                    metadata["channels"] = [{"state": "Driven"}]
            unread = Package()
            with self.subTest(case=invalid), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_prepare"](changed, unread)
            self.assertEqual(0, unread.opens)

    def test_selected_node_conflicts_in_later_clips_fail_before_streams(self):
        """All component and basis families conflict with a selected node even when the first clip is valid."""
        for prop in ("Translation", "Rotation", "Scale", "EulerRotation", "PostTransform"):
            package = Package()
            source = source_manifest(package)
            source["animations"][1]["channels"][0].update(node=0, property=prop)
            with self.subTest(property=prop), self.assertRaisesRegex(self.module["PackageError"], "component, Euler or basis"):
                self.module["_animation_prepare"](source, package)
            self.assertEqual(0, package.opens)

    def test_malformed_and_unqualified_layouts_fail_before_scene_or_streams(self):
        """Version, selection, complete proof, exact flags, matrix targets and source-carrier requirements are enforced."""
        mutations = [lambda value: value.update(packageVersion=12),
                     lambda value: value.update(evaluationVersion=2),
                     lambda value: value["nodes"][0].update(directMatrix=False),
                     lambda value: value["nodes"][0].update(directMatrix=1),
                     lambda value: value["nodes"][0].pop("directMatrix"),
                     lambda value: value["nodes"][1].update(worldComposition="Granny1Pc53"),
                     lambda value: value["nodes"][1].pop("trs"),
                     lambda value: value["nodes"][0].update(billboard={}),
                     lambda value: value.update(fidelity=value["fidelity"][:1]),
                     lambda value: value["fidelity"][1]["target"].update(index=0),
                     lambda value: value["fidelity"][1].update(observedError=.002),
                     lambda value: value["animations"][0]["channels"][0].update(node=1),
                     lambda value: value.pop("animationSources")]
        for index, mutate in enumerate(mutations):
            package = Package()
            source = source_manifest(package)
            mutate(source)
            with self.subTest(case=index), self.assertRaises(self.module["PackageError"]):
                self.module["_animation_prepare"](source, package)
            self.assertEqual(0, package.opens)
            self.assertEqual([], self.actions)
        source = source_manifest()
        source["animationSources"] = []
        with self.assertRaises(self.module["PackageError"]):
            self.module["_check_manifest"](source)

    def action(self, clip_index, node_index):
        """Find one executed action by original clip and node identity, never its duplicated name."""
        return next(action for action in self.actions if action["mt_animation_index"] == clip_index
                    and action["mt_node_index"] == node_index)

    @staticmethod
    def values(action, path):
        """Read the stored native ordinate for every component of one constant reset path."""
        curves = sorted((curve for curve in action.container.fcurves if curve.data_path == path),
                        key=lambda curve: curve.array_index)
        return [float(curve.keyframe_points[0].co[1]) for curve in curves]


if __name__ == "__main__":
    unittest.main()
