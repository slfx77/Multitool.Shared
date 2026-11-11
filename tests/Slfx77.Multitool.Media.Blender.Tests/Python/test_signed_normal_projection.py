# SPDX-License-Identifier: 0BSD
"""Check signed image sampling and reconstruction order through the actual importer material functions."""

import math
import types
import unittest

from test_clearcoat import coat_functions
from test_image_alpha_mode import _load_functions as image_functions


class NumericGraph:
    """Evaluate the selected scalar node operations independently of Blender."""

    def separate(self, value):
        return tuple(value)

    def combine(self, x, y, z):
        return x, y, z

    def math(self, operation, first, second=None):
        if operation == "MAXIMUM":
            return max(first, second)
        if operation == "SQRT":
            return math.sqrt(first)
        raise AssertionError(operation)


def context(positive=True, signed=True):
    """Only the numeric payload's actual typed source and declared normal transform select reconstruction."""
    image = {"packing": "Derivation", "descriptor": {"pixelFormatNamespace": "DXGI", "pixelFormatCode": "84"},
             "payloadDescriptor": {"pixelFormatNamespace": "OpenEXR", "pixelFormatCode": "FLOAT"},
             "displayTransforms": [{"type": "SceneNormalZReconstruction", "inputSigned": signed,
                                    "positiveZ": positive}]}
    return types.SimpleNamespace(manifest={"images": [image]})


class SignedNormalProjectionTests(unittest.TestCase):
    def setUp(self):
        self.module = coat_functions()
        self.module.update(_add_f=lambda g, a, b: a + b, _sub_f=lambda g, a, b: a - b,
                           PackageError=ValueError)
        self.graph = NumericGraph()

    def test_reconstruction_occurs_after_filtering_not_in_each_texel(self):
        # Two texels (-.8,0) and (+.8,0) filter to (0,0). Reconstructing each first would leave Z=.6.
        actual = self.module["_signed_normal_color"](self.graph, context(), {"image": 0}, (0, 0, 0))
        self.assertEqual((.5, .5, 1), actual)
        self.assertNotEqual((.5, .5, .8), actual)

    def test_signed_components_and_negative_hemisphere_are_retained(self):
        actual = self.module["_signed_normal_color"](self.graph, context(False), {"image": 0}, (-.6, 0, 0))
        self.assertAlmostEqual(.2, actual[0])
        self.assertEqual(.5, actual[1])
        self.assertAlmostEqual(.1, actual[2])

    def test_xy_outside_unit_disc_clamps_only_reconstructed_radicand(self):
        actual = self.module["_signed_normal_color"](self.graph, context(), {"image": 0}, (1, -1, 0))
        self.assertEqual((1, 0, .5), actual)

    def test_portable_normal_reconstructs_before_existing_material_scale(self):
        self.module["_sample"] = lambda *args, **kwargs: ((-.6, 0, 0), 1)
        self.module["_normal_map"] = lambda g, color, uv, green, scale: (color, uv, green, scale)
        surface = self.module["_Surface"]()
        entry = {"normalTexture": {"image": 0}, "normalScale": .25, "texture": {"image": 0}}
        self.module["_portable_surface"](self.graph, context(), entry, surface)
        self.assertEqual((-.6, 0, 0), surface.base_rgb)  # Same image used as data/color is not globally remapped.
        self.assertAlmostEqual(.9, surface.normal[0][2])  # Unscaled XY reconstruction: .8 maps to .9.
        self.assertEqual(.25, surface.normal[3])

    def test_clearcoat_uses_its_own_signed_binding(self):
        self.module["_sample"] = lambda *args, **kwargs: ((0, -.6, 0), 1)
        self.module["_normal_map"] = lambda g, color, uv, green, scale: (color, uv, green, scale)
        surface = self.module["_Surface"]()
        surface.normal = "separate base normal"
        self.module["_clearcoat_surface"](self.graph, context(),
            {"clearcoatNormalTexture": {"image": 0}, "clearcoatNormalScale": 2}, surface)
        self.assertEqual("separate base normal", surface.normal)
        self.assertAlmostEqual(.2, surface.coat_normal[0][1])
        self.assertEqual(2, surface.coat_normal[3])

    def test_ordinary_image_keeps_its_original_unsigned_normal_samples(self):
        ctx = context()
        ctx.manifest["images"][0]["packing"] = "Original"
        value = (.25, .75, .5)
        self.assertIs(value, self.module["_signed_normal_color"](self.graph, ctx, {"image": 0}, value))

    def test_mixed_roles_do_not_color_transform_signed_storage(self):
        image = context().manifest["images"][0]
        image["colorSpace"] = "Mixed"
        self.assertEqual("Non-Color", image_functions(None)["_image_color_space"](image, 0))

    def test_unsigned_or_missing_source_rule_is_not_invented(self):
        for ctx in (context(signed=False), context()):
            if ctx.manifest["images"][0]["displayTransforms"][0]["inputSigned"]:
                ctx.manifest["images"][0]["displayTransforms"] = []
            with self.assertRaises(ValueError):
                self.module["_signed_normal_color"](self.graph, ctx, {"image": 0}, (.5, .5, 0))

    def test_multiple_normal_layers_are_rejected_before_unsigned_composition(self):
        self.module["ROLE_CHAIN"]["Normal"] = "normal"
        layer = {"role": "Normal", "binding": {"image": 0}}
        with self.assertRaises(ValueError):
            self.module["_signed_normal_chain_color"](self.graph, context(), [layer, layer], "normal", (0, 0, 0))


if __name__ == "__main__":
    unittest.main()
