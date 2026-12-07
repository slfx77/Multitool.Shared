"""Check the real coat graph and version envelope without running Blender or claiming rendered equivalence."""

import ast
from importer_sources import parse_source
import copy
from pathlib import Path
import types
import unittest

from test_transmission import _load_functions, _Graph
from test_numeric_animation import load_module, manifest, clip, channel, Package
from test_armature_static_bounds import load_functions, manifest as armature_manifest


def coat_functions():
    """Extend the maintained material boundary with the actual independent coat implementation."""
    module = _load_functions()
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = parse_source(path)
    names = {"_clearcoat_surface", "_clearcoat_declared", "_clearcoat_limitation", "_clearcoat_layer_projection",
             "_first_chain_uv_set", "_binding_uv_set", "_optional_int"}
    nodes = [n for n in parsed.body if isinstance(n, ast.FunctionDef) and n.name in names]
    if {n.name for n in nodes} != names:
        raise AssertionError("Missing production clearcoat helper.")
    exec(compile(ast.Module(body=nodes, type_ignores=[]), str(path), "exec"), module)
    module["ROLE_CHAIN"].update(Clearcoat="clearcoat", ClearcoatRoughness="clearcoatRoughness",
                                 ClearcoatNormal="clearcoatNormal")
    return module


class CoatGraph(_Graph):
    """Capture the actual Principled sockets, keeping normal links separate from scalar writes."""

    def node(self, kind, name):
        result = super().node(kind, name)
        result.inputs.update({key: types.SimpleNamespace(default_value=None) for key in
                              ("Coat Weight", "Coat Roughness", "Coat IOR", "Coat Tint", "Coat Normal")})
        return result

    def link(self, source, destination):
        destination.default_value = source


class ClearcoatTests(unittest.TestCase):
    """Independent R/G/normal domains and original hierarchy rules remain observable."""

    def test_saved_carrier_binding_inventory_includes_independent_coat_slots(self):
        path = Path(__file__).resolve().parents[3] / "tools/blender/readback.py"
        parsed = parse_source(path)
        names = {"_source_material_bindings", "_source_required_bindings"}
        nodes = [n for n in parsed.body if isinstance(n, ast.FunctionDef) and n.name in names]
        self.assertEqual(names, {n.name for n in nodes})
        module = {}
        exec(compile(ast.Module(body=nodes, type_ignores=[]), str(path), "exec"), module)
        maps = [{"image": index, "sampler": index} for index in range(4)]
        material = dict(zip(("normalTexture", "clearcoatTexture", "clearcoatRoughnessTexture", "clearcoatNormalTexture"), maps))
        self.assertEqual(maps, list(module["_source_required_bindings"](material, [{}]*4)))
        material["source"] = {"layers": [{"binding": maps[2]}]}
        self.assertEqual([maps[2]], list(module["_source_required_bindings"](material, [{}]*4)))

    def test_portable_channels_normals_and_principled_sockets(self):
        module = coat_functions()
        observed = []
        bindings = [{"image": i, "sampler": i, "textureCoordinateSet": i} for i in range(3)]
        def sample(graph, context, binding, color):
            observed.append((binding, color))
            return (0.25, 0.75, 0.5), 0.9375
        module["_sample"] = sample
        module["_normal_map"] = lambda graph, color, uv, green, scale: (color, uv, green, scale)
        surface = module["_Surface"]()
        base_normal = object()
        surface.normal = base_normal
        module["_clearcoat_surface"](None, None, {"clearcoatFactor": .5, "clearcoatRoughnessFactor": .25,
            "clearcoatTexture": bindings[0], "clearcoatRoughnessTexture": bindings[1],
            "clearcoatNormalTexture": bindings[2], "clearcoatNormalScale": -.5}, surface)
        self.assertEqual(.125, surface.coat_weight)
        self.assertEqual(.1875, surface.coat_roughness)
        self.assertEqual(((.25, .75, .5), 2, False, -.5), surface.coat_normal)
        self.assertEqual([(binding, False) for binding in bindings], observed)
        graph = CoatGraph()
        module["_principled_closure"](graph, surface)
        values = graph.created.inputs
        self.assertEqual(.125, values["Coat Weight"].default_value)
        self.assertEqual(.1875, values["Coat Roughness"].default_value)
        self.assertEqual(1.5, values["Coat IOR"].default_value)
        self.assertEqual((1, 1, 1, 1), values["Coat Tint"].default_value)
        self.assertIs(base_normal, values["Normal"].default_value)
        self.assertEqual(surface.coat_normal, values["Coat Normal"].default_value)
        surface = module["_Surface"]()
        surface.normal = base_normal
        module["_clearcoat_surface"](None, None, {"clearcoatFactor": .5}, surface)
        graph = CoatGraph()
        module["_principled_closure"](graph, surface)
        self.assertIsNone(graph.created.inputs["Coat Normal"].default_value)
        self.assertEqual(0, graph.created.inputs["Coat Roughness"].default_value)

    def test_source_occurrence_uses_green_and_rejects_arbitrary_layer_programs(self):
        module = coat_functions()
        one = {"constant": [1]*4, "scale": [0]*4, "input": "Zero"}
        zero = {"constant": [0]*4, "scale": [0]*4, "input": "Zero"}
        layer = {"role": "ClearcoatRoughness", "binding": {"image": 9},
                 "colorOp": {"sourceFactor": one, "destinationFactor": zero, "clamp": False}}
        source = {"lightingModel": "MetallicRoughness", "clearcoatFactor": .5,
                  "clearcoatRoughnessFactor": .25, "layers": [{"role": "BaseColor"}, layer]}
        entry = {"source": source}
        self.assertIsNone(module["_clearcoat_limitation"](entry))
        seen = []
        module["_sample"] = lambda g, c, binding, color, index: (seen.append((binding, color, index)) or ((.25, .75, .5), 1))
        module["_apply_layer"] = lambda g, layer, rgb, alpha, prior, prior_alpha: (rgb, alpha)
        surface = module["_Surface"]()
        module["_clearcoat_surface"](None, None, entry, surface)
        self.assertEqual(.5, surface.coat_weight)
        self.assertEqual(.75, surface.coat_roughness)
        self.assertEqual([({"image": 9}, False, 1)], seen)
        for layers in ([layer, layer], [{**layer, "swizzle": ["Red", "Blue", "Blue", "Alpha"]}],
                       [{**layer, "clampResult": True}]):
            self.assertIsNotNone(module["_clearcoat_limitation"]({"source": {**source, "layers": layers}}))

    def test_version_envelope_retains_static_numeric_and_measured_rest_gates(self):
        module, _ = load_module()
        coat = {"clearcoatFactor": .5, "lightingModel": "MetallicRoughness"}
        for base in ({"packageVersion": 2}, manifest([clip(0, [channel(Package())])])):
            original_version = base["packageVersion"]
            wrapped = {**base, "packageVersion": 18, "constructionVersion": original_version, "materials": [coat]}
            module["_check_manifest"](wrapped)
            self.assertEqual(original_version, module["_evaluation_version"](wrapped))
            self.assertEqual(18, wrapped["packageVersion"])
        measured = armature_manifest()
        measured["packageVersion"] = 17
        bounds = measured["skins"][0]["staticBounds"]
        identity = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]
        bounds["evaluatedRoot"] = identity
        bounds["restChannels"] = [identity, identity]
        measured.update(packageVersion=18, constructionVersion=17, materials=[coat])
        native = load_functions()
        native["_check_manifest"](measured)
        altered = copy.deepcopy(measured)
        altered["skins"][0]["staticBounds"].pop("restChannels")
        with self.assertRaises(native["PackageError"]):
            native["_check_manifest"](altered)

    def test_malformed_envelopes_and_unsupported_closures_fail(self):
        module, _ = load_module()
        coat = {"clearcoatFactor": .5, "lightingModel": "MetallicRoughness"}
        for version in (None, 1, 18, 19, True, 2.0, "2"):
            with self.subTest(construction=version), self.assertRaises(module["PackageError"]):
                module["_check_manifest"]({"packageVersion": 18, "constructionVersion": version, "materials": [coat]})
        for declaration in ({"packageVersion": 18, "constructionVersion": 2},
                            {"packageVersion": 2, "materials": [coat]},
                            {"packageVersion": 2, "constructionVersion": 2}):
            with self.assertRaises(module["PackageError"]):
                module["_check_manifest"](declaration)
        for alteration in ({"unlit": True}, {"alphaMode": "Blend"}, {"clearcoatFactor": float("nan")},
                           {"source": {}}, {"lightingModel": "Phong"}):
            with self.assertRaises(module["PackageError"]):
                module["_check_manifest"]({"packageVersion": 18, "constructionVersion": 2,
                                           "materials": [{**coat, **alteration}]})
        self.assertIsNone(module["_clearcoat_limitation"](coat))
        for mode in ("Blend", "Additive", "Subtractive"):
            with self.subTest(alpha_mode=mode):
                self.assertIsNotNone(module["_clearcoat_limitation"]({**coat, "alphaMode": mode}))


if __name__ == "__main__":
    unittest.main()
