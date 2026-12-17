# SPDX-License-Identifier: 0BSD
"""Check static readback request admission and palette topology without importing or executing Blender."""

import ast
from importer_sources import parse_source
import copy
import io
import json
import math
from pathlib import Path
from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch

import numpy as np


def load_functions():
    """Use real request and matrix validators; omit all Blender imports and native preparation calls."""
    directory = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python"
    namespace = {"math": math, "np": np, "F32": np.dtype("<f4")}
    path = directory / "import_model.py"
    parsed = parse_source(path)
    required = {"PackageError", "_animation_number", "_animation_matrix", "_armature_static_number",
                "_armature_static_root", "_armature_static_channel"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef))
                and node.name in required]
    if required != {node.name for node in selected}:
        raise AssertionError("The importer no longer exposes the source matrix validation functions.")
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    model = SimpleNamespace(**{name: namespace[name] for name in required})

    path = directory / "prepare_armatures.py"
    parsed = parse_source(path)
    required = {"_object", "_index", "_validate", "_validate_local", "_parents", "_lanes",
                "prepare", "_prepare_channels", "main"}
    selected = [node for node in parsed.body if isinstance(node, ast.FunctionDef) and node.name in required]
    constants = [node for node in parsed.body if isinstance(node, ast.Assign)
                 and all(isinstance(target, ast.Name) and target.id in {"MAXIMUM_BYTES", "MAXIMUM_ITEMS"}
                         for target in node.targets)]
    if required != {node.name for node in selected} or len(constants) != 2:
        raise AssertionError("The static preparation producer no longer exposes its bounded request functions.")
    namespace = {"math": math, "np": np, "model": model, "json": json}
    exec(compile(ast.Module(body=constants + selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace


def request(parents=(None, 0, 1, 2, 2, None), joints=(3, 0, 4)):
    """Use duplicate display names, skipped ancestors, a reordered palette and an unused root."""
    return {"version": 1, "rootScale": .125, "rootMatrix": np.eye(4).ravel().tolist(),
            "nodes": [{"name": "same", "parent": parent} for parent in parents],
            "skins": [{"skinIndex": 0, "name": "same", "joints": list(joints),
                       "bindMode": "JointLocalIdentity", "inverseBinds": []}]}


class ArmaturePreparationRequestTests(unittest.TestCase):
    """Test request admission only; these checks make no claim about native bone storage or exported scenes."""

    @classmethod
    def setUpClass(cls):
        """Load the production definitions once, leaving native preparation unavailable in the namespace."""
        cls.module = load_functions()
        cls.error = cls.module["model"].PackageError

    def setUp(self):
        """Keep each mutation independent and preserve the original request objects for identity assertions."""
        self.source = request()
        self.skin = self.source["skins"][0]

    def validate(self, source=None):
        """Run the actual complete request validator without constructing scene data."""
        return self.module["_validate"](self.source if source is None else source)

    def parents(self, source=None):
        """Resolve only admitted forests; the topology helper relies on that production precondition."""
        nodes, skins, _ = self.validate(source)
        return self.module["_parents"](nodes, skins[0]["joints"])

    def test_reordered_palette_resolves_parent_slots_and_preserves_original_objects(self):
        """Source node zero is palette slot one, and both descendants share skipped nonjoint ancestors."""
        original = copy.deepcopy(self.source)
        nodes, skins, scale = self.validate()
        self.assertIs(self.source["nodes"], nodes)
        self.assertIs(self.source["skins"], skins)
        self.assertEqual(.125, scale)
        self.assertEqual([1, None, 1], self.parents())
        self.assertEqual(original, self.source)

    def test_nearest_joint_wins_over_more_distant_palette_ancestors(self):
        """A later palette slot can be the nearest parent even when an earlier slot is another ancestor."""
        self.skin["joints"] = [3, 0, 2, 4]
        self.assertEqual([2, None, 1, 2], self.parents())

    def test_separate_roots_and_nonjoint_ancestors_have_no_invented_palette_parent(self):
        """Absent and explicit null parents, plus a shared unselected root, remain independent roots."""
        source = request((None, 0, 1, 1, None), (2, 3, 4))
        source["nodes"][4].pop("parent")
        source["nodes"][0].pop("name")
        source["nodes"][1]["name"] = None
        self.assertEqual([None, None, None], self.parents(source))

    def test_node_cycles_are_rejected_even_outside_every_joint_palette(self):
        """Self, multi-node and unused-subgraph cycles fail complete-forest admission before resolution."""
        for parents, joints in (((0,), (0,)), ((1, 0), (0,)),
                                ((None, 2, 1), (0,)), ((None, 2, 3, 1), (0,))):
            with self.subTest(parents=parents), self.assertRaisesRegex(self.error, "cycle"):
                self.validate(request(parents, joints))

    def test_joint_indices_are_unique_within_each_original_palette(self):
        """Duplicate names are harmless, but a repeated original node identity cannot occupy two slots."""
        self.skin["joints"] = [3, 0, 3]
        with self.assertRaisesRegex(self.error, "joints are repeated"):
            self.validate()

    def test_original_skin_order_and_indices_are_exact(self):
        """Separate skins may share source joints; duplicate or reordered skin identities remain invalid."""
        second = copy.deepcopy(self.skin)
        second["skinIndex"] = 1
        self.source["skins"].append(second)
        self.validate()
        for value in (0, 2, -1, True, False, 1.0, "1", None):
            second["skinIndex"] = value
            with self.subTest(index=value), self.assertRaisesRegex(self.error, "original order"):
                self.validate()
        second["skinIndex"] = 1
        self.source["skins"].reverse()
        with self.assertRaisesRegex(self.error, "original order"):
            self.validate()

    def test_parent_and_joint_indices_reject_booleans_coercions_and_out_of_domain_values(self):
        """Neither True nor 1.0 may silently become the valid original source identity one."""
        for field in ("parent", "joint"):
            for value in (True, False, 1.0, "1", -1, 6, [], {}):
                source = request()
                if field == "parent":
                    source["nodes"][3]["parent"] = value
                else:
                    source["skins"][0]["joints"][0] = value
                with self.subTest(field=field, value=value), self.assertRaisesRegex(self.error, "Invalid static preparation"):
                    self.validate(source)
        self.skin["joints"][0] = None
        with self.assertRaises(self.error):
            self.validate()

    def test_version_requires_a_supported_integer_and_a_request_object(self):
        """JSON numeric coercions and missing versions cannot select a different protocol implicitly."""
        for version in (None, True, False, 1.0, "1", 0, 4, [], {}):
            source = request()
            source["version"] = version
            with self.subTest(version=version), self.assertRaisesRegex(self.error, "Unknown armature preparation request version"):
                self.validate(source)
        source = request()
        source["version"] = 3
        with self.assertRaisesRegex(self.error, "original inverse-bind palette"):
            self.validate(source)
        source = request()
        source.pop("version")
        for value in (source, [], "request", 1, False):
            with self.subTest(request=value), self.assertRaises(self.error):
                self.module["_validate"](value)

    def test_scale_requires_a_finite_positive_number_without_boolean_coercion(self):
        """Positive integer and fractional units are accepted; absent, nonnumeric and nonfinite values fail."""
        for scale in (1, .125, 1e-20):
            self.source["rootScale"] = scale
            self.assertEqual(scale, self.validate()[2])
        for scale in (None, True, False, "1", [], {}, 0, -0.0, -1, math.nan, math.inf, -math.inf, 10 ** 1000):
            self.source["rootScale"] = scale
            with self.subTest(scale=scale), self.assertRaisesRegex(self.error, "root scale"):
                self.validate()
        self.source.pop("rootScale")
        with self.assertRaises(self.error):
            self.validate()

    def test_node_and_skin_records_require_objects_and_node_names_require_text(self):
        """Malformed records are rejected before their parent or palette fields are dereferenced."""
        for field in ("nodes", "skins"):
            for value in (None, True, 1, "same", []):
                source = request()
                source[field][0] = value
                with self.subTest(field=field, value=value), self.assertRaises(self.error):
                    self.validate(source)
        for value in (True, 1, [], {}):
            self.source["nodes"][0]["name"] = value
            with self.subTest(name=value), self.assertRaises(self.error):
                self.validate()

    def test_root_matrix_requires_exact_float32_affine_storage(self):
        """The production root request must not silently round, coerce or invent a matrix."""
        for value in (None, [], [0] * 15, [0] * 17, "matrix"):
            source = request()
            source["rootMatrix"] = value
            with self.subTest(value=value), self.assertRaises(self.error):
                self.validate(source)
        for lane, value in ((0, True), (0, math.inf), (0, 1 + 2 ** -30), (0, 1e39), (3, .25), (15, 0)):
            source = request()
            source["rootMatrix"][lane] = value
            with self.subTest(lane=lane, value=value), self.assertRaises(self.error):
                self.validate(source)
        source = request()
        source.pop("rootMatrix")
        with self.assertRaises(self.error):
            self.validate(source)
        self.source["rootMatrix"][1] = -0.0
        # Match NumberWriter's explicit -0.0 spelling, including the request reader's duplicate guard.
        encoded = json.dumps(self.source)
        self.assertIn("-0.0", encoded)
        decoded = json.loads(encoded, object_pairs_hook=self.module["_object"])
        self.validate(decoded)
        self.assertEqual(-1, math.copysign(1, decoded["rootMatrix"][1]))

    def test_preparation_measures_production_evaluated_root_and_always_retires_scene(self):
        """Use the real orchestration with native object boundaries stubbed, retaining evaluated rather than input lanes."""
        measured = np.eye(4, dtype="<f4")
        measured[0, 0] = np.nextafter(np.float32(1), np.float32(2))
        root = SimpleNamespace(evaluated_get=Mock(return_value=SimpleNamespace(matrix_world=measured)))
        clear, make, runtime, skins = Mock(), Mock(return_value=root), Mock(), Mock(return_value=["completed"])
        update = Mock()
        bpy = SimpleNamespace(app=SimpleNamespace(version=(5, 1, 1)), context=SimpleNamespace(
            view_layer=SimpleNamespace(update=update), evaluated_depsgraph_get=Mock(return_value="graph")))
        with patch.object(self.module["model"], "_clear_scene", clear, create=True), \
                patch.object(self.module["model"], "_make_root", make, create=True), \
                patch.object(self.module["model"], "_require_runtime_routes", runtime, create=True), \
                patch.dict(self.module, bpy=bpy, _prepare_skins=skins):
            self.assertEqual(["completed"], self.module["prepare"](self.source))
            make.assert_called_once_with({"root": {"matrix": self.source["rootMatrix"], "scale": .125}})
            runtime.assert_called_once_with(("ordinary", "armaturePreparation"))
            self.assertEqual(measured.T.ravel().tolist(), skins.call_args.args[3])
            self.assertEqual(2, clear.call_count)
            update.assert_called_once()
            clear.reset_mock()
            make.side_effect = self.error("root failed")
            with self.assertRaisesRegex(self.error, "root failed"):
                self.module["prepare"](self.source)
            self.assertEqual(2, clear.call_count)

    def test_skin_names_require_explicit_text(self):
        """Missing or nontext names fail before native construction can interpret them as display labels."""
        for value in (None, True, 1, 1.0, [], {}):
            self.skin["name"] = value
            with self.subTest(name=value), self.assertRaisesRegex(self.error, "skin name"):
                self.validate()
        self.skin.pop("name")
        with self.assertRaisesRegex(self.error, "skin name"):
            self.validate()

    def test_complete_lists_are_required_for_nodes_skins_and_joint_palettes(self):
        """Empty, absent and non-list collections fail independently for each bounded domain."""
        for field in ("nodes", "skins", "joints"):
            for value in (None, [], {}, (), "items", True):
                source = request()
                owner = source["skins"][0] if field == "joints" else source
                owner[field] = value
                with self.subTest(field=field, value=value), self.assertRaises(self.error):
                    self.validate(source)
            source = request()
            owner = source["skins"][0] if field == "joints" else source
            owner.pop(field)
            with self.subTest(missing=field), self.assertRaises(self.error):
                self.validate(source)

    def test_individual_count_limits_accept_the_boundary_and_reject_the_next_item(self):
        """Reduce only the production allowance so exact boundary checks use three-item fixtures."""
        with patch.dict(self.module, MAXIMUM_ITEMS=3):
            self.validate(request((None, 0, 1), (2, 0, 1)))
            sources = [("node count", request((None, 0, 1, 2), (0,))),
                       ("joint palette", request((None, 0, 1), (0, 1, 2, 0)))]
            source = request((None,), (0,))
            source["skins"] = [dict(copy.deepcopy(source["skins"][0]), skinIndex=index) for index in range(3)]
            self.validate(source)
            source["skins"].append(dict(copy.deepcopy(source["skins"][0]), skinIndex=3))
            sources.append(("skin count", source))
            for reason, source in sources:
                with self.subTest(reason=reason), self.assertRaisesRegex(self.error, reason):
                    self.validate(source)

    def test_joint_allowance_is_aggregate_across_distinct_original_skins(self):
        """Every per-skin list can fit while the combined request still exceeds its retained-joint budget."""
        source = request((None, 0, 1), (2, 0))
        source["skins"].append({"skinIndex": 1, "name": "same", "joints": [1],
                                "bindMode": "JointLocalIdentity", "inverseBinds": []})
        with patch.dict(self.module, MAXIMUM_ITEMS=3):
            self.validate(source)
            source["skins"][1]["joints"].append(0)
            with self.assertRaisesRegex(self.error, "aggregate joint allowance"):
                self.validate(source)

    def test_bind_modes_are_explicit_and_inverse_bind_storage_is_a_list(self):
        """Unknown modes and missing storage cannot implicitly select joint-local identity construction."""
        for mode in (None, True, 0, "", "inversebind", "Identity", [], {}):
            self.skin["bindMode"] = mode
            with self.subTest(mode=mode), self.assertRaisesRegex(self.error, "bind mode"):
                self.validate()
        self.skin["bindMode"] = "JointLocalIdentity"
        for binds in (None, (), {}, "binds", True):
            self.skin["inverseBinds"] = binds
            with self.subTest(binds=binds), self.assertRaisesRegex(self.error, "bind mode"):
                self.validate()
        self.skin.pop("inverseBinds")
        with self.assertRaises(self.error):
            self.validate()

    def test_channel_request_requires_exact_local_storage_and_complete_execution_layout(self):
        """Version two keeps mixed direct/component ownership and rejects unqualified decomposition fallbacks."""
        self.source["version"] = 2
        for node in self.source["nodes"]:
            node.update(localMatrix=np.eye(4).ravel().tolist(), directMatrix=True, trs=None)
        self.source["nodes"][1].update(directMatrix=False, trs={
            "translation": [3, 4, -0.0], "rotation": [0, 0, 0, 1], "scale": [1, 2, 3]})
        self.validate()
        mutations = [lambda n: n.pop("localMatrix"), lambda n: n["localMatrix"].__setitem__(0, 1 + 2 ** -30),
                     lambda n: n.pop("directMatrix"), lambda n: n.update(directMatrix=1),
                     lambda n: n.pop("trs"), lambda n: n.update(trs=None),
                     lambda n: n["trs"].update(rotation=[0, 0, 1]),
                     lambda n: n["trs"]["translation"].__setitem__(0, True),
                     lambda n: n["trs"]["scale"].__setitem__(0, math.inf)]
        for index, mutate in enumerate(mutations):
            candidate = copy.deepcopy(self.source)
            mutate(candidate["nodes"][1])
            with self.subTest(case=index), self.assertRaises(self.error):
                self.validate(candidate)

    def test_channel_preparation_uses_production_graph_and_evaluated_joint_order(self):
        """Capture evaluated channels after both production builders, retaining nonaffine lanes and zero signs."""
        source = request((None, 0), (1, 0))
        source["version"] = 2
        for node in source["nodes"]:
            node.update(localMatrix=np.eye(4).ravel().tolist(), directMatrix=True, trs=None)
        channels = [np.eye(4, dtype="<f4"), np.eye(4, dtype="<f4")]
        channels[0][0, 3], channels[1][3, 1], channels[1][1, 0] = 9, .125, -0.0
        names = ["second", "first"]
        evaluated = SimpleNamespace(pose=SimpleNamespace(bones={name: SimpleNamespace(matrix_channel=channel)
                                                               for name, channel in zip(names, channels)}))
        target = SimpleNamespace(matrix_parent_inverse=np.eye(4))
        obj = SimpleNamespace(data=SimpleNamespace(bones={name: SimpleNamespace(matrix_local=np.eye(4)) for name in names}),
                              pose=SimpleNamespace(bones={name: SimpleNamespace(constraints={"mt_joint": SimpleNamespace(target=target)})
                                                          for name in names}), evaluated_get=Mock(return_value=evaluated))
        events = []
        context = SimpleNamespace(armatures={})
        def create_context(manifest, package, directory):
            self.assertIsNone(package)
            self.assertIsNone(directory)
            context.manifest = manifest
            return context
        def armatures(ctx):
            events.append("armatures")
            ctx.armatures[0] = (obj, names)
        bpy = SimpleNamespace(context=SimpleNamespace(view_layer=SimpleNamespace(update=lambda: events.append("update")),
                                                     evaluated_depsgraph_get=lambda: "graph"))
        with patch.object(self.module["model"], "_BuildContext", create_context, create=True), \
                patch.object(self.module["model"], "_make_objects", lambda ctx: events.append("objects"), create=True), \
                patch.object(self.module["model"], "_make_armatures", armatures, create=True), \
                patch.dict(self.module, bpy=bpy):
            rows = self.module["_prepare_channels"](source["nodes"], source["skins"], .125, source["rootMatrix"], "root")
        self.assertEqual(["objects", "armatures", "update"], events)
        self.assertEqual("root", context.root)
        self.assertEqual(frozenset((0, 1)), context.direct_matrix_nodes)
        self.assertNotIn("animations", context.manifest)
        self.assertEqual([1, 0], rows[0]["joints"])
        self.assertEqual([matrix.T.ravel().tolist() for matrix in channels], rows[0]["restChannels"])
        self.assertEqual(-1, math.copysign(1, rows[0]["restChannels"][1][1]))
        obj.evaluated_get.assert_called_once_with("graph")

    def test_inverse_bind_counts_are_complete_for_the_selected_mode(self):
        """Only joint-local identity permits omitted binds; either mode accepts exactly one per joint."""
        for mode in ("InverseBind", "JointLocalIdentity"):
            for count in range(5):
                self.skin.update(bindMode=mode, inverseBinds=[np.eye(4).ravel().tolist() for _ in range(count)])
                with self.subTest(mode=mode, count=count):
                    if count == 3 or (mode == "JointLocalIdentity" and count == 0):
                        self.validate()
                    else:
                        with self.assertRaisesRegex(self.error, "inverse binds are incomplete"):
                            self.validate()

    def test_joint_local_binds_require_exact_identity_in_every_affine_lane(self):
        """Representable one-ULP deviations in diagonals, shear or translation cannot use identity mode."""
        self.skin["inverseBinds"] = [np.eye(4).ravel().tolist() for _ in self.skin["joints"]]
        self.skin["inverseBinds"][0][1] = -0.0
        self.validate()
        for lane in (0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14):
            source = copy.deepcopy(self.source)
            matrix = source["skins"][0]["inverseBinds"][-1]
            matrix[lane] = float(np.nextafter(np.float32(matrix[lane]), np.float32(math.inf)))
            with self.subTest(lane=lane), self.assertRaisesRegex(self.error, "exact identity"):
                self.validate(source)

    def test_inverse_bind_mode_retains_finite_nonidentity_and_singular_affine_matrices(self):
        """Matrix admission does not replace native rest construction or reject supported singular binds."""
        binds = [np.eye(4).ravel().tolist() for _ in self.skin["joints"]]
        binds[0][0], binds[0][1], binds[0][12] = -2, .25, 7
        binds[1][5] = 0
        self.skin.update(bindMode="InverseBind", inverseBinds=binds)
        original = copy.deepcopy(self.source)
        self.validate()
        self.assertEqual(original, self.source)

    def test_inverse_bind_matrix_shape_scalar_and_representation_guards_are_production_code(self):
        """The real shared matrix parser rejects malformed shapes, booleans, nonfinite and overflow lanes."""
        identity = np.eye(4).ravel().tolist()
        matrices = [None, (), {}, "matrix", identity[:15], identity + [0], [identity] * 4]
        for value in (None, True, "1", [], {}, math.nan, math.inf, -math.inf, 1e39, -1e39, 10 ** 1000):
            matrix = identity.copy()
            matrix[0] = value
            matrices.append(matrix)
        for index, matrix in enumerate(matrices):
            source = request((None,), (0,))
            source["skins"][0].update(bindMode="InverseBind", inverseBinds=[matrix])
            with self.subTest(case=index), self.assertRaises(self.error):
                self.validate(source)

    def test_inverse_bind_affine_border_is_checked_in_source_row_vector_order(self):
        """Each perspective lane and the homogeneous scale must match the exact affine border."""
        for lane in (3, 7, 11, 15):
            source = request((None,), (0,))
            matrix = np.eye(4).ravel().tolist()
            matrix[lane] = .5
            source["skins"][0].update(bindMode="InverseBind", inverseBinds=[matrix])
            with self.subTest(lane=lane), self.assertRaisesRegex(self.error, "must be affine"):
                self.validate(source)

    def test_duplicate_json_properties_are_rejected_at_every_nesting_level(self):
        """Repeated source identities cannot disappear through the JSON decoder's usual last-value rule."""
        hook = self.module["_object"]
        self.assertEqual(self.source, json.loads(json.dumps(self.source), object_pairs_hook=hook))
        for text in ('{"version":1,"version":1}', '{"nodes":[{"parent":0,"parent":null}]}',
                     '{"skins":[{"skinIndex":0,"skinIndex":0}]}'):
            with self.subTest(text=text), self.assertRaisesRegex(self.error, "property is repeated"):
                json.loads(text, object_pairs_hook=hook)

    def test_request_byte_limit_fails_before_decoding_or_native_preparation(self):
        """Use a tiny stream to verify bounded reading, with native preparation represented only by a sentinel."""
        stream = io.BytesIO(b"0123456789")
        opened = Mock(return_value=stream)
        read = Mock(wraps=stream.read)
        stream.read = read
        prepare = Mock(side_effect=AssertionError("Native preparation must not execute."))
        with patch.dict(self.module, MAXIMUM_BYTES=8, open=opened, prepare=prepare,
                        sys=SimpleNamespace(argv=["prepare_armatures.py", "--", "request.json", "receipt.json"])):
            with self.assertRaisesRegex(self.error, "request exceeds its byte allowance"):
                self.module["main"]()
        opened.assert_called_once_with("request.json", "rb")
        read.assert_called_once_with(9)
        prepare.assert_not_called()


if __name__ == "__main__":
    unittest.main()
