# SPDX-License-Identifier: 0BSD
"""Exercise the importer's Subtractive alpha handling in _material_blend and _subtractive_limitation without Blender.

A Subtractive material that falls back to the portable blend graph is refused with the text C# BlendSubtractive.Message
uses: the graph E + T * Cd would need the negative emission E = -Sa * S. A disabled render-state blend draws opaque, and
an affine render-state blend (SRC_ALPHA/ONE reverse subtraction with ZERO/ONE alpha) draws through its own display
graph, so neither is refused. _subtractive_limitation, which _build_material checks with the material index, refuses
exactly the same set. Controls: a portable Additive material still returns its terms, so the refusal is specific to
Subtractive.
"""

import ast
from importer_sources import parse_source
from pathlib import Path
import unittest

IMPORTER = Path(__file__).resolve().parents[3] / "src/Slfx77.Multitool.Media.Blender/Python/import_model.py"
FUNCTIONS = frozenset({"PackageError", "_enum", "_vec", "_blend_term", "_blend_component", "_compile_blend_state",
                       "_portable_blend_terms", "_material_blend", "_subtractive_limitation"})
CONSTANTS = frozenset({"ALPHA_MODES", "BLEND_INPUTS", "BLEND_OPERATIONS", "_BLEND_SIGNS", "SUBTRACTIVE_REFUSAL"})
MESSAGE = "Portable Subtractive alpha needs a negative emission term, which the portable blend graph cannot draw."
SOURCE_ALPHA = {"constant": [0, 0, 0, 0], "scale": [1, 1, 1, 1], "input": "SourceAlpha"}
ONE = {"constant": [1, 1, 1, 1], "scale": [0, 0, 0, 0], "input": "Zero"}
ZERO = {"constant": [0, 0, 0, 0], "scale": [0, 0, 0, 0], "input": "Zero"}
DISPLAY = {"family": "additive", "fit": {"kind": "exact"}, "bound": 0.0}


def load_importer():
    """The importer's named definitions and constants; _display_record is a stub that returns its record."""
    parsed = parse_source(IMPORTER)
    selected = [node for node in parsed.body if isinstance(node, (ast.FunctionDef, ast.ClassDef)) and node.name in FUNCTIONS]
    missing = FUNCTIONS - {node.name for node in selected}
    if missing:
        raise AssertionError("The importer no longer exposes: %s." % sorted(missing))
    constants = [node for node in parsed.body if isinstance(node, ast.Assign)
                 and all(isinstance(target, ast.Name) and target.id in CONSTANTS for target in node.targets)]
    namespace = {"_display_record": lambda display, name: display}
    exec(compile(ast.Module(body=constants + selected, type_ignores=[]), str(IMPORTER), "exec"), namespace)
    return namespace


def material(alpha_mode, blend=None):
    """A manifest material entry with an optional render-state blend."""
    entry = {"name": "effect", "alphaMode": alpha_mode, "unlit": True}
    if blend is not None:
        entry["renderState"] = {"blend": blend}
    return entry


def subtract(operation="ReverseSubtract", enabled=True):
    """SRC_ALPHA/ONE under the given operation for RGB, ZERO/ONE addition for alpha, with a display record."""
    return {"colorEquation": {"sourceFactor": SOURCE_ALPHA, "destinationFactor": ONE, "operation": operation,
                              "clamp": True},
            "alphaEquation": {"sourceFactor": ZERO, "destinationFactor": ONE, "operation": "Add", "clamp": True},
            "enabled": enabled, "display": DISPLAY}


class SubtractiveBlendTests(unittest.TestCase):
    """The importer's alpha-mode list and its Subtractive refusal, admission and controls."""

    @classmethod
    def setUpClass(cls):
        cls.module = load_importer()

    def test_alpha_modes_end_with_subtractive(self):
        """The importer lists the five portable modes in enum order."""
        self.assertEqual(("Opaque", "Mask", "Blend", "Additive", "Subtractive"), self.module["ALPHA_MODES"])

    def test_portable_subtractive_is_refused(self):
        """Without a render-state blend, Subtractive is refused with the C# writer's text."""
        with self.assertRaises(self.module["PackageError"]) as refusal:
            self.module["_material_blend"](material("Subtractive"))
        self.assertEqual(MESSAGE, str(refusal.exception))

    def test_nonaffine_blend_falls_back_and_is_refused(self):
        """A Max blend is not affine, so it falls back to the portable mode and Subtractive is refused."""
        with self.assertRaises(self.module["PackageError"]) as refusal:
            self.module["_material_blend"](material("Subtractive", subtract("Max")))
        self.assertEqual(MESSAGE, str(refusal.exception))

    def test_disabled_blend_draws_opaque(self):
        """A disabled render-state blend takes precedence over the Subtractive mode."""
        emission, transmission, record = self.module["_material_blend"](material("Subtractive", subtract(enabled=False)))
        self.assertIsNone(emission)
        self.assertIsNone(transmission)
        self.assertEqual("Disabled", record["class"])
        self.assertEqual("renderState", record["source"])

    def test_affine_reverse_subtraction_draws_its_terms(self):
        """SRC_ALPHA/ONE reverse subtraction gives E = -Sa * S and T = 1 per RGB component, and ZERO/ONE alpha keeps the
        destination: E = 0 and T = 1."""
        emission, transmission, record = self.module["_material_blend"](material("Subtractive", subtract()))
        rgb_emission = [0.0, 0.0, 0.0, 0.0, -1.0]
        kept = [1.0, 0.0, 0.0, 0.0, 0.0]
        self.assertEqual([rgb_emission] * 3 + [[0.0, 0.0, 0.0, 0.0, 0.0]], emission)
        self.assertEqual([kept] * 4, transmission)
        self.assertEqual("Affine", record["class"])
        self.assertEqual("renderState", record["source"])
        self.assertEqual("Subtractive", record["alphaMode"])
        self.assertEqual(DISPLAY, record["display"])

    def test_limitation_refuses_exactly_the_blend_refusals(self):
        """_subtractive_limitation gives the refusal text exactly where _material_blend raises it."""
        self.assertEqual(MESSAGE, self.module["SUBTRACTIVE_REFUSAL"])
        cases = ((material("Subtractive"), MESSAGE),
                 (material("Subtractive", subtract("Max")), MESSAGE),
                 (material("Subtractive", subtract(enabled=False)), None),
                 (material("Subtractive", subtract()), None),
                 (material("Additive"), None),
                 (material("Blend", subtract("Max")), None))
        for entry, expected in cases:
            with self.subTest(entry=entry):
                self.assertEqual(expected, self.module["_subtractive_limitation"](entry))

    def test_portable_additive_is_not_refused(self):
        """Control: the portable Additive mode still returns E = Sa * S and T = 1."""
        emission, transmission, record = self.module["_material_blend"](material("Additive"))
        self.assertEqual([[0.0, 0.0, 0.0, 0.0, 1.0]] * 4, emission)
        self.assertEqual([[1.0, 0.0, 0.0, 0.0, 0.0]] * 4, transmission)
        self.assertEqual("alphaMode", record["source"])


if __name__ == "__main__":
    unittest.main()
