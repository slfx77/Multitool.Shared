"""Exercise the importer's actual transmission functions without importing Blender or running a viewport."""

import ast
import math
from pathlib import Path
import types
import unittest


def _load_functions():
    """Load only the named pure/graph-construction definitions; Blender-dependent module initialization stays outside this test."""
    path = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
    parsed = ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
    wanted = {"_Surface", "_portable_surface", "_principled_closure", "_ordinary_transmission_limitation"}
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in wanted]
    if {node.name for node in selected} != wanted:
        raise AssertionError("The importer no longer exposes the expected transmission construction functions.")
    namespace = {
        "math": math,
        "_optional_float": lambda value, default: default if value is None else float(value),
        "_rgba": lambda value, default: ((value or default)[:3], (value or default)[3]),
        "_vec": lambda value, count, default: tuple(default if value is None else value),
        "_mul_rgb": lambda graph, left, right: tuple(a * b for a, b in zip(left, right)),
        "_broadcast": lambda graph, scalar: (scalar, scalar, scalar),
        "_mul_f": lambda graph, left, right: left * right,
        "_component": lambda graph, value, index: value[index],
        "_enum": lambda value, choices, default=None, what=None: default if value is None else value,
        # With no animated source property the importer's binding returns the authored value unchanged.
        "_material_property": lambda graph, kind, original: original,
        "LIGHTING_MODELS": (),
        "ALPHA_MODES": (),
    }
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(path), "exec"), namespace)
    return namespace


class _Graph:
    """Record actual Principled socket writes through the importer's existing graph interface."""

    def __init__(self):
        """Create an empty node capture without Blender data."""
        self.created = None

    def node(self, kind, name):
        """Supply the named Principled sockets accessed by the actual closure function."""
        if kind != "ShaderNodeBsdfPrincipled":
            raise AssertionError("Unexpected shader type: " + kind)
        names = ("Base Color", "Metallic", "Roughness", "Transmission Weight", "IOR", "Specular IOR Level",
                 "Specular Tint", "Alpha", "Emission Color", "Emission Strength", "Normal")
        self.created = types.SimpleNamespace(inputs={name: types.SimpleNamespace(default_value=None) for name in names},
                                             outputs={"BSDF": object()})
        return self.created

    def plug(self, value, destination):
        """Record an actual scalar or color value at its requested socket."""
        destination.default_value = value


class TransmissionTests(unittest.TestCase):
    """Check source-independent weight transport and explicit rejection of unsupported combined closures."""

    def setUp(self):
        """Give every case independent function globals and sample captures."""
        self.module = _load_functions()

    def test_scalar_and_absent_field_defaults(self):
        """Legacy packages remain nontransmitting; a scalar weight reaches the surface unchanged."""
        for entry, expected in (({}, 0.0), ({"transmissionFactor": 0.625}, 0.625)):
            with self.subTest(entry=entry):
                surface = self.module["_Surface"]()
                self.module["_portable_surface"](None, None, entry, surface)
                self.assertEqual(expected, surface.transmission_weight)

    def test_texture_uses_linear_red_and_retains_its_binding(self):
        """The result uses red times factor, independently of green, blue, alpha or the base-color binding."""
        binding = {"image": 7, "sampler": 2, "textureCoordinateSet": 3, "transform": {"rotation": 0.125}}
        observed = []

        def sample(graph, context, requested, want_color):
            """Supply discriminating sampled components and retain the requested role/domain."""
            observed.append((requested, want_color))
            return (0.25, 0.75, 0.875), 0.9375

        self.module["_sample"] = sample
        surface = self.module["_Surface"]()
        self.module["_portable_surface"](None, None, {"transmissionFactor": 0.5, "transmissionTexture": binding}, surface)
        self.assertEqual(0.125, surface.transmission_weight)
        self.assertEqual([(binding, False)], observed)

    def test_principled_socket_receives_transmission_weight(self):
        """The actual closure builder feeds Transmission Weight and preserves separately declared IOR and roughness."""
        surface = self.module["_Surface"]()
        surface.transmission_weight = 0.375
        surface.ior = 1.0
        surface.roughness = 0.25
        graph = _Graph()
        self.module["_principled_closure"](graph, surface)
        self.assertEqual(0.375, graph.created.inputs["Transmission Weight"].default_value)
        self.assertEqual(1.0, graph.created.inputs["IOR"].default_value)
        self.assertEqual(0.25, graph.created.inputs["Roughness"].default_value)

    def test_unsupported_closures_do_not_silently_apply_both_paths(self):
        """Unsupported combinations are detected, while disabled source blending and absent ordinary transmission remain controls."""
        ordinary = {"transmissionFactor": 0.5, "lightingModel": "MetallicRoughness", "unlit": False, "alphaMode": "Opaque"}
        for change in ({"source": {}}, {"unlit": True}, {"lightingModel": "Lambert"}, {"alphaMode": "Blend"},
                       {"alphaMode": "Additive"}, {"renderState": {"blend": {"enabled": True}}},
                       {"transmissionFactor": float("nan")}, {"transmissionFactor": 1.5}):
            with self.subTest(change=change):
                self.assertIsNotNone(self.module["_ordinary_transmission_limitation"]({**ordinary, **change}))
        self.assertIsNone(self.module["_ordinary_transmission_limitation"](ordinary))
        self.assertIsNone(self.module["_ordinary_transmission_limitation"]({**ordinary, "renderState": {"blend": {"enabled": False}}}))
        self.assertIsNone(self.module["_ordinary_transmission_limitation"]({"renderState": {"blend": {"enabled": True}}, "unlit": True}))


if __name__ == "__main__":
    unittest.main()
