# SPDX-License-Identifier: 0BSD
"""Exercise rigid palette lowering and provenance through the actual importer without launching Blender."""

import copy
import json
import math
import types
import unittest

import numpy as np

from test_animation_sources import load_sources_module
from test_numeric_animation import Collection, Owner, Package


def source_manifest(mode="InverseBind"):
    """Keep a joint and an unskinned child with their original indices and complete hierarchy evidence."""
    identity = np.eye(4).ravel().tolist()
    inverse_bind = identity.copy()
    inverse_bind[1], inverse_bind[12] = -0.0, 2.5
    rest = identity.copy() if mode == "JointLocalIdentity" else inverse_bind.copy()
    return {
        "packageVersion": 13, "evaluationVersion": 4, "animationCount": 0,
        "nodes": [
            {"name": "same", "trs": {}, "localMatrix": identity.copy()},
            {"name": "same", "parent": 0, "mesh": 0, "localMatrix": rest, "directMatrix": True,
             "rigidSkinBinding": {"skinIndex": 0, "jointIndex": 0},
             "extras": {"sourceTag": "retained", "negativeZero": -0.0}},
        ],
        "meshes": [{"primitives": [{}]}],
        "skins": [{"joints": [0], "bindMode": mode,
                   "inverseBinds": [] if mode == "JointLocalIdentity" else [inverse_bind]}],
        "fidelity": [
            {"target": {"kind": "Node", "index": index}, "featureId": "transform/world-composition",
             "pending": False, "outcome": "Approximated", "reasonCode": "node-world-composition-bounded",
             "boundsUnit": "matrix-component", "maximumError": .001, "observedError": .001}
            for index in range(2)
        ],
    }


class RigidSkinBindingTests(unittest.TestCase):
    """Require exact structural provenance and direct-rest bytes without weakening existing palette or fidelity gates."""

    def setUp(self):
        """Reuse the established production-function loader and observable fake Blender owners."""
        self.module, self.actions = load_sources_module()

    def test_each_explicit_layout_version_accepts_the_selected_float32_bind_without_mutation(self):
        """The additive declaration keeps the v13–v17 execution contract and original source metadata unchanged."""
        for version in range(13, 18):
            for mode in ("InverseBind", "JointLocalIdentity"):
                source = source_manifest(mode)
                source["packageVersion"] = version
                original = copy.deepcopy(source)
                with self.subTest(version=version, mode=mode):
                    self.assertEqual(frozenset((1,)), self.module["_animation_native_layout"](source))
                    self.assertEqual(original, source)

    def test_direct_rest_compares_float32_values_and_retains_signed_zero(self):
        """JSON precision beyond a Float32 store is harmless, but a different stored component is rejected."""
        source = source_manifest()
        source["nodes"][1]["localMatrix"][12] += 2 ** -26
        self.assertEqual(frozenset((1,)), self.module["_animation_native_layout"](source))
        for lane, value in ((12, 2.5 + 2 ** -20), (1, 0.0)):
            changed = copy.deepcopy(source)
            changed["nodes"][1]["localMatrix"][lane] = value
            with self.subTest(lane=lane), self.assertRaisesRegex(self.module["PackageError"], "selected Float32"):
                self.module["_animation_native_layout"](changed)

    def test_joint_local_identity_uses_identity_and_keeps_existing_palette_validation(self):
        """Absent or identity binds work; a retained nonidentity bind is ignored for rest selection but still refused."""
        for retained in ([], [np.eye(4).ravel().tolist()]):
            source = source_manifest("JointLocalIdentity")
            source["skins"][0]["inverseBinds"] = retained
            original = copy.deepcopy(source)
            package = Package()
            self.assertEqual([], self.module["_animation_prepare"](source, package))
            self.assertEqual(original, source)
            self.assertEqual(0, package.opens)
        source = source_manifest("JointLocalIdentity")
        source["skins"][0]["inverseBinds"] = source_manifest()["skins"][0]["inverseBinds"]
        self.assertEqual(frozenset((1,)), self.module["_animation_native_layout"](source))
        package = Package()
        with self.assertRaisesRegex(self.module["PackageError"], "Joint-local identity animation"):
            self.module["_animation_prepare"](source, package)
        self.assertEqual(0, package.opens)

    def test_objects_preserve_exact_binding_metadata_parent_and_direct_rest(self):
        """Actual object construction stores the original indices as JSON and uses the admitted matrix without TRS."""
        source = source_manifest()
        original = copy.deepcopy(source)
        package = Package()
        self.module["_check_manifest"](source)
        prepared = self.module["_animation_prepare"](source, package)

        def make_object(name, data):
            obj = Owner()
            obj.name, obj.data, obj.parent = name, data, None
            return obj

        def ordinary_local(entry, index):
            self.assertEqual(0, index, "The rigid child must never pass through TRS decomposition.")
            return np.eye(4), (0, 0, 0), (1, 0, 0, 0), (1, 1, 1), np.eye(4)

        objects = Collection(make_object)
        self.module["bpy"].data.objects = objects
        self.module["bpy"].context.scene.collection = types.SimpleNamespace(
            objects=types.SimpleNamespace(link=lambda obj: None))
        self.module.update(Matrix=types.SimpleNamespace(Identity=np.eye), _to_matrix=lambda value: value.copy(),
                           _display_size=lambda ctx: 1, _node_local=ordinary_local,
                           _node_worlds=lambda ctx: [np.eye(4), np.eye(4)],
                           _matrix_to_row_major=lambda value: np.asarray(value).T.ravel().tolist())
        mesh = Owner()
        context = types.SimpleNamespace(manifest=source, package=package, animations=prepared, nodes=[], root=Owner(),
            native_hierarchy=False, direct_matrix_nodes=self.module["_animation_native_layout"](source),
            primitive_objects=[], geometry={(0, 0): types.SimpleNamespace(mesh=mesh)}, visibility_enabled=False,
            property_targets={}, property_bindings={}, material_keys=[], materials={})
        self.module["_make_objects"](context)
        joint, rigid = [record.object for record in context.nodes]
        self.assertIs(rigid.parent, joint)
        self.assertIs(rigid.data, mesh)
        self.assertEqual({"skinIndex": 0, "jointIndex": 0}, json.loads(rigid["mt_rigid_skin_binding"]))
        self.assertEqual(original["nodes"][1]["extras"], json.loads(rigid["mt_extras"]))
        self.assertNotIn("mt_rigid_skin_binding", joint)
        self.assertNotIn("mt_skin_index", rigid)
        self.assertEqual((0, 0, 0), rigid.location)
        self.assertEqual((1, 1, 1), rigid.scale)
        np.testing.assert_array_equal(np.asarray(rigid.matrix_parent_inverse, dtype="<f4").T.ravel().view("<u4"),
                                      np.asarray(original["nodes"][1]["localMatrix"], dtype="<f4").view("<u4"))
        self.assertEqual(original, source)
        self.assertEqual([], self.actions)
        self.assertEqual(0, package.opens)
        self.assertEqual(2, len(objects))

    def assert_preflight_refuses(self, source):
        """A rejection must precede package stream reads and scene/action creation."""
        package = Package()
        objects = Collection(lambda *args: self.fail("Invalid metadata created a Blender object."))
        self.module["bpy"].data.objects = objects
        with self.assertRaises(self.module["PackageError"]):
            self.module["_animation_prepare"](source, package)
        self.assertEqual(0, package.opens)
        self.assertEqual([], objects)
        self.assertEqual([], self.actions)

    def test_malformed_binding_shapes_and_indices_fail_before_scene_or_streams(self):
        """Neither coercion, incomplete provenance nor unknown members can invent a different original palette identity."""
        bindings = [None, [], True, {}, {"skinIndex": 0}, {"jointIndex": 0},
                    {"skinIndex": 0, "jointIndex": 0, "other": 1}]
        for key in ("skinIndex", "jointIndex"):
            for value in (True, False, -1, 1, 0.0, "0", None):
                bindings.append({"skinIndex": 0, "jointIndex": 0, key: value})
        for binding in bindings:
            source = source_manifest()
            source["nodes"][1]["rigidSkinBinding"] = binding
            with self.subTest(binding=binding):
                self.assert_preflight_refuses(source)

    def test_wrong_node_kind_parent_or_palette_is_refused(self):
        """Only an existing unskinned mesh directly under the exact selected joint can carry this lowering."""
        changes = [{"directMatrix": value} for value in (None, False, 1)]
        changes += [{"mesh": value} for value in (None, True, -1, 1, 0.0, "0")]
        changes += [{"parent": value} for value in (None, True, -1, 1, 0.0, "0")]
        changes += [{"trs": {}}, {"skin": 0}, {"worldComposition": "Granny1Pc53"},
                    {"worldComposition": "unknown"}, {"granny2Transform": None}]
        for change in changes:
            source = source_manifest()
            source["nodes"][1].update(change)
            with self.subTest(node=change):
                self.assert_preflight_refuses(source)
        palettes = [None, {}, [], [None], [{"joints": []}], [{"joints": [True]}],
                    [{"joints": [2]}], [{"joints": "0"}]]
        for skins in palettes:
            source = source_manifest()
            source["skins"] = skins
            with self.subTest(skins=skins):
                self.assert_preflight_refuses(source)
        for meshes in (None, {}, [], [None]):
            source = source_manifest()
            source["meshes"] = meshes
            with self.subTest(meshes=meshes):
                self.assert_preflight_refuses(source)

    def test_invalid_bind_mode_or_matrix_is_refused(self):
        """The selected bind and emitted rest both require finite affine Float32 values and exact palette shape."""
        for mode in (None, True, "unknown"):
            source = source_manifest()
            source["skins"][0]["bindMode"] = mode
            with self.subTest(mode=mode):
                self.assert_preflight_refuses(source)
        for binds in (None, {}, [], [np.eye(4).ravel().tolist()] * 2):
            source = source_manifest()
            source["skins"][0]["inverseBinds"] = binds
            with self.subTest(binds=binds):
                self.assert_preflight_refuses(source)
        valid = source_manifest()["nodes"][1]["localMatrix"]
        matrices = [None, valid[:-1], {"matrix": valid}]
        for index, value in ((0, True), (0, math.nan), (0, math.inf), (0, 1e40), (3, .25), (15, 0)):
            changed = valid.copy()
            changed[index] = value
            matrices.append(changed)
        for matrix in matrices:
            for target in ("local", "inverse"):
                source = source_manifest()
                if target == "local":
                    source["nodes"][1]["localMatrix"] = matrix
                else:
                    source["skins"][0]["inverseBinds"][0] = matrix
                with self.subTest(target=target, matrix=matrix):
                    self.assert_preflight_refuses(source)

    def test_rigid_provenance_never_bypasses_layout_version_fidelity_or_presentation(self):
        """Keep original gates for all-node evidence, camera-facing transforms and incompatible animated components."""
        mutations = [lambda source: source.update(packageVersion=12),
                     lambda source: source.update(evaluationVersion=2),
                     lambda source: source["nodes"][1].pop("directMatrix"),
                     lambda source: source.update(fidelity=source["fidelity"][:1]),
                     lambda source: source["nodes"][1].update(billboard={}),
                     lambda source: source["nodes"][1].update(presentation={"legacyBillboard": "Spherical"}),
                     lambda source: source.update(animations=[{"channels": [{"node": 1, "property": "Translation"}]}])]
        for index, mutate in enumerate(mutations):
            source = source_manifest()
            mutate(source)
            with self.subTest(case=index):
                self.assert_preflight_refuses(source)
        legacy = source_manifest()
        legacy.update(packageVersion=12, evaluationVersion=2)
        legacy["nodes"][1].pop("directMatrix")
        legacy["nodes"][1]["trs"] = {}
        with self.assertRaisesRegex(self.module["PackageError"], "version 13 through 17"):
            self.module["_animation_native_layout"](legacy)

    def test_bound_node_transform_channels_refuse_while_parent_animation_remains_supported(self):
        """The rigid rest cannot acquire local animation; an ordinary parent may still animate the complete binding."""
        for prop in ("LocalMatrix", "Translation", "Rotation", "Scale", "EulerRotation", "PostTransform"):
            source = source_manifest()
            source["animations"] = [{"channels": [{"node": 1, "property": prop}]}]
            with self.subTest(property=prop), self.assertRaisesRegex(self.module["PackageError"], "bound node"):
                self.module["_animation_native_layout"](source)
        source = source_manifest()
        source["animations"] = [{"channels": [{"node": 0, "property": "Translation"}]}]
        original = copy.deepcopy(source)
        self.assertEqual(frozenset((1,)), self.module["_animation_native_layout"](source))
        self.assertEqual(original, source)


if __name__ == "__main__":
    unittest.main()
